// 装备数据定义：脚本可序列化结构 + 默认值表。数值来自 cb-reference.md 第 3/4 节
// @trace MECH-011
// @trace ART-003
using System;
using System.Collections.Generic;

namespace Pz.Game
{
    public enum EquipSlot { None, Primary, Secondary, Armor, Headgear, Utility }

    /// <summary>一件装备的静态数据。运行时实例由 EquipmentRuntime 包装。</summary>
    [Serializable]
    public sealed class EquipmentDef
    {
        public string id;
        public string displayName;
        public EquipSlot slot = EquipSlot.Utility;
        public float weight = 1f;             // 负重格数（可用于 CombatMath.MoveSpeed 的 w）
        public bool isWeapon;
        public float baseDamage;
        public float falloffStart = 8f;
        public float maxRange = 60f;
        public float fireInterval = 0.25f;
        public int magazine = 12;
        public bool automatic;
        public float headMult = -1f;          // <0 表示用全局默认（人类 1.6）
        public float armorAbsorb;             // 护甲吸收率 0–0.75
        public float armorPool;               // 护甲池点数
        public float movePenalty;             // 装备导致移速惩罚（重甲 0.12）
        public float healAmount;              // 医疗包回血
        public float useDuration;             // 使用硬直秒数
        public float speedBuff;               // 肾上腺素加速 0.30
        public float buffDuration;            // 增益持续秒数
        public float drainPerSecond;          // 耗电速率
        public float batteryCapacity;         // 电池容量（秒·速率 单位见 cb-reference）
        public int visionGain = 1;            // 夜视增益档
        public int keycardLevel;              // 权限卡等级

        private static readonly Dictionary<string, EquipmentDef> Defaults = new Dictionary<string, EquipmentDef>
        {
            ["pistol"] = new EquipmentDef { id = "pistol", displayName = "手枪", slot = EquipSlot.Secondary, isWeapon = true, baseDamage = 10f, falloffStart = 8f, maxRange = 40f, fireInterval = 0.28f, magazine = 15, weight = 1f },
            ["rifle"] = new EquipmentDef { id = "rifle", displayName = "步枪", slot = EquipSlot.Primary, isWeapon = true, baseDamage = 26f, falloffStart = 14f, maxRange = 70f, fireInterval = 0.11f, magazine = 30, automatic = true, weight = 2f },
            ["sniper"] = new EquipmentDef { id = "sniper", displayName = "狙击枪", slot = EquipSlot.Primary, isWeapon = true, baseDamage = 95f, falloffStart = 30f, maxRange = 120f, fireInterval = 1.1f, magazine = 5, weight = 3f },
            ["armor_light"] = new EquipmentDef { id = "armor_light", displayName = "轻甲", slot = EquipSlot.Armor, armorAbsorb = 0.60f, armorPool = 200f, weight = 2f },
            ["armor_heavy"] = new EquipmentDef { id = "armor_heavy", displayName = "重甲", slot = EquipSlot.Armor, armorAbsorb = 0.75f, armorPool = 350f, movePenalty = 0.12f, weight = 4f },
            ["medkit"] = new EquipmentDef { id = "medkit", displayName = "医疗包", slot = EquipSlot.Utility, healAmount = 40f, useDuration = 4f, weight = 1f },
            ["stim"] = new EquipmentDef { id = "stim", displayName = "肾上腺素", slot = EquipSlot.Utility, speedBuff = 0.30f, buffDuration = 8f, weight = 0.5f },
            ["mask"] = new EquipmentDef { id = "mask", displayName = "过滤面罩", slot = EquipSlot.Headgear, batteryCapacity = 180f, weight = 1f },
            ["nightvision"] = new EquipmentDef { id = "nightvision", displayName = "夜视仪", slot = EquipSlot.Headgear, drainPerSecond = 1.5f, visionGain = 2, weight = 1f },
            ["snavigator"] = new EquipmentDef { id = "snavigator", displayName = "导航仪", slot = EquipSlot.Utility, drainPerSecond = 1.0f, weight = 1f },
            ["radio"] = new EquipmentDef { id = "radio", displayName = "对讲机", slot = EquipSlot.Utility, drainPerSecond = 0.5f, weight = 1f },
            ["battery_9v"] = new EquipmentDef { id = "battery_9v", displayName = "9V 电池", slot = EquipSlot.Utility, batteryCapacity = 120f, weight = 0.5f },
            ["battery_18v"] = new EquipmentDef { id = "battery_18v", displayName = "18V 电池", slot = EquipSlot.Utility, batteryCapacity = 300f, weight = 1f },
        };

        public static bool TryGet(string id, out EquipmentDef def)
        {
            return Defaults.TryGetValue(id, out def);
        }

        public static IEnumerable<EquipmentDef> All => Defaults.Values;
    }
}
