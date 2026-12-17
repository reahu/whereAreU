using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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
    }
}
