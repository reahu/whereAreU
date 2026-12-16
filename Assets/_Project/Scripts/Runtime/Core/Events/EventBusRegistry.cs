using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhereAreU.Core.Events
{
    /// <summary>
    /// Tracks every closed <see cref="EventBus{T}"/> clear callback so domain-reload-disabled Play sessions start clean.
    /// </summary>
    public static class EventBusRegistry
    {
        // NEVER clear this list. With domain reload off, static constructors do not run again,
        // so a cleared list would never be refilled.
        private static readonly List<Action> s_clearActions = new();

        internal static void Register(Action clear)
        {
            if (clear != null)
            {
                s_clearActions.Add(clear);
            }
        }

        /// <summary>
        /// Clears all subscribers from every registered event bus.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearAll()
        {
            for (var i = 0; i < s_clearActions.Count; i++)
            {
                s_clearActions[i]();
            }
        }
    }
}
