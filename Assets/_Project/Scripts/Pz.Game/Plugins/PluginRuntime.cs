// Unity 侧插件宿主：Assembly.Load(byte[]) 加载 + JsonUtility 清单 + 能力授予 + 逻辑停用
// 与 .NET PoC 的差异：Mono 不支持可回收 ALC，故"卸载"= 退订 + OnUnload + 标记失效（不释放程序集）
// @trace MECH-010
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Pz.Api;
using UnityEngine;

namespace Pz.Game.Plugins
{
    public sealed class PluginRuntime : MonoBehaviour
    {
        [Tooltip("插件根目录（相对 StreamingAssets，或绝对路径）")]
        public string pluginsFolder = "Plugins";

        private sealed class Loaded
        {
            public PluginManifest manifest;
            public IPlugin instance;
            public UnityPluginContext context;
            public readonly List<IDisposable> subscriptions = new List<IDisposable>();
            public bool active = true;
        }

        private readonly List<Loaded> _loaded = new List<Loaded>();
        private readonly List<string> _diagnostics = new List<string>();
        private UnityEventBus _bus;
        private HealthResolver _healthResolver;
        private Func<IEnumerable<PlayerSnapshot>> _snapshotProvider;
        private Action<string> _broadcast;
        private delegate HealthComponent HealthResolver(int playerId);

        private int _nextPlayerId = 1;
        private readonly Dictionary<int, HealthComponent> _players = new Dictionary<int, HealthComponent>();

        public IReadOnlyList<string> Diagnostics => _diagnostics;
        public UnityEventBus Events { get; private set; }
        public int ActiveCount => _loaded.Count(l => l.active);
        public int SubscriptionCount => _bus == null ? 0 : _bus.SubscriptionCount();

        /// <summary>由 GameBootstrap 注入依赖，避免插件宿主直接依赖具体场景结构。</summary>
        public void Configure(Func<IEnumerable<PlayerSnapshot>> snapshotProvider,
            HealthResolver healthResolver, Action<string> broadcast)
        {
            _snapshotProvider = snapshotProvider;
            _healthResolver = healthResolver;
            _broadcast = broadcast;
        }

        public void RegisterPlayer(int id, HealthComponent hp) { _players[id] = hp; }
        public int NextPlayerId() { return _nextPlayerId++; }

        private void Awake()
        {
            _bus = new UnityEventBus(msg => _diagnostics.Add(msg));
            Events = _bus;
        }

        /// <summary>扫描并加载所有插件。缺清单/无入口/无 IPlugin 实现的跳过并记诊断，不拖垮整批。</summary>
        public void LoadAll()
        {
            _diagnostics.Clear();
            var root = ResolveRoot();
            if (!Directory.Exists(root))
            {
                _diagnostics.Add("[跳过] 插件目录不存在: " + root + "（不影响游戏，仅插件未加载）");
                return;
            }

            foreach (var dir in Directory.GetDirectories(root))
            {
                var mfPath = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mfPath)) continue;
                LoadOne(dir, mfPath);
            }
        }

        private string ResolveRoot()
        {
            if (Path.IsPathRooted(pluginsFolder)) return pluginsFolder;
            return Path.Combine(Application.streamingAssetsPath, pluginsFolder);
        }

        private void LoadOne(string dir, string manifestPath)
        {
            PluginManifest man;
            try
            {
                man = JsonUtility.FromJson<PluginManifest>(File.ReadAllText(manifestPath));
            }
            catch (Exception ex)
            {
                _diagnostics.Add("[跳过] manifest 解析失败 " + Path.GetFileName(dir) + ": " + ex.Message);
                return;
            }
            if (man == null || string.IsNullOrEmpty(man.id))
            {
                _diagnostics.Add("[跳过] manifest 缺 id: " + Path.GetFileName(dir));
                return;
            }
            if (_loaded.Any(l => l.manifest.id == man.id))
            {
                _diagnostics.Add("[跳过] 重复 id: " + man.id);
                return;
            }

            var dllName = string.IsNullOrEmpty(man.entry) ? man.id + ".dll" : man.entry;
            var dllPath = Path.Combine(dir, dllName);
            if (!File.Exists(dllPath))
            {
                _diagnostics.Add("[跳过] " + man.id + " 找不到入口程序集 " + dllName);
                return;
            }

            try
            {
                // 关键：契约由宿主默认上下文（Pz.Api asmdef）提供，保证 IPlugin 类型身份一致
                var asm = Assembly.Load(File.ReadAllBytes(dllPath));
                var type = asm.GetTypes().FirstOrDefault(t =>
                    typeof(IPlugin).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface);
                if (type == null)
                {
                    _diagnostics.Add("[跳过] " + man.id + " 程序集内无 IPlugin 实现");
                    return;
                }

                var granted = Capability.None;
                foreach (var c in man.capabilities ?? new List<string>())
                {
                    Capability parsed;
                    if (Enum.TryParse(c, true, out parsed)) granted |= parsed;
                }

                var ctx = new UnityPluginContext(man.id, man.version, dir, granted, _bus,
                    () => _snapshotProvider != null ? _snapshotProvider() : new PlayerSnapshot[0],
                    id => _healthResolver != null ? _healthResolver(id) : null,
                    msg => { if (_broadcast != null) _broadcast(msg); });

                var instance = (IPlugin)Activator.CreateInstance(type);
                instance.OnLoad(ctx); // 抛异常 → 记诊断，插件不进入活动表
                _loaded.Add(new Loaded { manifest = man, instance = instance, context = ctx });
                _diagnostics.Add("[加载] " + man.id + " v" + man.version + " 能力=" + granted);
            }
            catch (Exception ex)
            {
                _diagnostics.Add("[加载失败] " + man.id + ": " + ex.GetType().Name + " " + ex.Message);
            }
        }

        /// <summary>停用插件（Mono 侧无法真正释放程序集，措辞用"停用"）。</summary>
        public void Disable(string pluginId)
        {
            foreach (var l in _loaded)
            {
                if (l.manifest.id != pluginId || !l.active) continue;
                try { l.instance.OnUnload(); }
                catch (Exception ex) { _diagnostics.Add("[停用异常] " + pluginId + ": " + ex.Message); }
                foreach (var s in l.subscriptions)
                {
                    try { s.Dispose(); } catch { /* 退订失败不阻断 */ }
                }
                l.active = false;
                _diagnostics.Add("[停用] " + pluginId + "（Mono：仅逻辑停用，需重启进程才释放内存）");
            }
        }

        public void DisableAll()
        {
            foreach (var l in _loaded.Select(x => x.manifest.id).ToList()) Disable(l);
        }

        /// <summary>构建玩家只读快照（副本），供插件 GetPlayers 使用。</summary>
        public PlayerSnapshot[] BuildSnapshots()
        {
            var arr = new PlayerSnapshot[_players.Count];
            var i = 0;
            foreach (var kv in _players)
            {
                var hp = kv.Value;
                arr[i++] = new PlayerSnapshot(kv.Key, hp.gameObject.name, Team.ClassD,
                    hp.Health, hp.maxHealth, false);
            }
            return arr;
        }

        private void OnDestroy()
        {
            DisableAll();
        }
    }
}
