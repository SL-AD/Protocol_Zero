// Unity 侧插件上下文：能力门控 + 只读快照 + 受控写操作（经宿主注入的回调落到真实组件）
// @trace MECH-010
using System;
using System.Collections.Generic;
using Pz.Api;
using UnityEngine;

namespace Pz.Game.Plugins
{
    public sealed class UnityPluginContext : IPluginContext
    {
        private sealed class GatedBus : IEventBus
        {
            private readonly UnityPluginContext _ctx;
            public GatedBus(UnityPluginContext ctx) { _ctx = ctx; }
            public IDisposable Subscribe<T>(string eventName, Action<T> handler)
            {
                _ctx.RequireCapability(Capability.ReadWorld);
                return _ctx._bus.Subscribe(eventName, handler);
            }
            public void Emit<T>(string eventName, T payload)
            {
                _ctx.RequireCapability(RequiredFor(eventName));
                _ctx._bus.Emit(eventName, payload);
            }
        }

        private static Capability RequiredFor(string eventName)
        {
            switch (eventName)
            {
                case GameEvents.PlayerDamaged:
                case GameEvents.PlayerDied: return Capability.ModifyHealth;
                case GameEvents.DoorInteracted: return Capability.ControlDoors;
                case GameEvents.RespawnWave:
                case GameEvents.RoundEnded: return Capability.AdminCommand;
                default: return Capability.ReadWorld;
            }
        }

        // 宿主注入：把 playerId 映射到真实 HealthComponent；插件拿不到组件引用本身
        private delegate HealthComponent HealthResolver(int playerId);
        private readonly UnityEventBus _bus;
        private readonly HealthResolver _resolveHealth;
        private readonly Func<string, IEnumerable<PlayerSnapshot>> _snapshotProvider;
        private readonly Action<string> _broadcast;

        public UnityPluginContext(string id, string version, string dir, Capability granted,
            UnityEventBus bus, Func<string, IEnumerable<PlayerSnapshot>> snapshotProvider,
            HealthResolver resolveHealth, Action<string> broadcast)
        {
            Info = new InfoImpl(id, version, dir);
            Granted = granted;
            _bus = bus;
            _snapshotProvider = snapshotProvider;
            _resolveHealth = resolveHealth;
            _broadcast = broadcast;
            Events = new GatedBus(this);
            Log = new UnityLog(id);
        }

        private sealed class InfoImpl : IPluginInfo
        {
            public InfoImpl(string id, string version, string dir) { Id = id; Version = version; Directory = dir; }
            public string Id { get; }
            public string Version { get; }
            public string Directory { get; }
        }

        private sealed class UnityLog : IPluginLog
        {
            private readonly string _p;
            public UnityLog(string p) { _p = p; }
            public void Info(string m) { Debug.Log("[插件:" + _p + "] " + m); }
            public void Warn(string m) { Debug.LogWarning("[插件:" + _p + "] " + m); }
            public void Error(string m, Exception e)
            { Debug.LogError("[插件:" + _p + "] " + m + (e == null ? "" : " :: " + e.Message)); }
        }

        public IPluginInfo Info { get; }
        public IEventBus Events { get; }
        public IPluginLog Log { get; }
        public Capability Granted { get; }

        public bool HasCapability(Capability capability) { return (Granted & capability) == capability; }

        public void RequireCapability(Capability capability)
        {
            if (!HasCapability(capability)) throw new CapabilityDeniedException(Info.Id, capability);
        }

        public PlayerSnapshot[] GetPlayers()
        {
            RequireCapability(Capability.ReadWorld);
            return _snapshotProvider == null ? new PlayerSnapshot[0] : ToArray(_snapshotProvider(null));
        }

        public void SetHealth(int playerId, float health)
        {
            RequireCapability(Capability.ModifyHealth);
            var hp = _resolveHealth != null ? _resolveHealth(playerId) : null;
            if (hp == null) throw new InvalidOperationException("玩家不存在: " + playerId);
            hp.SetHealth(Mathf.Clamp(health, 0f, hp.maxHealth));
            Log.Info("设置 " + playerId + " 血量为 " + hp.Health);
        }

        public void Broadcast(string message)
        {
            RequireCapability(Capability.SendChat);
            if (_broadcast != null) _broadcast(message);
        }

        public void SetDoorOpen(string doorId, bool open)
        {
            RequireCapability(Capability.ControlDoors);
            Log.Warn("SetDoorOpen 在自用版尚未接到门实例（door=" + doorId + "，open=" + open + "）");
        }

        private static PlayerSnapshot[] ToArray(IEnumerable<PlayerSnapshot> src)
        {
            var list = new List<PlayerSnapshot>();
            if (src != null) list.AddRange(src);
            return list.ToArray();
        }
    }
}
