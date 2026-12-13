// 登录界面：OnGUI 立即模式，不依赖预制体与 Canvas，避免手写序列化文件
// @trace UI-002
using System.Collections;
using UnityEngine;

namespace Pz.Game
{
    /// <summary>
    /// 三态门禁：启动即静默续期 → 失败才亮界面 → 成功/离线都放行世界生成。
    /// 服务端连不上时必须留「离线进入」，否则自己断网就进不了自己写的游戏。
    /// </summary>
    [RequireComponent(typeof(AuthClient))]
    public sealed class LoginScreen : MonoBehaviour
    {
        private enum Phase
        {
            Boot,
            Ready,
            Busy,
            Done
        }

        private enum Tab
        {
            Email,
            Github
        }

        private static readonly Color Accent = new Color(0.77f, 0.38f, 0.18f);

        private Phase _phase = Phase.Boot;
        private Tab _tab = Tab.Email;
        private string _email = "";
        private string _code = "";
        private string _pat = "";
        private string _msg = "";
        private string _baseUrlInput = "";
        private bool _msgError;
        private float _resendAt;

        private GUIStyle _title;
        private GUIStyle _sub;
        private GUIStyle _label;
        private GUIStyle _input;
        private GUIStyle _button;
        private GUIStyle _tabOn;
        private GUIStyle _tabOff;
        private GUIStyle _msgStyle;
        private GUIStyle _hint;
        private GUIStyle _minor;

        private Texture2D _panelTex;
        private Texture2D _fieldTex;
        private Texture2D _btnTex;
        private Texture2D _btnHoverTex;

        private void Start()
        {
            AuthSession.Load();
            _email = AuthSession.LastEmail;
            _baseUrlInput = AuthSession.BaseUrl;

            if (AuthClient.Instance != null)
            {
                AuthClient.Instance.BaseUrl = AuthSession.BaseUrl;
                AuthClient.Instance.Token = AuthSession.Token;
            }

            SetCursorLocked(false);

            if (AuthSession.HasToken)
            {
                _phase = Phase.Busy;
                _msg = "正在验证登录状态…";
                StartCoroutine(RestoreSession());
            }
            else
            {
                _phase = Phase.Ready;
                if (!string.IsNullOrEmpty(AuthSession.Token))
                {
                    _msg = "本地票据已过期，请重新验证";
                    _msgError = true;
                }
            }
        }

        private IEnumerator RestoreSession()
        {
            ProfileResult r = default(ProfileResult);
            yield return StartCoroutine(AuthClient.Instance.FetchProfile(x => r = x));

            if (r.ok)
            {
                SignIn(AuthSession.AccountValue);
                yield break;
            }

            if (r.status == 401 || r.status == 403)
            {
                AuthClient.Instance.Invalidate();
                _phase = Phase.Ready;
                SetMsg("登录已失效：" + r.error, true);
                yield break;
            }

            _phase = Phase.Ready;
            SetMsg(r.error + "\n服务端没开也能点「离线进入」先玩", true);
        }

        // ------------------------------------------------------------ 动作

        private void SendCode()
        {
            var email = (_email ?? "").Trim();
            if (!IsEmail(email))
            {
                SetMsg("邮箱格式不对，检查 @ 前后", true);
                return;
            }

            AuthSession.LastEmail = email;
            _phase = Phase.Busy;
            SetMsg("正在发送验证码…", false);

            StartCoroutine(AuthClient.Instance.RequestEmailCode(email, r =>
            {
                _phase = Phase.Ready;
                if (r.ok)
                {
                    _resendAt = Time.realtimeSinceStartup + 60f;
                    SetMsg("验证码已发送。它打印在服务端控制台（SMTP 未接）", false);
                }
                else
                {
                    SetMsg(r.error, true);
                }
            }));
        }

