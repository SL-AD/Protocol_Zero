// @trace MECH-010 上下文：插件只能通过它接触宿主，能力不足即拒绝
using System;

namespace Pz.Api
{
    public interface IPluginContext
    {
        IPluginInfo Info { get; }
        IEventBus Events { get; }
        IPluginLog Log { get; }

        bool HasCapability(Capability capability);

        /// <summary>带门控的写操作入口：无能力直接抛 CapabilityDeniedException。</summary>
        void RequireCapability(Capability capability);

        /// <summary>查询在线玩家只读快照，需要 ReadWorld。</summary>
        PlayerSnapshot[] GetPlayers();

        /// <summary>改血量，需要 ModifyHealth。</summary>
        void SetHealth(int playerId, float health);

        /// <summary>广播，需要 SendChat。</summary>
        void Broadcast(string message);

        /// <summary>开关门，需要 ControlDoors。</summary>
        void SetDoorOpen(string doorId, bool open);
    }

    public interface IPluginLog
    {
        void Info(string message);
        void Warn(string message);
        void Error(string message, Exception exception = null);
    }
}
