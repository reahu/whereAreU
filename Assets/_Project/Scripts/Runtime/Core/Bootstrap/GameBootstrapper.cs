using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Core.Bootstrap
{
    /// <summary>
    /// Instantiates the persistent <c>Resources/Systems.prefab</c> before the first scene loads,
    /// allowing Play Mode to start cleanly from any scene.
    /// </summary>
    public static class GameBootstrapper
    {
        private const string SystemsResourcePath = "Systems";
        private const string SystemsInstanceName = "[Systems]";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var prefab = Resources.Load<GameObject>(SystemsResourcePath);
            if (prefab == null)
            {
                Log.Error("[Boot] Resources/Systems.prefab missing. Run Tools ▸ Where Are U ▸ Run Project Setup.");
                return;
            }

            var systems = Object.Instantiate(prefab);
            systems.name = SystemsInstanceName;
            Object.DontDestroyOnLoad(systems);
        }
    }
}
