using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using WhereAreU.Gameplay.Backdrop;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace WhereAreU.Tests.PlayMode
{
    /// <summary>
    /// PlayMode tests for the Angkor War parallax rig fallback camera path and the
    /// <c>Sandbox_AngkorWar</c> scene smoke test.
    /// </summary>
    public sealed class BackdropParallaxTests
    {
        private const string BackdropPrefabPath = "Assets/_Project/Prefabs/Environment/PF_Backdrop_AngkorWar.prefab";
        private const string SandboxScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_AngkorWar.unity";
        private const int PixelsPerUnit = 64;

        [UnityTest]
        public IEnumerator FallbackPath_WithoutCinemachineBrain_MovesTempleAndWrapsLoopingLayers()
        {
#if UNITY_EDITOR
            var previousScenes = new List<Scene>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                // Keep Unity Test Runner's InitTestScene alive so its PlayMode runner object is not destroyed.
                if (!scene.name.StartsWith("InitTestScene", System.StringComparison.Ordinal))
                {
                    previousScenes.Add(scene);
                }
            }

            var testScene = SceneManager.CreateScene("BackdropFallbackTestScene");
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

            var rigInstance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                // Allow Start() to cache the plain camera and align at origin.
                yield return null;

                var temple = rigInstance.transform.Find("Temple");
                Assert.That(temple != null, Is.True, "PF_Backdrop_AngkorWar must contain a Temple child.");
                var templeStartX = temple.position.x;

                // Move camera +10 units in X and wait one frame for LateUpdate fallback path.
                camGo.transform.position = new Vector3(10f, 0f, -10f);
                yield return null;

                var templeDeltaX = temple.position.x - templeStartX;
                Assert.That(
                    templeDeltaX,
                    Is.EqualTo(9.2f).Within((1f / PixelsPerUnit) + 1e-4f),
                    "Temple layer (follow X = 0.92) should move 9.2 +/- 1/64 units when camera moves +10 units.");

                var viewHalfWidth = cam.orthographicSize * cam.aspect;
                var viewMinX = camGo.transform.position.x - viewHalfWidth;
                var viewMaxX = camGo.transform.position.x + viewHalfWidth;

                var layers = rigInstance.GetComponentsInChildren<ParallaxLayer>();
                var loopingCount = 0;
                for (var i = 0; i < layers.Length; i++)
                {
                    if (!layers[i].LoopX)
                    {
                        continue;
                    }

                    loopingCount++;
                    var sr = layers[i].GetComponent<SpriteRenderer>();
                    Assert.That(sr != null, Is.True, $"Looping layer '{layers[i].name}' must have a SpriteRenderer.");
                    Assert.That(
                        sr.bounds.min.x,
                        Is.LessThanOrEqualTo(viewMinX + 1e-3f),
                        $"Looping layer '{layers[i].name}' left bound ({sr.bounds.min.x}) leaves a gap inside view left ({viewMinX}).");
                    Assert.That(
                        sr.bounds.max.x,
                        Is.GreaterThanOrEqualTo(viewMaxX - 1e-3f),
                        $"Looping layer '{layers[i].name}' right bound ({sr.bounds.max.x}) leaves a gap inside view right ({viewMaxX}).");
                }

                Assert.That(loopingCount, Is.GreaterThanOrEqualTo(4), "Expected at least 4 looping layers in PF_Backdrop_AngkorWar.");
            }
            finally
            {
                if (rigInstance != null)
                {
                    Object.Destroy(rigInstance);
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

        [UnityTest]
        public IEnumerator SandboxAngkorWar_LoadsAndRunsThirtyFramesWithoutUnexpectedLogs()
        {
#if UNITY_EDITOR
            var op = EditorSceneManager.LoadSceneAsyncInPlayMode(
                SandboxScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            Assert.That(op != null, Is.True, $"Failed to start loading {SandboxScenePath}.");

            while (!op.isDone)
            {
                yield return null;
            }

            for (var frame = 0; frame < 30; frame++)
            {
                yield return null;
            }

            LogAssert.NoUnexpectedReceived();
#else
            yield return null;
#endif
        }
    }
}
