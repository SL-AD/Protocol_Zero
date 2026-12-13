// @trace MECH-010 故障插件：在回调里抛异常，用于验证宿主隔离（不应拖垮其他插件与主循环）
using System;
using Pz.Api;

namespace Pz.Plugin.Crashy
{
    public sealed class CrashyPlugin : IPlugin
    {
        private IDisposable _sub;

        public void OnLoad(IPluginContext context)
        {
            _sub = context.Events.Subscribe<PlayerSnapshot>(GameEvents.PlayerSpawned, p =>
            {
                if (p.Id == 2) throw new InvalidOperationException("故意在回调里抛异常");
            });
            context.Log.Info("已加载，将在玩家 #2 出生时抛异常");
        }

        public void OnUnload() => _sub?.Dispose();
    }
}
