using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Backdrop;

namespace WhereAreU.Editor.Art
{
    /// <summary>
    /// Generates 4x nearest-neighbour contact sheets with a 40% onion-skin overlay cell
    /// under <c>Logs/preview/m4/&lt;Key&gt;.png</c> for every M4 player, story, and enemy animation strip.
    /// Pure <see cref="Texture2D"/> work with no GPU rendering required.
    /// </summary>
    public static class M4ContactSheet
    {
        private const int Scale = 4;
        private const int DividerWidth = 2;
        private const float OnionSkinAlpha = 0.40f;
        private static readonly Color32 s_background = new(128, 128, 128, 255);
        private static readonly Color32 s_divider = new(64, 64, 64, 255);

        private readonly struct StripSpec
        {
            public string Key { get; }
            public string Pattern { get; }
            public int FrameCount { get; }
            public int Width { get; }
            public int Height { get; }

            public StripSpec(string key, string pattern, int frameCount, int width, int height)
            {
                Key = key;
                Pattern = pattern;
                FrameCount = frameCount;
                Width = width;
                Height = height;
            }
        }

        private static readonly StripSpec[] s_strips =
        {
            // Group 3: Pich remaining combat + unarmed story frames
            new("Player_Hurt", "Assets/_Project/Art/Sprites/Player/SPR_Player_Khmer_Hurt_{NN}.png", 2, 64, 64),
            new("Player_Down", "Assets/_Project/Art/Sprites/Player/SPR_Player_Khmer_Down_{NN}.png", 2, 64, 64),
            new("Story_Hero_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_Hero_Idle_{NN}.png", 2, 64, 64),
            new("Story_Hero_Walk", "Assets/_Project/Art/Sprites/Story/SPR_Story_Hero_Walk_{NN}.png", 6, 64, 64),
            new("Story_Hero_Run", "Assets/_Project/Art/Sprites/Story/SPR_Story_Hero_Run_{NN}.png", 6, 64, 64),
            new("Story_Hero_Sit", "Assets/_Project/Art/Sprites/Story/SPR_Story_Hero_Sit_{NN}.png", 2, 64, 64),

            // Group 4: Story characters
            new("Story_Friend_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_Friend_Idle_{NN}.png", 2, 64, 64),
            new("Story_Friend_Walk", "Assets/_Project/Art/Sprites/Story/SPR_Story_Friend_Walk_{NN}.png", 6, 64, 64),
            new("Story_Friend_Run", "Assets/_Project/Art/Sprites/Story/SPR_Story_Friend_Run_{NN}.png", 6, 64, 64),
            new("Story_Friend_Sit", "Assets/_Project/Art/Sprites/Story/SPR_Story_Friend_Sit_{NN}.png", 2, 64, 64),
            new("Story_Professor_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_Professor_Idle_{NN}.png", 2, 64, 64),
            new("Story_Professor_Walk", "Assets/_Project/Art/Sprites/Story/SPR_Story_Professor_Walk_{NN}.png", 6, 64, 64),
            new("Story_Professor_Sit", "Assets/_Project/Art/Sprites/Story/SPR_Story_Professor_Sit_{NN}.png", 2, 64, 64),
            new("Story_Captain_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_Captain_Idle_{NN}.png", 2, 64, 64),
            new("Story_Captain_Walk", "Assets/_Project/Art/Sprites/Story/SPR_Story_Captain_Walk_{NN}.png", 6, 64, 64),
            new("Story_Guard_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_Guard_Idle_{NN}.png", 2, 64, 64),
            new("Story_Guard_Walk", "Assets/_Project/Art/Sprites/Story/SPR_Story_Guard_Walk_{NN}.png", 6, 64, 64),
            new("Story_Guard_SitWounded", "Assets/_Project/Art/Sprites/Story/SPR_Story_Guard_SitWounded_{NN}.png", 2, 64, 64),
            new("Story_Messenger_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_Messenger_Idle_{NN}.png", 2, 64, 64),
            new("Story_Messenger_Run", "Assets/_Project/Art/Sprites/Story/SPR_Story_Messenger_Run_{NN}.png", 6, 64, 64),
            new("Story_Messenger_Talk", "Assets/_Project/Art/Sprites/Story/SPR_Story_Messenger_Talk_{NN}.png", 2, 64, 64),
            new("Story_StudentA_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentA_Idle_{NN}.png", 2, 64, 64),
            new("Story_StudentA_Run", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentA_Run_{NN}.png", 6, 64, 64),
            new("Story_StudentA_Sit", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentA_Sit_{NN}.png", 2, 64, 64),
            new("Story_StudentB_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentB_Idle_{NN}.png", 2, 64, 64),
            new("Story_StudentB_Run", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentB_Run_{NN}.png", 6, 64, 64),
            new("Story_StudentB_Sit", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentB_Sit_{NN}.png", 2, 64, 64),
            new("Story_StudentC_Idle", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentC_Idle_{NN}.png", 2, 64, 64),
            new("Story_StudentC_Run", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentC_Run_{NN}.png", 6, 64, 64),
            new("Story_StudentC_Sit", "Assets/_Project/Art/Sprites/Story/SPR_Story_StudentC_Sit_{NN}.png", 2, 64, 64),

            // Group 5: Spearman
            new("Enemy_Spearman_Idle", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Idle_{NN}.png", 2, 96, 64),
            new("Enemy_Spearman_Walk", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Walk_{NN}.png", 4, 96, 64),
            new("Enemy_Spearman_Hurt", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Hurt_{NN}.png", 2, 96, 64),
            new("Enemy_Spearman_Down", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Down_{NN}.png", 4, 96, 64),
            new("Enemy_Spearman_Windup", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Windup_{NN}.png", 3, 256, 64),
            new("Enemy_Spearman_Thrust", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Thrust_{NN}.png", 2, 256, 64),
            new("Enemy_Spearman_Recover", "Assets/_Project/Art/Sprites/Enemies/SPR_Spearman_Recover_{NN}.png", 4, 256, 64),
        };

        /// <summary>
        /// Writes all available M4 contact sheets to <c>Logs/preview/m4/</c>.
        /// </summary>
        [MenuItem("Tools/Where Are U/Write M4 Contact Sheets")]
        public static void Write()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var outputDir = Path.Combine(projectRoot, "Logs", "preview", "m4");
            Directory.CreateDirectory(outputDir);

            var written = 0;
            for (var i = 0; i < s_strips.Length; i++)
            {
                var spec = s_strips[i];
                var frames = LoadStripFrames(projectRoot, spec);
                if (frames == null)
                {
                    continue;
                }

                var png = BuildSheetPng(frames, spec.Width, spec.Height);
                File.WriteAllBytes(Path.Combine(outputDir, $"{spec.Key}.png"), png);
                written++;
            }

            Log.Info($"[M4ContactSheet] Wrote {written} contact sheet(s) to '{outputDir}'.");
        }

        /// <summary>
        /// Batch-mode entry point for writing M4 contact sheets.
        /// </summary>
        public static void RunBatch()
        {
            var success = false;
            try
            {
                Write();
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

        private static Color32[][] LoadStripFrames(string projectRoot, StripSpec spec)
        {
            var frames = new Color32[spec.FrameCount][];
            for (var f = 0; f < spec.FrameCount; f++)
            {
                var rel = spec.Pattern.Replace("{NN}", (f + 1).ToString("D2", CultureInfo.InvariantCulture));
                var fullPath = Path.Combine(projectRoot, rel);
                if (!File.Exists(fullPath))
                {
                    return null;
                }

                var bytes = File.ReadAllBytes(fullPath);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    if (!tex.LoadImage(bytes, markNonReadable: false)
                        || tex.width != spec.Width
                        || tex.height != spec.Height)
                    {
                        return null;
                    }

                    frames[f] = tex.GetPixels32();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }

            return frames;
        }

        private static byte[] BuildSheetPng(Color32[][] frames, int frameW, int frameH)
        {
            var scale = frameW > 128 ? 2 : Scale;
            var cellW = frameW * scale;
            var cellH = frameH * scale;
            var cellCount = frames.Length + 1;
            var totalW = cellCount * cellW + (cellCount - 1) * DividerWidth;
            var totalH = cellH;

            var canvas = new Color32[totalW * totalH];
            for (var i = 0; i < canvas.Length; i++)
            {
                canvas[i] = s_background;
            }

            for (var c = 1; c < cellCount; c++)
            {
                var divStartX = c * cellW + (c - 1) * DividerWidth;
                for (var y = 0; y < totalH; y++)
                {
                    var row = y * totalW;
                    for (var dx = 0; dx < DividerWidth; dx++)
                    {
                        canvas[row + divStartX + dx] = s_divider;
                    }
                }
            }

            for (var f = 0; f < frames.Length; f++)
            {
                var originX = f * (cellW + DividerWidth);
                BlitScaled(canvas, totalW, originX, frames[f], frameW, frameH, scale);
            }

            var onion = new Color32[frameW * frameH];
            for (var i = 0; i < onion.Length; i++)
            {
                onion[i] = s_background;
            }

            for (var f = 0; f < frames.Length; f++)
            {
                var src = frames[f];
                for (var i = 0; i < src.Length; i++)
                {
                    var c = src[i];
                    if (c.a == 0)
                    {
                        continue;
                    }

                    var dst = onion[i];
                    var invA = 1f - OnionSkinAlpha;
                    onion[i] = new Color32(
                        (byte)Mathf.RoundToInt(c.r * OnionSkinAlpha + dst.r * invA),
                        (byte)Mathf.RoundToInt(c.g * OnionSkinAlpha + dst.g * invA),
                        (byte)Mathf.RoundToInt(c.b * OnionSkinAlpha + dst.b * invA),
                        255);
                }
            }

            var onionOriginX = frames.Length * (cellW + DividerWidth);
            BlitScaled(canvas, totalW, onionOriginX, onion, frameW, frameH, scale);

            var outTex = new Texture2D(totalW, totalH, TextureFormat.RGBA32, mipChain: false);
            try
            {
                outTex.SetPixels32(canvas);
                outTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                return outTex.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(outTex);
            }
        }

        private static void BlitScaled(
            Color32[] canvas,
            int canvasWidth,
            int originX,
            Color32[] frame,
            int frameW,
            int frameH,
            int scale)
        {
            for (var y = 0; y < frameH; y++)
            {
                var srcRow = y * frameW;
                for (var sy = 0; sy < scale; sy++)
                {
                    var dstRow = (y * scale + sy) * canvasWidth + originX;
                    for (var x = 0; x < frameW; x++)
                    {
                        var pixel = frame[srcRow + x];
                        if (pixel.a == 0)
                        {
                            continue;
                        }

                        var dstX = dstRow + x * scale;
                        for (var sx = 0; sx < scale; sx++)
                        {
                            canvas[dstX + sx] = pixel;
                        }
                    }
                }
            }
        }
    }
}
