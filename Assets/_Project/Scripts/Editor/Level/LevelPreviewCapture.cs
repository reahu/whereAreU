using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Story;

namespace WhereAreU.Editor.Level
{
    /// <summary>
    /// Captures preview pictures of a level, one per 20 units across its <c>CameraBounds</c>,
    /// into <c>Logs/preview/&lt;scene&gt;/</c>. Modeled on <c>KhmerTextPreviewCapture</c>;
    /// run in batch mode <b>without</b> <c>-nographics</c> and without <c>-quit</c>.
    /// </summary>
    public static class LevelPreviewCapture
    {
        private const string DefaultScenePath = "Assets/_Project/Scenes/Levels/Level_01.unity";
        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;
        private const float StepUnits = 20f;
        private const float HalfViewWidth = 10f;
        private const float OrthoSize = 5.625f;
        private const float CaptureCameraY = 3.625f;
        private const int WarmupFrames = 4;

        /// <summary>
        /// Captures every 20-unit slice of <c>Level_01</c> to <c>Logs/preview/Level_01/</c>.
        /// </summary>
        [MenuItem("Tools/Where Are U/Capture Level_01 Preview")]
        public static void CaptureLevel01()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            StartCapture(DefaultScenePath);
        }

        /// <summary>
        /// Batch-mode entry point. Quits the Editor once all slices are written.
        /// </summary>
        public static void RunBatch()
        {
            try
            {
                StartCapture(DefaultScenePath);
            }
            catch (Exception ex)
            {
                Log.Exception(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void StartCapture(string scenePath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var sceneName = Path.GetFileNameWithoutExtension(scenePath);
            var session = new Session(scenePath, sceneName);
            EditorApplication.update += session.Step;
        }

        private sealed class Session
        {
            private readonly string _scenePath;
            private readonly string _outputDir;
            private readonly List<float> _cameraXs = new();
            private readonly RenderTexture _target;
            private readonly GameObject _cameraObject;
            private readonly Camera _camera;
            private int _framesLeft = WarmupFrames;

            public Session(string scenePath, string sceneName)
            {
                _scenePath = scenePath;

                var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                _outputDir = Path.Combine(projectRoot, "Logs", "preview", sceneName);

                var minX = Level01Setup.LevelMinX;
                var maxX = Level01Setup.LevelMaxX;
                var boundsObj = GameObject.Find("CameraBounds");
                if (boundsObj != null && boundsObj.TryGetComponent<Collider2D>(out var col))
                {
                    minX = col.bounds.min.x;
                    maxX = col.bounds.max.x;
                }

                // Step every 20 u from left to right, always ending flush on the right edge.
                var firstCenter = minX + HalfViewWidth;
                var lastCenter = Mathf.Max(firstCenter, maxX - HalfViewWidth);
                for (var x = firstCenter; x < lastCenter - 0.5f; x += StepUnits)
                {
                    _cameraXs.Add(x);
                }

                _cameraXs.Add(lastCenter);

                // Ensure the scene's global light shows the sunset evening tone during preview capture.
                var globalLight = UnityEngine.Object.FindAnyObjectByType<Light2D>();
                if (globalLight != null && globalLight.lightType == Light2D.LightType.Global)
                {
                    globalLight.color = OpeningCutsceneScript.FireNight;
                }

                _target = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _target.Create();

                _cameraObject = new GameObject("LevelPreviewCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
                _camera = _cameraObject.AddComponent<Camera>();
                _camera.orthographic = true;
                _camera.orthographicSize = OrthoSize;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(51f / 255f, 32f / 255f, 58f / 255f, 1f);
                _camera.targetTexture = _target;
                _camera.nearClipPlane = -10f;
                _camera.farClipPlane = 20f;
            }

            public void Step()
            {
                if (_framesLeft-- > 0)
                {
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }

                EditorApplication.update -= Step;
                var success = false;
                try
                {
                    CaptureAll();
                    success = true;
                }
                catch (Exception ex)
                {
                    Log.Exception(ex);
                }
                finally
                {
                    _camera.targetTexture = null;
                    UnityEngine.Object.DestroyImmediate(_cameraObject);
                    _target.Release();
                    UnityEngine.Object.DestroyImmediate(_target);
                    EditorSceneManager.OpenScene(_scenePath, OpenSceneMode.Single);
                }

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(success ? 0 : 1);
                }
            }

            private void CaptureAll()
            {
                Directory.CreateDirectory(_outputDir);
                var previous = RenderTexture.active;
                var image = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, mipChain: false);

                try
                {
                    for (var i = 0; i < _cameraXs.Count; i++)
                    {
                        var x = _cameraXs[i];
                        _cameraObject.transform.position = new Vector3(x, CaptureCameraY, -10f);
                        _camera.Render();

                        RenderTexture.active = _target;
                        image.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
                        image.Apply();

                        var label = x < 0f ? $"m{Mathf.RoundToInt(-x):000}" : $"{Mathf.RoundToInt(x):000}";
                        var filePath = Path.Combine(_outputDir, $"{i:00}_x{label}.png");
                        File.WriteAllBytes(filePath, image.EncodeToPNG());
                    }

                    Log.Info($"[LevelPreviewCapture] Wrote {_cameraXs.Count} slice(s) to '{_outputDir}'.");
                }
                finally
                {
                    RenderTexture.active = previous;
                    UnityEngine.Object.DestroyImmediate(image);
                }
            }
        }
    }
}
