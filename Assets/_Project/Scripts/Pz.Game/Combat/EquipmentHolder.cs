// 装备持有：槽位、负重、医疗/肾上腺素使用、耗电设备的电量与开关
// @trace MECH-011
// @trace NUM-004
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pz.Game
{
    /// <summary>玩家身上携带的装备状态。武器由 WeaponController 单独管弹道。</summary>
    public sealed class EquipmentHolder : MonoBehaviour
    {
        public float baseMoveSpeed = 5f;

        private readonly Dictionary<EquipSlot, EquipmentDef> _equipped = new Dictionary<EquipSlot, EquipmentDef>();
        private readonly Dictionary<string, float> _charge = new Dictionary<string, float>(); // 各设备剩余电量（秒）

        private HealthComponent _health;
        private float _useUntil;
        private EquipmentDef _pendingUse;

        public event Action<string> DeviceDepleted;

        public float MoveSpeed
        {
            get
            {
                var w = WeightSlots;
                var penalty = 0f;
                foreach (var kv in _equipped) penalty += kv.Value.movePenalty;
                var buff = _health != null ? _health.SpeedBuff : 0f;
                return CombatMath.MoveSpeed(baseMoveSpeed, Mathf.RoundToInt(w), buff) * (1f - Mathf.Min(0.5f, penalty));
            }
        }

        public int WeightSlots
        {
            get
            {
                var w = 0f;
                foreach (var kv in _equipped) w += kv.Value.weight;
                return Mathf.RoundToInt(w);
            }
        }

        public bool IsBusy => _useUntil > 0f;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void Update()
        {
            if (_useUntil > 0f && Time.time >= _useUntil)
            {
                _useUntil = 0f;
                ApplyConsumable(_pendingUse);
                _pendingUse = null;
            }

            // 已开启且耗电的设备按秒扣电；耗尽自动关并广播
            var drained = new List<string>();
            foreach (var kv in _charge)
            {
                if (kv.Value <= 0f) continue;
                EquipmentDef d;
                if (!TryGetEquipped(kv.Key, out d) || d.drainPerSecond <= 0f) continue;
                var left = kv.Value - d.drainPerSecond * Time.deltaTime;
                _charge[kv.Key] = Mathf.Max(0f, left);
                if (left <= 0f) drained.Add(kv.Key);
            }
            foreach (var id in drained)
                if (DeviceDepleted != null) DeviceDepleted(id);
        }

        /// <summary>拾取：武器返回给调用方去设置弹道，其余进槽位。</summary>
        public bool Pickup(EquipmentDef def)
        {
            if (def == null) return false;
            _equipped[def.slot] = def;
            if (def.batteryCapacity > 0f) _charge[def.id] = def.batteryCapacity;
            Debug.Log("[PZ] 拾取 " + def.displayName + " → " + def.slot);
            return true;
        }

        public bool TryGetEquipped(string id, out EquipmentDef def)
        {
            foreach (var kv in _equipped)
            {
                if (kv.Value.id == id) { def = kv.Value; return true; }
            }
            def = null;
            return false;
        }

        public EquipmentDef InSlot(EquipSlot slot)
        {
            EquipmentDef d;
            return _equipped.TryGetValue(slot, out d) ? d : null;
        }

        /// <summary>使用消耗品：医疗包回血、肾上腺素加速；带硬直。</summary>
        public bool Use(EquipmentDef def)
        {
            if (def == null || IsBusy) return false;
            if (def.slot != EquipSlot.Utility) return false;
            _pendingUse = def;
            _useUntil = Time.time + Mathf.Max(0f, def.useDuration);
            Debug.Log("[PZ] 使用 " + def.displayName + "（硬直 " + def.useDuration + "s）");
            return true;
        }

        private void ApplyConsumable(EquipmentDef def)
        {
            if (def.healAmount > 0f && _health != null) _health.Heal(def.healAmount);
            if (def.speedBuff > 0f && _health != null) _health.ApplySpeedBuff(def.speedBuff, def.buffDuration);
        }

        /// <summary>切换耗电设备开关。返回当前是否开启。</summary>
        public bool ToggleDevice(string id)
        {
            EquipmentDef d;
            if (!TryGetEquipped(id, out d) || d.drainPerSecond <= 0f) return false;
            if (_charge.ContainsKey(id) && _charge[id] > 0f)
            {
                _charge[id] = 0f; // 关掉即视为停止供电，下次开需要换电池
                return false;
            }
            float cap;
            if (!_charge.TryGetValue(id, out cap) || cap <= 0f)
            {
                var battery = InSlot(EquipSlot.Utility);
                cap = battery != null && battery.batteryCapacity > 0f ? battery.batteryCapacity : 0f;
            }
            _charge[id] = cap;
            return cap > 0f;
        }

        public float ChargeOf(string id)
        {
            float v;
            return _charge.TryGetValue(id, out v) ? v : 0f;
        }
    }
}