        private void SubmitEmail()
        {
            if (_phase == Phase.Busy) return;

            var email = (_email ?? "").Trim();
            if (!IsEmail(email))
            {
                SetMsg("邮箱格式不对", true);
                return;
            }

            if (_code == null || _code.Length != 6)
            {
                SetMsg("请输入 6 位验证码", true);
                return;
            }

            _phase = Phase.Busy;
            SetMsg("正在验证…", false);

            StartCoroutine(AuthClient.Instance.VerifyEmailCode(email, _code, r =>
            {
                if (r.ok)
                {
                    _code = "";
                    SignIn(email);
                }
                else
                {
                    _phase = Phase.Ready;
                    SetMsg(r.error, true);
                }
            }));
        }

        private void SubmitGithub()
        {
            if (_phase == Phase.Busy) return;

            var pat = (_pat ?? "").Trim();
            if (pat.Length < 20)
            {
                SetMsg("PAT 长度不对，github_pat_ 开头通常 90+ 字符", true);
                return;
            }

            _phase = Phase.Busy;
            SetMsg("正在向 GitHub 校验身份…", false);

            StartCoroutine(AuthClient.Instance.VerifyGithub(pat, r =>
            {
                if (r.ok)
                {
                    _pat = "";
                    SignIn("GitHub");
                }
                else
                {
                    _phase = Phase.Ready;
                    SetMsg(r.error, true);
                }
            }));
        }

        private void SignIn(string label)
        {
            _phase = Phase.Done;
            AuthSession.BaseUrl = AuthClient.Instance.BaseUrl;
            AuthSession.Save();
            SetCursorLocked(true);
            AuthRuntime.Set(AuthState.Authenticated, label);
            Debug.Log("[PZ] 登录成功：" + label);
            StartCoroutine(CloudProfile.Pull());
        }

        private void GoOffline()
        {
            _phase = Phase.Done;
            AuthSession.BaseUrl = AuthClient.Instance.BaseUrl;
            AuthSession.Save();
            SetCursorLocked(true);
            AuthRuntime.Set(AuthState.Offline, "离线");
            Debug.Log("[PZ] 离线进入：不校验账号，云档案不同步");
        }

        private void ApplyBaseUrl()
        {
            var v = (_baseUrlInput ?? "").Trim();
            if (v.StartsWith("http://") || v.StartsWith("https://"))
            {
                if (AuthClient.Instance != null) AuthClient.Instance.BaseUrl = v;
                AuthSession.BaseUrl = v;
            }
        }

        private void SetMsg(string text, bool error)
        {
            _msg = text;
            _msgError = error;
        }

        private static bool IsEmail(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            var at = s.IndexOf('@');
            var dot = s.LastIndexOf('.');
            return at > 0 && dot > at + 1 && s.Length > dot + 1;
        }

