using System.Collections.Generic;
using UnityEngine;

namespace WhereAreU.Gameplay.Level
{
    /// <summary>
    /// Lightweight runtime registry of active <see cref="ICallResponder"/> instances so Call queries
    /// never scan the scene graph or allocate per call.
    /// </summary>
    public static class CallResponderRegistry
    {
        private static readonly List<ICallResponder> s_responders = new(16);

        /// <summary>
        /// Currently registered responders.
        /// </summary>
        public static IReadOnlyList<ICallResponder> Responders => s_responders;

        /// <summary>
        /// Registers <paramref name="responder"/> while it is active.
        /// </summary>
        public static void Register(ICallResponder responder)
        {
            if (responder != null && !s_responders.Contains(responder))
            {
                s_responders.Add(responder);
            }
        }

        /// <summary>
        /// Unregisters <paramref name="responder"/> when disabled or destroyed.
        /// </summary>
        public static void Unregister(ICallResponder responder)
        {
            s_responders.Remove(responder);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_responders.Clear();
        }
    }
}
