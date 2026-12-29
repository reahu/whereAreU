using System.Collections;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Core.Common;

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// Smoke test verifying every Build Settings scene loads cleanly and runs 10 frames without unexpected logs.
    /// </summary>
    public sealed class BuildScenesSmokeTests
    {
        private const int FramesToWait = 10;

        /// <summary>
        /// Leaves the last level, so its opening cutscene does not run on into other tests.
        /// </summary>
        [UnityTearDown]
        public IEnumerator ReturnToMainMenuScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.MainMenu, LoadSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator AllBuildSettingsScenes_LoadAndRunTenFramesWithoutUnexpectedLogs()
        {
            for (var i = 0; i < SceneNames.BuildOrder.Count; i++)
            {
                var sceneName = SceneNames.BuildOrder[i];
                var loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                Assert.That(loadOp != null, Is.True, $"Failed to start loading Build Settings scene '{sceneName}'.");

                while (!loadOp.isDone)
                {
                    yield return null;
                }

                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(sceneName));

                for (var frame = 0; frame < FramesToWait; frame++)
                {
                    yield return null;
                }

                LogAssert.NoUnexpectedReceived();
            }
        }
    }
}