        private static string DigitsOnly(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(max);
            for (var i = 0; i < s.Length && sb.Length < max; i++)
                if (s[i] >= '0' && s[i] <= '9') sb.Append(s[i]);
            return sb.ToString();
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------ 绘制

        private void OnGUI()
        {
            if (_phase == Phase.Done) return;
            EnsureStyles();

            var oldMatrix = GUI.matrix;
            var s = Mathf.Clamp(Screen.height / 900f, 0.8f, 1.6f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));

            var w = Screen.width / s;
            var h = Screen.height / s;

            GUI.color = new Color(0.035f, 0.045f, 0.05f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

            GUI.color = new Color(1f, 1f, 1f, 0.025f);
            for (var i = 1; i < 24; i++)
                GUI.DrawTexture(new Rect(0f, h / 24f * i, w, 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            const float pw = 520f;
            const float ph = 500f;
            var px = (w - pw) * 0.5f;
            var py = (h - ph) * 0.5f;

            GUI.DrawTexture(new Rect(px, py, pw, ph), _panelTex);
            GUI.color = Accent;
            GUI.DrawTexture(new Rect(px, py, pw, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(px + 32f, py + 24f, pw - 64f, 44f), "PROTOCOL ZERO", _title);
            GUI.Label(new Rect(px + 32f, py + 74f, pw - 64f, 20f), "设施访问验证 · 自用构建", _sub);

            DrawTabs(px, py);
            if (_tab == Tab.Email) DrawEmailTab(px, py, pw);
            else DrawGithubTab(px, py, pw);

            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(new Rect(px + 32f, py + 362f, pw - 64f, 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (!string.IsNullOrEmpty(_msg))
            {
                _msgStyle.normal.textColor = _msgError
                    ? new Color(0.93f, 0.45f, 0.38f)
                    : new Color(0.55f, 0.75f, 0.64f);
                GUI.Label(new Rect(px + 32f, py + 372f, pw - 64f, 42f), _msg, _msgStyle);
            }

            GUI.Label(new Rect(px + 32f, py + 420f, 56f, 18f), "服务端", _hint);
            var url = GUI.TextField(new Rect(px + 92f, py + 414f, pw - 124f, 28f), _baseUrlInput, 140, _inputSmall());
            if (url != _baseUrlInput)
            {
                _baseUrlInput = url;
                ApplyBaseUrl();
            }

            GUI.enabled = _phase != Phase.Busy;
            if (GUI.Button(new Rect(px + 32f, py + 452f, 120f, 30f), "离线进入", _tabOff)) GoOffline();
            GUI.enabled = true;

            GUI.Label(new Rect(px + pw - 216f, py + 458f, 184f, 18f), AuthClient.Instance != null && AuthClient.Instance.BaseUrl.StartsWith("https") ? "v0.2 · TLS" : "v0.2 · 明文 HTTP（仅本机/局域网）", _minor);

            GUI.matrix = oldMatrix;
        }

        private void DrawTabs(float px, float py)
        {
            var ty = py + 108f;
            if (GUI.Button(new Rect(px + 32f, ty, 150f, 34f), "邮箱验证码", _tab == Tab.Email ? _tabOn : _tabOff))
            {
                _tab = Tab.Email;
                _msg = "";
            }

            if (GUI.Button(new Rect(px + 190f, ty, 110f, 34f), "GitHub", _tab == Tab.Github ? _tabOn : _tabOff))
            {
                _tab = Tab.Github;
                _msg = "";
            }
        }

        private void DrawEmailTab(float px, float py, float pw)
        {
            var cy = py + 158f;

            GUI.Label(new Rect(px + 32f, cy, pw - 64f, 18f), "邮箱地址（需已在服务端白名单）", _label);
            _email = GUI.TextField(new Rect(px + 32f, cy + 22f, pw - 64f, 40f), _email, 64, _input);

            var left = _resendAt - Time.realtimeSinceStartup;
            var sendLabel = left > 0f ? ("重发 " + Mathf.CeilToInt(left) + "s") : "发送验证码";

            var prev = GUI.enabled;
            GUI.enabled = prev && left <= 0f && _phase != Phase.Busy;
            if (GUI.Button(new Rect(px + 32f, cy + 74f, 160f, 38f), sendLabel, _button)) SendCode();
            GUI.enabled = prev;

            GUI.Label(new Rect(px + 206f, cy + 84f, pw - 238f, 18f), "验证码在服务端控制台", _hint);

            GUI.Label(new Rect(px + 32f, cy + 126f, pw - 64f, 18f), "6 位验证码", _label);
            _code = DigitsOnly(GUI.TextField(new Rect(px + 32f, cy + 148f, 180f, 40f), _code, 6, _input), 6);

            GUI.enabled = prev && _phase != Phase.Busy;
            if (GUI.Button(new Rect(px + 228f, cy + 148f, pw - 260f, 40f), "登录", _button)) SubmitEmail();
            GUI.enabled = prev;
        }

        private void DrawGithubTab(float px, float py, float pw)
        {
            var cy = py + 158f;

            GUI.Label(new Rect(px + 32f, cy, pw - 64f, 18f), "Personal Access Token（只勾 read:user）", _label);
            _pat = GUI.PasswordField(new Rect(px + 32f, cy + 22f, pw - 64f, 40f), _pat, '*', 200, _input);

            var prev = GUI.enabled;
            GUI.enabled = prev && _phase != Phase.Busy;
            if (GUI.Button(new Rect(px + 32f, cy + 74f, 160f, 38f), "登录", _button)) SubmitGithub();
            GUI.enabled = prev;

            GUI.Label(new Rect(px + 32f, cy + 126f, pw - 64f, 64f),
                "令牌只用于这一次校验，不写入本机、不进日志。\n先把账号加进白名单：python3 app.py add --github 你的用户名",
                _hint);
        }

        private GUIStyle _inputSmallCache;

        private GUIStyle _inputSmall()
        {
            if (_inputSmallCache != null) return _inputSmallCache;
            _inputSmallCache = new GUIStyle(_input);
            _inputSmallCache.fontSize = 13;
            _inputSmallCache.padding = new RectOffset(8, 8, 5, 5);
            return _inputSmallCache;
        }

        private void EnsureStyles()
        {
            if (_title != null) return;

            var font = LoadFont();

            _panelTex = Solid(new Color(0.075f, 0.09f, 0.10f, 0.985f));
            _fieldTex = Solid(new Color(0.115f, 0.135f, 0.145f, 1f));
            _btnTex = Solid(new Color(0.20f, 0.23f, 0.25f, 1f));
            _btnHoverTex = Solid(Accent);

            _title = new GUIStyle();
            _title.font = font;
            _title.fontSize = 34;
            _title.fontStyle = FontStyle.Bold;
            _title.normal.textColor = new Color(0.94f, 0.95f, 0.96f);

            _sub = new GUIStyle();
            _sub.font = font;
            _sub.fontSize = 13;
            _sub.normal.textColor = new Color(0.48f, 0.54f, 0.56f);

            _label = new GUIStyle();
            _label.font = font;
            _label.fontSize = 13;
            _label.normal.textColor = new Color(0.62f, 0.67f, 0.69f);

            _input = new GUIStyle(GUI.skin.textField);
            _input.font = font;
            _input.fontSize = 16;
            _input.padding = new RectOffset(12, 12, 9, 9);
            _input.border = new RectOffset(0, 0, 0, 0);
            _input.alignment = TextAnchor.MiddleLeft;
            _input.normal.background = _fieldTex;
            _input.normal.textColor = new Color(0.90f, 0.92f, 0.93f);
            _input.hover.background = _fieldTex;
            _input.focused.background = _fieldTex;
            _input.focused.textColor = Color.white;

            _button = new GUIStyle(GUI.skin.button);
            _button.font = font;
            _button.fontSize = 16;
            _button.alignment = TextAnchor.MiddleCenter;
            _button.border = new RectOffset(0, 0, 0, 0);
            _button.normal.background = _btnTex;
            _button.normal.textColor = new Color(0.88f, 0.90f, 0.91f);
            _button.hover.background = _btnHoverTex;
            _button.hover.textColor = Color.white;
            _button.active.background = _btnHoverTex;
            _button.active.textColor = Color.white;
            _button.focused.background = _btnTex;

            _tabOn = new GUIStyle(_button);
            _tabOn.fontSize = 14;
            _tabOn.normal.background = _btnHoverTex;
            _tabOn.normal.textColor = Color.white;

            _tabOff = new GUIStyle(_button);
            _tabOff.fontSize = 14;
            _tabOff.normal.background = _btnTex;
            _tabOff.normal.textColor = new Color(0.62f, 0.67f, 0.69f);

            _msgStyle = new GUIStyle(GUI.skin.label);
            _msgStyle.font = font;
            _msgStyle.fontSize = 13;
            _msgStyle.wordWrap = true;
            _msgStyle.alignment = TextAnchor.UpperLeft;

            _hint = new GUIStyle(GUI.skin.label);
            _hint.font = font;
            _hint.fontSize = 12;
            _hint.wordWrap = true;
            _hint.normal.textColor = new Color(0.44f, 0.49f, 0.51f);

            _minor = new GUIStyle(GUI.skin.label);
            _minor.font = font;
            _minor.fontSize = 11;
            _minor.alignment = TextAnchor.MiddleRight;
            _minor.normal.textColor = new Color(0.34f, 0.38f, 0.40f);
        }

        private static Font LoadFont()
        {
            string[] names =
            {
                "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC",
                "Noto Sans CJK SC", "WenQuanYi Micro Hei", "SimHei", "Arial"
            };

            try
            {
                return Font.CreateDynamicFontFromOSFont(names, 18);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            t.hideFlags = HideFlags.DontSave;
            return t;
        }
    }
}
