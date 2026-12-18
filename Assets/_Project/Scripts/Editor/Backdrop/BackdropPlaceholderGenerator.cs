using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Editor.Backdrop
{
    /// <summary>
    /// Generates missing Angkor War backdrop placeholder PNGs at their exact spec sizes
    /// using strictly colours from <c>ArtSource/AngkorWar/palette.hex</c> and binary alpha (0 or 255).
    /// <see cref="GenerateMissing"/> never overwrites an existing PNG.
    /// </summary>
    public static class BackdropPlaceholderGenerator
    {
        private const int BackgroundsMaxTextureSize = 4096;
        private static readonly Color32 s_transparent = new(0, 0, 0, 0);

        private readonly struct PaletteLookup
        {
            private readonly Dictionary<int, Color32> _byRgb;

            public PaletteLookup(Color32[] palette)
            {
                _byRgb = new Dictionary<int, Color32>(palette.Length);
                for (var i = 0; i < palette.Length; i++)
                {
                    _byRgb[AngkorWarLayout.PackRgb(palette[i])] = palette[i];
                }
            }

            public Color32 Hex(string rrggbb)
            {
                var rgb = int.Parse(rrggbb, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                if (!_byRgb.TryGetValue(rgb, out var color))
                {
                    throw new InvalidOperationException(
                        $"Placeholder generator requested colour #{rrggbb}, which is not in {AngkorWarLayout.PaletteRelativePath}.");
                }

                return color;
            }
        }

        private sealed class PixelCanvas
        {
            public int Width { get; }
            public int Height { get; }
            private readonly Color32[] _pixels;

            public PixelCanvas(int width, int height)
            {
                Width = width;
                Height = height;
                _pixels = new Color32[width * height];
                Clear(s_transparent);
            }

            public void Clear(Color32 color)
            {
                for (var i = 0; i < _pixels.Length; i++)
                {
                    _pixels[i] = color;
                }
            }

            public void SetPixel(int x, int y, Color32 color)
            {
                if (x < 0 || x >= Width || y < 0 || y >= Height)
                {
                    return;
                }

                _pixels[y * Width + x] = color;
            }

            public void FillRect(int x, int y, int w, int h, Color32 color)
            {
                var x0 = Math.Max(0, x);
                var y0 = Math.Max(0, y);
                var x1 = Math.Min(Width, x + w);
                var y1 = Math.Min(Height, y + h);

                for (var py = y0; py < y1; py++)
                {
                    var row = py * Width;
                    for (var px = x0; px < x1; px++)
                    {
                        _pixels[row + px] = color;
                    }
                }
            }

            public void FillTrapezoid(int centerX, int yBottom, int yTop, int halfWidthBottom, int halfWidthTop, Color32 color)
            {
                if (yTop <= yBottom)
                {
                    return;
                }

                var span = yTop - yBottom;
                for (var py = yBottom; py < yTop; py++)
                {
                    var t = (py - yBottom) / (float)span;
                    var halfW = Mathf.RoundToInt(Mathf.Lerp(halfWidthBottom, halfWidthTop, t));
                    FillRect(centerX - halfW, py, halfW * 2 + 1, 1, color);
                }
            }

            public void FillCircle(int cx, int cy, int radius, Color32 color)
            {
                var r2 = radius * radius;
                for (var dy = -radius; dy <= radius; dy++)
                {
                    for (var dx = -radius; dx <= radius; dx++)
                    {
                        if (dx * dx + dy * dy <= r2)
                        {
                            SetPixel(cx + dx, cy + dy, color);
                        }
                    }
                }
            }

            public void DrawLine(int x0, int y0, int x1, int y1, Color32 color, int thickness = 1)
            {
                var dx = Math.Abs(x1 - x0);
                var sx = x0 < x1 ? 1 : -1;
                var dy = -Math.Abs(y1 - y0);
                var sy = y0 < y1 ? 1 : -1;
                var err = dx + dy;

                while (true)
                {
                    if (thickness <= 1)
                    {
                        SetPixel(x0, y0, color);
                    }
                    else
                    {
                        FillRect(x0, y0, thickness, thickness, color);
                    }

                    if (x0 == x1 && y0 == y1)
                    {
                        break;
                    }

                    var e2 = 2 * err;
                    if (e2 >= dy)
                    {
                        err += dy;
                        x0 += sx;
                    }

                    if (e2 <= dx)
                    {
                        err += dx;
                        y0 += sy;
                    }
                }
            }

            public void SetPixels(Color32[] pixels)
            {
                if (pixels == null || pixels.Length != _pixels.Length)
                {
                    throw new ArgumentException("Pixel buffer size does not match canvas dimensions.", nameof(pixels));
                }

                Array.Copy(pixels, _pixels, _pixels.Length);
            }

            public byte[] EncodeToPng()
            {
                var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    texture.SetPixels32(_pixels);
                    texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                    return texture.EncodeToPNG();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }
        }

        private static readonly int[] s_attackShifts = { 0, 2, 3, 1 };

        /// <summary>
        /// Generates every PNG listed in <see cref="AngkorWarLayout"/> that does not yet exist on disk.
        /// Never overwrites existing PNGs. Returns the number of PNG files created.
        /// </summary>
        public static int GenerateMissing(string projectRoot)
        {
            return GenerateInternal(projectRoot, overwriteExisting: false);
        }

        /// <summary>
        /// Rewrites the derived frames of one unit sequence over its existing PNG bytes, keeping every
        /// <c>.meta</c> GUID intact. Used as the Phase D fallback when generated art fails consistency checks.
        /// </summary>
        public static int RegenerateDerivedInPlace(string key)
        {
            return RegenerateDerivedInPlace(AngkorWarLayout.GetProjectRoot(), key, refreshAssetDatabase: true);
        }

        /// <summary>
        /// Batch-mode entry point for <see cref="RegenerateDerivedInPlace(string)"/>.
        /// Pass one or more <c>-derivedKey &lt;Key&gt;</c> command-line arguments.
        /// </summary>
        public static void RegenerateDerivedInPlaceBatch()
        {
            var success = false;
            try
            {
                var args = Environment.GetCommandLineArgs();
                var keys = new List<string>();
                for (var i = 0; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], "-derivedKey", StringComparison.OrdinalIgnoreCase))
                    {
                        keys.Add(args[i + 1]);
                    }
                }

                if (keys.Count == 0)
                {
                    throw new InvalidOperationException("Missing -derivedKey <Key> argument.");
                }

                var projectRoot = AngkorWarLayout.GetProjectRoot();
                for (var i = 0; i < keys.Count; i++)
                {
                    RegenerateDerivedInPlace(projectRoot, keys[i], refreshAssetDatabase: false);
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.SaveAssets();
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
        /// Rewrites the derived frames of one unit sequence under <paramref name="projectRoot"/>.
        /// </summary>
        public static int RegenerateDerivedInPlace(string projectRoot, string key, bool refreshAssetDatabase = false)
        {
            if (!TryParseDerivedSpearKey(key, out _, out _))
            {
                throw new ArgumentException($"Sequence '{key}' is not a derived spearman sequence.", nameof(key));
            }

            if (!AngkorWarLayout.TryGetUnitSequence(key, out var spec))
            {
                throw new ArgumentException($"Unknown Angkor War unit sequence '{key}'.", nameof(key));
            }

            var palette = new PaletteLookup(AngkorWarLayout.LoadPalette(projectRoot));
            var stillCache = new Dictionary<string, Color32[]>(StringComparer.Ordinal);
            var writtenCount = 0;

            for (var frame = 0; frame < spec.FrameCount; frame++)
            {
                var assetPath = spec.GetFrameAssetPath(frame);
                var fullPath = Path.Combine(projectRoot, assetPath);
                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var item = new AngkorWarLayout.ExpectedPng(
                    assetPath,
                    spec.Width,
                    spec.Height,
                    "Unit",
                    spec.Key,
                    frame,
                    spec.FrameCount);

                var canvas = new PixelCanvas(item.Width, item.Height);
                RenderPlaceholder(canvas, item, palette, projectRoot, stillCache);
                File.WriteAllBytes(fullPath, canvas.EncodeToPng());
                writtenCount++;
            }

            if (refreshAssetDatabase)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            Log.Info($"[BackdropPlaceholderGenerator] Regenerated {writtenCount} derived frame(s) in place for '{key}'.");
            return writtenCount;
        }

        /// <summary>
        /// Explicit batch-mode helper used when changing target PPU/resolution before final art exists.
        /// Overwrites placeholder PNG bytes in place (keeping every <c>.meta</c> GUID) and updates
        /// sprite importer PPU and maxTextureSize settings to match <see cref="AngkorWarLayout"/>.
        /// </summary>
        public static void RegenerateAllInPlaceBatch()
        {
            var success = false;
            try
            {
                var projectRoot = AngkorWarLayout.GetProjectRoot();
                var written = GenerateInternal(projectRoot, overwriteExisting: true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                var expectedPngs = AngkorWarLayout.GetAllExpectedPngs();
                var reimported = 0;
                for (var i = 0; i < expectedPngs.Count; i++)
                {
                    var path = expectedPngs[i].AssetPath;
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null)
                    {
                        continue;
                    }

                    var changed = false;
                    if (!Mathf.Approximately(importer.spritePixelsPerUnit, AngkorWarLayout.PixelsPerUnit))
                    {
                        importer.spritePixelsPerUnit = AngkorWarLayout.PixelsPerUnit;
                        changed = true;
                    }

                    if (importer.maxTextureSize < BackgroundsMaxTextureSize)
                    {
                        importer.maxTextureSize = BackgroundsMaxTextureSize;
                        changed = true;
                    }

                    if (changed)
                    {
                        importer.SaveAndReimport();
                        reimported++;
                    }
                }

                AssetDatabase.SaveAssets();
                Log.Info(
                    $"[BackdropPlaceholderGenerator] Regenerated {written} placeholder PNG(s) in place; updated {reimported} importer(s).");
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

        private static int GenerateInternal(string projectRoot, bool overwriteExisting)
        {
            var palette = new PaletteLookup(AngkorWarLayout.LoadPalette(projectRoot));
            var expectedPngs = AngkorWarLayout.GetAllExpectedPngs();
            var stillCache = new Dictionary<string, Color32[]>(StringComparer.Ordinal);
            var writtenCount = 0;

            for (var i = 0; i < expectedPngs.Count; i++)
            {
                var item = expectedPngs[i];
                var fullPath = Path.Combine(projectRoot, item.AssetPath);
                if (!overwriteExisting && File.Exists(fullPath))
                {
                    continue;
                }

                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var canvas = new PixelCanvas(item.Width, item.Height);
                RenderPlaceholder(canvas, item, palette, projectRoot, stillCache);
                File.WriteAllBytes(fullPath, canvas.EncodeToPng());
                writtenCount++;
            }

            return writtenCount;
        }

        private static int S(int value, int scale)
        {
            return value * scale;
        }

        private static void RenderPlaceholder(
            PixelCanvas canvas,
            AngkorWarLayout.ExpectedPng item,
            PaletteLookup p,
            string projectRoot,
            Dictionary<string, Color32[]> stillCache)
        {
            if (string.Equals(item.Category, "Layer", StringComparison.Ordinal))
            {
                RenderLayer(canvas, item.Key, p);
                return;
            }

            if (string.Equals(item.Category, "Unit", StringComparison.Ordinal))
            {
                RenderUnit(canvas, item.Key, item.FrameIndex, p, projectRoot, stillCache);
                return;
            }

            RenderFx(canvas, item.Key, item.FrameIndex, p);
        }

        private static void RenderLayer(PixelCanvas canvas, string layerName, PaletteLookup p)
        {
            switch (layerName)
            {
                case "Sky":
                    DrawSky(canvas, p);
                    break;
                case "FarSmoke":
                    DrawFarSmoke(canvas, p);
                    break;
                case "Temple":
                    DrawTemple(canvas, p);
                    break;
                case "Moat":
                    DrawMoat(canvas, p);
                    break;
                case "GroundHaze":
                    DrawGroundHaze(canvas, p);
                    break;
                case "NearSmoke":
                    DrawNearSmoke(canvas, p);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown Angkor War layer placeholder '{layerName}'.");
            }
        }

        private static void DrawSky(PixelCanvas c, PaletteLookup p)
        {
            var scaleY = Math.Max(1, c.Height / 360);
            var bands = new[]
            {
                p.Hex("f8dc96"),
                p.Hex("eda54f"),
                p.Hex("d0683a"),
                p.Hex("9c3d36"),
                p.Hex("5e2a3c"),
                p.Hex("33203a"),
                p.Hex("1a1424"),
            };

            var bandStarts = new[] { 0, 76, 130, 178, 224, 272, 316, 360 };
            for (var i = 0; i < bands.Length; i++)
            {
                var y0 = S(bandStarts[i], scaleY);
                var y1 = i == bands.Length - 1 ? c.Height : S(bandStarts[i + 1], scaleY);
                c.FillRect(0, y0, c.Width, y1 - y0, bands[i]);
            }

            // Low dawn sun behind the central tower (right third).
            var sunX = (int)(c.Width * 0.68f);
            var sunY = (int)(c.Height * 0.36f);
            c.FillCircle(sunX, sunY, S(34, scaleY), p.Hex("f8dc96"));
            c.FillCircle(sunX, sunY, S(22, scaleY), p.Hex("fff4b8"));

            // Subtle horizontal haze bands near the horizon.
            c.FillRect(0, S(66, scaleY), c.Width, S(6, scaleY), p.Hex("eda54f"));
            c.FillRect(0, S(114, scaleY), c.Width, S(4, scaleY), p.Hex("9a8580"));
            c.FillRect(0, S(152, scaleY), c.Width, S(3, scaleY), p.Hex("6c5b5c"));
        }

        private static void DrawFarSmoke(PixelCanvas c, PaletteLookup p)
        {
            var sy = c.Height / 180f;
            var smokeDark = p.Hex("262029");
            var smokeMid = p.Hex("44393f");
            var smokeLight = p.Hex("6c5b5c");
            var haze = p.Hex("9a8580");

            for (var x = 0; x < c.Width; x++)
            {
                var phase = (x / (float)c.Width) * Mathf.PI * 2f;
                var crest1 = Mathf.RoundToInt((78f + 26f * Mathf.Sin(phase * 3f) + 14f * Mathf.Cos(phase * 7f + 0.8f)) * sy);
                var crest2 = Mathf.RoundToInt((46f + 18f * Mathf.Sin(phase * 5f + 1.4f) + 10f * Mathf.Sin(phase * 11f)) * sy);
                var baseLine = Mathf.RoundToInt((14f + 8f * Mathf.Cos(phase * 4f)) * sy);
                var hazeThickness = Mathf.RoundToInt(8f * sy);
                var lightOffset = Mathf.RoundToInt(12f * sy);
                var midOffset = Mathf.RoundToInt(6f * sy);

                for (var y = baseLine; y < crest1; y++)
                {
                    if (y > crest1 - hazeThickness)
                    {
                        c.SetPixel(x, y, haze);
                    }
                    else if (y > crest2 + lightOffset)
                    {
                        c.SetPixel(x, y, smokeLight);
                    }
                    else if (y > crest2 - midOffset)
                    {
                        c.SetPixel(x, y, smokeMid);
                    }
                    else
                    {
                        c.SetPixel(x, y, smokeDark);
                    }
                }
            }
        }

        private static void DrawTemple(PixelCanvas c, PaletteLookup p)
        {
            var s = Math.Max(1, c.Width / 1024);
            var stoneDeep = p.Hex("2e2629");
            var stoneDark = p.Hex("5a4a45");
            var stoneMid = p.Hex("86715d");
            var stoneLight = p.Hex("b09a7a");
            var stoneRim = p.Hex("d8c49c");
            var laterite = p.Hex("7a3f2d");
            var canopyDark = p.Hex("17211b");
            var canopyMid = p.Hex("2b3f2e");

            // Distant jungle canopy framing left and right edges.
            var leftEdge = S(160, s);
            for (var x = 0; x < leftEdge; x++)
            {
                var nx = x / (float)s;
                var h = Mathf.RoundToInt((54f + 18f * Mathf.Sin(nx * 0.09f) + 8f * Mathf.Cos(nx * 0.21f)) * s);
                c.FillRect(x, 0, 1, h, canopyDark);
                c.FillRect(x, h - S(8, s), 1, S(8, s), canopyMid);
            }

            var rightStart = c.Width - S(150, s);
            for (var x = rightStart; x < c.Width; x++)
            {
                var nx = x / (float)s;
                var h = Mathf.RoundToInt((52f + 16f * Mathf.Cos(nx * 0.1f) + 8f * Mathf.Sin(nx * 0.23f)) * s);
                c.FillRect(x, 0, 1, h, canopyDark);
                c.FillRect(x, h - S(8, s), 1, S(8, s), canopyMid);
            }

            // Outer laterite enclosure wall and long western gallery.
            c.FillRect(S(96, s), 0, S(832, s), S(34, s), laterite);
            c.FillRect(S(96, s), S(30, s), S(832, s), S(4, s), stoneDark);
            c.FillRect(S(140, s), S(34, s), S(744, s), S(24, s), stoneDark);
            c.FillRect(S(140, s), S(54, s), S(744, s), S(4, s), stoneMid);

            // Western entrance gopura.
            DrawLotusTower(c, S(250, s), S(34, s), S(62, s), S(24, s), s, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);

            // Three stepped gallery terraces rising toward the central quincunx.
            c.FillRect(S(220, s), S(58, s), S(584, s), S(24, s), stoneDark);
            c.FillRect(S(220, s), S(78, s), S(584, s), S(4, s), stoneLight);

            c.FillRect(S(290, s), S(82, s), S(444, s), S(24, s), stoneMid);
            c.FillRect(S(290, s), S(102, s), S(444, s), S(4, s), stoneLight);

            c.FillRect(S(356, s), S(106, s), S(312, s), S(24, s), stoneMid);
            c.FillRect(S(356, s), S(126, s), S(312, s), S(4, s), stoneRim);

            // Five lotus-bud towers in quincunx (slight western angle so all five read cleanly).
            DrawLotusTower(c, S(452, s), S(130, s), S(108, s), S(22, s), s, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);
            DrawLotusTower(c, S(578, s), S(130, s), S(108, s), S(22, s), s, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);
            DrawLotusTower(c, S(384, s), S(130, s), S(122, s), S(26, s), s, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);
            DrawLotusTower(c, S(644, s), S(130, s), S(122, s), S(26, s), s, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);
            DrawLotusTower(c, S(514, s), S(130, s), S(152, s), S(34, s), s, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);

            // Dark arcade openings along galleries.
            for (var x = 160; x < 860; x += 18)
            {
                c.FillRect(S(x, s), S(38, s), S(6, s), S(12, s), stoneDeep);
            }

            for (var x = 240; x < 780; x += 22)
            {
                c.FillRect(S(x, s), S(62, s), S(8, s), S(12, s), stoneDeep);
            }
        }

        private static void DrawLotusTower(
            PixelCanvas c,
            int centerX,
            int baseY,
            int totalHeight,
            int baseHalfWidth,
            int scale,
            Color32 deep,
            Color32 dark,
            Color32 mid,
            Color32 light,
            Color32 rim)
        {
            const int TierCount = 7;
            var tierHeight = Math.Max(4 * scale, totalHeight / TierCount);
            var y = baseY;

            for (var tier = 0; tier < TierCount; tier++)
            {
                var t0 = tier / (float)TierCount;
                var t1 = (tier + 1) / (float)TierCount;
                var hwBottom = Math.Max(2 * scale, Mathf.RoundToInt(baseHalfWidth * Mathf.Pow(1f - t0 * 0.88f, 0.72f)));
                var hwTop = Math.Max(scale, Mathf.RoundToInt(baseHalfWidth * Mathf.Pow(1f - t1 * 0.92f, 0.75f)));
                var h = tier == TierCount - 1 ? Math.Max(6 * scale, baseY + totalHeight - y) : tierHeight;

                c.FillTrapezoid(centerX, y, y + h, hwBottom, hwTop, tier % 2 == 0 ? mid : dark);
                c.FillRect(centerX - hwTop, y + h - scale, hwTop * 2 + 1, scale, tier >= TierCount - 2 ? rim : light);
                c.FillRect(centerX - hwBottom + scale, y, Math.Max(scale, hwBottom * 2 - scale), scale, deep);

                y += h;
            }

            // Narrow lotus-bud finial tip.
            c.FillRect(centerX - scale, y, 2 * scale + 1, 4 * scale, light);
            c.FillRect(centerX - scale / 2, y + 4 * scale, Math.Max(1, scale), Math.Max(1, scale), rim);
        }

        private static void DrawMoat(PixelCanvas c, PaletteLookup p)
        {
            var s = Math.Max(1, c.Width / 640);
            var waterDark = p.Hex("1f2a3a");
            var waterLight = p.Hex("3e5568");
            var dawnReflect = p.Hex("eda54f");
            var stoneDark = p.Hex("5a4a45");
            var stoneMid = p.Hex("86715d");
            var stoneLight = p.Hex("b09a7a");
            var trunkDark = p.Hex("2e2629");
            var leafDark = p.Hex("17211b");
            var leafMid = p.Hex("2b3f2e");
            var leafLight = p.Hex("4a6540");

            // Flat still moat water at bottom.
            c.FillRect(0, 0, c.Width, S(42, s), waterDark);
            for (var x = 0; x < 640; x += 32)
            {
                c.FillRect(S(x + 4, s), S(28, s), S(18, s), S(2, s), waterLight);
                c.FillRect(S(x + 12, s), S(16, s), S(14, s), S(1, s), waterLight);
                c.FillRect(S(x + 8, s), S(34, s), S(10, s), S(1, s), dawnReflect);
            }

            // Stone embankment and causeway deck.
            c.FillRect(0, S(42, s), c.Width, S(12, s), stoneDark);
            c.FillRect(0, S(50, s), c.Width, S(4, s), stoneMid);
            c.FillRect(0, S(54, s), c.Width, S(2, s), stoneLight);

            // Repeating causeway balustrade posts (seamless across tile width).
            for (var x = 16; x < 640; x += 64)
            {
                c.FillRect(S(x, s), S(56, s), S(6, s), S(8, s), stoneMid);
                c.FillRect(S(x - 1, s), S(64, s), S(8, s), S(2, s), stoneLight);
            }

            // Stick sugar palms (tall bare trunk + round crown of fan leaves) spaced seamlessly.
            var palmXs = new[] { 72, 232, 392, 552 };
            var palmHeights = new[] { 58, 66, 54, 62 };
            for (var i = 0; i < palmXs.Length; i++)
            {
                var px = S(palmXs[i], s);
                var baseY = S(54, s);
                var height = S(palmHeights[i], s);
                var topY = baseY + height;

                c.FillRect(px - s, baseY, 3 * s, height, trunkDark);
                c.FillRect(px, baseY, s, height, stoneDark);

                c.FillCircle(px, topY, S(11, s), leafDark);
                c.FillCircle(px, topY + S(2, s), S(8, s), leafMid);
                c.FillCircle(px + S(2, s), topY + S(3, s), S(4, s), leafLight);
            }
        }

        private static void DrawGroundHaze(PixelCanvas c, PaletteLookup p)
        {
            var sy = c.Height / 96f;
            var dark = p.Hex("262029");
            var mid = p.Hex("44393f");
            var light = p.Hex("6c5b5c");
            var pale = p.Hex("9a8580");
            var paleHeight = Mathf.RoundToInt(4f * sy);

            for (var x = 0; x < c.Width; x++)
            {
                var phase = (x / (float)c.Width) * Mathf.PI * 2f;
                var top = Mathf.RoundToInt((56f + 18f * Mathf.Sin(phase * 3f) + 10f * Mathf.Cos(phase * 7f + 0.5f)) * sy);
                var midY = Mathf.RoundToInt((34f + 10f * Mathf.Sin(phase * 4f + 1.2f)) * sy);
                var darkY = Mathf.RoundToInt((18f + 6f * Mathf.Cos(phase * 2f)) * sy);

                c.FillRect(x, 0, 1, darkY, dark);
                c.FillRect(x, darkY, 1, Math.Max(0, midY - darkY), mid);
                c.FillRect(x, midY, 1, Math.Max(0, top - midY - paleHeight), light);
                c.FillRect(x, Math.Max(0, top - paleHeight), 1, paleHeight, pale);
            }
        }

        private static void DrawNearSmoke(PixelCanvas c, PaletteLookup p)
        {
            var sy = c.Height / 180f;
            var dark = p.Hex("262029");
            var mid = p.Hex("44393f");
            var light = p.Hex("6c5b5c");
            var rimH = Math.Max(1, Mathf.RoundToInt(2f * sy));

            for (var x = 0; x < c.Width; x++)
            {
                var phase = (x / (float)c.Width) * Mathf.PI * 2f;
                var wisp1Y = Mathf.RoundToInt((48f + 22f * Mathf.Sin(phase * 2f) + 8f * Mathf.Cos(phase * 5f)) * sy);
                var wisp2Y = Mathf.RoundToInt((112f + 24f * Mathf.Cos(phase * 3f + 0.9f)) * sy);

                var rawT1 = 10f + 6f * Mathf.Sin(phase * 3f + 0.4f);
                var rawT2 = 8f + 5f * Mathf.Cos(phase * 4f + 1.1f);

                if (rawT1 > 6f)
                {
                    var t1 = Mathf.RoundToInt(rawT1 * sy);
                    c.FillRect(x, wisp1Y, 1, t1, mid);
                    c.FillRect(x, wisp1Y + t1 - rimH, 1, rimH, light);
                }

                if (rawT2 > 6f)
                {
                    var t2 = Mathf.RoundToInt(rawT2 * sy);
                    c.FillRect(x, wisp2Y, 1, t2, dark);
                    c.FillRect(x, wisp2Y + t2 - rimH, 1, rimH, mid);
                }
            }
        }

        private static void RenderUnit(
            PixelCanvas c,
            string key,
            int frame,
            PaletteLookup p,
            string projectRoot,
            Dictionary<string, Color32[]> stillCache)
        {
            var isKhmer = key.StartsWith("Khmer", StringComparison.Ordinal);
            var primary = isKhmer ? p.Hex("c8942e") : p.Hex("2e3f86");
            var secondary = isKhmer ? p.Hex("8a1f1f") : p.Hex("e6e0d0");
            var outline = p.Hex("0e0b10");
            var skin = p.Hex("8c5a3c");
            var wood = p.Hex("b09a7a");
            var stoneDark = p.Hex("5a4a45");
            var stoneDeep = p.Hex("2e2629");
            var ivory = p.Hex("e6e0d0");

            // Khmer hold the right (face left = -1); Siamese advance from the left (face right = +1).
            var dir = isKhmer ? -1 : 1;

            if (TryParseDerivedSpearKey(key, out var side, out var animState))
            {
                if (TryLoadSpearStill(projectRoot, side, c.Width, c.Height, stillCache, out var sourcePixels))
                {
                    c.SetPixels(DeriveSpearFrame(sourcePixels, c.Width, c.Height, dir, animState, frame));
                    return;
                }

                DrawInfantryPlaceholder(c, dir, frame, primary, secondary, outline, skin, wood, isArcher: false);
                return;
            }

            if (key.EndsWith("Spear_Fight", StringComparison.Ordinal))
            {
                DrawInfantryPlaceholder(c, dir, frame, primary, secondary, outline, skin, wood, isArcher: false);
            }
            else if (key.EndsWith("Archer_Shoot", StringComparison.Ordinal))
            {
                DrawInfantryPlaceholder(c, dir, frame, primary, secondary, outline, skin, wood, isArcher: true);
            }
            else if (key.EndsWith("Elephant_Walk", StringComparison.Ordinal))
            {
                DrawElephantPlaceholder(c, dir, frame, primary, secondary, outline, skin, stoneDark, stoneDeep, ivory, wood, isBallista: false);
            }
            else if (key.EndsWith("Ballista_Idle", StringComparison.Ordinal))
            {
                DrawElephantPlaceholder(c, dir, frame, primary, secondary, outline, skin, stoneDark, stoneDeep, ivory, wood, isBallista: true);
            }
            else if (key.EndsWith("ElephantFar_Walk", StringComparison.Ordinal))
            {
                DrawFarElephantPlaceholder(c, dir, frame, primary, secondary, outline, stoneDark, ivory);
            }
            else if (key.EndsWith("Row_March", StringComparison.Ordinal))
            {
                DrawRowMarchPlaceholder(c, dir, frame, primary, secondary, outline, skin, wood);
            }
            else if (key.EndsWith("Banner_Wave", StringComparison.Ordinal))
            {
                DrawBannerPlaceholder(c, isKhmer, frame, primary, secondary, outline, wood);
            }
            else
            {
                throw new InvalidOperationException($"Unknown Angkor War unit placeholder '{key}'.");
            }
        }

        private static bool TryParseDerivedSpearKey(string key, out string side, out string animState)
        {
            const string Marker = "Spear_";
            var markerIndex = key.IndexOf(Marker, StringComparison.Ordinal);
            if (markerIndex > 0)
            {
                var candidateSide = key.Substring(0, markerIndex);
                var candidateState = key.Substring(markerIndex + Marker.Length);
                if ((string.Equals(candidateSide, "Khmer", StringComparison.Ordinal) ||
                     string.Equals(candidateSide, "Siam", StringComparison.Ordinal)) &&
                    (string.Equals(candidateState, "Walk", StringComparison.Ordinal) ||
                     string.Equals(candidateState, "Attack", StringComparison.Ordinal) ||
                     string.Equals(candidateState, "Die", StringComparison.Ordinal)))
                {
                    side = candidateSide;
                    animState = candidateState;
                    return true;
                }
            }

            side = null;
            animState = null;
            return false;
        }

        private static bool TryLoadSpearStill(
            string projectRoot,
            string side,
            int expectedWidth,
            int expectedHeight,
            Dictionary<string, Color32[]> cache,
            out Color32[] pixels)
        {
            if (cache.TryGetValue(side, out pixels))
            {
                return pixels != null;
            }

            var stillAssetPath = $"{AngkorWarLayout.UnitsFolderAssetPath}/SPR_AngkorWar_{side}Spear_Fight_01.png";
            var fullPath = Path.Combine(projectRoot, stillAssetPath);
            if (!File.Exists(fullPath))
            {
                cache[side] = null;
                pixels = null;
                return false;
            }

            var bytes = File.ReadAllBytes(fullPath);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            try
            {
                if (!texture.LoadImage(bytes, markNonReadable: false) ||
                    texture.width != expectedWidth ||
                    texture.height != expectedHeight)
                {
                    cache[side] = null;
                    pixels = null;
                    return false;
                }

                pixels = texture.GetPixels32();
                cache[side] = pixels;
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static Color32[] DeriveSpearFrame(
            Color32[] src,
            int width,
            int height,
            int dir,
            string animState,
            int frame)
        {
            if (string.Equals(animState, "Walk", StringComparison.Ordinal))
            {
                // Frames 1 and 3 are the still; frames 2 and 4 are shifted up 1 px.
                return ShiftPixels(src, width, height, 0, frame % 2 == 1 ? 1 : 0);
            }

            if (string.Equals(animState, "Attack", StringComparison.Ordinal))
            {
                // Shifted toward the enemy by 0, 2, 3, and 1 px.
                var shift = frame >= 0 && frame < s_attackShifts.Length ? s_attackShifts[frame] : 0;
                return ShiftPixels(src, width, height, dir * shift, 0);
            }

            // Die: 1 = 1 px away, 2 = sunk 4 px, 3 = 45° away about feet, 4 = 90° exact lying on row 0.
            switch (frame)
            {
                case 0:
                    return ShiftPixels(src, width, height, -dir, 0);
                case 1:
                    return ShiftPixels(src, width, height, 0, -4);
                case 2:
                    var (footX, footY) = FindFootPivot(src, width, height);
                    return RotateNearest(src, width, height, dir * 45f, footX, footY);
                default:
                    return Rotate90AwayAndGround(src, width, height, dir);
            }
        }

        private static Color32[] ShiftPixels(Color32[] src, int width, int height, int dx, int dy)
        {
            var dst = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                var sy = y - dy;
                if (sy < 0 || sy >= height)
                {
                    continue;
                }

                var dstRow = y * width;
                var srcRow = sy * width;
                for (var x = 0; x < width; x++)
                {
                    var sx = x - dx;
                    if (sx >= 0 && sx < width)
                    {
                        dst[dstRow + x] = src[srcRow + sx];
                    }
                }
            }

            return dst;
        }

        private static (float X, float Y) FindFootPivot(Color32[] src, int width, int height)
        {
            var minY = -1;
            for (var y = 0; y < height && minY < 0; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    if (src[row + x].a == 255)
                    {
                        minY = y;
                        break;
                    }
                }
            }

            if (minY < 0)
            {
                return (width * 0.5f, 0f);
            }

            var endY = Math.Min(height - 1, minY + 3);
            var sumX = 0L;
            var count = 0;
            for (var y = minY; y <= endY; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    if (src[row + x].a == 255)
                    {
                        sumX += x;
                        count++;
                    }
                }
            }

            return (count > 0 ? sumX / (float)count : width * 0.5f, minY);
        }

        private static Color32[] RotateNearest(
            Color32[] src,
            int width,
            int height,
            float angleDegrees,
            float pivotX,
            float pivotY)
        {
            var dst = new Color32[width * height];
            var radians = angleDegrees * Mathf.Deg2Rad;
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);

            // Compute forward-rotated bounds so the falling figure stays unclipped inside the frame.
            var minX = float.PositiveInfinity;
            var maxX = float.NegativeInfinity;
            var minY = float.PositiveInfinity;
            for (var sy = 0; sy < height; sy++)
            {
                var row = sy * width;
                var dy = sy - pivotY;
                for (var sx = 0; sx < width; sx++)
                {
                    if (src[row + sx].a != 255)
                    {
                        continue;
                    }

                    var dx = sx - pivotX;
                    var fx = pivotX + dx * cos - dy * sin;
                    var fy = pivotY + dx * sin + dy * cos;
                    if (fx < minX) minX = fx;
                    if (fx > maxX) maxX = fx;
                    if (fy < minY) minY = fy;
                }
            }

            var shiftX = 0f;
            var shiftY = 0f;
            if (!float.IsPositiveInfinity(minX))
            {
                if (minX < 0f && maxX > width - 1)
                {
                    shiftX = (width - 1 - (minX + maxX)) * 0.5f;
                }
                else if (minX < 0f)
                {
                    shiftX = Math.Min(-minX, width - 1 - maxX);
                }
                else if (maxX > width - 1)
                {
                    shiftX = Math.Max(width - 1 - maxX, -minX);
                }

                if (minY < 0f)
                {
                    shiftY = -minY;
                }
            }

            for (var y = 0; y < height; y++)
            {
                var ry = (y - shiftY) - pivotY;
                var dstRow = y * width;
                for (var x = 0; x < width; x++)
                {
                    var rx = (x - shiftX) - pivotX;
                    var sx = Mathf.RoundToInt(pivotX + rx * cos + ry * sin);
                    var sy = Mathf.RoundToInt(pivotY - rx * sin + ry * cos);
                    if (sx >= 0 && sx < width && sy >= 0 && sy < height)
                    {
                        dst[dstRow + x] = src[sy * width + sx];
                    }
                }
            }

            return dst;
        }

        private static Color32[] Rotate90AwayAndGround(Color32[] src, int width, int height, int dir)
        {
            var dst = new Color32[width * height];
            var minRx = int.MaxValue;
            var maxRx = int.MinValue;
            var minRy = int.MaxValue;

            for (var sy = 0; sy < height; sy++)
            {
                var srcRow = sy * width;
                for (var sx = 0; sx < width; sx++)
                {
                    if (src[srcRow + sx].a != 255)
                    {
                        continue;
                    }

                    var rx = dir > 0 ? (height - 1) - sy : sy;
                    var ry = dir > 0 ? sx : (width - 1) - sx;

                    if (rx < minRx) minRx = rx;
                    if (rx > maxRx) maxRx = rx;
                    if (ry < minRy) minRy = ry;
                }
            }

            if (minRx == int.MaxValue)
            {
                return dst;
            }

            var offsetX = (width - 1 - (minRx + maxRx)) / 2;
            var offsetY = -minRy;

            for (var sy = 0; sy < height; sy++)
            {
                var srcRow = sy * width;
                for (var sx = 0; sx < width; sx++)
                {
                    var pixel = src[srcRow + sx];
                    if (pixel.a != 255)
                    {
                        continue;
                    }

                    var rx = dir > 0 ? (height - 1) - sy : sy;
                    var ry = dir > 0 ? sx : (width - 1) - sx;
                    var dx = rx + offsetX;
                    var dy = ry + offsetY;
                    if (dx >= 0 && dx < width && dy >= 0 && dy < height)
                    {
                        dst[dy * width + dx] = pixel;
                    }
                }
            }

            return dst;
        }

        private static void DrawInfantryPlaceholder(
            PixelCanvas c,
            int dir,
            int frame,
            Color32 primary,
            Color32 secondary,
            Color32 outline,
            Color32 skin,
            Color32 wood,
            bool isArcher)
        {
            var s = Math.Max(1, c.Width / 24);
            var cx = c.Width / 2;
            var thrust = S((frame % 2) * dir * 2, s);
            var step = S(frame % 2, s);

            // Legs
            c.FillRect(cx - S(3, s), 0, S(2, s), S(6, s) + step, outline);
            c.FillRect(cx + S(1, s), 0, S(2, s), S(7, s) - step, outline);

            // Sampot / tunic two-colour block
            c.FillRect(cx - S(4, s), S(6, s), S(8, s), S(5, s), secondary);
            c.FillRect(cx - S(4, s), S(11, s), S(8, s), S(6, s), primary);

            // Head + distinct side headgear silhouette
            c.FillRect(cx - S(2, s), S(17, s), S(5, s), S(4, s), skin);
            if (dir < 0)
            {
                c.FillRect(cx - S(3, s), S(21, s), S(7, s), S(2, s), primary);
                c.FillRect(cx, S(23, s), s, s, primary);
            }
            else
            {
                c.FillRect(cx - S(3, s), S(21, s), S(7, s), s, secondary);
                c.FillRect(cx - S(2, s), S(22, s), S(5, s), S(2, s), primary);
            }

            if (isArcher)
            {
                var bowX = cx + dir * S(5, s);
                c.DrawLine(bowX, S(10, s), bowX + dir * S(2, s), S(14, s), wood, s);
                c.DrawLine(bowX + dir * S(2, s), S(14, s), bowX, S(18, s), wood, s);
                c.DrawLine(cx, S(14, s), bowX + dir * S(3 + (frame % 2), s), S(14, s), secondary, s);
            }
            else
            {
                c.FillRect(cx + dir * S(4, s) - s, S(9, s), S(3, s), S(7, s), secondary);
                c.DrawLine(cx - dir * S(5, s) + thrust, S(9, s), cx + dir * S(10, s) + thrust, S(18, s), wood, s);
                c.FillRect(cx + dir * S(10, s) + thrust, S(18, s), s, s, secondary);
            }
        }

        private static void DrawElephantPlaceholder(
            PixelCanvas c,
            int dir,
            int frame,
            Color32 primary,
            Color32 secondary,
            Color32 outline,
            Color32 skin,
            Color32 bodyMid,
            Color32 bodyDark,
            Color32 ivory,
            Color32 wood,
            bool isBallista)
        {
            var s = Math.Max(1, c.Width / 56);
            var cx = c.Width / 2;
            var stride = S((frame % 3) - 1, s);

            // Four elephant legs
            c.FillRect(cx - S(14, s) + stride, 0, S(5, s), S(13, s), bodyDark);
            c.FillRect(cx - S(6, s) - stride, 0, S(5, s), S(13, s), bodyMid);
            c.FillRect(cx + S(4, s) + stride, 0, S(5, s), S(13, s), bodyDark);
            c.FillRect(cx + S(11, s) - stride, 0, S(5, s), S(13, s), bodyMid);

            // Body + head + trunk + tusks
            c.FillRect(cx - S(16, s), S(12, s), S(32, s), S(16, s), bodyMid);
            c.FillRect(cx - S(15, s), S(26, s), S(30, s), S(2, s), bodyDark);
            var headX = dir > 0 ? cx + S(12, s) : cx - S(22, s);
            c.FillRect(headX, S(14, s), S(10, s), S(12, s), bodyMid);
            var trunkX = dir > 0 ? headX + S(8, s) : headX - S(2, s);
            c.FillRect(trunkX, S(6, s), S(4, s), S(12, s), bodyDark);
            c.DrawLine(trunkX + dir * s, S(14, s), trunkX + dir * S(6, s), S(17, s), ivory, s);

            // Side caparison cloth
            c.FillRect(cx - S(10, s), S(14, s), S(20, s), S(10, s), secondary);
            c.FillRect(cx - S(8, s), S(16, s), S(16, s), S(4, s), primary);

            if (isBallista)
            {
                c.FillRect(cx - S(9, s), S(28, s), S(18, s), S(9, s), wood);
                c.FillRect(cx - S(7, s), S(30, s), S(14, s), S(5, s), primary);
                c.DrawLine(cx - S(14, s), S(34, s), cx + S(14, s), S(34, s), wood, s);
                c.DrawLine(cx - S(10, s), S(38, s), cx + S(10, s), S(38, s), secondary, s);
                c.DrawLine(cx, S(32, s), cx + dir * S(18, s), S(35, s), ivory, s);
            }
            else
            {
                c.FillRect(cx - S(8, s), S(28, s), S(16, s), S(9, s), primary);
                c.FillRect(cx - S(6, s), S(30, s), S(12, s), S(5, s), secondary);
                c.FillRect(cx - S(2, s), S(37, s), S(4, s), S(5, s), skin);
                c.FillRect(cx + dir * S(11, s) - s, S(26, s), S(3, s), S(5, s), skin);
                c.FillRect(cx, S(37, s), s, S(16, s), wood);
                c.FillRect(cx - S(7, s), S(46, s), S(15, s), S(3, s), primary);
                c.FillRect(cx - S(5, s), S(50, s), S(11, s), S(2, s), secondary);
                c.FillRect(cx - S(3, s), S(53, s), S(7, s), S(2, s), primary);

                var bannerX = cx - dir * S(12, s);
                c.FillRect(bannerX, S(28, s), s, S(24, s), wood);
                c.FillRect(bannerX - dir * S(5, s), S(44, s), S(6, s), S(6, s), secondary);
                c.FillRect(bannerX - dir * S(4, s), S(46, s), S(4, s), S(2, s), primary);
            }

            c.FillRect(cx - S(14, s), 0, S(28, s), s, outline);
        }

        private static void DrawFarElephantPlaceholder(
            PixelCanvas c,
            int dir,
            int frame,
            Color32 primary,
            Color32 secondary,
            Color32 outline,
            Color32 body,
            Color32 ivory)
        {
            var s = Math.Max(1, c.Width / 28);
            var cx = c.Width / 2;
            var stride = S(frame % 2, s);

            c.FillRect(cx - S(7, s) + stride, 0, S(3, s), S(6, s), outline);
            c.FillRect(cx + S(4, s) - stride, 0, S(3, s), S(6, s), outline);
            c.FillRect(cx - S(8, s), S(6, s), S(16, s), S(8, s), body);
            c.FillRect(cx - S(5, s), S(8, s), S(10, s), S(4, s), secondary);
            c.FillRect(cx + dir * S(8, s), S(4, s), S(2, s), S(7, s), body);
            c.DrawLine(cx + dir * S(9, s), S(8, s), cx + dir * S(12, s), S(10, s), ivory, s);

            c.FillRect(cx - S(4, s), S(14, s), S(8, s), S(4, s), primary);
            c.FillRect(cx, S(18, s), s, S(6, s), outline);
            c.FillRect(cx - S(4, s), S(22, s), S(9, s), S(2, s), primary);
            c.FillRect(cx - S(2, s), S(24, s), S(5, s), S(2, s), secondary);
        }

        private static void DrawRowMarchPlaceholder(
            PixelCanvas c,
            int dir,
            int frame,
            Color32 primary,
            Color32 secondary,
            Color32 outline,
            Color32 skin,
            Color32 wood)
        {
            var s = Math.Max(1, c.Width / 96);
            const int SoldierCount = 7;
            var spacing = c.Width / SoldierCount;

            for (var i = 0; i < SoldierCount; i++)
            {
                var x = i * spacing + spacing / 2;
                var bob = S((i + frame) % 2, s);

                c.FillRect(x - s, 0, s, S(3, s) + bob, outline);
                c.FillRect(x + s, 0, s, S(4, s) - bob, outline);
                c.FillRect(x - S(2, s), S(3, s), S(5, s), S(3, s), secondary);
                c.FillRect(x - S(2, s), S(6, s), S(5, s), S(3, s), primary);
                c.FillRect(x - s, S(9, s), S(3, s), S(2, s), skin);
                c.DrawLine(x + dir * S(2, s), S(4, s), x + dir * S(4, s), S(14, s) + bob, wood, s);
            }
        }

        private static void DrawBannerPlaceholder(
            PixelCanvas c,
            bool isKhmer,
            int frame,
            Color32 primary,
            Color32 secondary,
            Color32 outline,
            Color32 wood)
        {
            var s = Math.Max(1, c.Width / 16);
            var poleX = S(isKhmer ? 11 : 4, s);
            var dir = isKhmer ? -1 : 1;
            var wave = frame % 2;

            c.FillRect(poleX, 0, S(2, s), S(30, s), wood);
            c.FillRect(poleX, S(30, s), S(2, s), S(2, s), primary);

            for (var i = 1; i <= 9; i++)
            {
                var px = poleX + dir * S(i, s);
                var ripple = ((i + frame) % 3) == 0 ? 1 : 0;
                var topY = S(28 - (isKhmer ? i / 2 : 0) + ripple - wave, s);
                var height = S(isKhmer ? Math.Max(3, 12 - i) : (i > 6 ? 4 : 10), s);

                c.FillRect(px, topY - height, s, height, i % 2 == 0 ? primary : secondary);
                c.FillRect(px, topY, s, s, outline);
            }
        }

        private static void RenderFx(PixelCanvas c, string key, int frame, PaletteLookup p)
        {
            switch (key)
            {
                case "Fire_Wall":
                    DrawFireWall(c, frame, p);
                    break;
                case "Arrow":
                {
                    var sw = Math.Max(1, c.Width / 3);
                    c.FillRect(0, 0, sw, c.Height, p.Hex("5a4a45"));
                    c.FillRect(sw, 0, sw, c.Height, p.Hex("b09a7a"));
                    c.FillRect(sw * 2, 0, c.Width - sw * 2, c.Height, p.Hex("e6e0d0"));
                    break;
                }
                case "Ember":
                    c.Clear(p.Hex("fff4b8"));
                    break;
                case "SmokePuff":
                {
                    var s = Math.Max(1, c.Width / 8);
                    c.FillCircle(S(4, s), S(4, s), S(3, s), p.Hex("44393f"));
                    c.FillCircle(S(4, s), S(4, s), S(2, s), p.Hex("6c5b5c"));
                    c.FillCircle(S(3, s), S(5, s), s, p.Hex("9a8580"));
                    break;
                }
                default:
                    throw new InvalidOperationException($"Unknown Angkor War FX placeholder '{key}'.");
            }
        }

        private static void DrawFireWall(PixelCanvas c, int frame, PaletteLookup p)
        {
            var s = Math.Max(1, c.Width / 24);
            var red = p.Hex("b8321f");
            var orange = p.Hex("f0662a");
            var amber = p.Hex("ffb347");
            var core = p.Hex("fff4b8");

            var cx = c.Width / 2;
            var sway = Mathf.RoundToInt(Mathf.Sin(frame * Mathf.PI / 3f) * 2f * s);
            var tipHeight = S(26 + (frame % 3) * 2, s);

            c.FillTrapezoid(cx, 0, tipHeight, S(9, s), s, red);
            c.FillTrapezoid(cx + sway / 2, 0, tipHeight - S(4, s), S(7, s), s, orange);
            c.FillTrapezoid(cx + sway / 2, s, tipHeight - S(10, s), S(5, s), s, amber);
            c.FillTrapezoid(cx, S(2, s), tipHeight - S(16, s), S(3, s), s, core);
        }
    }
}
