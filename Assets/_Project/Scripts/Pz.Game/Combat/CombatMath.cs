// 战斗数值核心：GDD 8.1 伤害公式 + cb-reference 三条装备公式
// 纯 System 实现（不依赖 UnityEngine），便于离线编译验算极值
// @trace NUM-001
// @trace NUM-004
using System;

namespace Pz.Game
{
    public enum HitZone { Head, Torso, Limb }

    /// <summary>
    /// 所有战斗数值的唯一真源。任何武器/装备代码都不得内嵌这些系数。
    /// </summary>
    public static class CombatMath
    {
        public const float HumanHeadMultiplier = 1.6f;    // GDD 8.1 结论：人类爆头压到 1.6
        public const float AnomalyHeadMultiplier = 1.0f;  // 异常体不吃爆头加成
        public const float LimbMultiplier = 0.7f;
        public const float TorsoMultiplier = 1.0f;
        public const float MinFalloff = 0.55f;
        public const float MinFinalDamage = 1f;

        public static float HitboxMultiplier(HitZone zone, bool isAnomaly)
        {
            switch (zone)
            {
                case HitZone.Head: return isAnomaly ? AnomalyHeadMultiplier : HumanHeadMultiplier;
                case HitZone.Limb: return LimbMultiplier;
                default: return TorsoMultiplier;
            }
        }

        /// <summary>距离衰减：fullStart 内 1.0，到 maxRange 线性降到 minFalloff。</summary>
        public static float Falloff(float distance, float fullStart, float maxRange)
        {
            if (maxRange <= fullStart) return MinFalloff;
            if (distance <= fullStart) return 1f;
            if (distance >= maxRange) return MinFalloff;
            var t = (distance - fullStart) / (maxRange - fullStart);
            return 1f + (MinFalloff - 1f) * t;
        }

        /// <summary>
        /// 无护甲基础伤害 = max(1, floor(base × falloff × hitbox))。
        /// 护甲另走 ApplyArmor，避免与 (1-armor) 双重减伤（见【假设 H3】）。
        /// </summary>
        public static int RawDamage(float baseDamage, float distance, HitZone zone, bool isAnomaly,
            float fullStart, float maxRange)
        {
            var v = baseDamage * Falloff(distance, fullStart, maxRange) * HitboxMultiplier(zone, isAnomaly);
            return Finalize(v);
        }

        public struct ArmorResult
        {
            public int taken;
            public float absorbed;
            public float poolLeft;
            public bool brokeThisHit;
        }

        /// <summary>
        /// 护甲池吸收（cb-reference）：absorbed = min(pool, raw × absorbRate)；
        /// taken = max(1, raw - absorbed)。池空后 absorb 自然失效，不出现负吸收。
        /// </summary>
        public static ArmorResult ApplyArmor(int raw, float absorbRate, float pool)
        {
            absorbRate = Clamp01(absorbRate);
            pool = Math.Max(0f, pool);
            var want = raw * absorbRate;
            var absorbed = Math.Min(pool, want);
            var taken = Finalize(raw - absorbed);
            var left = pool - absorbed;
            return new ArmorResult
            {
                taken = taken,
                absorbed = absorbed,
                poolLeft = left,
                brokeThisHit = pool > 0f && left <= 0f
            };
        }

        /// <summary>旧口径（GDD 8.1 原式）保留供对照与回归测试，不用于实际结算。</summary>
        public static int LegacyDamage(float baseDamage, float distance, HitZone zone, float armor,
            float fullStart, float maxRange, bool isAnomaly = false)
        {
            var v = baseDamage * Falloff(distance, fullStart, maxRange)
                    * HitboxMultiplier(zone, isAnomaly) * (1f - Clamp01(armor));
            return Finalize(v);
        }

        /// <summary>移速 v = v0 × (1 − 0.05×w) × (1 + buff)，w∈[0,6]。</summary>
        public static float MoveSpeed(float baseSpeed, int weightSlots, float buff = 0f)
        {
            var w = Math.Max(0, Math.Min(6, weightSlots));
            return baseSpeed * (1f - 0.05f * w) * (1f + buff);
        }

        /// <summary>续航 t = E / r（秒）；r≤0 视为不耗电。</summary>
        public static float BatterySeconds(float capacity, float drainPerSecond)
        {
            return drainPerSecond <= 0f ? float.PositiveInfinity : capacity / drainPerSecond;
        }

        private static int Finalize(float v)
        {
            return (int)Math.Max(MinFinalDamage, Math.Floor(v));
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }
    }
}
