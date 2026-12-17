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
    /// Converts raw source images listed in <c>ArtSource/AngkorWar/manifest.json</c> into
    /// palette-locked, binary-alpha pixel art PNGs and overwrites the target PNG bytes in place
    /// so every <c>.meta</c> GUID stays intact.
    /// </summary>
    public static class PixelArtConverter
    {
        private const string ManifestRelativePath = "ArtSource/AngkorWar/manifest.json";
        private const string SourceRootRelativePath = "ArtSource/AngkorWar";
        private const float BayerDitherSpread = 22f;

        private static readonly float[] s_bayer4x4 =
        {
             0f / 16f - 0.5f,  8f / 16f - 0.5f,  2f / 16f - 0.5f, 10f / 16f - 0.5f,
            12f / 16f - 0.5f,  4f / 16f - 0.5f, 14f / 16f - 0.5f,  6f / 16f - 0.5f,
             3f / 16f - 0.5f, 11f / 16f - 0.5f,  1f / 16f - 0.5f,  9f / 16f - 0.5f,
            15f / 16f - 0.5f,  7f / 16f - 0.5f, 13f / 16f - 0.5f,  5f / 16f - 0.5f,
        };

        [Serializable]
        private sealed class ManifestFile
        {
            public ManifestEntry[] entries;
        }

        [Serializable]
        private sealed class ManifestEntry
        {
            public string source;
            public string target;
            public int width;
            public int height;
            public string keyColor;
            public float alphaThreshold = 0.5f;
            public bool seamless;
            public bool dither;
        }

        private struct FloatPixel
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        /// <summary>
        /// Batch-mode entry point for converting all entries in <c>ArtSource/AngkorWar/manifest.json</c>.
        /// </summary>
        public static void RunBatch()
        {
            var success = false;
            try
            {
                ConvertAll();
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
        /// Converts every entry in <c>ArtSource/AngkorWar/manifest.json</c> and refreshes the AssetDatabase.
        /// </summary>
        [MenuItem("Tools/Where Are U/Convert Angkor War Pixel Art")]
        public static void ConvertAll()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var manifestPath = Path.Combine(projectRoot, ManifestRelativePath);
            if (!File.Exists(manifestPath))
            {
                throw new FileNotFoundException($"Pixel art manifest not found at '{manifestPath}'.", manifestPath);
            }

            var json = File.ReadAllText(manifestPath);
            var manifest = JsonUtility.FromJson<ManifestFile>(json);
            if (manifest == null || manifest.entries == null || manifest.entries.Length == 0)
            {
                Log.Warn($"[PixelArtConverter] Manifest '{manifestPath}' contains no entries.");
                return;
            }

            var palette = AngkorWarLayout.LoadPalette(projectRoot);
            var convertedCount = 0;

            for (var i = 0; i < manifest.entries.Length; i++)
            {
                var entry = manifest.entries[i];
                if (string.IsNullOrEmpty(entry.source) || string.IsNullOrEmpty(entry.target))
                {
                    throw new InvalidOperationException($"Manifest entry {i} is missing 'source' or 'target'.");
                }

                if (entry.width <= 0 || entry.height <= 0)
                {
                    throw new InvalidOperationException($"Manifest entry {i} ('{entry.target}') has invalid target size.");
                }

                var sourceFullPath = ResolveSourcePath(projectRoot, entry.source);
                if (!File.Exists(sourceFullPath))
                {
                    throw new FileNotFoundException(
                        $"Manifest entry {i} source file not found: '{sourceFullPath}'.",
                        sourceFullPath);
                }

                var targetFullPath = Path.Combine(projectRoot, entry.target);
                var targetDir = Path.GetDirectoryName(targetFullPath);
                if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                var pngBytes = ProcessEntry(sourceFullPath, entry, palette);
                // Overwrite PNG bytes in place so .meta GUIDs never change (Rule 6).
                File.WriteAllBytes(targetFullPath, pngBytes);
                convertedCount++;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Log.Info($"[PixelArtConverter] Converted {convertedCount} asset(s) from '{ManifestRelativePath}'.");
        }

        private static string ResolveSourcePath(string projectRoot, string sourcePath)
        {
            if (Path.IsPathRooted(sourcePath))
            {
                return sourcePath;
            }

            var underArtSource = Path.Combine(projectRoot, SourceRootRelativePath, sourcePath);
            if (File.Exists(underArtSource))
            {
                return underArtSource;
            }

            return Path.Combine(projectRoot, sourcePath);
        }

        private static byte[] ProcessEntry(string sourceFullPath, ManifestEntry entry, Color32[] palette)
        {
            var srcBytes = File.ReadAllBytes(sourceFullPath);
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            try
            {
                if (!srcTex.LoadImage(srcBytes, markNonReadable: false))
                {
                    throw new InvalidOperationException($"Failed to decode source image '{sourceFullPath}'.");
                }

                var srcW = srcTex.width;
                var srcH = srcTex.height;
                var rawPixels = srcTex.GetPixels32();
                var buffer = new FloatPixel[srcW * srcH];

                for (var i = 0; i < rawPixels.Length; i++)
                {
                    var p = rawPixels[i];
                    buffer[i] = new FloatPixel
                    {
                        R = p.r,
                        G = p.g,
                        B = p.b,
                        A = p.a / 255f,
                    };
                }

                // Step 1: Key colour removal (flat #FF00FF chroma key + magenta fringe cleanup).
                if (TryParseHexColor(entry.keyColor, out var keyColor))
                {
                    ApplyChromaKey(buffer, srcW, srcH, keyColor);
                }

                // Step 2: Optional seamless horizontal edge cross-blend (outer 10%).
                var workW = srcW;
                var workPixels = buffer;
                if (entry.seamless && srcW >= 20)
                {
                    workPixels = ApplySeamlessCrossBlend(buffer, srcW, srcH, out workW);
                }

                // Step 3: Exact-size area-averaging downscale (premultiplied alpha to avoid edge bleed).
                var resized = DownscaleAreaAverage(workPixels, workW, srcH, entry.width, entry.height);

                // Step 4 & 5: Binary alpha threshold (0 or 255) + redmean palette quantisation (+ optional Bayer dither).
                var threshold = entry.alphaThreshold <= 0f ? 0.5f : entry.alphaThreshold;
                var outPixels = new Color32[entry.width * entry.height];

                for (var y = 0; y < entry.height; y++)
                {
                    var row = y * entry.width;
                    for (var x = 0; x < entry.width; x++)
                    {
                        var fp = resized[row + x];
                        if (fp.A < threshold)
                        {
                            outPixels[row + x] = new Color32(0, 0, 0, 0);
                            continue;
                        }

                        var r = fp.R;
                        var g = fp.G;
                        var b = fp.B;

                        if (entry.dither)
                        {
                            var bayer = s_bayer4x4[(y & 3) * 4 + (x & 3)] * BayerDitherSpread;
                            r = Mathf.Clamp(r + bayer, 0f, 255f);
                            g = Mathf.Clamp(g + bayer, 0f, 255f);
                            b = Mathf.Clamp(b + bayer, 0f, 255f);
                        }

                        outPixels[row + x] = FindNearestPaletteColor(r, g, b, palette);
                    }
                }

                var outTex = new Texture2D(entry.width, entry.height, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    outTex.SetPixels32(outPixels);
                    outTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                    return outTex.EncodeToPNG();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(outTex);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
            }
        }

        private static void ApplyChromaKey(FloatPixel[] pixels, int width, int height, Color32 keyColor)
        {
            var isMagentaKey = keyColor.r > 200 && keyColor.b > 200 && keyColor.g < 55;
            const float DirectDistSqThreshold = 105f * 105f;

            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (p.A <= 0.01f)
                {
                    pixels[i].A = 0f;
                    continue;
                }

                var dr = p.R - keyColor.r;
                var dg = p.G - keyColor.g;
                var db = p.B - keyColor.b;
                var distSq = dr * dr + dg * dg + db * db;

                var magentaChroma = isMagentaKey && (Mathf.Min(p.R, p.B) - p.G) > 48f && p.R > 110f && p.B > 110f;
                if (distSq <= DirectDistSqThreshold || magentaChroma)
                {
                    pixels[i].A = 0f;
                }
            }

            if (!isMagentaKey)
            {
                return;
            }

            // De-fringe opaque border pixels that picked up anti-aliased magenta spill.
            var alphaCopy = new float[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
            {
                alphaCopy[i] = pixels[i].A;
            }

            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    var idx = row + x;
                    if (alphaCopy[idx] <= 0f)
                    {
                        continue;
                    }

                    var touchesTransparent =
                        (x > 0 && alphaCopy[idx - 1] <= 0f) ||
                        (x + 1 < width && alphaCopy[idx + 1] <= 0f) ||
                        (y > 0 && alphaCopy[idx - width] <= 0f) ||
                        (y + 1 < height && alphaCopy[idx + width] <= 0f);

                    if (!touchesTransparent)
                    {
                        continue;
                    }

                    var p = pixels[idx];
                    if ((Mathf.Min(p.R, p.B) - p.G) > 22f)
                    {
                        pixels[idx].A = 0f;
                    }
                }
            }
        }

        private static FloatPixel[] ApplySeamlessCrossBlend(FloatPixel[] src, int srcW, int srcH, out int outW)
        {
            var blendW = Math.Max(1, Mathf.RoundToInt(srcW * 0.10f));
            outW = srcW - blendW;
            var dst = new FloatPixel[outW * srcH];

            for (var y = 0; y < srcH; y++)
            {
                var srcRow = y * srcW;
                var dstRow = y * outW;

                for (var x = 0; x < outW; x++)
                {
                    if (x < blendW)
                    {
                        var t = (x + 0.5f) / blendW;
                        var left = src[srcRow + x];
                        var rightWrap = src[srcRow + outW + x];
                        dst[dstRow + x] = BlendPremultiplied(rightWrap, left, t);
                    }
                    else
                    {
                        dst[dstRow + x] = src[srcRow + x];
                    }
                }
            }

            return dst;
        }

        private static FloatPixel BlendPremultiplied(FloatPixel a, FloatPixel b, float t)
        {
            var invT = 1f - t;
            var outA = a.A * invT + b.A * t;
            if (outA <= 1e-5f)
            {
                return default;
            }

            var r = (a.R * a.A * invT + b.R * b.A * t) / outA;
            var g = (a.G * a.A * invT + b.G * b.A * t) / outA;
            var bl = (a.B * a.A * invT + b.B * b.A * t) / outA;

            return new FloatPixel { R = r, G = g, B = bl, A = outA };
        }

        private static FloatPixel[] DownscaleAreaAverage(FloatPixel[] src, int srcW, int srcH, int dstW, int dstH)
        {
            var dst = new FloatPixel[dstW * dstH];
            var scaleX = srcW / (float)dstW;
            var scaleY = srcH / (float)dstH;

            for (var dy = 0; dy < dstH; dy++)
            {
                var sy0 = dy * scaleY;
                var sy1 = (dy + 1) * scaleY;
                var iy0 = Math.Max(0, (int)Math.Floor(sy0));
                var iy1 = Math.Min(srcH - 1, (int)Math.Ceiling(sy1) - 1);
                if (iy1 < iy0)
                {
                    iy1 = iy0;
                }

                var dstRow = dy * dstW;
                for (var dx = 0; dx < dstW; dx++)
                {
                    var sx0 = dx * scaleX;
                    var sx1 = (dx + 1) * scaleX;
                    var ix0 = Math.Max(0, (int)Math.Floor(sx0));
                    var ix1 = Math.Min(srcW - 1, (int)Math.Ceiling(sx1) - 1);
                    if (ix1 < ix0)
                    {
                        ix1 = ix0;
                    }

                    var sumArea = 0f;
                    var sumAlpha = 0f;
                    var sumR = 0f;
                    var sumG = 0f;
                    var sumB = 0f;

                    for (var sy = iy0; sy <= iy1; sy++)
                    {
                        var wy = Math.Min(sy + 1f, sy1) - Math.Max(sy, sy0);
                        if (wy <= 0f)
                        {
                            wy = 1f;
                        }

                        var srcRow = sy * srcW;
                        for (var sx = ix0; sx <= ix1; sx++)
                        {
                            var wx = Math.Min(sx + 1f, sx1) - Math.Max(sx, sx0);
                            if (wx <= 0f)
                            {
                                wx = 1f;
                            }

                            var weight = wx * wy;
                            var p = src[srcRow + sx];
                            var alphaWeight = weight * p.A;

                            sumArea += weight;
                            sumAlpha += alphaWeight;
                            sumR += p.R * alphaWeight;
                            sumG += p.G * alphaWeight;
                            sumB += p.B * alphaWeight;
                        }
                    }

                    var avgAlpha = sumArea > 0f ? sumAlpha / sumArea : 0f;
                    if (sumAlpha > 1e-5f)
                    {
                        dst[dstRow + dx] = new FloatPixel
                        {
                            R = sumR / sumAlpha,
                            G = sumG / sumAlpha,
                            B = sumB / sumAlpha,
                            A = avgAlpha,
                        };
                    }
                    else
                    {
                        dst[dstRow + dx] = default;
                    }
                }
            }

            return dst;
        }

        private static Color32 FindNearestPaletteColor(float r, float g, float b, Color32[] palette)
        {
            var bestIndex = 0;
            var bestDist = float.MaxValue;

            for (var i = 0; i < palette.Length; i++)
            {
                var c = palette[i];
                var rMean = 0.5f * (r + c.r);
                var dr = r - c.r;
                var dg = g - c.g;
                var db = b - c.b;
                var dist =
                    (2f + rMean / 256f) * dr * dr +
                    4f * dg * dg +
                    (2f + (255f - rMean) / 256f) * db * db;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestIndex = i;
                }
            }

            var chosen = palette[bestIndex];
            return new Color32(chosen.r, chosen.g, chosen.b, 255);
        }

        private static bool TryParseHexColor(string raw, out Color32 color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var hex = raw.Trim();
            if (hex.StartsWith("#", StringComparison.Ordinal))
            {
                hex = hex.Substring(1);
            }

            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            {
                return false;
            }

            color = new Color32(
                (byte)((rgb >> 16) & 0xFF),
                (byte)((rgb >> 8) & 0xFF),
                (byte)(rgb & 0xFF),
                255);
            return true;
        }
    }
}
