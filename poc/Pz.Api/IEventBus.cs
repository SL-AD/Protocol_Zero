// @trace MECH-010 事件总线契约：只传快照，不传可变对象引用
using System;

namespace Pz.Api
{
    public interface IEventBus
    {
        /// <summary>返回值用于取消订阅；插件卸载时宿主兜底清理，避免泄漏。</summary>
        IDisposable Subscribe<T>(string eventName, Action<T> handler);

        /// <summary>只能派发自己声明过能力的事件；未声明抛 CapabilityDeniedException。</summary>
        void Emit<T>(string eventName, T payload);
    }

    /// <summary>事件名集中定义，禁止插件自造字符串常量导致拼写漂移。</summary>
    public static class GameEvents
    {
        public const string RoundStarted = "round.started";
        public const string RoundEnded = "round.ended";
        public const string PlayerSpawned = "player.spawned";
        public const string PlayerDamaged = "player.damaged";
        public const string PlayerDied = "player.died";
        public const string PlayerEscaped = "player.escaped";
        public const string DoorInteracted = "door.interacted";
        public const string RespawnWave = "respawn.wave";
    }
}
