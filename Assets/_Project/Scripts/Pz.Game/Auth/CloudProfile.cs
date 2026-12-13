// 云档案：登录后拉取、退出/定时上传；只同步偏好与统计，不同步局内状态
// @trace PLAT-004
using System;
using System.Collections;
using UnityEngine;

namespace Pz.Game
{
    public static class CloudProfile
    {
        public static PlayerProfile Current = new PlayerProfile();
        public static bool Loaded;

        public static IEnumerator Pull()
        {
            if (AuthClient.Instance == null) yield break;

            ProfileResult r = default(ProfileResult);
            yield return AuthClient.Instance.StartCoroutine(
                AuthClient.Instance.FetchProfile(x => r = x));

            if (!r.ok)
            {
                Debug.LogWarning("[PZ] 云档案拉取失败：" + r.error);
                if (r.status == 401 || r.status == 403) AuthClient.Instance.Invalidate();
                yield break;
            }

            if (r.env != null && r.env.exists && r.env.data != null)
            {
                Current = r.env.data;
                Loaded = true;
                Debug.Log("[PZ] 云档案已加载：fov=" + Current.fov + " best=" + Current.bestExtract);
                ApplyToScene();
            }
            else
            {
                // 首次登录没有档案，用默认值并立刻写一份，避免服务端一直是空文件
                Loaded = true;
                Current.displayName = AuthSession.AccountValue;
                yield return AuthClient.Instance.StartCoroutine(Push());
            }
        }

        public static IEnumerator Push()
        {
            if (AuthClient.Instance == null) yield break;

            Current.updatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            AuthResult r = default(AuthResult);
            yield return AuthClient.Instance.StartCoroutine(
                AuthClient.Instance.PushProfile(Current, x => r = x));

            if (!r.ok) Debug.LogWarning("[PZ] 云档案上传失败：" + r.error);
            else Debug.Log("[PZ] 云档案已上传");
        }

        /// <summary>档案晚于场景加载时，把 FOV 之类已生效的项补到现有相机上。</summary>
        public static void ApplyToScene()
        {
            var cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (cam != null) cam.fieldOfView = Mathf.Clamp(Current.fov, 60f, 110f);
        }
    }
}
