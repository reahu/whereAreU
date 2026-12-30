using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Backdrop;
using WhereAreU.Editor.Player;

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
        public const string StoryManifestRelativePath = "ArtSource/Story/manifest.json";
        public const string StorySourceRootRelativePath = "ArtSource/Story";
        public const string EnemiesManifestRelativePath = "ArtSource/Enemies/manifest.json";
        public const string EnemiesSourceRootRelativePath = "ArtSource/Enemies";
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
            public Entry[] entries;
        }

        [Serializable]
        public sealed class Entry
        {
            public string source;
            public string target;
            public int width;
            public int height;
            public string keyColor;
            public float alphaThreshold = 0.5f;
            public bool seamless;
            public bool dither;
            public int frames;
            public string slice;
            public int figureHeight;
            public bool alignFeet;
            public bool alignAnchor;
        }

        private readonly struct CellSpan
        {
            public int StartX { get; }
            public int Width { get; }

            public CellSpan(int startX, int width)
            {
                StartX = startX;
                Width = width;
            }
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
        /// Batch-mode entry point for converting all entries in <c>ArtSource/Player/manifest.json</c>.
        /// </summary>
        public static void RunBatchPlayer()
        {
            var success = false;
            try
            {
                ConvertPlayer();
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
        /// Batch-mode entry point for converting all entries in <c>ArtSource/Story/manifest.json</c>.
        /// </summary>
        public static void RunBatchStory()
        {
            var success = false;
            try
            {
                ConvertStory();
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
        /// Batch-mode entry point for converting all entries in <c>ArtSource/Enemies/manifest.json</c>.
        /// </summary>
        public static void RunBatchEnemies()
        {
            var success = false;
            try
            {
                ConvertEnemies();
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
            ConvertManifest(ManifestRelativePath, SourceRootRelativePath, AngkorWarLayout.PaletteRelativePath);
        }

        /// <summary>
        /// Converts every entry in <c>ArtSource/Player/manifest.json</c> and refreshes the AssetDatabase.
        /// </summary>
        [MenuItem("Tools/Where Are U/Convert Khmer Player Pixel Art")]
        public static void ConvertPlayer()
        {
            ConvertManifest(
                PlayerArtLayout.ManifestRelativePath,
                PlayerArtLayout.SourceRootRelativePath,
                PlayerArtLayout.PaletteRelativePath);
        }

        /// <summary>
        /// Converts every entry in <c>ArtSource/Story/manifest.json</c> using the locked 40-colour palette.
        /// </summary>
        [MenuItem("Tools/Where Are U/Convert Story Pixel Art")]
        public static void ConvertStory()
        {
            ConvertManifest(
                StoryManifestRelativePath,
                StorySourceRootRelativePath,
                PlayerArtLayout.PaletteRelativePath);
        }

        /// <summary>
        /// Converts every entry in <c>ArtSource/Enemies/manifest.json</c> using the locked 40-colour palette.
        /// </summary>
        [MenuItem("Tools/Where Are U/Convert Enemies Pixel Art")]
        public static void ConvertEnemies()
        {
            ConvertManifest(
                EnemiesManifestRelativePath,
                EnemiesSourceRootRelativePath,
                PlayerArtLayout.PaletteRelativePath);
        }

        /// <summary>
        /// Converts every entry in the specified manifest using its source folder and locked palette.
        /// </summary>
        public static void ConvertManifest(
            string manifestRelativePath,
            string sourceRootRelativePath,
            string paletteRelativePath)
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var manifestPath = Path.Combine(projectRoot, manifestRelativePath);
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

            var palette = PlayerArtLayout.LoadPaletteFromRelativePath(projectRoot, paletteRelativePath);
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

                var sourceFullPath = ResolveSourcePath(projectRoot, sourceRootRelativePath, entry.source);
                if (!File.Exists(sourceFullPath))
                {
                    throw new FileNotFoundException(
                        $"Manifest entry {i} source file not found: '{sourceFullPath}'.",
                        sourceFullPath);
                }

                if (entry.frames > 1)
                {
                    if (!entry.target.Contains("{NN}", StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Manifest strip entry {i} ('{entry.target}') has frames={entry.frames} but target does not contain '{{NN}}'.");
                    }

                    var framePngs = ProcessStripEntry(sourceFullPath, entry, palette);
                    for (var f = 0; f < framePngs.Length; f++)
                    {
                        var frameTarget = entry.target.Replace("{NN}", (f + 1).ToString("D2", CultureInfo.InvariantCulture));
                        var targetFullPath = Path.Combine(projectRoot, frameTarget);
                        var targetDir = Path.GetDirectoryName(targetFullPath);
                        if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                        {
                            Directory.CreateDirectory(targetDir);
                        }

                        // Overwrite PNG bytes in place so .meta GUIDs never change (Rule 6).
                        File.WriteAllBytes(targetFullPath, framePngs[f]);
                        convertedCount++;
                    }
                }
                else
                {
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
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Log.Info($"[PixelArtConverter] Converted {convertedCount} asset(s) from '{manifestRelativePath}'.");
        }

        /// <summary>
        /// Pure sprite-strip conversion entry point: chroma-keys, slices horizontal poses, applies
        /// one uniform scale and one horizontal anchor offset across the whole strip, optionally
        /// aligns feet to row 0, thresholds alpha to 0/255, and quantises to the locked palette.
        /// </summary>
        public static Color32[][] ConvertStrip(
            Color32[] pixels,
            int width,
            int height,
            Entry entry,
            Color32[] palette)
        {
            if (pixels == null) throw new ArgumentNullException(nameof(pixels));
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (palette == null || palette.Length == 0) throw new ArgumentException("Palette cannot be empty.", nameof(palette));
            if (width <= 0 || height <= 0 || pixels.Length != width * height)
            {
                throw new ArgumentException("Pixel buffer dimensions do not match width x height.", nameof(pixels));
            }

            var frameCount = entry.frames > 0 ? entry.frames : 1;
            if (entry.width <= 0 || entry.height <= 0)
            {
                throw new ArgumentException("Entry target width and height must be positive.", nameof(entry));
            }

            var buffer = ToFloatPixels(pixels);
            if (TryParseHexColor(entry.keyColor, out var keyColor))
            {
                ApplyChromaKey(buffer, width, height, keyColor);
            }

            var useComponents = string.Equals(entry.slice, "components", StringComparison.OrdinalIgnoreCase);
            var cellBuffers = new FloatPixel[frameCount][];
            CellSpan[] spans;
            if (useComponents)
            {
                ExtractConnectedComponents(buffer, width, height, frameCount, out spans, out cellBuffers);
            }
            else
            {
                spans = SliceStrip(buffer, width, height, frameCount, entry.slice);
                for (var f = 0; f < frameCount; f++)
                {
                    cellBuffers[f] = ExtractCell(buffer, width, height, spans[f].StartX, spans[f].Width);
                }
            }

            var maxOpaqueHeight = 0;
            var maxOpaqueWidth = 0;
            var maxCellWidth = 0;

            for (var f = 0; f < frameCount; f++)
            {
                var span = spans[f];
                var cell = cellBuffers[f];
                if (span.Width > maxCellWidth)
                {
                    maxCellWidth = span.Width;
                }

                if (TryFindOpaqueBounds(cell, span.Width, height, 0.01f, out var minX, out var maxX, out var minY, out var maxY))
                {
                    var h = maxY - minY + 1;
                    var w = maxX - minX + 1;
                    if (h > maxOpaqueHeight) maxOpaqueHeight = h;
                    if (w > maxOpaqueWidth) maxOpaqueWidth = w;
                }
            }

            // Compute ONE uniform scale for the entire strip so the figure never pulses between frames.
            float scale;
            if (entry.figureHeight > 0 && maxOpaqueHeight > 0)
            {
                scale = entry.figureHeight / (float)maxOpaqueHeight;
                if (maxOpaqueWidth * scale > entry.width)
                {
                    scale = entry.width / (float)maxOpaqueWidth;
                }
            }
            else if (maxOpaqueHeight > 0 && maxOpaqueWidth > 0)
            {
                scale = Math.Min(entry.width / (float)maxOpaqueWidth, entry.height / (float)maxOpaqueHeight);
            }
            else
            {
                scale = Math.Min(entry.width / (float)Math.Max(1, maxCellWidth), entry.height / (float)height);
            }

            var threshold = entry.alphaThreshold <= 0f ? 0.5f : entry.alphaThreshold;
            var quantisedCells = new Color32[frameCount][];
            var scaledWidths = new int[frameCount];
            var scaledHeights = new int[frameCount];

            for (var f = 0; f < frameCount; f++)
            {
                var cellW = spans[f].Width;
                var scaledW = Math.Max(1, Mathf.RoundToInt(cellW * scale));
                var scaledH = Math.Max(1, Mathf.RoundToInt(height * scale));
                scaledWidths[f] = scaledW;
                scaledHeights[f] = scaledH;

                var resized = DownscaleAreaAverage(cellBuffers[f], cellW, height, scaledW, scaledH);
                quantisedCells[f] = QuantiseToPalette(resized, scaledW, scaledH, threshold, entry.dither, palette);
            }

            // Compute ONE horizontal offset for the whole strip from frame 0's foot anchor -> column width / 2.
            var targetAnchorColumn = entry.width / 2;
            var anchorOffsetFromCellCenter = 0f;
            var frame0MinY = 0;
            if (TryComputeFootMetrics(quantisedCells[0], scaledWidths[0], scaledHeights[0], out var f0MinY, out var f0AnchorX))
            {
                frame0MinY = f0MinY;
                anchorOffsetFromCellCenter = f0AnchorX - scaledWidths[0] * 0.5f;
            }

            var results = new Color32[frameCount][];
            for (var f = 0; f < frameCount; f++)
            {
                var qPixels = quantisedCells[f];
                var sw = scaledWidths[f];
                var sh = scaledHeights[f];

                var placeX = Mathf.RoundToInt(targetAnchorColumn - anchorOffsetFromCellCenter - sw * 0.5f);
                if (entry.alignAnchor && TryComputeFootMetrics(qPixels, sw, sh, out _, out var frameAnchorX))
                {
                    placeX = Mathf.RoundToInt(targetAnchorColumn - frameAnchorX);
                }
                int placeY;
                if (entry.alignFeet)
                {
                    placeY = TryFindLowestOpaqueRow(qPixels, sw, sh, out var minY) ? -minY : 0;
                }
                else
                {
                    placeY = -frame0MinY;
                    if (TryFindLowestOpaqueRow(qPixels, sw, sh, out var minY) && minY + placeY < 0)
                    {
                        placeY = -minY;
                    }
                }

                var frameOut = new Color32[entry.width * entry.height];
                for (var sy = 0; sy < sh; sy++)
                {
                    var dy = sy + placeY;
                    if (dy < 0 || dy >= entry.height)
                    {
                        continue;
                    }

                    var srcRow = sy * sw;
                    var dstRow = dy * entry.width;
                    for (var sx = 0; sx < sw; sx++)
                    {
                        var dx = sx + placeX;
                        if (dx < 0 || dx >= entry.width)
                        {
                            continue;
                        }

                        var c = qPixels[srcRow + sx];
                        if (c.a == 255)
                        {
                            frameOut[dstRow + dx] = c;
                        }
                    }
                }

                results[f] = frameOut;
            }

            return results;
        }

        private static byte[][] ProcessStripEntry(string sourceFullPath, Entry entry, Color32[] palette)
        {
            var srcBytes = File.ReadAllBytes(sourceFullPath);
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            try
            {
                if (!srcTex.LoadImage(srcBytes, markNonReadable: false))
                {
                    throw new InvalidOperationException($"Failed to decode source image '{sourceFullPath}'.");
                }

                var frames = ConvertStrip(srcTex.GetPixels32(), srcTex.width, srcTex.height, entry, palette);
                var encoded = new byte[frames.Length][];
                for (var f = 0; f < frames.Length; f++)
                {
                    encoded[f] = EncodePixelsToPng(frames[f], entry.width, entry.height);
                }

                return encoded;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
            }
        }

        private static CellSpan[] SliceStrip(FloatPixel[] pixels, int width, int height, int frameCount, string sliceMode)
        {
            var useGaps = string.Equals(sliceMode, "gaps", StringComparison.OrdinalIgnoreCase);
            if (!useGaps)
            {
                var spans = new CellSpan[frameCount];
                for (var i = 0; i < frameCount; i++)
                {
                    var x0 = (int)Math.Round(i * (width / (double)frameCount));
                    var x1 = (int)Math.Round((i + 1) * (width / (double)frameCount));
                    spans[i] = new CellSpan(x0, Math.Max(1, x1 - x0));
                }

                return spans;
            }

            var found = new System.Collections.Generic.List<CellSpan>(frameCount + 2);
            var inRun = false;
            var runStart = 0;

            for (var x = 0; x < width; x++)
            {
                var hasOpaque = false;
                for (var y = 0; y < height; y++)
                {
                    if (pixels[y * width + x].A > 0.01f)
                    {
                        hasOpaque = true;
                        break;
                    }
                }

                if (hasOpaque && !inRun)
                {
                    inRun = true;
                    runStart = x;
                }
                else if (!hasOpaque && inRun)
                {
                    inRun = false;
                    found.Add(new CellSpan(runStart, x - runStart));
                }
            }

            if (inRun)
            {
                found.Add(new CellSpan(runStart, width - runStart));
            }

            if (found.Count != frameCount)
            {
                throw new InvalidOperationException(
                    $"Sprite strip slice='gaps' found {found.Count} pose region(s), but entry specifies frames={frameCount}.");
            }

            return found.ToArray();
        }

        private static void ExtractConnectedComponents(
            FloatPixel[] pixels,
            int width,
            int height,
            int frameCount,
            out CellSpan[] spans,
            out FloatPixel[][] cellBuffers)
        {
            var labels = new int[width * height];
            var components = new System.Collections.Generic.List<(int Id, int Count, int MinX, int MaxX, double SumX)>();
            var queue = new int[width * height];
            var nextId = 0;

            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    var startIdx = row + x;
                    if (labels[startIdx] != 0 || pixels[startIdx].A <= 0.01f)
                    {
                        continue;
                    }

                    nextId++;
                    var head = 0;
                    var tail = 0;
                    queue[tail++] = startIdx;
                    labels[startIdx] = nextId;

                    var count = 0;
                    var minX = x;
                    var maxX = x;
                    double sumX = 0;

                    while (head < tail)
                    {
                        var idx = queue[head++];
                        var cx = idx % width;
                        var cy = idx / width;
                        count++;
                        sumX += cx;
                        if (cx < minX) minX = cx;
                        if (cx > maxX) maxX = cx;

                        if (cx > 0)
                        {
                            var n = idx - 1;
                            if (labels[n] == 0 && pixels[n].A > 0.01f) { labels[n] = nextId; queue[tail++] = n; }
                        }
                        if (cx + 1 < width)
                        {
                            var n = idx + 1;
                            if (labels[n] == 0 && pixels[n].A > 0.01f) { labels[n] = nextId; queue[tail++] = n; }
                        }
                        if (cy > 0)
                        {
                            var n = idx - width;
                            if (labels[n] == 0 && pixels[n].A > 0.01f) { labels[n] = nextId; queue[tail++] = n; }
                        }
                        if (cy + 1 < height)
                        {
                            var n = idx + width;
                            if (labels[n] == 0 && pixels[n].A > 0.01f) { labels[n] = nextId; queue[tail++] = n; }
                        }
                    }

                    components.Add((nextId, count, minX, maxX, sumX));
                }
            }

            if (components.Count < frameCount)
            {
                throw new InvalidOperationException(
                    $"Sprite strip slice='components' found {components.Count} component(s), fewer than frames={frameCount}.");
            }

            // Pick the largest frameCount components (ignoring any tiny stray dust specks), then order left-to-right.
            components.Sort((a, b) => b.Count.CompareTo(a.Count));
            var selected = components.GetRange(0, frameCount);
            selected.Sort((a, b) => (a.SumX / a.Count).CompareTo(b.SumX / b.Count));

            spans = new CellSpan[frameCount];
            cellBuffers = new FloatPixel[frameCount][];

            for (var f = 0; f < frameCount; f++)
            {
                var comp = selected[f];
                var cellW = Math.Max(1, comp.MaxX - comp.MinX + 1);
                spans[f] = new CellSpan(comp.MinX, cellW);
                var cell = new FloatPixel[cellW * height];

                for (var y = 0; y < height; y++)
                {
                    var srcRow = y * width;
                    var dstRow = y * cellW;
                    for (var x = comp.MinX; x <= comp.MaxX; x++)
                    {
                        if (labels[srcRow + x] == comp.Id)
                        {
                            cell[dstRow + (x - comp.MinX)] = pixels[srcRow + x];
                        }
                    }
                }

                cellBuffers[f] = cell;
            }
        }

        private static FloatPixel[] ExtractCell(FloatPixel[] strip, int stripWidth, int height, int startX, int cellWidth)
        {
            var cell = new FloatPixel[cellWidth * height];
            for (var y = 0; y < height; y++)
            {
                var srcRow = y * stripWidth + startX;
                var dstRow = y * cellWidth;
                Array.Copy(strip, srcRow, cell, dstRow, cellWidth);
            }

            return cell;
        }

        private static bool TryFindOpaqueBounds(
            FloatPixel[] pixels,
            int width,
            int height,
            float alphaThreshold,
            out int minX,
            out int maxX,
            out int minY,
            out int maxY)
        {
            minX = int.MaxValue;
            maxX = int.MinValue;
            minY = int.MaxValue;
            maxY = int.MinValue;

            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    if (pixels[row + x].A >= alphaThreshold)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            return minX <= maxX;
        }

        private static bool TryFindLowestOpaqueRow(Color32[] pixels, int width, int height, out int minY)
        {
            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    if (pixels[row + x].a == 255)
                    {
                        minY = y;
                        return true;
                    }
                }
            }

            minY = 0;
            return false;
        }

        private static bool TryComputeFootMetrics(
            Color32[] pixels,
            int width,
            int height,
            out int minY,
            out float footAnchorX)
        {
            if (!TryFindLowestOpaqueRow(pixels, width, height, out minY))
            {
                footAnchorX = width * 0.5f;
                return false;
            }

            var endY = Math.Min(height - 1, minY + 3);
            var sumX = 0L;
            var count = 0;
            for (var y = minY; y <= endY; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    if (pixels[row + x].a == 255)
                    {
                        sumX += x;
                        count++;
                    }
                }
            }

            footAnchorX = count > 0 ? sumX / (float)count : width * 0.5f;
            return true;
        }

        private static FloatPixel[] ToFloatPixels(Color32[] rawPixels)
        {
            var buffer = new FloatPixel[rawPixels.Length];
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

            return buffer;
        }

        private static Color32[] QuantiseToPalette(
            FloatPixel[] resized,
            int width,
            int height,
            float threshold,
            bool dither,
            Color32[] palette)
        {
            var outPixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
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

                    if (dither)
                    {
                        var bayer = s_bayer4x4[(y & 3) * 4 + (x & 3)] * BayerDitherSpread;
                        r = Mathf.Clamp(r + bayer, 0f, 255f);
                        g = Mathf.Clamp(g + bayer, 0f, 255f);
                        b = Mathf.Clamp(b + bayer, 0f, 255f);
                    }

                    outPixels[row + x] = FindNearestPaletteColor(r, g, b, palette);
                }
            }

            return outPixels;
        }

        private static byte[] EncodePixelsToPng(Color32[] pixels, int width, int height)
        {
            var outTex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            try
            {
                outTex.SetPixels32(pixels);
                outTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                return outTex.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(outTex);
            }
        }

        private static string ResolveSourcePath(string projectRoot, string sourceRootRelativePath, string sourcePath)
        {
            if (Path.IsPathRooted(sourcePath))
            {
                return sourcePath;
            }

            var underArtSource = Path.Combine(projectRoot, sourceRootRelativePath, sourcePath);
            if (File.Exists(underArtSource))
            {
                return underArtSource;
            }

            return Path.Combine(projectRoot, sourcePath);
        }

        private static byte[] ProcessEntry(string sourceFullPath, Entry entry, Color32[] palette)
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
                var buffer = ToFloatPixels(srcTex.GetPixels32());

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
                var outPixels = QuantiseToPalette(resized, entry.width, entry.height, threshold, entry.dither, palette);
                return EncodePixelsToPng(outPixels, entry.width, entry.height);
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
