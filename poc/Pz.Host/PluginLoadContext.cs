// @trace MECH-010 隔离加载：可回收 AssemblyLoadContext，契约程序集回退默认上下文
using System;
using System.Reflection;
using System.Runtime.Loader;

namespace Pz.Host
{
    internal sealed class PluginLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;

        public PluginLoadContext(string pluginDllPath)
            : base(name: "pz.plugin:" + System.IO.Path.GetFileName(pluginDllPath), isCollectible: true)
        {
            _resolver = new AssemblyDependencyResolver(pluginDllPath);
        }

        protected override Assembly Load(AssemblyName assemblyName)
        {
            // 关键：契约程序集必须由默认上下文提供。
            // 若插件自己也带一份 Pz.Api.dll，类型身份会分裂，IPlugin 强转必然失败。
            if (assemblyName.Name == "Pz.Api") return null;

            var path = _resolver.ResolveAssemblyToPath(assemblyName);
            return path != null ? LoadFromAssemblyPath(path) : null;
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            return path != null ? LoadUnmanagedDllFromPath(path) : IntPtr.Zero;
        }
    }
}
