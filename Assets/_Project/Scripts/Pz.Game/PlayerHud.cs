// 极简 HUD：准星 + 交互提示 + 持卡等级。M1 用 OnGUI，正式版换 Canvas
// @trace UI-001
using UnityEngine;

namespace Pz.Game
{
    public sealed class PlayerHud : MonoBehaviour
    {
        public PlayerInteractor interactor;

        private GUIStyle _promptStyle;
        private GUIStyle _infoStyle;

        private void OnGUI()
        {
            if (interactor == null) return;

            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = new Color(0.9f, 0.92f, 0.94f) }
                };
                _infoStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    normal = { textColor = new Color(0.8f, 0.84f, 0.86f) }
                };
            }

            // 准星
            var cx = Screen.width * 0.5f;
            var cy = Screen.height * 0.5f;
            GUI.color = new Color(1f, 1f, 1f, 0.75f);
            GUI.DrawTexture(new Rect(cx - 1f, cy - 8f, 2f, 16f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 8f, cy - 1f, 16f, 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (!string.IsNullOrEmpty(interactor.Prompt))
                GUI.Label(new Rect(0f, cy + 40f, Screen.width, 30f), interactor.Prompt, _promptStyle);

            GUI.Label(new Rect(20f, 20f, 320f, 24f), "权限卡：L" + interactor.CardLevel, _infoStyle);
            GUI.Label(new Rect(20f, 44f, 420f, 24f), "WASD 移动 / Shift 冲刺 / 空格跳 / E 交互", _infoStyle);
            var who = string.IsNullOrEmpty(AuthRuntime.AccountLabel) ? "未验证" : AuthRuntime.AccountLabel;
            GUI.Label(new Rect(20f, 68f, 420f, 24f), "账号：" + who, _infoStyle);
        }
    }
}
