using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Editor.Backdrop
{
    /// <summary>
    /// Generates 4x nearest-neighbour contact sheets with a 40% onion-skin overlay cell
    /// at <c>Logs/preview/units/&lt;Key&gt;.png</c> for every unit sequence in <see cref="AngkorWarLayout"/>.
    /// Pure <see cref="Texture2D"/> composition with no GPU rendering required.
    /// </summary>
    public static class UnitContactSheet
    {
        private const int Scale = 4;
        private const int DividerWidth = 2;
        private const float OnionSkinAlpha = 0.40f;
        private static readonly Color32 s_background = new(128, 128, 128, 255);
        private static readonly Color32 s_divider = new(64, 64, 64, 255);

        /// <summary>
        /// Writes a contact sheet for every unit sequence under <c>Logs/preview/units/</c>.
        /// </summary>
        [MenuItem("Tools/Where Are U/Write Unit Contact Sheets")]
        public static void Write()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var outputDir = Path.Combine(projectRoot, "Logs", "preview", "units");
            Directory.CreateDirectory(outputDir);

            var units = AngkorWarLayout.Units;
            var written = 0;

            for (var i = 0; i < units.Count; i++)
            {
                var seq = units[i];
                var frames = LoadSequencePixels(projectRoot, seq);
                if (frames == null)
                {
                    continue;
                }

                var sheetPng = BuildContactSheetPng(frames, seq.Width, seq.Height);
                var outPath = Path.Combine(outputDir, $"{seq.Key}.png");
                File.WriteAllBytes(outPath, sheetPng);
                written++;
            }

            Log.Info($"[UnitContactSheet] Wrote {written} unit contact sheet(s) to '{outputDir}'.");
        }

        private static Color32[][] LoadSequencePixels(string projectRoot, AngkorWarLayout.SpriteSequenceSpec seq)
        {
            var frames = new Color32[seq.FrameCount][];
            for (var f = 0; f < seq.FrameCount; f++)
            {
                var fullPath = Path.Combine(projectRoot, seq.GetFrameAssetPath(f));
                if (!File.Exists(fullPath))
                {
                    return null;
                }

                var bytes = File.ReadAllBytes(fullPath);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    if (!tex.LoadImage(bytes, markNonReadable: false) ||
                        tex.width != seq.Width ||
                        tex.height != seq.Height)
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

        private static byte[] BuildContactSheetPng(Color32[][] frames, int frameW, int frameH)
        {
            var cellW = frameW * Scale;
            var cellH = frameH * Scale;
            var cellCount = frames.Length + 1; // N individual frames + 1 onion-skin cell.
            var totalW = cellCount * cellW + (cellCount - 1) * DividerWidth;
            var totalH = cellH;

            var canvas = new Color32[totalW * totalH];
            for (var i = 0; i < canvas.Length; i++)
            {
                canvas[i] = s_background;
            }

            // Draw vertical dividers between cells.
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

            // Blit each individual frame at 4x nearest-neighbour.
            for (var f = 0; f < frames.Length; f++)
            {
                var originX = f * (cellW + DividerWidth);
                BlitScaled(canvas, totalW, originX, frames[f], frameW, frameH);
            }

            // Compose onion-skin cell by overlaying every frame at 40% alpha over mid-grey.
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
                    var a = OnionSkinAlpha;
                    var invA = 1f - a;
                    onion[i] = new Color32(
                        (byte)Mathf.RoundToInt(c.r * a + dst.r * invA),
                        (byte)Mathf.RoundToInt(c.g * a + dst.g * invA),
                        (byte)Mathf.RoundToInt(c.b * a + dst.b * invA),
                        255);
                }
            }

            var onionOriginX = frames.Length * (cellW + DividerWidth);
            BlitScaled(canvas, totalW, onionOriginX, onion, frameW, frameH);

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
            int frameH)
        {
            for (var y = 0; y < frameH; y++)
            {
                var srcRow = y * frameW;
                for (var sy = 0; sy < Scale; sy++)
                {
                    var dstRow = (y * Scale + sy) * canvasWidth + originX;
                    for (var x = 0; x < frameW; x++)
                    {
                        var pixel = frame[srcRow + x];
                        if (pixel.a == 0)
                        {
                            continue;
                        }

                        var dstX = dstRow + x * Scale;
                        for (var sx = 0; sx < Scale; sx++)
                        {
                            canvas[dstX + sx] = pixel;
                        }
                    }
                }
            }
        }
    }
}
