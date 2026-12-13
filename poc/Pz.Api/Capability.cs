// @trace MECH-010 能力令牌模型：插件必须在清单里声明，运行时逐个校验
using System;

namespace Pz.Api
{
    /// <summary>插件可申请的宿主能力。数量刻意保持少，每加一个都要评审。</summary>
    [Flags]
    public enum Capability
    {
        None = 0,
        ReadWorld = 1 << 0,      // 只读世界快照
        ModifyHealth = 1 << 1,   // 改血量/护甲
        SpawnEntity = 1 << 2,    // 生成实体
        SendChat = 1 << 3,       // 发聊天/广播
        ControlDoors = 1 << 4,   // 开关门与电梯
        AdminCommand = 1 << 5,   // 执行管理指令
        FileStorage = 1 << 6     // 读写插件自己的数据目录
    }

    /// <summary>未授权调用时抛出，宿主捕获后只记日志，不中断其他插件。</summary>
    public sealed class CapabilityDeniedException : Exception
    {
        public CapabilityDeniedException(string pluginId, Capability required)
            : base($"插件 {pluginId} 未获得能力 {required}，调用被拒绝")
        {
            PluginId = pluginId;
            Required = required;
        }

        public string PluginId { get; }
        public Capability Required { get; }
    }
}
