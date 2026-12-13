// @trace MECH-010 事件总线实现：单订阅者异常不拖垮其他订阅者与主循环
using System;
using System.Collections.Generic;
using Pz.Api;

namespace Pz.Host
{
    internal sealed class EventBus : IEventBus
    {
        private sealed class Subscription : IDisposable
        {
            private readonly EventBus _owner;
            private readonly string _event;
            private readonly Delegate _handler;
            private bool _disposed;

            public Subscription(EventBus owner, string evt, Delegate handler)
            {
                _owner = owner; _event = evt; _handler = handler;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _owner.Remove(_event, _handler);
            }
        }

        private readonly Dictionary<string, List<Delegate>> _map =
            new Dictionary<string, List<Delegate>>(StringComparer.Ordinal);
        private readonly Action<string> _diagnostics;

        public EventBus(Action<string> diagnostics) { _diagnostics = diagnostics; }

        public IDisposable Subscribe<T>(string eventName, Action<T> handler)
        {
            if (string.IsNullOrEmpty(eventName)) throw new ArgumentException("事件名不能为空", nameof(eventName));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            if (!_map.TryGetValue(eventName, out var list))
            {
                list = new List<Delegate>();
                _map[eventName] = list;
            }
            list.Add(handler);
            return new Subscription(this, eventName, handler);
        }

        public void Emit<T>(string eventName, T payload)
        {
            if (!_map.TryGetValue(eventName, out var list)) return;

            // 快照遍历：允许订阅者在回调里取消订阅而不破坏枚举
            var snapshot = list.ToArray();
            foreach (var d in snapshot)
            {
                if (d is not Action<T> typed) continue;
                try
                {
                    typed(payload);
                }
                catch (Exception ex)
                {
                    // 隔离：一个插件抛异常不得影响其它插件与宿主主循环
                    _diagnostics($"[事件异常] {eventName} :: {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        internal void Remove(string eventName, Delegate handler)
        {
            if (_map.TryGetValue(eventName, out var list)) list.Remove(handler);
        }

        internal int SubscriptionCount()
        {
            var n = 0;
            foreach (var kv in _map) n += kv.Value.Count;
            return n;
        }
    }
}
