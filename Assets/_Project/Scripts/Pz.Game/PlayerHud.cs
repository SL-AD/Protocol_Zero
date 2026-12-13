// 对局 HUD：准星（含后坐力扩散）/ 交互提示 / 血甲条 / 弹药 / 负重 / 状态 / 账号
// OnGUI 立即模式，不生成 Canvas 或预制体（沿用既定原则：不手写序列化文件）
// @trace UI-001
using UnityEngine;

namespace Pz.Game
{
    public sealed class PlayerHud : MonoBehaviour
    {
        [Header("引用（留空则自动查找，便于手工搭场景）")]
        public PlayerInteractor interactor;
        public HealthComponent health;
        public WeaponController weapon;
        public EquipmentHolder equipment;

        private GUIStyle _prompt;
        private GUIStyle _info;
        private GUIStyle _big;
        private GUIStyle _ammo;
        private Texture2D _barBg;
        private Texture2D _barHp;
        private Texture2D _barArmor;

        private const float cHpMax = 100f;

        private void Awake()
        {
            if (interactor == null) interactor = GetComponent<PlayerInteractor>();
            if (health == null) health = GetComponent<HealthComponent>();
            if (weapon == null) weapon = GetComponentInChildren<WeaponController>();
            if (equipment == null) equipment = GetComponent<EquipmentHolder>();
        }

        private void OnGUI()
        {
            EnsureStyles();
            DrawCrosshair();
            DrawPrompt();
            DrawVitals();
            DrawAmmo();
            DrawStatus();
        }

        private void EnsureStyles()
        {
            if (_info != null) return;
            _prompt = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.90f, 0.92f, 0.94f) }
            };
            _info = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13, normal = { textColor = new Color(0.78f, 0.82f, 0.85f) }
            };
            _big = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15, fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.96f, 0.97f, 0.98f) }
            };
            _ammo = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.95f, 0.95f, 0.92f) }
            };
            _barBg = Solid(new Color(0.12f, 0.13f, 0.14f, 0.85f));
            _barHp = Solid(new Color(0.78f, 0.26f, 0.24f));      // 血红
            _barArmor = Solid(new Color(0.30f, 0.56f, 0.70f));   // 冷蓝
        }

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void DrawCrosshair()
        {
            var cx = Screen.width * 0.5f;
            var cy = Screen.height * 0.5f;
            var spread = 6f;
            if (weapon != null) spread += Mathf.Min(14f, weapon.RecoilPitch() * 4f);
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(cx - 1f, cy - spread - 4f, 2f, 8f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1f, cy + spread - 4f, 2f, 8f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - spread - 4f, cy - 1f, 8f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + spread - 4f, cy - 1f, 8f, 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawPrompt()
        {
            if (interactor == null || string.IsNullOrEmpty(interactor.Prompt)) return;
            var cy = Screen.height * 0.5f;
            GUI.Label(new Rect(0f, cy + 52f, Screen.width, 30f), interactor.Prompt, _prompt);
        }

        private void DrawVitals()
        {
            var x = 22f;
            var y = Screen.height - 92f;
            var barW = 220f;

            if (health != null)
            {
                GUI.DrawTexture(new Rect(x, y, barW, 16f), _barBg);
                var hpFrac = Mathf.Clamp01(health.Health / cHpMax);
                GUI.DrawTexture(new Rect(x, y, barW * hpFrac, 16f), _barHp);
                GUI.Label(new Rect(x + 6f, y - 1f, barW - 12f, 18f), "HP " + Mathf.CeilToInt(health.Health) + "/" + Mathf.CeilToInt(health.maxHealth), _info);

                if (health.armorAbsorb > 0f || health.ArmorLeft > 0f)
                {
                    var ay = y + 20f;
                    var frac = Mathf.Clamp01(health.ArmorLeft / 350f);
                    GUI.DrawTexture(new Rect(x, ay, barW, 10f), _barBg);
                    GUI.DrawTexture(new Rect(x, ay, barW * frac, 10f), _barArmor);
                    GUI.Label(new Rect(x + 6f, ay - 2f, barW - 12f, 14f), "护甲 " + Mathf.CeilToInt(health.ArmorLeft), _info);
                }
            }
            else
            {
                GUI.Label(new Rect(x, y, barW, 20f), "无生命组件", _info);
            }

            var card = interactor != null ? "L" + interactor.CardLevel : "L?";
            GUI.Label(new Rect(x, Screen.height - 28f, 260f, 22f), "权限卡：" + card + "   WASD/Shift/空格/E", _info);
            var who = string.IsNullOrEmpty(AuthRuntime.AccountLabel) ? "未验证" : AuthRuntime.AccountLabel;
            GUI.Label(new Rect(x, Screen.height - 50f, 360f, 22f), "账号：" + who, _info);

            if (equipment != null)
                GUI.Label(new Rect(x, Screen.height - 72f, 260f, 22f), "负重：" + equipment.WeightSlots + "/6   移速：" + equipment.MoveSpeed.ToString("0.00") + " m/s", _info);
        }

        private void DrawAmmo()
        {
            if (weapon == null || weapon.def == null) return;
            var x = Screen.width - 190f;
            var y = Screen.height - 78f;
            var txt = (weapon.IsReloading ? "换弹…" : weapon.AmmoInMag.ToString()) + " / " + weapon.AmmoReserve;
            GUI.Label(new Rect(x - 80f, y, 240f, 40f), txt, _ammo);
            GUI.Label(new Rect(x - 80f, y + 38f, 240f, 22f), weapon.def.displayName, _info);
        }

        private void DrawStatus()
        {
            if (health == null) return;
            var lines = "";
            if (health.Stunned) lines += "眩晕  ";
            if (health.InToxic) lines += "毒气中  ";
            if (health.SpeedBuff > 0f) lines += "加速+" + Mathf.RoundToInt(health.SpeedBuff * 100f) + "%";
            if (lines.Length > 0)
                GUI.Label(new Rect(Screen.width * 0.5f - 150f, 20f, 300f, 24f), lines, _big);
        }
    }
}
