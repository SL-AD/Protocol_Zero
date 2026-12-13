// Unity 侧事件总线：实现 Pz.Api.IEventBus，单订阅者异常隔离，不拖垮主循环
// @trace MECH-010
using System;
using System.Collections.Generic;
using Pz.Api;

namespace Pz.Game.Plugins
{
    public sealed class UnityEventBus : IEventBus
    {
        private sealed class Sub : IDisposable
        {
            private readonly UnityEventBus _owner;
            private readonly string _evt;
            private readonly Delegate _handler;
            private bool _disposed;
            public Sub(UnityEventBus owner, string evt, Delegate handler)
            { _owner = owner; _evt = evt; _handler = handler; }
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _owner.Remove(_evt, _handler);
            }
        }

        private readonly Dictionary<string, List<Delegate>> _map =
            new Dictionary<string, List<Delegate>>(StringComparer.Ordinal);
        private readonly Action<string> _diag;

        public UnityEventBus(Action<string> diagnostics) { _diag = diagnostics; }

        public IDisposable Subscribe<T>(string eventName, Action<T> handler)
        {
            if (string.IsNullOrEmpty(eventName)) throw new ArgumentException("事件名不能为空", nameof(eventName));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            List<Delegate> list;
            if (!_map.TryGetValue(eventName, out list))
            {
                list = new List<Delegate>();
                _map[eventName] = list;
            }
            list.Add(handler);
            return new Sub(this, eventName, handler);
        }

        public void Emit<T>(string eventName, T payload)
        {
            List<Delegate> list;
            if (!_map.TryGetValue(eventName, out list)) return;
            var snapshot = list.ToArray(); // 允许回调里退订
            foreach (var d in snapshot)
            {
                var typed = d as Action<T>;
                if (typed == null) continue;
                try { typed(payload); }
                catch (Exception ex)
                {
                    if (_diag != null) _diag("[事件异常] " + eventName + " :: " + ex.GetType().Name + ": " + ex.Message);
                }
            }
        }

        internal void Remove(string eventName, Delegate handler)
        {
            List<Delegate> list;
            if (_map.TryGetValue(eventName, out list)) list.Remove(handler);
        }

        public int SubscriptionCount()
        {
            var n = 0;
            foreach (var kv in _map) n += kv.Value.Count;
            return n;
        }
    }
}
