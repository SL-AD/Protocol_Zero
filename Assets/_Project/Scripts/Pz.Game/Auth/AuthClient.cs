// 服务端通信：UnityWebRequest 协程封装，无第三方库，NET Standard 2.1 直接可用
// @trace PLAT-004
using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Pz.Game
{
    public enum AuthState
    {
        Unknown = 0,
        Required = 1,
        Authenticated = 2,
        Offline = 3
    }

    /// <summary>登录门禁的全局状态：世界生成等待这个状态变为 Authenticated 或 Offline。</summary>
    public static class AuthRuntime
    {
        public static AuthState State = AuthState.Unknown;
        public static string AccountLabel = "";

        public static event Action Changed;

        public static void Set(AuthState state, string label)
        {
            State = state;
            AccountLabel = label ?? "";
            var h = Changed;
            if (h != null) h();
        }

        /// <summary>编辑器关闭 Domain Reload 时必须手动复位，否则改代码后会带着旧的已登录状态进播放。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            State = AuthState.Unknown;
            AccountLabel = "";
            Changed = null;
        }
    }

    public struct AuthResult
    {
        public bool ok;
        public int status;
        public string error;

        public static AuthResult Ok(int status)
        {
            return new AuthResult { ok = true, status = status, error = null };
        }

        public static AuthResult Fail(int status, string error)
        {
            return new AuthResult { ok = false, status = status, error = error };
        }
    }

    public struct ProfileResult
    {
        public bool ok;
        public int status;
        public string error;
        public ProfileEnvelope env;
    }

    /// <summary>
    /// 单例通信组件。挂在场景的 [Auth] 对象上，DontDestroyOnLoad。
    /// 所有方法都是协程，调用方 StartCoroutine 驱动。
    /// </summary>
    public sealed class AuthClient : MonoBehaviour
    {
        public static AuthClient Instance { get; private set; }

        public string BaseUrl = AuthSession.DefaultBaseUrl;
        public string Token = "";
        public int timeoutSeconds = 10;

        private struct HttpReply
        {
            public int status;
            public string body;
            public string netError;

            public bool ok
            {
                get { return status >= 200 && status < 300 && string.IsNullOrEmpty(netError); }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            AuthSession.Load();
            BaseUrl = AuthSession.BaseUrl;
            Token = AuthSession.Token;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ 公开接口

        public IEnumerator Ping(Action<bool> done)
        {
            HttpReply reply = default(HttpReply);
            yield return StartCoroutine(Send("GET", "/healthz", null, false, r => reply = r));
            done(reply.ok);
        }

        public IEnumerator RequestEmailCode(string email, Action<AuthResult> done)
        {
            var body = JsonUtility.ToJson(new EmailCodeRequest { email = email });
            HttpReply reply = default(HttpReply);
            yield return StartCoroutine(Send("POST", "/v1/auth/email/code", body, false, r => reply = r));
            done(ToResult(reply));
        }

        public IEnumerator VerifyEmailCode(string email, string code, Action<AuthResult> done)
        {
            var body = JsonUtility.ToJson(new EmailVerifyRequest { email = email, code = code });
            HttpReply reply = default(HttpReply);
            yield return StartCoroutine(Send("POST", "/v1/auth/email/verify", body, false, r => reply = r));

            if (!reply.ok)
            {
                done(ToResult(reply));
                yield break;
            }

            var resp = Parse<AuthResponse>(reply.body);
            if (resp == null || string.IsNullOrEmpty(resp.token))
            {
                done(AuthResult.Fail(reply.status, "服务端返回的票据为空"));
                yield break;
            }

            Accept(resp);
            done(AuthResult.Ok(reply.status));
        }

        public IEnumerator VerifyGithub(string pat, Action<AuthResult> done)
        {
            // PAT 只在这里出现一次，不写 PlayerPrefs、不打日志
            var body = JsonUtility.ToJson(new GithubVerifyRequest { token = pat });
            HttpReply reply = default(HttpReply);
            yield return StartCoroutine(Send("POST", "/v1/auth/github/verify", body, false, r => reply = r));

            if (!reply.ok)
            {
                done(ToResult(reply));
                yield break;
            }

            var resp = Parse<AuthResponse>(reply.body);
            if (resp == null || string.IsNullOrEmpty(resp.token))
            {
                done(AuthResult.Fail(reply.status, "服务端返回的票据为空"));
                yield break;
            }

            Accept(resp);
            done(AuthResult.Ok(reply.status));
        }

        public IEnumerator FetchProfile(Action<ProfileResult> done)
        {
            HttpReply reply = default(HttpReply);
            yield return StartCoroutine(Send("GET", "/v1/profile", null, true, r => reply = r));

            var result = new ProfileResult { status = reply.status };
            if (!reply.ok)
            {
                result.ok = false;
                result.error = Describe(reply);
                done(result);
                yield break;
            }

            result.ok = true;
            result.env = Parse<ProfileEnvelope>(reply.body);
            done(result);
        }

        public IEnumerator PushProfile(PlayerProfile profile, Action<AuthResult> done)
        {
            var body = JsonUtility.ToJson(new ProfilePutRequest { data = profile });
            HttpReply reply = default(HttpReply);
            yield return StartCoroutine(Send("PUT", "/v1/profile", body, true, r => reply = r));
            done(ToResult(reply));
        }

        /// <summary>会话失效（401/403）时统一清理，避免拿着废票反复请求。</summary>
        public void Invalidate()
        {
            Token = "";
            AuthSession.Clear();
        }

        // ------------------------------------------------------------ 内部

        private void Accept(AuthResponse resp)
        {
            Token = resp.token;
            AuthSession.Token = resp.token;
            AuthSession.ExpiresAt = AuthSession.Now() + Mathf.Max(60, resp.expiresIn);
            if (resp.account != null)
            {
                AuthSession.AccountType = resp.account.type;
                AuthSession.AccountValue = resp.account.value;
                AuthSession.AccountId = resp.account.id;
            }
            AuthSession.BaseUrl = BaseUrl;
            AuthSession.Save();
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PZ] JSON 解析失败: " + ex.Message);
                return null;
            }
        }

        private static AuthResult ToResult(HttpReply reply)
        {
            return reply.ok ? AuthResult.Ok(reply.status) : AuthResult.Fail(reply.status, Describe(reply));
        }

        private static string Describe(HttpReply reply)
        {
            if (!string.IsNullOrEmpty(reply.netError)) return reply.netError;

            var detail = "";
            var err = Parse<ErrorResponse>(reply.body);
            if (err != null) detail = err.detail;
            // FastAPI 的 422 会把 detail 变成数组，JsonUtility 解析失败；直接把原文吐出来更有用
            if (string.IsNullOrEmpty(detail) && !string.IsNullOrEmpty(reply.body) && reply.body.Length < 200)
                detail = reply.body;
            if (string.IsNullOrEmpty(detail)) detail = reply.status > 0 ? ("HTTP " + reply.status) : "请求失败";
            return detail;
        }

        private static string Combine(string baseUrl, string path)
        {
            var b = string.IsNullOrEmpty(baseUrl) ? AuthSession.DefaultBaseUrl : baseUrl.Trim();
            return b.TrimEnd('/') + path;
        }

        private IEnumerator Send(string method, string path, string json, bool auth, Action<HttpReply> done)
        {
            var url = Combine(BaseUrl, path);
            var req = new UnityWebRequest(url, method);
            req.downloadHandler = new DownloadHandlerBuffer();

            if (!string.IsNullOrEmpty(json))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            }

            if (auth && !string.IsNullOrEmpty(Token))
                req.SetRequestHeader("Authorization", "Bearer " + Token);

            req.timeout = timeoutSeconds;

            yield return req.SendWebRequest();

            var reply = new HttpReply
            {
                status = (int)req.responseCode,
                body = req.downloadHandler != null ? req.downloadHandler.text : "",
                netError = null
            };

            if (req.result == UnityWebRequest.Result.ConnectionError)
                reply.netError = "连不上服务端 " + url;
            else if (req.result == UnityWebRequest.Result.DataProcessingError)
                reply.netError = "响应处理失败";
            else if (req.result == UnityWebRequest.Result.ProtocolError && reply.status == 0)
                reply.netError = "协议错误：" + req.error;

            req.Dispose();
            done(reply);
        }
    }
}
