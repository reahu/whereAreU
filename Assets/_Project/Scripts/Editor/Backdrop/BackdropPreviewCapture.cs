using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Player;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Editor.Backdrop
{
    /// <summary>
    /// Captures deterministic preview frames of <c>Sandbox_AngkorWar</c> across multiple camera
    /// positions for visual inspection without opening the Unity Editor GUI.
    /// Must run without <c>-nographics</c>.
    /// </summary>
    public static class BackdropPreviewCapture
    {
        private const int UpscaleFactor = 2;
        private const float ParticleSimulateSeconds = 3f;
        private const float BattleWarmupSeconds = 12f;
        private const int BattleStripFrames = 6;
        private const float BattleStripStepSeconds = 0.5f;

        private const float BaseCameraY = 4.625f;

        private static readonly Vector2[] s_shotPositions =
        {
            new(-40f, BaseCameraY),
            new(0f, BaseCameraY),
            new(40f, BaseCameraY),
            new(0f, BaseCameraY + 4f),
        };

        /// <summary>
        /// Batch-mode entry point invoked by <c>Tools/verify.ps1 -Preview</c>.
        /// </summary>
        public static void RunBatch()
        {
            var success = false;
            try
            {
                UnitContactSheet.Write();
                PlayerContactSheet.Write();
                CaptureAll();
                success = true;
            }
            catch (Exception ex)
            {
                Log.Exception(ex);
            }
            finally
            {
                EditorApplication.Exit(success ? 0 : 1);
            }
        }

        /// <summary>
        /// Opens <c>Sandbox_AngkorWar</c>, simulates particles, and renders all preview shots to <c>Logs/preview/</c>.
        /// </summary>
        [MenuItem("Tools/Where Are U/Capture Angkor War Previews")]
        public static void CaptureAll()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var outputDir = Path.Combine(projectRoot, "Logs", "preview");
            Directory.CreateDirectory(outputDir);

            EditorSceneManager.OpenScene(AngkorWarLayout.SandboxSceneAssetPath, OpenSceneMode.Single);

            var particleSystems = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude);
            var directors = UnityEngine.Object.FindObjectsByType<BattleLineDirector>(FindObjectsInactive.Exclude);
            var archers = UnityEngine.Object.FindObjectsByType<VolleyArcher>(FindObjectsInactive.Exclude);

            for (var i = 0; i < particleSystems.Length; i++)
            {
                particleSystems[i].Simulate(ParticleSimulateSeconds, withChildren: true, restart: true);
            }

            for (var i = 0; i < directors.Length; i++)
            {
                directors[i].Simulate(BattleWarmupSeconds);
            }

            for (var i = 0; i < archers.Length; i++)
            {
                archers[i].ApplyCurrentVolleyTime();
            }

            var camera = UnityEngine.Camera.main;
            if (camera == null)
            {
                camera = UnityEngine.Object.FindAnyObjectByType<UnityEngine.Camera>();
            }

            if (camera == null)
            {
                throw new InvalidOperationException("No Camera found in Sandbox_AngkorWar for preview capture.");
            }

            var rigs = UnityEngine.Object.FindObjectsByType<ParallaxRig>(FindObjectsInactive.Exclude);

            var width = AngkorWarLayout.ReferenceResolutionX;
            var height = AngkorWarLayout.ReferenceResolutionY;
            var originalPosition = camera.transform.position;
            var originalOrtho = camera.orthographicSize;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                filterMode = FilterMode.Point,
            };
            rt.Create();

            try
            {
                camera.orthographic = true;
                camera.orthographicSize = height / (2f * AngkorWarLayout.PixelsPerUnit);
                camera.aspect = width / (float)height;

                // Warm up URP 2D lighting and SpriteAtlas texture bindings before saving the first shot.
                var warmupPos = new Vector3(s_shotPositions[0].x, s_shotPositions[0].y, originalPosition.z);
                camera.transform.position = warmupPos;
                for (var r = 0; r < rigs.Length; r++)
                {
                    rigs[r].ApplyFor(warmupPos);
                }

                RenderCameraToTarget(camera, rt);

                for (var i = 0; i < s_shotPositions.Length; i++)
                {
                    var shot = s_shotPositions[i];
                    var camPos = new Vector3(shot.x, shot.y, originalPosition.z);
                    camera.transform.position = camPos;

                    for (var r = 0; r < rigs.Length; r++)
                    {
                        rigs[r].ApplyFor(camPos);
                    }

                    RenderCameraToTarget(camera, rt);

                    var baseName = $"angkorwar_{i + 1}";
                    var rawPath = Path.Combine(outputDir, $"{baseName}.png");
                    var upscaledPath = Path.Combine(outputDir, $"{baseName}_{UpscaleFactor}x.png");
                    SaveRenderTextureAndUpscaled(rt, rawPath, upscaledPath, UpscaleFactor);
                }

                // Battle strip: camera at the primary melee zone, 6 frames stepped 0.5 s apart.
                var zoneCenterX = AngkorWarLayout.BattleZones.Zones.Count > 0
                    ? AngkorWarLayout.BattleZones.Zones[0].CenterX
                    : 0f;
                var battleCamPos = new Vector3(zoneCenterX, BaseCameraY, originalPosition.z);
                camera.transform.position = battleCamPos;
                for (var r = 0; r < rigs.Length; r++)
                {
                    rigs[r].ApplyFor(battleCamPos);
                }

                for (var frame = 0; frame < BattleStripFrames; frame++)
                {
                    for (var i = 0; i < directors.Length; i++)
                    {
                        directors[i].Simulate(BattleStripStepSeconds);
                    }

                    for (var i = 0; i < particleSystems.Length; i++)
                    {
                        particleSystems[i].Simulate(BattleStripStepSeconds, withChildren: true, restart: false);
                    }

                    for (var i = 0; i < archers.Length; i++)
                    {
                        archers[i].ApplyCurrentVolleyTime();
                    }

                    RenderCameraToTarget(camera, rt);

                    var baseName = $"battle_{frame + 1}";
                    var rawPath = Path.Combine(outputDir, $"{baseName}.png");
                    var upscaledPath = Path.Combine(outputDir, $"{baseName}_{UpscaleFactor}x.png");
                    SaveRenderTextureAndUpscaled(rt, rawPath, upscaledPath, UpscaleFactor);
                }

                Log.Info(
                    $"[BackdropPreviewCapture] Wrote {s_shotPositions.Length} panorama shot(s) and {BattleStripFrames} battle-strip frame(s) to '{outputDir}'.");
            }
            finally
            {
                camera.targetTexture = null;
                camera.ResetAspect();
                camera.orthographicSize = originalOrtho;
                camera.transform.position = originalPosition;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void RenderCameraToTarget(UnityEngine.Camera camera, RenderTexture target)
        {
            var request = new RenderPipeline.StandardRequest
            {
                destination = target,
                mipLevel = 0,
                slice = 0,
            };

            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                return;
            }

            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
        }

        private static void SaveRenderTextureAndUpscaled(
            RenderTexture rt,
            string rawPath,
            string upscaledPath,
            int scale)
        {
            var width = rt.width;
            var height = rt.height;
            var previousActive = RenderTexture.active;
            RenderTexture.active = rt;

            var rawTexture = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            var upscaledTexture = new Texture2D(width * scale, height * scale, TextureFormat.RGBA32, mipChain: false);

            try
            {
                rawTexture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                rawTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                File.WriteAllBytes(rawPath, rawTexture.EncodeToPNG());

                var src = rawTexture.GetPixels32();
                var upW = width * scale;
                var upH = height * scale;
                var dst = new Color32[upW * upH];

                for (var y = 0; y < height; y++)
                {
                    var srcRow = y * width;
                    for (var sy = 0; sy < scale; sy++)
                    {
                        var dstRow = (y * scale + sy) * upW;
                        for (var x = 0; x < width; x++)
                        {
                            var pixel = src[srcRow + x];
                            var dstX = dstRow + x * scale;
                            for (var sx = 0; sx < scale; sx++)
                            {
                                dst[dstX + sx] = pixel;
                            }
                        }
                    }
                }

                upscaledTexture.SetPixels32(dst);
                upscaledTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                File.WriteAllBytes(upscaledPath, upscaledTexture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                UnityEngine.Object.DestroyImmediate(rawTexture);
                UnityEngine.Object.DestroyImmediate(upscaledTexture);
            }
        }
    }
}
