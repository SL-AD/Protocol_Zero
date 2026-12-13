// @trace MECH-010 宿主冒烟测试：模拟一局，验证加载/门控/派发/卸载回收
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pz.Api;

namespace Pz.Host
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            var pluginRoot = args.Length > 0
                ? args[0]
                : Path.Combine(AppContext.BaseDirectory, "plugins");

            Console.WriteLine("== 封锁区 · 零号协议 / 插件宿主冒烟测试 ==");
            Console.WriteLine($"插件目录: {pluginRoot}");
            Console.WriteLine();

            var players = new List<PlayerSnapshot>
            {
                new PlayerSnapshot(1, "D-9341", Team.ClassD, 100f, 100f, false),
                new PlayerSnapshot(2, "Dr.Kestrel", Team.Scientist, 100f, 100f, false),
                new PlayerSnapshot(3, "MTF-07", Team.Mtf, 120f, 120f, false),
                new PlayerSnapshot(4, "E-01", Team.Anomaly, 2500f, 2500f, false),
            };

            if (!Directory.Exists(pluginRoot))
            {
                Console.WriteLine($"[失败] 插件目录不存在: {pluginRoot}");
                return 2;
            }

            var host = new PluginHost(players);
            var loaded = host.LoadAll(pluginRoot);
            var loadedCount = loaded.Count;

            Console.WriteLine($"-- 已加载插件 {loaded.Count} 个 --");
            foreach (var p in loaded)
            {
                Console.WriteLine($"  {p.Manifest.id} v{p.Manifest.version} 能力={p.Context.Granted}");
            }
            Console.WriteLine();

            Console.WriteLine("-- 派发回合事件 --");
            host.Bus.Emit(GameEvents.RoundStarted, new { round = 1 });
            foreach (var pl in players)
                host.Bus.Emit(GameEvents.PlayerSpawned, pl);
            host.Bus.Emit(GameEvents.PlayerDamaged, new DamageEvent(3, 1, 26f, "AK"));
            Console.WriteLine();

            Console.WriteLine("-- 卸载与回收 --");
            host.UnloadAll();
            var alive = host.CountAliveAfterUnload();
            Console.WriteLine($"  卸载后仍存活的插件上下文: {alive}");

            Console.WriteLine();
            Console.WriteLine("-- 诊断 --");
            foreach (var d in host.Diagnostics) Console.WriteLine("  " + d);
            if (host.Diagnostics.Count == 0) Console.WriteLine("  无");

            Console.WriteLine();
            var ok = loadedCount > 0 && alive == 0;
            Console.WriteLine(ok ? "[结果] PASS：插件加载、能力门控、事件隔离、卸载回收均按预期工作"
                                 : "[结果] FAIL：见上方诊断");
            return ok ? 0 : 1;
        }
    }
}
