// @trace MECH-010 示例插件：订阅出生事件、合法广播、并故意越权以验证门控
using System;
using Pz.Api;

namespace Pz.Plugin.Sample
{
    public sealed class SamplePlugin : IPlugin
    {
        private IPluginContext _ctx;
        private IDisposable _subSpawn;

        public void OnLoad(IPluginContext context)
        {
            _ctx = context;
            _ctx.Log.Info($"已加载 v{context.Info.Version}，能力={context.GetType().Name}");

            _subSpawn = _ctx.Events.Subscribe<PlayerSnapshot>(
                GameEvents.PlayerSpawned,
                p => _ctx.Log.Info($"观察到出生: #{p.Id} {p.Name} 阵营={p.Team} HP={p.Health}"));

            // 有 SendChat：合法
            if (_ctx.HasCapability(Capability.SendChat))
                _ctx.Broadcast("[示例插件] 收容协议已启动");

            // 没有 ModifyHealth：应当被拒绝，且不影响后续逻辑
            try
            {
                _ctx.Events.Emit(GameEvents.PlayerDamaged, new DamageEvent(1, 2, 15f, "sample-plugin"));
                _ctx.Log.Error("越权调用竟然通过了，门控有漏洞");
            }
            catch (CapabilityDeniedException ex)
            {
                _ctx.Log.Warn("越权调用被拒绝（预期行为）: " + ex.Required);
            }

            // 没有 ControlDoors：直接调 API 也必须被拒
            try
            {
                _ctx.SetDoorOpen("HZ_GATE_A", true);
                _ctx.Log.Error("越权开门竟然通过了，门控有漏洞");
            }
            catch (CapabilityDeniedException ex)
            {
                _ctx.Log.Warn("越权开门被拒绝（预期行为）: " + ex.Required);
            }
        }

        public void OnUnload()
        {
            _subSpawn?.Dispose();
            _ctx?.Log.Info("已卸载，订阅已释放");
        }
    }
}
