using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Gameplay.Backdrop;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode verification for <see cref="BattleLineDirector"/> inside <c>PF_Backdrop_AngkorWar</c>.
    /// </summary>
    public sealed class BattleLinePlayModeTests
    {
        private const string BackdropPrefabPath = "Assets/_Project/Prefabs/Environment/PF_Backdrop_AngkorWar.prefab";

        [UnityTest]
        public IEnumerator BattleLineDirector_SimulatesKillsOnBothSidesWithoutUnexpectedLogs()
        {
#if UNITY_EDITOR
            var previousScenes = new List<Scene>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.name.StartsWith("InitTestScene", System.StringComparison.Ordinal))
                {
                    previousScenes.Add(scene);
                }
            }

            var testScene = SceneManager.CreateScene("BattleLinePlayModeTestScene");
            SceneManager.SetActiveScene(testScene);

            for (var i = 0; i < previousScenes.Count; i++)
            {
                var unload = SceneManager.UnloadSceneAsync(previousScenes[i]);
                while (unload != null && !unload.isDone)
                {
                    yield return null;
                }
            }

            var camGo = new GameObject("PlainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
            cam.aspect = 16f / 9f;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BackdropPrefabPath);
            Assert.That(prefab != null, Is.True, $"Missing backdrop prefab at {BackdropPrefabPath}.");

            var instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var director = instance.GetComponentInChildren<BattleLineDirector>();
                Assert.That(director != null, Is.True, "PF_Backdrop_AngkorWar must contain a BattleLineDirector.");

                director.Simulate(60f);

                Assert.That(director.KillsOf(BattleSide.Siam), Is.GreaterThan(0), "Expected Siamese kills after 60 s.");
                Assert.That(director.KillsOf(BattleSide.Khmer), Is.GreaterThan(0), "Expected Khmer kills after 60 s.");

                for (var frame = 0; frame < 30; frame++)
                {
                    yield return null;
                }

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (instance != null)
                {
                    Object.Destroy(instance);
                }

                if (camGo != null)
                {
                    Object.Destroy(camGo);
                }
            }

            if (SceneManager.sceneCount > 1 && testScene.IsValid())
            {
                var unloadTest = SceneManager.UnloadSceneAsync(testScene);
                while (unloadTest != null && !unloadTest.isDone)
                {
                    yield return null;
                }
            }
#else
            yield return null;
#endif
        }
    }
}
