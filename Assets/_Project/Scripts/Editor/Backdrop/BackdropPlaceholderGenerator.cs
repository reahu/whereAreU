using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace WhereAreU.Editor.Backdrop
{
    /// <summary>
    /// Generates missing Angkor War backdrop placeholder PNGs at their exact spec sizes
    /// using strictly colours from <c>ArtSource/AngkorWar/palette.hex</c> and binary alpha (0 or 255).
    /// Existing PNGs are never overwritten.
    /// </summary>
    public static class BackdropPlaceholderGenerator
    {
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

            public void DrawLine(int x0, int y0, int x1, int y1, Color32 color)
            {
                var dx = Math.Abs(x1 - x0);
                var sx = x0 < x1 ? 1 : -1;
                var dy = -Math.Abs(y1 - y0);
                var sy = y0 < y1 ? 1 : -1;
                var err = dx + dy;

                while (true)
                {
                    SetPixel(x0, y0, color);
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

        /// <summary>
        /// Generates every PNG listed in <see cref="AngkorWarLayout"/> that does not yet exist on disk.
        /// Returns the number of PNG files created.
        /// </summary>
        public static int GenerateMissing(string projectRoot)
        {
            var palette = new PaletteLookup(AngkorWarLayout.LoadPalette(projectRoot));
            var expectedPngs = AngkorWarLayout.GetAllExpectedPngs();
            var createdCount = 0;

            for (var i = 0; i < expectedPngs.Count; i++)
            {
                var item = expectedPngs[i];
                var fullPath = Path.Combine(projectRoot, item.AssetPath);
                if (File.Exists(fullPath))
                {
                    continue;
                }

                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var canvas = new PixelCanvas(item.Width, item.Height);
                RenderPlaceholder(canvas, item, palette);
                File.WriteAllBytes(fullPath, canvas.EncodeToPng());
                createdCount++;
            }

            return createdCount;
        }

        private static void RenderPlaceholder(
            PixelCanvas canvas,
            AngkorWarLayout.ExpectedPng item,
            PaletteLookup p)
        {
            if (string.Equals(item.Category, "Layer", StringComparison.Ordinal))
            {
                RenderLayer(canvas, item.Key, p);
                return;
            }

            if (string.Equals(item.Category, "Unit", StringComparison.Ordinal))
            {
                RenderUnit(canvas, item.Key, item.FrameIndex, p);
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
            // Horizontal dawn gradient bands from bottom (horizon) to top (zenith).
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

            var bandStarts = new[] { 0, 76, 130, 178, 224, 272, 316, c.Height };
            for (var i = 0; i < bands.Length; i++)
            {
                c.FillRect(0, bandStarts[i], c.Width, bandStarts[i + 1] - bandStarts[i], bands[i]);
            }

            // Low dawn sun behind the central tower (right third).
            var sunX = (int)(c.Width * 0.68f);
            var sunY = (int)(c.Height * 0.36f);
            c.FillCircle(sunX, sunY, 34, p.Hex("f8dc96"));
            c.FillCircle(sunX, sunY, 22, p.Hex("fff4b8"));

            // Subtle horizontal haze bands near the horizon.
            c.FillRect(0, 66, c.Width, 6, p.Hex("eda54f"));
            c.FillRect(0, 114, c.Width, 4, p.Hex("9a8580"));
            c.FillRect(0, 152, c.Width, 3, p.Hex("6c5b5c"));
        }

        private static void DrawFarSmoke(PixelCanvas c, PaletteLookup p)
        {
            var smokeDark = p.Hex("262029");
            var smokeMid = p.Hex("44393f");
            var smokeLight = p.Hex("6c5b5c");
            var haze = p.Hex("9a8580");

            for (var x = 0; x < c.Width; x++)
            {
                var phase = (x / (float)c.Width) * Mathf.PI * 2f;
                var crest1 = 78 + Mathf.RoundToInt(26f * Mathf.Sin(phase * 3f) + 14f * Mathf.Cos(phase * 7f + 0.8f));
                var crest2 = 46 + Mathf.RoundToInt(18f * Mathf.Sin(phase * 5f + 1.4f) + 10f * Mathf.Sin(phase * 11f));
                var baseLine = 14 + Mathf.RoundToInt(8f * Mathf.Cos(phase * 4f));

                for (var y = baseLine; y < crest1; y++)
                {
                    if (y > crest1 - 8)
                    {
                        c.SetPixel(x, y, haze);
                    }
                    else if (y > crest2 + 12)
                    {
                        c.SetPixel(x, y, smokeLight);
                    }
                    else if (y > crest2 - 6)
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
            var stoneDeep = p.Hex("2e2629");
            var stoneDark = p.Hex("5a4a45");
            var stoneMid = p.Hex("86715d");
            var stoneLight = p.Hex("b09a7a");
            var stoneRim = p.Hex("d8c49c");
            var laterite = p.Hex("7a3f2d");
            var canopyDark = p.Hex("17211b");
            var canopyMid = p.Hex("2b3f2e");

            // Distant jungle canopy framing left and right edges.
            for (var x = 0; x < 160; x++)
            {
                var h = 54 + Mathf.RoundToInt(18f * Mathf.Sin(x * 0.09f) + 8f * Mathf.Cos(x * 0.21f));
                c.FillRect(x, 0, 1, h, canopyDark);
                c.FillRect(x, h - 8, 1, 8, canopyMid);
            }

            for (var x = c.Width - 150; x < c.Width; x++)
            {
                var h = 52 + Mathf.RoundToInt(16f * Mathf.Cos(x * 0.1f) + 8f * Mathf.Sin(x * 0.23f));
                c.FillRect(x, 0, 1, h, canopyDark);
                c.FillRect(x, h - 8, 1, 8, canopyMid);
            }

            // Outer laterite enclosure wall and long western gallery.
            c.FillRect(96, 0, 832, 34, laterite);
            c.FillRect(96, 30, 832, 4, stoneDark);
            c.FillRect(140, 34, 744, 24, stoneDark);
            c.FillRect(140, 54, 744, 4, stoneMid);

            // Western entrance gopura (small stepped gate on the left-front of the outer gallery).
            DrawLotusTower(c, 250, 34, 62, 24, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);

            // Three stepped gallery terraces rising toward the central quincunx.
            c.FillRect(220, 58, 584, 24, stoneDark);
            c.FillRect(220, 78, 584, 4, stoneLight);

            c.FillRect(290, 82, 444, 24, stoneMid);
            c.FillRect(290, 102, 444, 4, stoneLight);

            c.FillRect(356, 106, 312, 24, stoneMid);
            c.FillRect(356, 126, 312, 4, stoneRim);

            // Five lotus-bud towers in quincunx (slight western angle so all five read cleanly).
            // Back pair (smaller, slightly behind)
            DrawLotusTower(c, 452, 130, 108, 22, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);
            DrawLotusTower(c, 578, 130, 108, 22, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);

            // Outer front pair
            DrawLotusTower(c, 384, 130, 122, 26, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);
            DrawLotusTower(c, 644, 130, 122, 26, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);

            // Central lotus-bud tower (clearly tallest)
            DrawLotusTower(c, 514, 130, 152, 34, stoneDeep, stoneDark, stoneMid, stoneLight, stoneRim);

            // Dark arcade openings along galleries.
            for (var x = 160; x < 860; x += 18)
            {
                c.FillRect(x, 38, 6, 12, stoneDeep);
            }

            for (var x = 240; x < 780; x += 22)
            {
                c.FillRect(x, 62, 8, 12, stoneDeep);
            }
        }

        private static void DrawLotusTower(
            PixelCanvas c,
            int centerX,
            int baseY,
            int totalHeight,
            int baseHalfWidth,
            Color32 deep,
            Color32 dark,
            Color32 mid,
            Color32 light,
            Color32 rim)
        {
            const int TierCount = 7;
            var tierHeight = Math.Max(4, totalHeight / TierCount);
            var y = baseY;

            for (var tier = 0; tier < TierCount; tier++)
            {
                var t0 = tier / (float)TierCount;
                var t1 = (tier + 1) / (float)TierCount;
                // Curved lotus-bud tapering (corncob profile).
                var hwBottom = Math.Max(2, Mathf.RoundToInt(baseHalfWidth * Mathf.Pow(1f - t0 * 0.88f, 0.72f)));
                var hwTop = Math.Max(1, Mathf.RoundToInt(baseHalfWidth * Mathf.Pow(1f - t1 * 0.92f, 0.75f)));
                var h = tier == TierCount - 1 ? Math.Max(6, baseY + totalHeight - y) : tierHeight;

                c.FillTrapezoid(centerX, y, y + h, hwBottom, hwTop, tier % 2 == 0 ? mid : dark);
                // Sunlit rim on top edge of each stacked tier.
                c.FillRect(centerX - hwTop, y + h - 1, hwTop * 2 + 1, 1, tier >= TierCount - 2 ? rim : light);
                // Shadow recess notch under each tier.
                c.FillRect(centerX - hwBottom + 1, y, Math.Max(1, hwBottom * 2 - 1), 1, deep);

                y += h;
            }

            // Narrow lotus-bud finial tip.
            c.FillRect(centerX - 1, y, 3, 4, light);
            c.SetPixel(centerX, y + 4, rim);
        }

        private static void DrawMoat(PixelCanvas c, PaletteLookup p)
        {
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
            c.FillRect(0, 0, c.Width, 42, waterDark);
            for (var x = 0; x < c.Width; x += 32)
            {
                c.FillRect(x + 4, 28, 18, 2, waterLight);
                c.FillRect(x + 12, 16, 14, 1, waterLight);
                c.FillRect(x + 8, 34, 10, 1, dawnReflect);
            }

            // Stone embankment and causeway deck.
            c.FillRect(0, 42, c.Width, 12, stoneDark);
            c.FillRect(0, 50, c.Width, 4, stoneMid);
            c.FillRect(0, 54, c.Width, 2, stoneLight);

            // Repeating causeway balustrade posts (seamless across 640 px).
            for (var x = 16; x < c.Width; x += 64)
            {
                c.FillRect(x, 56, 6, 8, stoneMid);
                c.FillRect(x - 1, 64, 8, 2, stoneLight);
            }

            // Stick sugar palms (tall bare trunk + round crown of fan leaves) spaced seamlessly.
            var palmXs = new[] { 72, 232, 392, 552 };
            var palmHeights = new[] { 58, 66, 54, 62 };
            for (var i = 0; i < palmXs.Length; i++)
            {
                var px = palmXs[i];
                var baseY = 54;
                var topY = baseY + palmHeights[i];

                c.FillRect(px - 1, baseY, 3, palmHeights[i], trunkDark);
                c.FillRect(px, baseY, 1, palmHeights[i], stoneDark);

                // Round fan-leaf crown.
                c.FillCircle(px, topY, 11, leafDark);
                c.FillCircle(px, topY + 2, 8, leafMid);
                c.FillCircle(px + 2, topY + 3, 4, leafLight);
            }
        }

        private static void DrawGroundHaze(PixelCanvas c, PaletteLookup p)
        {
            var dark = p.Hex("262029");
            var mid = p.Hex("44393f");
            var light = p.Hex("6c5b5c");
            var pale = p.Hex("9a8580");

            for (var x = 0; x < c.Width; x++)
            {
                var phase = (x / (float)c.Width) * Mathf.PI * 2f;
                var top = 56 + Mathf.RoundToInt(18f * Mathf.Sin(phase * 3f) + 10f * Mathf.Cos(phase * 7f + 0.5f));
                var midY = 34 + Mathf.RoundToInt(10f * Mathf.Sin(phase * 4f + 1.2f));
                var darkY = 18 + Mathf.RoundToInt(6f * Mathf.Cos(phase * 2f));

                c.FillRect(x, 0, 1, darkY, dark);
                c.FillRect(x, darkY, 1, Math.Max(0, midY - darkY), mid);
                c.FillRect(x, midY, 1, Math.Max(0, top - midY - 4), light);
                c.FillRect(x, Math.Max(0, top - 4), 1, 4, pale);
            }
        }

        private static void DrawNearSmoke(PixelCanvas c, PaletteLookup p)
        {
            var dark = p.Hex("262029");
            var mid = p.Hex("44393f");
            var light = p.Hex("6c5b5c");

            // Thin, mostly transparent drifting wisps (seamless in X).
            for (var x = 0; x < c.Width; x++)
            {
                var phase = (x / (float)c.Width) * Mathf.PI * 2f;
                var wisp1Y = 48 + Mathf.RoundToInt(22f * Mathf.Sin(phase * 2f) + 8f * Mathf.Cos(phase * 5f));
                var wisp2Y = 112 + Mathf.RoundToInt(24f * Mathf.Cos(phase * 3f + 0.9f));

                var thickness1 = 10 + Mathf.RoundToInt(6f * Mathf.Sin(phase * 3f + 0.4f));
                var thickness2 = 8 + Mathf.RoundToInt(5f * Mathf.Cos(phase * 4f + 1.1f));

                if (thickness1 > 6)
                {
                    c.FillRect(x, wisp1Y, 1, thickness1, mid);
                    c.FillRect(x, wisp1Y + thickness1 - 2, 1, 2, light);
                }

                if (thickness2 > 6)
                {
                    c.FillRect(x, wisp2Y, 1, thickness2, dark);
                    c.FillRect(x, wisp2Y + thickness2 - 2, 1, 2, mid);
                }
            }
        }

        private static void RenderUnit(PixelCanvas c, string key, int frame, PaletteLookup p)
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
            var cx = c.Width / 2;
            var thrust = (frame % 2) * dir * 2;
            var step = frame % 2;

            // Legs
            c.FillRect(cx - 3, 0, 2, 6 + step, outline);
            c.FillRect(cx + 1, 0, 2, 7 - step, outline);

            // Sampot / tunic two-colour block
            c.FillRect(cx - 4, 6, 8, 5, secondary);
            c.FillRect(cx - 4, 11, 8, 6, primary);

            // Head + distinct side headgear silhouette
            c.FillRect(cx - 2, 17, 5, 4, skin);
            if (dir < 0)
            {
                // Khmer peaked headband/crown silhouette
                c.FillRect(cx - 3, 21, 7, 2, primary);
                c.SetPixel(cx, 23, primary);
            }
            else
            {
                // Siamese brimmed/rounded war cap silhouette
                c.FillRect(cx - 3, 21, 7, 1, secondary);
                c.FillRect(cx - 2, 22, 5, 2, primary);
            }

            if (isArcher)
            {
                // Bow arc + arrow
                var bowX = cx + dir * 5;
                c.DrawLine(bowX, 10, bowX + dir * 2, 14, wood);
                c.DrawLine(bowX + dir * 2, 14, bowX, 18, wood);
                c.DrawLine(cx, 14, bowX + dir * (3 + (frame % 2)), 14, secondary);
            }
            else
            {
                // Shield + diagonal spear line
                c.FillRect(cx + dir * 4 - 1, 9, 3, 7, secondary);
                c.DrawLine(cx - dir * 5 + thrust, 9, cx + dir * 10 + thrust, 18, wood);
                c.SetPixel(cx + dir * 10 + thrust, 18, secondary);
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
            var cx = c.Width / 2;
            var stride = (frame % 3) - 1;

            // Four elephant legs
            c.FillRect(cx - 14 + stride, 0, 5, 13, bodyDark);
            c.FillRect(cx - 6 - stride, 0, 5, 13, bodyMid);
            c.FillRect(cx + 4 + stride, 0, 5, 13, bodyDark);
            c.FillRect(cx + 11 - stride, 0, 5, 13, bodyMid);

            // Body + head + trunk + tusks
            c.FillRect(cx - 16, 12, 32, 16, bodyMid);
            c.FillRect(cx - 15, 26, 30, 2, bodyDark);
            var headX = dir > 0 ? cx + 12 : cx - 22;
            c.FillRect(headX, 14, 10, 12, bodyMid);
            var trunkX = dir > 0 ? headX + 8 : headX - 2;
            c.FillRect(trunkX, 6, 4, 12, bodyDark);
            c.DrawLine(trunkX + dir, 14, trunkX + dir * 6, 17, ivory);

            // Side caparison cloth
            c.FillRect(cx - 10, 14, 20, 10, secondary);
            c.FillRect(cx - 8, 16, 16, 4, primary);

            // Howdah or ballista mount on back
            if (isBallista)
            {
                c.FillRect(cx - 9, 28, 18, 9, wood);
                c.FillRect(cx - 7, 30, 14, 5, primary);
                // Double crossbow arms
                c.DrawLine(cx - 14, 34, cx + 14, 34, wood);
                c.DrawLine(cx - 10, 38, cx + 10, 38, secondary);
                c.DrawLine(cx, 32, cx + dir * 18, 35, ivory);
            }
            else
            {
                c.FillRect(cx - 8, 28, 16, 9, primary);
                c.FillRect(cx - 6, 30, 12, 5, secondary);
                // Commander + mahout
                c.FillRect(cx - 2, 37, 4, 5, skin);
                c.FillRect(cx + dir * 11 - 1, 26, 3, 5, skin);
                // Tiered parasol
                c.FillRect(cx, 37, 1, 16, wood);
                c.FillRect(cx - 7, 46, 15, 3, primary);
                c.FillRect(cx - 5, 50, 11, 2, secondary);
                c.FillRect(cx - 3, 53, 7, 2, primary);
                // Rear banner pole
                var bannerX = cx - dir * 12;
                c.FillRect(bannerX, 28, 1, 24, wood);
                c.FillRect(bannerX - dir * 5, 44, 6, 6, secondary);
                c.FillRect(bannerX - dir * 4, 46, 4, 2, primary);
            }

            // Ground shadow outline accent
            c.FillRect(cx - 14, 0, 28, 1, outline);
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
            var cx = c.Width / 2;
            var stride = frame % 2;

            c.FillRect(cx - 7 + stride, 0, 3, 6, outline);
            c.FillRect(cx + 4 - stride, 0, 3, 6, outline);
            c.FillRect(cx - 8, 6, 16, 8, body);
            c.FillRect(cx - 5, 8, 10, 4, secondary);
            c.FillRect(cx + dir * 8, 4, 2, 7, body);
            c.DrawLine(cx + dir * 9, 8, cx + dir * 12, 10, ivory);

            // Tiny parasol silhouette
            c.FillRect(cx - 4, 14, 8, 4, primary);
            c.FillRect(cx, 18, 1, 6, outline);
            c.FillRect(cx - 4, 22, 9, 2, primary);
            c.FillRect(cx - 2, 24, 5, 2, secondary);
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
            // 7 small soldiers (8-12 px tall) across 96 px width.
            const int SoldierCount = 7;
            var spacing = c.Width / SoldierCount;

            for (var i = 0; i < SoldierCount; i++)
            {
                var x = i * spacing + spacing / 2;
                var bob = (i + frame) % 2;

                c.FillRect(x - 1, 0, 1, 3 + bob, outline);
                c.FillRect(x + 1, 0, 1, 4 - bob, outline);
                c.FillRect(x - 2, 3, 5, 3, secondary);
                c.FillRect(x - 2, 6, 5, 3, primary);
                c.FillRect(x - 1, 9, 3, 2, skin);
                // Spear line
                c.DrawLine(x + dir * 2, 4, x + dir * 4, 14 + bob, wood);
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
            var poleX = isKhmer ? 11 : 4;
            var dir = isKhmer ? -1 : 1;
            var wave = frame % 2;

            c.FillRect(poleX, 0, 2, 30, wood);
            c.FillRect(poleX, 30, 2, 2, primary);

            for (var i = 1; i <= 9; i++)
            {
                var px = poleX + dir * i;
                var ripple = ((i + frame) % 3) == 0 ? 1 : 0;
                var topY = 28 - (isKhmer ? i / 2 : 0) + ripple - wave;
                var height = isKhmer ? Math.Max(3, 12 - i) : (i > 6 ? 4 : 10);

                c.FillRect(px, topY - height, 1, height, i % 2 == 0 ? primary : secondary);
                c.SetPixel(px, topY, outline);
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
                    c.SetPixel(0, 0, p.Hex("5a4a45"));
                    c.SetPixel(1, 0, p.Hex("b09a7a"));
                    c.SetPixel(2, 0, p.Hex("e6e0d0"));
                    break;
                case "Ember":
                    c.SetPixel(0, 0, p.Hex("fff4b8"));
                    break;
                case "SmokePuff":
                    c.FillCircle(4, 4, 3, p.Hex("44393f"));
                    c.FillCircle(4, 4, 2, p.Hex("6c5b5c"));
                    c.FillCircle(3, 5, 1, p.Hex("9a8580"));
                    break;
                default:
                    throw new InvalidOperationException($"Unknown Angkor War FX placeholder '{key}'.");
            }
        }

        private static void DrawFireWall(PixelCanvas c, int frame, PaletteLookup p)
        {
            var red = p.Hex("b8321f");
            var orange = p.Hex("f0662a");
            var amber = p.Hex("ffb347");
            var core = p.Hex("fff4b8");

            var cx = c.Width / 2;
            var sway = Mathf.RoundToInt(Mathf.Sin(frame * Mathf.PI / 3f) * 2f);
            var tipHeight = 26 + (frame % 3) * 2;

            c.FillTrapezoid(cx, 0, tipHeight, 9, 1, red);
            c.FillTrapezoid(cx + sway / 2, 0, tipHeight - 4, 7, 1, orange);
            c.FillTrapezoid(cx + sway / 2, 1, tipHeight - 10, 5, 1, amber);
            c.FillTrapezoid(cx, 2, tipHeight - 16, 3, 1, core);
        }
    }
}
