// 生命与护甲：血量结算 + 护甲池吸收 + 状态标记（眩晕/毒气/加速）
// @trace MECH-011
// @trace NUM-001
using System;
using UnityEngine;

namespace Pz.Game
{
    /// <summary>挂在玩家/靶子/异常体上。所有伤害必须经 TakeDamage，禁止外部直接改 health。</summary>
    public sealed class HealthComponent : MonoBehaviour
    {
        [Header("基础")]
        public float maxHealth = 100f;
        public bool isAnomaly;
        public int teamId = 1;

        [Header("护甲")]
        public float armorPool;
        public float armorAbsorb;

        public float Health { get; private set; }
        public bool Alive => Health > 0f;
        public float ArmorLeft => armorPool;

        // 供 UI / 插件读取的瞬时状态
        public bool Stunned { get; private set; }
        public bool InToxic { get; private set; }
        public float SpeedBuff { get; private set; }
        private float _buffUntil;

        public event Action<HealthComponent, int, string> Damaged;
        public event Action<HealthComponent, string> Died;

        private void Awake()
        {
            Health = maxHealth;
        }

        private void Update()
        {
            if (_buffUntil > 0f && Time.time >= _buffUntil)
            {
                _buffUntil = 0f;
                SpeedBuff = 0f;
            }
        }

        /// <summary>核心伤害入口：先算基础伤害，再走护甲池，最后扣血。</summary>
        public CombatMath.ArmorResult TakeDamage(float baseDamage, HitZone zone, float distance,
            float falloffStart, float maxRange, string cause)
        {
            if (!Alive) return default;

            var raw = CombatMath.RawDamage(baseDamage, distance, zone, isAnomaly, falloffStart, maxRange);
            var res = CombatMath.ApplyArmor(raw, armorAbsorb, armorPool);
            armorPool = Mathf.Max(0f, res.poolLeft);
            Health = Mathf.Max(0f, Health - res.taken);
            Debug.Log("[PZ] " + gameObject.name + " 受击 " + res.taken + " HP（cause=" + cause + "，护甲吸收 " + res.absorbed + "）");

            if (Damaged != null) Damaged(this, res.taken, cause);
            if (!Alive && Died != null) Died(this, cause);
            return res;
        }

        public void Heal(float amount)
        {
            Health = Mathf.Clamp(Health + amount, 0f, maxHealth);
        }

        /// <summary>受控写入：仅供插件上下文等已通过能力门控的调用方使用。</summary>
        public void SetHealth(float value)
        {
            Health = Mathf.Clamp(value, 0f, maxHealth);
        }

        public void EquipArmor(float absorb, float pool)
        {
            armorAbsorb = Mathf.Clamp01(absorb);
            armorPool = Mathf.Max(0f, pool);
        }

        public void ApplyStun(float seconds)
        {
            Stunned = true;
            CancelInvoke(nameof(ClearStun));
            Invoke(nameof(ClearStun), Mathf.Max(0.05f, seconds));
        }

        public void ApplyToxic(bool on) { InToxic = on; }

        public void ApplySpeedBuff(float buff, float duration)
        {
            SpeedBuff = buff;
            _buffUntil = Time.time + duration;
        }

        public void ResetForRound()
        {
            Health = maxHealth;
            Stunned = false;
            InToxic = false;
            SpeedBuff = 0f;
            _buffUntil = 0f;
        }

        private void ClearStun() { Stunned = false; }
    }
}
