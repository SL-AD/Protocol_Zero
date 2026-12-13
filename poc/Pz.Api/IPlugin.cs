// @trace MECH-010 插件契约与清单模型
using System;
using System.Collections.Generic;

namespace Pz.Api
{
    /// <summary>插件入口。宿主用反射找到实现该接口的唯一类型并实例化。</summary>
    public interface IPlugin
    {
        void OnLoad(IPluginContext context);
        void OnUnload();
    }

    /// <summary>清单 manifest.json 的强类型映射，由宿主解析后交给加载器。</summary>
    [Serializable]
    public sealed class PluginManifest
    {
        public string id;
        public string name;
        public string version;
        public string author;
        /// <summary>面向玩家的能力说明，管理台展示用。</summary>
        public string description;
        public string entry;
        public List<string> capabilities = new List<string>();
        /// <summary>依赖的插件 id，加载时做拓扑排序。</summary>
        public List<string> dependencies = new List<string>();
    }

    /// <summary>插件元数据，运行时通过上下文读取，避免插件自己硬编码。</summary>
    public interface IPluginInfo
    {
        string Id { get; }
        string Version { get; }
        string Directory { get; }
    }
}
