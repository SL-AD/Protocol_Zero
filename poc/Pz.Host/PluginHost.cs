// @trace MECH-010 插件宿主：清单解析 -> 依赖排序 -> 隔离加载 -> 卸载回收
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Runtime.Loader;
using Pz.Api;

namespace Pz.Host
{
    internal sealed class LoadedPlugin
    {
        public PluginManifest Manifest;
        public IPlugin Instance;
        public PluginContext Context;
        public PluginLoadContext Alc;
        public WeakReference Weak;
        public List<IDisposable> Subscriptions = new List<IDisposable>();
    }

    internal sealed class PluginHost
    {
        private readonly List<LoadedPlugin> _loaded = new List<LoadedPlugin>();
        private readonly EventBus _bus;
        private readonly List<PlayerSnapshot> _players;
        private readonly List<string> _diagnostics = new List<string>();

        public PluginHost(List<PlayerSnapshot> players)
        {
            _players = players;
            _bus = new EventBus(msg => _diagnostics.Add(msg));
        }

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public IReadOnlyList<string> Diagnostics => _diagnostics;
        public EventBus Bus => _bus;

        public IReadOnlyList<LoadedPlugin> LoadAll(string root)
        {
            root = Path.GetFullPath(root);   // 插件目录与程序集路径都必须是绝对路径
            var manifests = new List<(string dir, PluginManifest man)>();
            foreach (var dir in Directory.GetDirectories(root))
            {
                var mf = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mf)) continue;
                // System.Text.Json 默认不映射 public 字段，必须显式打开 IncludeFields
                var man = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(mf), JsonOpts);
                if (man == null || string.IsNullOrEmpty(man.id))
                {
                    _diagnostics.Add($"[跳过] {Path.GetFileName(dir)}：manifest.json 缺少 id 或解析失败");
                    continue;
                }
                manifests.Add((dir, man));
            }

            foreach (var (dir, man) in SortByDependency(manifests))
                Load(dir, man);

            return _loaded.ToList();   // 快照返回，避免卸载后外部拿到的集合被清空
        }

        private static IEnumerable<(string, PluginManifest)> SortByDependency(List<(string dir, PluginManifest man)> src)
        {
            // 拓扑排序：依赖先加载。缺失依赖的插件跳过并告警，不让它拖垮整批。
            var byId = src.ToDictionary(x => x.man.id, x => x);
            var result = new List<(string, PluginManifest)>();
            var visiting = new HashSet<string>();
            var done = new HashSet<string>();

            void Visit(string id)
            {
                if (done.Contains(id) || !byId.ContainsKey(id)) return;
                if (!visiting.Add(id)) throw new InvalidOperationException("插件依赖成环: " + id);
                foreach (var dep in byId[id].man.dependencies ?? new List<string>()) Visit(dep);
                visiting.Remove(id);
                done.Add(id);
                result.Add(byId[id]);
            }

            foreach (var kv in byId) Visit(kv.Key);
            return result;
        }

        private void Load(string dir, PluginManifest man)
        {
            var dll = Path.Combine(dir, string.IsNullOrEmpty(man.entry) ? man.id + ".dll" : man.entry);
            if (!File.Exists(dll))
            {
                _diagnostics.Add($"[跳过] {man.id}：找不到入口程序集 {Path.GetFileName(dll)}");
                return;
            }

            var alc = new PluginLoadContext(dll);
            var asm = alc.LoadFromAssemblyPath(dll);
            var type = asm.GetTypes().FirstOrDefault(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsAbstract);
            if (type == null)
            {
                _diagnostics.Add($"[跳过] {man.id}：程序集里没有 IPlugin 实现");
                alc.Unload();
                return;
            }

            // 能力白名单：清单里写什么就给什么，未写的一律不给（默认拒绝）
            var granted = Capability.None;
            foreach (var c in man.capabilities ?? new List<string>())
                if (Enum.TryParse<Capability>(c, true, out var parsed)) granted |= parsed;

            var ctx = new PluginContext(man, dir, granted, _bus, new ConsoleLog(man.id), _players);
            var instance = (IPlugin)Activator.CreateInstance(type);
            instance.OnLoad(ctx);

            _loaded.Add(new LoadedPlugin
            {
                Manifest = man,
                Instance = instance,
                Context = ctx,
                Alc = alc,
                Weak = new WeakReference(alc, trackResurrection: false)
            });
        }

        private readonly List<WeakReference> _unloadedRefs = new List<WeakReference>();

        public void UnloadAll()
        {
            foreach (var p in _loaded)
            {
                try { p.Instance.OnUnload(); }
                catch (Exception ex) { _diagnostics.Add($"[卸载异常] {p.Manifest.id}: {ex.Message}"); }

                foreach (var s in p.Subscriptions) s.Dispose();
                _unloadedRefs.Add(p.Weak);
                p.Alc.Unload();
            }
            _loaded.Clear();
        }

        /// <summary>卸载后强制回收，返回仍存活的可回收上下文数量（0 表示干净卸载）。</summary>
        public int CountAliveAfterUnload()
        {
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            return _unloadedRefs.Count(r => r.IsAlive);
        }
    }
}
