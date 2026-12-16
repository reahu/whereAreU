using System;
using System.Collections.Generic;
using WhereAreU.Core.Common;

namespace WhereAreU.Core.Events
{
    /// <summary>
    /// Typed publish-subscribe bus for discrete cross-system notifications. Not intended for per-frame traffic.
    /// </summary>
    /// <typeparam name="T">Value-type event payload.</typeparam>
    public static class EventBus<T> where T : struct, IEvent
    {
        private static readonly List<Action<T>> s_handlers = new();

        static EventBus()
        {
            EventBusRegistry.Register(Clear);
        }

        /// <summary>
        /// Subscribes a handler to receive events of type <typeparamref name="T"/>.
        /// </summary>
        public static void Subscribe(Action<T> handler)
        {
            if (handler == null)
            {
                return;
            }

            if (!s_handlers.Contains(handler))
            {
                s_handlers.Add(handler);
            }
        }

        /// <summary>
        /// Unsubscribes a previously registered handler.
        /// </summary>
        public static void Unsubscribe(Action<T> handler)
        {
            if (handler == null)
            {
                return;
            }

            s_handlers.Remove(handler);
        }

        /// <summary>
        /// Dispatches an event to a snapshot of current subscribers, isolating exceptions per handler.
        /// </summary>
        public static void Raise(in T evt)
        {
            var snapshot = s_handlers.ToArray();
            for (var i = 0; i < snapshot.Length; i++)
            {
                try
                {
                    snapshot[i](evt);
                }
                catch (Exception ex)
                {
                    Log.Exception(ex);
                }
            }
        }

        private static void Clear()
        {
            s_handlers.Clear();
        }
    }
}
