using System;
using System.Diagnostics;
using UnityEngine;

namespace WhereAreU.Core.Common
{
    /// <summary>
    /// Centralized logging wrapper. Info and Warn calls are stripped from release builds.
    /// </summary>
    public static class Log
    {
        /// <summary>
        /// Logs an informational message in Editor and Development builds.
        /// </summary>
        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Info(string message, UnityEngine.Object context = null)
        {
            if (context != null)
            {
                UnityEngine.Debug.Log(message, context);
            }
            else
            {
                UnityEngine.Debug.Log(message);
            }
        }

        /// <summary>
        /// Logs a warning message in Editor and Development builds.
        /// </summary>
        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Warn(string message, UnityEngine.Object context = null)
        {
            if (context != null)
            {
                UnityEngine.Debug.LogWarning(message, context);
            }
            else
            {
                UnityEngine.Debug.LogWarning(message);
            }
        }

        /// <summary>
        /// Logs an error message in all build configurations.
        /// </summary>
        public static void Error(string message, UnityEngine.Object context = null)
        {
            if (context != null)
            {
                UnityEngine.Debug.LogError(message, context);
            }
            else
            {
                UnityEngine.Debug.LogError(message);
            }
        }

        /// <summary>
        /// Logs an exception in all build configurations.
        /// </summary>
        public static void Exception(Exception exception, UnityEngine.Object context = null)
        {
            if (context != null)
            {
                UnityEngine.Debug.LogException(exception, context);
            }
            else
            {
                UnityEngine.Debug.LogException(exception);
            }
        }
    }
}
