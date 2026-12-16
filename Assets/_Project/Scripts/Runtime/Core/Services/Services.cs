using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhereAreU.Core
{
    /// <summary>
    /// Minimal static service registry replacing per-class singletons. Cleared automatically on subsystem registration.
    /// </summary>
    public static class Services
    {
        private static readonly Dictionary<Type, object> s_services = new();

        /// <summary>
        /// Registers a service instance under type <typeparamref name="T"/>. Throws if already registered.
        /// </summary>
        public static void Register<T>(T service) where T : class
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            var key = typeof(T);
            if (s_services.ContainsKey(key))
            {
                throw new InvalidOperationException($"Service '{key.Name}' is already registered.");
            }

            s_services.Add(key, service);
        }

        /// <summary>
        /// Returns the registered service of type <typeparamref name="T"/> or throws if missing.
        /// </summary>
        public static T Get<T>() where T : class
        {
            var key = typeof(T);
            if (s_services.TryGetValue(key, out var instance))
            {
                return (T)instance;
            }

            throw new InvalidOperationException(
                $"Service '{key.Name}' is not registered. Ensure [Systems] has booted before accessing it.");
        }

        /// <summary>
        /// Attempts to retrieve a registered service without throwing when absent.
        /// </summary>
        public static bool TryGet<T>(out T service) where T : class
        {
            if (s_services.TryGetValue(typeof(T), out var instance))
            {
                service = (T)instance;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>
        /// Unregisters the given service instance if it is currently registered under <typeparamref name="T"/>.
        /// </summary>
        public static void Unregister<T>(T service) where T : class
        {
            if (service == null)
            {
                return;
            }

            var key = typeof(T);
            if (s_services.TryGetValue(key, out var existing) && ReferenceEquals(existing, service))
            {
                s_services.Remove(key);
            }
        }

        /// <summary>
        /// Clears all registered services so domain-reload-disabled Play sessions start clean.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            s_services.Clear();
        }
    }
}
