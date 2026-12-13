using System;
using Pz.Game;

class Program
{
    static int fails = 0;
    static void Check(string name, float got, float want, string unit = "")
    {
        var ok = Math.Abs(got - want) < 0.001f;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}: got={got:0.###}{unit} want={want:0.###}{unit}");
        if (!ok) fails++;
    }

    static void Main()
    {
        Console.WriteLine("--- A. GDD 8.1 原式（LegacyDamage，armor 为减伤率 0-0.40）---");
        Check("全最小 手枪远距四肢满甲", CombatMath.LegacyDamage(10f, 100f, HitZone.Limb, 0.40f, 8f, 40f), 2, " HP");
        Check("全最大 狙击贴脸爆头无甲(已按GDD压1.6)", CombatMath.LegacyDamage(95f, 0f, HitZone.Head, 0f, 30f, 120f), 152, " HP");
        Check("边界 满甲伤害1不归零", CombatMath.LegacyDamage(1f, 0f, HitZone.Torso, 0.40f, 8f, 40f), 1, " HP");

        Console.WriteLine("--- B. 实际结算基础伤害（RawDamage，无护甲，人类爆头 1.6）---");
        Check("手枪远距四肢", CombatMath.RawDamage(10f, 100f, HitZone.Limb, false, 8f, 40f), 3, " HP");
        Check("狙击贴脸爆头1.6", CombatMath.RawDamage(95f, 0f, HitZone.Head, false, 30f, 120f), 152, " HP");
        Check("异常体爆头不吃加成", CombatMath.RawDamage(95f, 0f, HitZone.Head, true, 30f, 120f), 95, " HP");
        Check("四肢0.7倍", CombatMath.RawDamage(100f, 0f, HitZone.Limb, false, 8f, 40f), 70, " HP");

        Console.WriteLine("--- C. 护甲池吸收（ApplyArmor，cb-reference）---");
        var r1 = CombatMath.ApplyArmor(26, 0.60f, 200f);
        Check("轻甲26伤害-掉血", r1.taken, 10, " HP");
        Check("轻甲26伤害-池消耗", r1.absorbed, 15.6f, " 点");
        var r2 = CombatMath.ApplyArmor(26, 0.60f, 5f);
        Check("残池5点-掉血", r2.taken, 21, " HP");
        Check("残池5点-池归零", r2.poolLeft, 0, " 点");
        Check("残池5点-报废标记", r2.brokeThisHit ? 1 : 0, 1);
        var r3 = CombatMath.ApplyArmor(1, 0.40f, 100f);
        Check("满甲伤害1不归零", r3.taken, 1, " HP");

        Console.WriteLine("--- D. 端到端 狙击爆头打轻甲 ---");
        var raw = CombatMath.RawDamage(95f, 0f, HitZone.Head, false, 30f, 120f); // 152
        var end = CombatMath.ApplyArmor(raw, 0.60f, 200f);
        Check("152打轻甲-实际掉血", end.taken, 60, " HP");
        Check("152打轻甲-池剩", end.poolLeft, 108.8f, " 点");

        Console.WriteLine("--- E. 移速（cb-reference）---");
        Check("空手", CombatMath.MoveSpeed(5f, 0), 5f, " m/s");
        Check("满负重6格", CombatMath.MoveSpeed(5f, 6), 3.5f, " m/s");
        Check("满负重+重甲12%", CombatMath.MoveSpeed(5f, 6) * (1f - 0.12f), 3.08f, " m/s");
        Check("负重超界钳制", CombatMath.MoveSpeed(5f, 99), 3.5f, " m/s");

        Console.WriteLine("--- F. 耗电 t=E/r ---");
        Check("9V导航仪", CombatMath.BatterySeconds(120f, 1.0f), 120, " s");
        Check("18V夜视仪", CombatMath.BatterySeconds(300f, 1.5f), 200, " s");
        Check("9V对讲机", CombatMath.BatterySeconds(120f, 0.5f), 240, " s");

        Console.WriteLine(fails == 0 ? "=== ALL PASS ===" : $"=== FAIL={fails} ===");
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
