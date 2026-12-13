// @trace MECH-010 上下文实现：所有写操作先过能力门控，事件派发按事件-能力映射校验
using System;
using System.Collections.Generic;
using Pz.Api;

namespace Pz.Host
{
    internal sealed class PluginContext : IPluginContext
    {
        private sealed class GatedBus : IEventBus
        {
            private readonly PluginContext _ctx;
            public GatedBus(PluginContext ctx) { _ctx = ctx; }

            public IDisposable Subscribe<T>(string eventName, Action<T> handler)
            {
                _ctx.RequireCapability(Capability.ReadWorld);
                return _ctx._bus.Subscribe(eventName, handler);
            }

            public void Emit<T>(string eventName, T payload)
            {
                _ctx.RequireCapability(RequiredForEvent(eventName));
                _ctx._bus.Emit(eventName, payload);
            }
        }

        // 事件 -> 所需能力。插件能派发什么，由这张表决定，而不是由插件自称。
        private static Capability RequiredForEvent(string eventName)
        {
            switch (eventName)
            {
                case GameEvents.PlayerDamaged:
                case GameEvents.PlayerDied:
                    return Capability.ModifyHealth;
                case GameEvents.DoorInteracted:
                    return Capability.ControlDoors;
                case GameEvents.RespawnWave:
                case GameEvents.RoundEnded:
                    return Capability.AdminCommand;
                case GameEvents.PlayerSpawned:
                case GameEvents.PlayerEscaped:
                case GameEvents.RoundStarted:
                    return Capability.ReadWorld;
                default:
                    return Capability.AdminCommand;
            }
        }

        private readonly EventBus _bus;
        private readonly IPluginLog _log;
        private readonly List<PlayerSnapshot> _players;
        private readonly HashSet<string> _broadcasts = new HashSet<string>();

        public PluginContext(PluginManifest manifest, string directory, Capability granted,
                             EventBus bus, IPluginLog log, List<PlayerSnapshot> players)
        {
            Info = new InfoImpl(manifest.id, manifest.version, directory);
            Granted = granted;
            _bus = bus;
            _log = log;
            _players = players;
            Events = new GatedBus(this);
        }

        private sealed class InfoImpl : IPluginInfo
        {
            public InfoImpl(string id, string version, string dir) { Id = id; Version = version; Directory = dir; }
            public string Id { get; }
            public string Version { get; }
            public string Directory { get; }
        }

        public IPluginInfo Info { get; }
        public IEventBus Events { get; }
        public IPluginLog Log => _log;
        public Capability Granted { get; }
        public IReadOnlyCollection<string> Outbox => _broadcasts;

        public bool HasCapability(Capability capability) => (Granted & capability) == capability;

        public void RequireCapability(Capability capability)
        {
            if (!HasCapability(capability)) throw new CapabilityDeniedException(Info.Id, capability);
        }

        public PlayerSnapshot[] GetPlayers()
        {
            RequireCapability(Capability.ReadWorld);
            return _players.ToArray();     // 副本，插件改不到仿真状态
        }

        public void SetHealth(int playerId, float health)
        {
            RequireCapability(Capability.ModifyHealth);
            var idx = _players.FindIndex(p => p.Id == playerId);
            if (idx < 0) throw new InvalidOperationException("玩家不存在: " + playerId);
            var p = _players[idx];
            var clamped = Math.Max(0f, Math.Min(health, p.MaxHealth));
            _players[idx] = new PlayerSnapshot(p.Id, p.Name, p.Team, clamped, p.MaxHealth, p.Escaped);
        }

        public void Broadcast(string message)
        {
            RequireCapability(Capability.SendChat);
            _broadcasts.Add(message);
        }

        public void SetDoorOpen(string doorId, bool open)
        {
            RequireCapability(Capability.ControlDoors);
        }
    }

    internal sealed class ConsoleLog : IPluginLog
    {
        private readonly string _prefix;
        public ConsoleLog(string prefix) { _prefix = prefix; }
        public void Info(string m) => Console.WriteLine($"  [{_prefix}][INFO ] {m}");
        public void Warn(string m) => Console.WriteLine($"  [{_prefix}][WARN ] {m}");
        public void Error(string m, Exception e = null) =>
            Console.WriteLine($"  [{_prefix}][ERROR] {m}{(e == null ? "" : " :: " + e.GetType().Name + ": " + e.Message)}");
    }
}
