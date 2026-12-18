using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WhereAreU.Editor.Art;
using WhereAreU.Editor.Backdrop;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Enforces Angkor War backdrop art rules: exact spec dimensions, binary alpha (0 or 255),
    /// locked palette colours only, no unlisted PNGs, and expected sprite import defaults.
    /// </summary>
    public sealed class AngkorWarArtAuditTests
    {
        [Test]
        public void PaletteFile_ExistsAndHas32UniqueColors()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var colors = AngkorWarLayout.LoadPalette(projectRoot);
            var unique = AngkorWarLayout.LoadPaletteRgbSet(projectRoot);

            Assert.That(colors.Length, Is.EqualTo(32), "Locked palette should contain 32 colours.");
            Assert.That(unique.Count, Is.EqualTo(colors.Length), "Locked palette should not contain duplicates.");
        }

        [Test]
        public void AllExpectedPngs_ExistAtExactSizeWithBinaryAlphaAndLockedPalette()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var palette = AngkorWarLayout.LoadPaletteRgbSet(projectRoot);
            var expectedPngs = AngkorWarLayout.GetAllExpectedPngs();
            var failures = new StringBuilder();

            for (var i = 0; i < expectedPngs.Count; i++)
            {
                var item = expectedPngs[i];
                var fullPath = Path.Combine(projectRoot, item.AssetPath);

                if (!File.Exists(fullPath))
                {
                    failures.AppendLine($"Missing PNG: {item.AssetPath}");
                    continue;
                }

                var bytes = File.ReadAllBytes(fullPath);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    if (!texture.LoadImage(bytes, markNonReadable: false))
                    {
                        failures.AppendLine($"Failed to decode PNG: {item.AssetPath}");
                        continue;
                    }

                    if (texture.width != item.Width || texture.height != item.Height)
                    {
                        failures.AppendLine(
                            $"Size mismatch for {item.AssetPath}: expected {item.Width}x{item.Height}, actual {texture.width}x{texture.height}");
                        continue;
                    }

                    var pixels = texture.GetPixels32();
                    var badAlphaCount = 0;
                    var badColorCount = 0;
                    string firstBadAlpha = null;
                    string firstBadColor = null;

                    for (var p = 0; p < pixels.Length; p++)
                    {
                        var c = pixels[p];
                        if (c.a != 0 && c.a != 255)
                        {
                            badAlphaCount++;
                            if (firstBadAlpha == null)
                            {
                                var x = p % texture.width;
                                var y = p / texture.width;
                                firstBadAlpha = $"({x},{y}) a={c.a}";
                            }

                            continue;
                        }

                        if (c.a == 255 && !palette.Contains(AngkorWarLayout.PackRgb(c)))
                        {
                            badColorCount++;
                            if (firstBadColor == null)
                            {
                                var x = p % texture.width;
                                var y = p / texture.width;
                                firstBadColor = $"({x},{y}) #{c.r:x2}{c.g:x2}{c.b:x2}";
                            }
                        }
                    }

                    if (badAlphaCount > 0)
                    {
                        failures.AppendLine(
                            $"Non-binary alpha in {item.AssetPath}: {badAlphaCount} pixel(s), first at {firstBadAlpha}");
                    }

                    if (badColorCount > 0)
                    {
                        failures.AppendLine(
                            $"Off-palette colour in {item.AssetPath}: {badColorCount} pixel(s), first at {firstBadColor}");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
        }

        [Test]
        public void ArtFolder_ContainsNoUnlistedPngs()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var artRootFull = Path.Combine(projectRoot, AngkorWarLayout.ArtRootAssetPath);
            Assert.That(Directory.Exists(artRootFull), Is.True, $"Art root folder missing: {AngkorWarLayout.ArtRootAssetPath}");

            var expectedPaths = new HashSet<string>(StringComparer.Ordinal);
            var expectedPngs = AngkorWarLayout.GetAllExpectedPngs();
            for (var i = 0; i < expectedPngs.Count; i++)
            {
                expectedPaths.Add(expectedPngs[i].AssetPath);
            }

            var actualFiles = Directory.GetFiles(artRootFull, "*.png", SearchOption.AllDirectories);
            var unlisted = new List<string>();

            for (var i = 0; i < actualFiles.Length; i++)
            {
                var relative = Path.GetRelativePath(projectRoot, actualFiles[i]).Replace('\\', '/');
                if (!expectedPaths.Contains(relative))
                {
                    unlisted.Add(relative);
                }
            }

            Assert.That(
                unlisted,
                Is.Empty,
                "Found unlisted PNG(s) under AngkorWar art folder:\n" + string.Join("\n", unlisted));
        }

        [Test]
        public void BackgroundSprites_UseExpectedImportDefaults()
        {
            var expectedPngs = AngkorWarLayout.GetAllExpectedPngs();
            var failures = new StringBuilder();

            for (var i = 0; i < expectedPngs.Count; i++)
            {
                var path = expectedPngs[i].AssetPath;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    failures.AppendLine($"No TextureImporter found for {path}");
                    continue;
                }

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                if (importer.textureType != TextureImporterType.Sprite)
                {
                    failures.AppendLine($"{path}: textureType={importer.textureType} (expected Sprite)");
                }

                if (!Mathf.Approximately(importer.spritePixelsPerUnit, AngkorWarLayout.PixelsPerUnit))
                {
                    failures.AppendLine($"{path}: PPU={importer.spritePixelsPerUnit} (expected {AngkorWarLayout.PixelsPerUnit})");
                }

                if (importer.mipmapEnabled)
                {
                    failures.AppendLine($"{path}: mipmapEnabled=true (expected false)");
                }

                if (importer.filterMode != FilterMode.Point)
                {
                    failures.AppendLine($"{path}: filterMode={importer.filterMode} (expected Point)");
                }

                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    failures.AppendLine($"{path}: compression={importer.textureCompression} (expected Uncompressed)");
                }

                if (settings.spriteMeshType != SpriteMeshType.FullRect)
                {
                    failures.AppendLine($"{path}: spriteMeshType={settings.spriteMeshType} (expected FullRect)");
                }

                if (settings.spriteAlignment != (int)SpriteAlignment.BottomCenter)
                {
                    failures.AppendLine($"{path}: spriteAlignment={settings.spriteAlignment} (expected BottomCenter)");
                }

                var minMaxSize = Math.Max(expectedPngs[i].Width, expectedPngs[i].Height);
                if (importer.maxTextureSize < minMaxSize)
                {
                    failures.AppendLine(
                        $"{path}: maxTextureSize={importer.maxTextureSize} (must be >= {minMaxSize} to avoid downscaling)");
                }
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
        }

        [Test]
        public void ApprovedUnitSequences_SatisfyFrameRuleConsistency()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var units = AngkorWarLayout.Units;
            var failures = new StringBuilder();

            for (var i = 0; i < units.Count; i++)
            {
                var seq = units[i];
                if (seq.FrameRule == AngkorWarLayout.FrameRule.None || seq.FrameCount < 2)
                {
                    continue;
                }

                var frames = new Color32[seq.FrameCount][];
                var loadedAll = true;
                for (var f = 0; f < seq.FrameCount; f++)
                {
                    var fullPath = Path.Combine(projectRoot, seq.GetFrameAssetPath(f));
                    if (!File.Exists(fullPath))
                    {
                        failures.AppendLine($"{seq.Key}: missing frame {f + 1} at {seq.GetFrameAssetPath(f)}");
                        loadedAll = false;
                        break;
                    }

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                    try
                    {
                        if (!tex.LoadImage(File.ReadAllBytes(fullPath), markNonReadable: false))
                        {
                            failures.AppendLine($"{seq.Key}: failed to decode frame {f + 1}");
                            loadedAll = false;
                            break;
                        }

                        frames[f] = tex.GetPixels32();
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(tex);
                    }
                }

                if (!loadedAll)
                {
                    continue;
                }

                ValidateFrameSequence(seq.Key, frames, seq.Width, seq.Height, seq.FrameRule, failures);
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
        }

        [Test]
        public void ConvertStrip_UsesOneUniformScaleOneHorizontalOffsetAndAlignsFeet()
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var palette = AngkorWarLayout.LoadPalette(projectRoot);
            var paletteSet = AngkorWarLayout.LoadPaletteRgbSet(projectRoot);
            var magenta = new Color32(255, 0, 255, 255);
            var bodyColor = palette[palette.Length - 1];

            // Build a 4-cell synthetic strip (320 x 80, each cell 80 x 80):
            // Cell 0: tall standing figure (height 60, centred at x=40, bottom y=8)
            // Cell 1: same height, raised up in cell (bottom y=16) -> alignFeet should ground to row 0
            // Cell 2: same height, lunging right (+10 px in cell) -> horizontal offset must preserve rightward shift
            // Cell 3: shorter crouched figure (height 45) -> uniform strip scale must keep it proportionally shorter (~33 px)
            const int CellW = 80;
            const int CellH = 80;
            const int Frames = 4;
            const int StripW = CellW * Frames;
            var strip = new Color32[StripW * CellH];
            for (var i = 0; i < strip.Length; i++)
            {
                strip[i] = magenta;
            }

            DrawSolidRect(strip, StripW, 0 * CellW + 34, 8, 12, 60, bodyColor);
            DrawSolidRect(strip, StripW, 1 * CellW + 34, 16, 12, 60, bodyColor);
            DrawSolidRect(strip, StripW, 2 * CellW + 44, 8, 12, 60, bodyColor);
            DrawSolidRect(strip, StripW, 3 * CellW + 34, 8, 12, 45, bodyColor);

            var entry = new PixelArtConverter.Entry
            {
                width = 48,
                height = 48,
                keyColor = "#FF00FF",
                alphaThreshold = 0.5f,
                frames = Frames,
                slice = "grid",
                figureHeight = 44,
                alignFeet = true,
            };

            var converted = PixelArtConverter.ConvertStrip(strip, StripW, CellH, entry, palette);
            Assert.That(converted.Length, Is.EqualTo(Frames));

            var minYs = new int[Frames];
            var heights = new int[Frames];
            var anchors = new float[Frames];

            for (var f = 0; f < Frames; f++)
            {
                Assert.That(converted[f].Length, Is.EqualTo(48 * 48));
                for (var p = 0; p < converted[f].Length; p++)
                {
                    var c = converted[f][p];
                    Assert.That(c.a == 0 || c.a == 255, Is.True, $"Frame {f} has non-binary alpha {c.a}.");
                    if (c.a == 255)
                    {
                        Assert.That(paletteSet.Contains(AngkorWarLayout.PackRgb(c)), Is.True, $"Frame {f} has off-palette colour.");
                    }
                }

                MeasureFrame(converted[f], 48, 48, out minYs[f], out heights[f], out anchors[f]);
                Assert.That(minYs[f], Is.EqualTo(0), $"Frame {f} feet must land on bottom row 0 when alignFeet=true.");
            }

            // Frame 0 foot anchor lands on column 24 (+/- 1 px for integer pixel grid rounding).
            Assert.That(anchors[0], Is.EqualTo(24f).Within(1f), "Frame 0 foot anchor should land on column 24.");

            // Uniform scale: frame 0 (~44 px) stays taller than crouched frame 3 (~33 px).
            Assert.That(heights[0], Is.InRange(42, 46), "Tallest cell should scale to figureHeight (44).");
            Assert.That(heights[3], Is.LessThanOrEqualTo(heights[0] - 8), "Uniform strip scale must not stretch shorter frames.");

            // Single horizontal offset: frame 2's rightward lunge (+10 src px -> ~+7 dst px) is preserved.
            Assert.That(anchors[2] - anchors[0], Is.GreaterThanOrEqualTo(5f), "Authored horizontal lunge motion must be preserved.");

            // Verify slice='gaps' succeeds on 4 separated poses and fails cleanly when count mismatches.
            entry.slice = "gaps";
            var gapConverted = PixelArtConverter.ConvertStrip(strip, StripW, CellH, entry, palette);
            Assert.That(gapConverted.Length, Is.EqualTo(Frames));

            entry.frames = 5;
            Assert.Throws<InvalidOperationException>(() => PixelArtConverter.ConvertStrip(strip, StripW, CellH, entry, palette));

            // Verify Grounded and Free consistency checks catch identical frames and accept distinct grounded frames.
            var groundedFailures = new StringBuilder();
            ValidateFrameSequence("SyntheticDup", new[] { converted[0], converted[0] }, 48, 48, AngkorWarLayout.FrameRule.Grounded, groundedFailures);
            Assert.That(groundedFailures.Length, Is.GreaterThan(0), "Grounded rule should reject duplicate consecutive frames.");

            var freeFailures = new StringBuilder();
            ValidateFrameSequence("SyntheticFree", new[] { converted[0], converted[2], converted[3] }, 48, 48, AngkorWarLayout.FrameRule.Free, freeFailures);
            Assert.That(freeFailures.Length, Is.EqualTo(0), "Free rule should accept distinct frames.");
        }

        private static void DrawSolidRect(Color32[] pixels, int stride, int x0, int y0, int w, int h, Color32 color)
        {
            for (var y = y0; y < y0 + h; y++)
            {
                var row = y * stride;
                for (var x = x0; x < x0 + w; x++)
                {
                    pixels[row + x] = color;
                }
            }
        }

        private static void ValidateFrameSequence(
            string key,
            Color32[][] frames,
            int width,
            int height,
            AngkorWarLayout.FrameRule rule,
            StringBuilder failures)
        {
            for (var f = 1; f < frames.Length; f++)
            {
                if (FramesIdentical(frames[f - 1], frames[f]))
                {
                    failures.AppendLine($"{key} ({rule}): frames {f} and {f + 1} are identical.");
                }
            }

            if (rule != AngkorWarLayout.FrameRule.Grounded)
            {
                return;
            }

            var refMinY = -1;
            var minHeight = int.MaxValue;
            var maxHeight = int.MinValue;
            var minAnchor = float.PositiveInfinity;
            var maxAnchor = float.NegativeInfinity;

            for (var f = 0; f < frames.Length; f++)
            {
                if (!MeasureFrame(frames[f], width, height, out var minY, out var opaqueH, out var footAnchorX))
                {
                    failures.AppendLine($"{key} (Grounded): frame {f + 1} has no opaque pixels.");
                    continue;
                }

                if (refMinY < 0)
                {
                    refMinY = minY;
                }
                else if (minY != refMinY)
                {
                    failures.AppendLine($"{key} (Grounded): frame {f + 1} lowest opaque row is {minY}, expected {refMinY}.");
                }

                if (opaqueH < minHeight) minHeight = opaqueH;
                if (opaqueH > maxHeight) maxHeight = opaqueH;
                if (footAnchorX < minAnchor) minAnchor = footAnchorX;
                if (footAnchorX > maxAnchor) maxAnchor = footAnchorX;
            }

            if (maxHeight - minHeight > 2)
            {
                failures.AppendLine(
                    $"{key} (Grounded): opaque height varies by {maxHeight - minHeight} px (min={minHeight}, max={maxHeight}, limit=2).");
            }

            if (maxAnchor - minAnchor > 2f + 1e-4f)
            {
                failures.AppendLine(
                    $"{key} (Grounded): foot anchor drifts by {maxAnchor - minAnchor:F2} px (min={minAnchor:F2}, max={maxAnchor:F2}, limit=2).");
            }
        }

        private static bool FramesIdentical(Color32[] a, Color32[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (var i = 0; i < a.Length; i++)
            {
                if (a[i].a != b[i].a)
                {
                    return false;
                }

                if (a[i].a == 255 && (a[i].r != b[i].r || a[i].g != b[i].g || a[i].b != b[i].b))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool MeasureFrame(
            Color32[] pixels,
            int width,
            int height,
            out int minY,
            out int opaqueHeight,
            out float footAnchorX)
        {
            minY = int.MaxValue;
            var maxY = int.MinValue;

            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    if (pixels[row + x].a == 255)
                    {
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (minY > maxY)
            {
                minY = 0;
                opaqueHeight = 0;
                footAnchorX = width * 0.5f;
                return false;
            }

            opaqueHeight = maxY - minY + 1;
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
    }
}
