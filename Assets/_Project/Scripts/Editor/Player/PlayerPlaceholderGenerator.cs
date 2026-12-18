using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using WhereAreU.Editor.Backdrop;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Editor.Player
{
    /// <summary>
    /// Generates missing Khmer protagonist placeholder sprite PNGs at their exact spec sizes
    /// using strictly colours from <c>ArtSource/Player/palette.hex</c> and binary alpha (0 or 255).
    /// <see cref="GenerateMissing"/> never overwrites existing PNGs.
    /// </summary>
    public static class PlayerPlaceholderGenerator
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
                        $"Player placeholder generator requested colour #{rrggbb}, which is not in {PlayerArtLayout.PaletteRelativePath}.");
                }

                return color;
            }
        }

        private readonly struct HeroColors
        {
            public Color32 Ink { get; }
            public Color32 Hair { get; }
            public Color32 SkinLight { get; }
            public Color32 SkinMid { get; }
            public Color32 SkinDark { get; }
            public Color32 TunicLight { get; }
            public Color32 TunicMid { get; }
            public Color32 TunicShadow { get; }
            public Color32 KramaBright { get; }
            public Color32 KramaMid { get; }
            public Color32 KramaDark { get; }
            public Color32 GoldBright { get; }
            public Color32 GoldMid { get; }
            public Color32 SampotDark { get; }
            public Color32 SampotMid { get; }
            public Color32 Leather { get; }
            public Color32 Blade { get; }

            public HeroColors(PaletteLookup pal)
            {
                Ink = pal.Hex("09070c");
                Hair = pal.Hex("2e2629");
                SkinLight = pal.Hex("b57c52");
                SkinMid = pal.Hex("8c5a3c");
                SkinDark = pal.Hex("6e4228");
                TunicLight = pal.Hex("fff9ec");
                TunicMid = pal.Hex("f2e8d5");
                TunicShadow = pal.Hex("d8c49c");
                KramaBright = pal.Hex("d91e2a");
                KramaMid = pal.Hex("a81420");
                KramaDark = pal.Hex("8a1f1f");
                GoldBright = pal.Hex("ffd84d");
                GoldMid = pal.Hex("c8942e");
                SampotDark = pal.Hex("1f2a3a");
                SampotMid = pal.Hex("2e3f86");
                Leather = pal.Hex("5a4a45");
                Blade = pal.Hex("e6e0d0");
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

            public void DrawThickLine(int x0, int y0, int x1, int y1, int thickness, Color32 color)
            {
                var dx = Math.Abs(x1 - x0);
                var sx = x0 < x1 ? 1 : -1;
                var dy = -Math.Abs(y1 - y0);
                var sy = y0 < y1 ? 1 : -1;
                var err = dx + dy;
                var half = thickness / 2;

                while (true)
                {
                    FillRect(x0 - half, y0 - half, thickness, thickness, color);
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

            public void ApplyOutline(Color32 outlineColor)
            {
                var snapshot = new byte[_pixels.Length];
                for (var i = 0; i < _pixels.Length; i++)
                {
                    snapshot[i] = _pixels[i].a;
                }

                for (var y = 0; y < Height; y++)
                {
                    var row = y * Width;
                    for (var x = 0; x < Width; x++)
                    {
                        var idx = row + x;
                        if (snapshot[idx] != 0)
                        {
                            continue;
                        }

                        var touchesOpaque =
                            (x > 0 && snapshot[idx - 1] == 255) ||
                            (x + 1 < Width && snapshot[idx + 1] == 255) ||
                            (y > 0 && snapshot[idx - Width] == 255) ||
                            (y + 1 < Height && snapshot[idx + Width] == 255);

                        if (touchesOpaque)
                        {
                            _pixels[idx] = outlineColor;
                        }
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

        private struct PoseSpec
        {
            public int BodyX;
            public int BodyY;
            public int LeanX;
            public int BackFootX;
            public int BackFootY;
            public int BackKneeX;
            public int BackKneeY;
            public int FrontFootX;
            public int FrontFootY;
            public int FrontKneeX;
            public int FrontKneeY;
            public int BackHandX;
            public int BackHandY;
            public int FrontHandX;
            public int FrontHandY;
            public int ScarfEndX;
            public int ScarfEndY;
            public int ScarfMidY;
            public int ScarfTipDrop;
        }

        /// <summary>
        /// Generates every player sprite PNG listed in <see cref="PlayerArtLayout"/> that does not yet exist on disk.
        /// Never overwrites existing PNGs. Returns the number of PNG files created.
        /// </summary>
        public static int GenerateMissing(string projectRoot)
        {
            var palette = PlayerArtLayout.LoadPalette(projectRoot);
            var colors = new HeroColors(new PaletteLookup(palette));
            var sequences = PlayerArtLayout.Sequences;
            var created = 0;

            for (var s = 0; s < sequences.Count; s++)
            {
                var seq = sequences[s];
                for (var f = 0; f < seq.FrameCount; f++)
                {
                    var fullPath = Path.Combine(projectRoot, seq.GetFrameAssetPath(f));
                    if (File.Exists(fullPath))
                    {
                        continue;
                    }

                    var dir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    var canvas = new PixelCanvas(seq.Width, seq.Height);
                    DrawPose(canvas, colors, BuildPose(seq.Clip, f));
                    canvas.ApplyOutline(colors.Ink);
                    File.WriteAllBytes(fullPath, canvas.EncodeToPng());
                    created++;
                }
            }

            return created;
        }

        /// <summary>
        /// Generates missing training dummy sprites (<c>Idle</c>, <c>Hit</c>, <c>Burst</c>) at 32x48 px.
        /// Never overwrites existing PNGs.
        /// </summary>
        public static int GenerateMissingDummySprites(string projectRoot)
        {
            var palette = PlayerArtLayout.LoadPalette(projectRoot);
            var pal = new PaletteLookup(palette);
            var created = 0;

            created += WriteIfMissing(projectRoot, PlayerArtLayout.DummyIdleSpriteAssetPath, () => BuildDummyPng(pal, mode: 0));
            created += WriteIfMissing(projectRoot, PlayerArtLayout.DummyHitSpriteAssetPath, () => BuildDummyPng(pal, mode: 1));
            created += WriteIfMissing(projectRoot, PlayerArtLayout.DummyBurstSpriteAssetPath, () => BuildDummyPng(pal, mode: 2));

            return created;
        }

        private static int WriteIfMissing(string projectRoot, string assetPath, Func<byte[]> buildPng)
        {
            var fullPath = Path.Combine(projectRoot, assetPath);
            if (File.Exists(fullPath))
            {
                return 0;
            }

            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullPath, buildPng());
            return 1;
        }

        private static byte[] BuildDummyPng(PaletteLookup pal, int mode)
        {
            var canvas = new PixelCanvas(PlayerArtLayout.DummyWidth, PlayerArtLayout.DummyHeight);
            var ink = pal.Hex("09070c");
            var bambooDark = pal.Hex("5a4a45");
            var bambooMid = pal.Hex("86715d");
            var bambooLight = pal.Hex("b09a7a");
            var strawDark = pal.Hex("c8942e");
            var strawMid = pal.Hex("eda54f");
            var strawLight = pal.Hex("f8dc96");
            var rope = pal.Hex("6e4228");
            var redMark = pal.Hex("a81420");

            const int cx = 16;
            var tilt = mode == 1 ? 2 : 0;

            // Grounded wooden base stake
            canvas.FillRect(cx - 5, 1, 10, 3, bambooDark);
            canvas.FillRect(cx - 3, 2, 6, 2, bambooMid);

            // Central bamboo post (rises from base y=3 to top y=45)
            for (var y = 3; y <= 44; y++)
            {
                var t = (y - 3) / 41f;
                var xOff = Mathf.RoundToInt(tilt * t);
                canvas.FillRect(cx - 2 + xOff, y, 4, 1, bambooDark);
                canvas.FillRect(cx - 1 + xOff, y, 2, 1, bambooMid);
                if (y % 9 == 0)
                {
                    canvas.FillRect(cx - 2 + xOff, y, 4, 1, bambooLight);
                }
            }

            // Crossbar arms at shoulder height (y=32..34)
            var armTilt = Mathf.RoundToInt(tilt * 0.75f);
            canvas.FillRect(cx - 11 + armTilt, 32, 22, 3, bambooDark);
            canvas.FillRect(cx - 10 + armTilt, 33, 20, 1, bambooMid);

            if (mode != 2)
            {
                // Wrapped straw torso cylinder (y=14..38)
                for (var y = 14; y <= 38; y++)
                {
                    var t = (y - 3) / 41f;
                    var xOff = Mathf.RoundToInt(tilt * t);
                    var halfW = y < 17 || y > 35 ? 5 : 6;
                    canvas.FillRect(cx - halfW + xOff, y, halfW * 2, 1, strawDark);
                    canvas.FillRect(cx - halfW + 1 + xOff, y, halfW * 2 - 2, 1, strawMid);
                    canvas.FillRect(cx - 1 + xOff, y, 4, 1, strawLight);
                }

                // Straw head bundle (y=39..45)
                var headOff = tilt;
                canvas.FillRect(cx - 4 + headOff, 39, 8, 6, strawDark);
                canvas.FillRect(cx - 3 + headOff, 40, 6, 4, strawMid);
                canvas.FillRect(cx - 1 + headOff, 41, 3, 2, strawLight);

                // Horizontal rope bindings + painted red target band
                var ropeOffMid = Mathf.RoundToInt(tilt * 0.55f);
                canvas.FillRect(cx - 6 + ropeOffMid, 18, 12, 2, rope);
                canvas.FillRect(cx - 6 + ropeOffMid, 26, 12, 3, redMark);
                canvas.FillRect(cx - 6 + armTilt, 34, 12, 2, rope);
                canvas.FillRect(cx - 4 + headOff, 39, 8, 1, rope);
            }
            else
            {
                // Burst state: ragged core + flying straw tufts outward
                canvas.FillRect(cx - 4, 16, 8, 18, strawDark);
                canvas.FillRect(cx - 3, 18, 6, 14, strawMid);
                canvas.FillRect(cx - 4, 24, 8, 2, rope);

                // Bursting straw shards radiating out
                canvas.DrawThickLine(cx - 5, 28, 3, 35, 2, strawLight);
                canvas.DrawThickLine(cx + 5, 29, 28, 36, 2, strawLight);
                canvas.DrawThickLine(cx - 6, 22, 2, 20, 2, strawMid);
                canvas.DrawThickLine(cx + 6, 23, 29, 21, 2, strawMid);
                canvas.DrawThickLine(cx - 3, 36, 6, 44, 2, strawLight);
                canvas.DrawThickLine(cx + 3, 36, 26, 44, 2, strawLight);
                canvas.DrawThickLine(cx - 5, 16, 4, 11, 2, strawDark);
                canvas.DrawThickLine(cx + 5, 16, 27, 11, 2, strawDark);
                canvas.FillRect(cx - 2, 26, 4, 3, redMark);
            }

            canvas.ApplyOutline(ink);
            return canvas.EncodeToPng();
        }

        private static PoseSpec BuildPose(PlayerClip clip, int frame)
        {
            const int cx = 32;

            switch (clip)
            {
                case PlayerClip.Idle:
                {
                    var bob = frame == 1 || frame == 2 ? 1 : 0;
                    var swayY = frame switch { 0 => 0, 1 => 2, 2 => 1, _ => -1 };
                    var swayX = frame switch { 0 => 0, 1 => -1, 2 => -2, _ => -1 };
                    return new PoseSpec
                    {
                        BodyX = cx,
                        BodyY = 23 + bob,
                        LeanX = 0,
                        BackFootX = cx - 4,
                        BackFootY = 1,
                        BackKneeX = cx - 3,
                        BackKneeY = 12,
                        FrontFootX = cx + 4,
                        FrontFootY = 1,
                        FrontKneeX = cx + 4,
                        FrontKneeY = 12,
                        BackHandX = cx - 6,
                        BackHandY = 24 + bob,
                        FrontHandX = cx + 7,
                        FrontHandY = 25 + bob,
                        ScarfEndX = cx - 15 + swayX,
                        ScarfEndY = 30 + bob + swayY,
                        ScarfMidY = 35 + bob + (swayY / 2),
                        ScarfTipDrop = 4,
                    };
                }

                case PlayerClip.Run:
                    return frame switch
                    {
                        // 0: Contact (front leg forward, back leg extended back)
                        0 => new PoseSpec
                        {
                            BodyX = cx,
                            BodyY = 22,
                            LeanX = 3,
                            BackFootX = cx - 9,
                            BackFootY = 1,
                            BackKneeX = cx - 4,
                            BackKneeY = 12,
                            FrontFootX = cx + 9,
                            FrontFootY = 1,
                            FrontKneeX = cx + 6,
                            FrontKneeY = 12,
                            BackHandX = cx - 8,
                            BackHandY = 25,
                            FrontHandX = cx + 10,
                            FrontHandY = 29,
                            ScarfEndX = cx - 19,
                            ScarfEndY = 36,
                            ScarfMidY = 38,
                            ScarfTipDrop = 2,
                        },
                        // 1: Down (body dips, weight over front foot)
                        1 => new PoseSpec
                        {
                            BodyX = cx,
                            BodyY = 20,
                            LeanX = 4,
                            BackFootX = cx - 7,
                            BackFootY = 4,
                            BackKneeX = cx - 2,
                            BackKneeY = 11,
                            FrontFootX = cx + 4,
                            FrontFootY = 1,
                            FrontKneeX = cx + 6,
                            FrontKneeY = 11,
                            BackHandX = cx - 6,
                            BackHandY = 23,
                            FrontHandX = cx + 9,
                            FrontHandY = 26,
                            ScarfEndX = cx - 20,
                            ScarfEndY = 35,
                            ScarfMidY = 36,
                            ScarfTipDrop = 1,
                        },
                        // 2: Passing (legs cross under torso)
                        2 => new PoseSpec
                        {
                            BodyX = cx,
                            BodyY = 22,
                            LeanX = 3,
                            BackFootX = cx - 2,
                            BackFootY = 1,
                            BackKneeX = cx + 1,
                            BackKneeY = 12,
                            FrontFootX = cx + 2,
                            FrontFootY = 6,
                            FrontKneeX = cx + 7,
                            FrontKneeY = 14,
                            BackHandX = cx + 5,
                            BackHandY = 24,
                            FrontHandX = cx - 5,
                            FrontHandY = 25,
                            ScarfEndX = cx - 21,
                            ScarfEndY = 38,
                            ScarfMidY = 38,
                            ScarfTipDrop = 0,
                        },
                        // 3: High-point / push-off
                        3 => new PoseSpec
                        {
                            BodyX = cx,
                            BodyY = 24,
                            LeanX = 3,
                            BackFootX = cx - 8,
                            BackFootY = 1,
                            BackKneeX = cx - 3,
                            BackKneeY = 13,
                            FrontFootX = cx + 8,
                            FrontFootY = 5,
                            FrontKneeX = cx + 9,
                            FrontKneeY = 15,
                            BackHandX = cx + 9,
                            BackHandY = 30,
                            FrontHandX = cx - 8,
                            FrontHandY = 26,
                            ScarfEndX = cx - 19,
                            ScarfEndY = 39,
                            ScarfMidY = 40,
                            ScarfTipDrop = 1,
                        },
                        // 4: Opposite contact
                        4 => new PoseSpec
                        {
                            BodyX = cx,
                            BodyY = 21,
                            LeanX = 4,
                            BackFootX = cx + 8,
                            BackFootY = 1,
                            BackKneeX = cx + 5,
                            BackKneeY = 12,
                            FrontFootX = cx - 8,
                            FrontFootY = 2,
                            FrontKneeX = cx - 3,
                            FrontKneeY = 11,
                            BackHandX = cx + 10,
                            BackHandY = 28,
                            FrontHandX = cx - 8,
                            FrontHandY = 24,
                            ScarfEndX = cx - 20,
                            ScarfEndY = 36,
                            ScarfMidY = 37,
                            ScarfTipDrop = 2,
                        },
                        // 5: Opposite passing
                        _ => new PoseSpec
                        {
                            BodyX = cx,
                            BodyY = 23,
                            LeanX = 3,
                            BackFootX = cx + 2,
                            BackFootY = 6,
                            BackKneeX = cx + 6,
                            BackKneeY = 14,
                            FrontFootX = cx - 1,
                            FrontFootY = 1,
                            FrontKneeX = cx + 2,
                            FrontKneeY = 12,
                            BackHandX = cx - 4,
                            BackHandY = 26,
                            FrontHandX = cx + 6,
                            FrontHandY = 25,
                            ScarfEndX = cx - 21,
                            ScarfEndY = 37,
                            ScarfMidY = 39,
                            ScarfTipDrop = 1,
                        },
                    };

                case PlayerClip.Jump:
                    return frame == 0
                        ? new PoseSpec
                        {
                            // Launch: tucked knee, arms driving up
                            BodyX = cx,
                            BodyY = 25,
                            LeanX = 2,
                            BackFootX = cx - 5,
                            BackFootY = 5,
                            BackKneeX = cx - 2,
                            BackKneeY = 15,
                            FrontFootX = cx + 5,
                            FrontFootY = 10,
                            FrontKneeX = cx + 9,
                            FrontKneeY = 19,
                            BackHandX = cx - 5,
                            BackHandY = 38,
                            FrontHandX = cx + 8,
                            FrontHandY = 43,
                            ScarfEndX = cx - 15,
                            ScarfEndY = 27,
                            ScarfMidY = 34,
                            ScarfTipDrop = 5,
                        }
                        : new PoseSpec
                        {
                            // Rising stretch
                            BodyX = cx,
                            BodyY = 28,
                            LeanX = 1,
                            BackFootX = cx - 4,
                            BackFootY = 6,
                            BackKneeX = cx - 2,
                            BackKneeY = 17,
                            FrontFootX = cx + 4,
                            FrontFootY = 12,
                            FrontKneeX = cx + 8,
                            FrontKneeY = 21,
                            BackHandX = cx - 6,
                            BackHandY = 40,
                            FrontHandX = cx + 7,
                            FrontHandY = 47,
                            ScarfEndX = cx - 14,
                            ScarfEndY = 25,
                            ScarfMidY = 35,
                            ScarfTipDrop = 6,
                        };

                case PlayerClip.Fall:
                default:
                    return frame == 0
                        ? new PoseSpec
                        {
                            // Descending: legs reaching down, arms wide, krama fluttering up
                            BodyX = cx,
                            BodyY = 24,
                            LeanX = 1,
                            BackFootX = cx - 6,
                            BackFootY = 3,
                            BackKneeX = cx - 4,
                            BackKneeY = 14,
                            FrontFootX = cx + 5,
                            FrontFootY = 2,
                            FrontKneeX = cx + 6,
                            FrontKneeY = 14,
                            BackHandX = cx - 11,
                            BackHandY = 39,
                            FrontHandX = cx + 11,
                            FrontHandY = 37,
                            ScarfEndX = cx - 16,
                            ScarfEndY = 48,
                            ScarfMidY = 45,
                            ScarfTipDrop = -2,
                        }
                        : new PoseSpec
                        {
                            // Landing prep: knees slightly bent, krama higher
                            BodyX = cx,
                            BodyY = 22,
                            LeanX = 2,
                            BackFootX = cx - 5,
                            BackFootY = 2,
                            BackKneeX = cx - 2,
                            BackKneeY = 13,
                            FrontFootX = cx + 6,
                            FrontFootY = 2,
                            FrontKneeX = cx + 8,
                            FrontKneeY = 13,
                            BackHandX = cx - 10,
                            BackHandY = 36,
                            FrontHandX = cx + 10,
                            FrontHandY = 35,
                            ScarfEndX = cx - 15,
                            ScarfEndY = 50,
                            ScarfMidY = 46,
                            ScarfTipDrop = -3,
                        };
            }
        }

        private static void DrawPose(PixelCanvas canvas, HeroColors c, PoseSpec p)
        {
            var hipX = p.BodyX;
            var hipY = p.BodyY;
            var shoulderX = p.BodyX + p.LeanX;
            var shoulderY = p.BodyY + 15;
            var neckX = shoulderX;
            var neckY = shoulderY + 2;
            var headX = neckX + 1;
            var headY = neckY + 6;

            // 1. Trailing crimson krama tail (behind torso)
            var scarfMidX = (shoulderX + p.ScarfEndX) / 2;
            canvas.DrawThickLine(shoulderX - 2, shoulderY - 1, scarfMidX, p.ScarfMidY, 4, c.KramaMid);
            canvas.DrawThickLine(scarfMidX, p.ScarfMidY, p.ScarfEndX, p.ScarfEndY, 3, c.KramaBright);
            canvas.DrawThickLine(p.ScarfEndX, p.ScarfEndY, p.ScarfEndX - 3, p.ScarfEndY - p.ScarfTipDrop, 2, c.KramaDark);

            // 2. Back arm
            var backElbowX = (shoulderX - 2 + p.BackHandX) / 2;
            var backElbowY = (shoulderY - 2 + p.BackHandY) / 2 - 1;
            canvas.DrawThickLine(shoulderX - 2, shoulderY - 2, backElbowX, backElbowY, 3, c.SkinDark);
            canvas.DrawThickLine(backElbowX, backElbowY, p.BackHandX, p.BackHandY, 3, c.SkinMid);

            // 3. Back leg (sampot thigh + bare lower leg + wrapped sandal/foot)
            canvas.DrawThickLine(hipX - 2, hipY, p.BackKneeX, p.BackKneeY, 4, c.SampotDark);
            canvas.DrawThickLine(p.BackKneeX, p.BackKneeY, p.BackFootX, p.BackFootY + 2, 3, c.SkinDark);
            canvas.FillRect(p.BackFootX - 2, p.BackFootY, 5, 3, c.Leather);

            // 4. Front leg
            canvas.DrawThickLine(hipX + 2, hipY, p.FrontKneeX, p.FrontKneeY, 4, c.SampotMid);
            canvas.DrawThickLine(p.FrontKneeX, p.FrontKneeY, p.FrontFootX, p.FrontFootY + 2, 3, c.SkinMid);
            canvas.FillRect(p.FrontFootX - 2, p.FrontFootY, 6, 3, c.Leather);

            // 5. Wrapped Khmer sampot waist & hip cloth
            canvas.FillRect(hipX - 6, hipY - 3, 12, 7, c.SampotDark);
            canvas.FillRect(hipX - 4, hipY - 2, 9, 5, c.SampotMid);
            // Gold-trimmed waist belt
            canvas.FillRect(hipX - 6, hipY + 3, 12, 2, c.GoldMid);
            canvas.FillRect(hipX - 2, hipY + 3, 5, 2, c.GoldBright);

            // 6. Warm ivory scout tunic (high contrast against muted dawn Angkor backdrop)
            for (var dy = 0; dy <= 11; dy++)
            {
                var t = dy / 11f;
                var xCenter = Mathf.RoundToInt(Mathf.Lerp(hipX, shoulderX, t));
                var y = hipY + 5 + dy;
                canvas.FillRect(xCenter - 5, y, 10, 1, c.TunicShadow);
                canvas.FillRect(xCenter - 3, y, 8, 1, c.TunicMid);
                canvas.FillRect(xCenter + 1, y, 4, 1, c.TunicLight);
            }

            // Diagonal gold chest trim / baldric
            canvas.DrawThickLine(hipX - 4, hipY + 5, shoulderX + 4, shoulderY - 1, 2, c.GoldBright);

            // 7. Short sword sheathed at the hip (A1 weapon at rest)
            canvas.DrawThickLine(hipX - 8, hipY - 4, hipX + 4, hipY + 4, 2, c.Leather);
            canvas.FillRect(hipX + 3, hipY + 3, 3, 3, c.GoldBright); // crossguard
            canvas.DrawThickLine(hipX + 5, hipY + 5, hipX + 8, hipY + 7, 2, c.Blade); // hilt/pommel gleam

            // 8. Crimson krama collar wrap
            canvas.FillRect(shoulderX - 5, shoulderY - 2, 11, 4, c.KramaMid);
            canvas.FillRect(shoulderX - 3, shoulderY - 1, 9, 2, c.KramaBright);

            // 9. Head (facing right +X)
            canvas.FillRect(neckX - 1, neckY, 3, 3, c.SkinMid);
            canvas.FillCircle(headX, headY, 5, c.SkinMid);
            canvas.FillRect(headX, headY - 3, 4, 6, c.SkinLight);
            // Hair (back and crown)
            canvas.FillRect(headX - 5, headY - 1, 5, 6, c.Hair);
            canvas.FillRect(headX - 4, headY + 3, 8, 3, c.Hair);
            // Crimson scout headband with gold clasp
            canvas.FillRect(headX - 5, headY + 2, 10, 2, c.KramaBright);
            canvas.FillRect(headX + 2, headY + 2, 2, 2, c.GoldBright);
            // Eye pixel (reads clearly facing right)
            canvas.SetPixel(headX + 3, headY, c.Ink);

            // 10. Front arm (drawn over tunic)
            var frontElbowX = (shoulderX + 2 + p.FrontHandX) / 2;
            var frontElbowY = (shoulderY - 2 + p.FrontHandY) / 2 - 1;
            canvas.DrawThickLine(shoulderX + 2, shoulderY - 2, frontElbowX, frontElbowY, 3, c.SkinMid);
            canvas.DrawThickLine(frontElbowX, frontElbowY, p.FrontHandX, p.FrontHandY, 3, c.SkinLight);
            // Gold bracer accent
            canvas.FillRect(p.FrontHandX - 1, p.FrontHandY - 1, 2, 2, c.GoldBright);
        }
    }
}
