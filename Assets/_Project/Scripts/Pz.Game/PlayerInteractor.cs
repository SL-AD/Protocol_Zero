// 交互：3m 射线检测，E 键触发，提示由目标自己描述
// @trace MECH-005
using UnityEngine;

namespace Pz.Game
{
    public interface IInteractable
    {
        string GetPrompt(PlayerInteractor player);
        void Interact(PlayerInteractor player);
    }

    public sealed class PlayerInteractor : MonoBehaviour
    {
        public float range = 3f;
        public KeyCode interactKey = KeyCode.E;

        /// <summary>当前持有的最高权限等级，0 表示无卡。</summary>
        public int CardLevel { get; private set; }

        /// <summary>每帧刷新，供 HUD 显示。</summary>
        public string Prompt { get; private set; }

        private Camera _cam;
        private IInteractable _focused;

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();
        }

        private void Update()
        {
            Prompt = null;
            _focused = null;

            if (_cam == null) return;

            var ray = new Ray(_cam.transform.position, _cam.transform.forward);
            if (Physics.Raycast(ray, out var hit, range))
            {
                _focused = hit.collider.GetComponentInParent<IInteractable>();
                if (_focused != null)
                {
                    Prompt = _focused.GetPrompt(this);
                    if (Input.GetKeyDown(interactKey)) _focused.Interact(this);
                }
            }
        }

        public void GrantCard(int level)
        {
            if (level > CardLevel)
            {
                CardLevel = level;
                Debug.Log("[PZ] 获得权限卡 L" + level + "（当前最高 L" + CardLevel + "）");
            }
        }
    }
}
