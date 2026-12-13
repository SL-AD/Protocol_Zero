// 通用装备拾取物：按 EquipmentDef.id 取默认数据，E 拾取后进玩家槽位
// @trace MECH-011
// @trace ART-003
using UnityEngine;

namespace Pz.Game
{
    public sealed class PickupItem : MonoBehaviour, IInteractable
    {
        public string defId = "medkit";
        public bool consumed = true;
        private EquipmentDef _def;
        private Vector3 _basePos;

        private void Awake()
        {
            if (!EquipmentDef.TryGet(defId, out _def))
                Debug.LogWarning("[PZ] 拾取物引用了未知装备 id: " + defId);
            _basePos = transform.position;
        }

        private void Update()
        {
            transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.World);
            transform.position = _basePos + Vector3.up * (0.08f * Mathf.Sin(Time.time * 2f));
        }

        public string GetPrompt(PlayerInteractor player)
        {
            return _def == null ? "[E] 未知物品" : "[E] 拾取 " + _def.displayName;
        }

        public void Interact(PlayerInteractor player)
        {
            if (_def == null) return;
            var holder = player.GetComponent<EquipmentHolder>();
            var health = player.GetComponent<HealthComponent>();

            if (_def.isWeapon)
            {
                var cam = player.GetComponentInChildren<Camera>();
                var wpn = cam != null ? cam.GetComponent<WeaponController>() : null;
                if (wpn != null) wpn.SetWeapon(_def);
            }
            else if (_def.armorPool > 0f && health != null)
            {
                health.EquipArmor(_def.armorAbsorb, _def.armorPool);
            }
            else if (holder != null)
            {
                holder.Pickup(_def);
            }

            if (consumed) Destroy(gameObject);
        }
    }
}
