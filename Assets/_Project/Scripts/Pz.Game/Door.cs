// 权限门：读卡 0.8s 硬直（可被打断），滑动开合，等级不足只给红灯反馈
// @trace MECH-005
using System.Collections;
using UnityEngine;

namespace Pz.Game
{
    public sealed class Door : MonoBehaviour, IInteractable
    {
        public string doorId = "DOOR";
        public int requiredLevel = 1;
        public float readTime = 0.8f;
        public float slideDistance = 2.4f;
        public float slideDuration = 0.35f;
        public Transform leaf;

        private Vector3 _closedLocalPos;
        private bool _open;
        private bool _busy;
        private Material _lamp;

        private void Awake()
        {
            if (leaf == null) leaf = transform;
            _closedLocalPos = leaf.localPosition;

            // 门楣指示灯：绿=已开，红=锁定，黄=可读卡
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "Lamp";
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            lamp.transform.localScale = Vector3.one * 0.18f;
            _lamp = new Material(Shader.Find("Standard")) { color = new Color(0.85f, 0.75f, 0.2f) };
            lamp.GetComponent<Renderer>().sharedMaterial = _lamp;
        }

        public string GetPrompt(PlayerInteractor player)
        {
            if (_busy) return "读卡中…";
            if (_open) return "[E] 关门";
            return player.CardLevel >= requiredLevel
                ? "[E] 读卡开门（L" + requiredLevel + "）"
                : "需要 L" + requiredLevel + " 权限卡";
        }

        public void Interact(PlayerInteractor player)
        {
            if (_busy) return;

            if (_open)
            {
                StartCoroutine(Slide(false));
                return;
            }

            if (player.CardLevel < requiredLevel)
            {
                Debug.Log("[PZ] " + doorId + " 拒绝：需要 L" + requiredLevel + "，当前 L" + player.CardLevel);
                StartCoroutine(BlinkError());
                return;
            }

            StartCoroutine(ReadThenOpen());
        }

        private IEnumerator ReadThenOpen()
        {
            _busy = true;
            if (_lamp != null) _lamp.color = new Color(0.9f, 0.9f, 0.35f);
            yield return new WaitForSeconds(readTime);
            _busy = false;
            StartCoroutine(Slide(true));
        }

        private IEnumerator Slide(bool open)
        {
            _busy = true;
            var from = leaf.localPosition;
            var to = open ? _closedLocalPos + new Vector3(slideDistance, 0f, 0f) : _closedLocalPos;
            var t = 0f;

            while (t < 1f)
            {
                t += Time.deltaTime / slideDuration;
                leaf.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            leaf.localPosition = to;
            _open = open;
            _busy = false;
            if (_lamp != null) _lamp.color = open ? new Color(0.35f, 0.8f, 0.45f) : new Color(0.85f, 0.75f, 0.2f);
            Debug.Log("[PZ] " + doorId + (open ? " 已开启" : " 已关闭"));
        }

        private IEnumerator BlinkError()
        {
            if (_lamp == null) yield break;
            var original = _lamp.color;
            for (var i = 0; i < 3; i++)
            {
                _lamp.color = new Color(0.85f, 0.2f, 0.2f);
                yield return new WaitForSeconds(0.12f);
                _lamp.color = original;
                yield return new WaitForSeconds(0.12f);
            }
        }
    }
}
