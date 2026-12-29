using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using WhereAreU.Core.Common;

namespace WhereAreU.Editor.Text
{
    /// <summary>
    /// Renders <c>Sandbox_KhmerText</c> to <c>Logs/preview/khmer_text.png</c> so Khmer text can be checked
    /// without opening the scene. In batch mode, run without <c>-nographics</c> and without <c>-quit</c>.
    /// </summary>
    public static class KhmerTextPreviewCapture
    {
        private const string OutputRelativePath = "Logs/preview/khmer_text.png";
        private const int Width = 1920;
        private const int Height = 1080;
        private const int FramesBeforeCapture = 20;

        /// <summary>
        /// Opens the Khmer test scene and saves a screenshot a few frames later.
        /// </summary>
        [MenuItem("Tools/Where Are U/Capture Khmer Text Preview")]
        public static void Capture()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(KhmerTextSetup.TestScenePath, OpenSceneMode.Single);
            var session = new Session(UnityEngine.Object.FindAnyObjectByType<UIDocument>());
            EditorApplication.update += session.Step;
        }

        /// <summary>
        /// Batch-mode entry point. Quits the Editor when the screenshot is saved.
        /// </summary>
        public static void RunBatch()
        {
            try
            {
                Capture();
            }
            catch (Exception ex)
            {
                Log.Exception(ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// One capture: renders the panel to a texture, waits for layout and text, saves, and cleans up.
        /// </summary>
        private sealed class Session
        {
            private readonly RenderTexture _target;
            private readonly PanelSettings _panel;
            private int _framesLeft = FramesBeforeCapture;

            public Session(UIDocument document)
            {
                // HideAndDontSave keeps Unity from unloading the temporary objects when a scene opens.
                _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _target.Create();

                // A temporary copy, so the shared PanelSettings asset never points at the capture texture.
                _panel = UnityEngine.Object.Instantiate(document.panelSettings);
                _panel.hideFlags = HideFlags.HideAndDontSave;
                _panel.targetTexture = _target;
                document.panelSettings = _panel;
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
                    Save();
                    success = true;
                }
                catch (Exception ex)
                {
                    Log.Exception(ex);
                }
                finally
                {
                    // Detach the texture first: the panel still renders to it until the scene is reopened.
                    _panel.targetTexture = null;
                    EditorSceneManager.OpenScene(KhmerTextSetup.TestScenePath, OpenSceneMode.Single);
                    UnityEngine.Object.DestroyImmediate(_panel);
                    _target.Release();
                    UnityEngine.Object.DestroyImmediate(_target);
                }

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(success ? 0 : 1);
                }
            }

            private void Save()
            {
                var previous = RenderTexture.active;
                var image = new Texture2D(Width, Height, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    RenderTexture.active = _target;
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    image.Apply();

                    var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                    var path = Path.Combine(projectRoot, OutputRelativePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    Log.Info($"[KhmerTextPreviewCapture] Wrote '{path}'.");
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
