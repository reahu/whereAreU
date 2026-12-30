using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using WhereAreU.Editor.Art;
using WhereAreU.Editor.Backdrop;
using WhereAreU.Editor.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Enforces M4 pixel art rules (exact dimensions, binary alpha 0/255, and strictly the 40 colours
    /// in <c>ArtSource/Player/palette.hex</c>) on M4 manifests and every approved M4 art group.
    /// </summary>
    public sealed class M4ArtAuditTests
    {
        [Serializable]
        private sealed class ManifestStub
        {
            public PixelArtConverter.Entry[] entries;
        }

        private readonly struct ExpectedAsset
        {
            public string AssetPath { get; }
            public int Width { get; }
            public int Height { get; }

            public ExpectedAsset(string assetPath, int width, int height)
            {
                AssetPath = assetPath;
                Width = width;
                Height = height;
            }
        }

        // Assets are added here as each M4 art group (Groups 1–7) is converted and approved.
        private static readonly ExpectedAsset[] s_approvedM4Assets =
        {
            // Group 1: Courtyard Look (sunset sky + cool slate palace wall with raised walkway)
            new("Assets/_Project/Art/Cutscenes/Opening/SPR_Opening_Courtyard_Sky.png", 2560, 720),
            new("Assets/_Project/Art/Cutscenes/Opening/SPR_Opening_Courtyard_Wall.png", 2560, 720),
        };

        [TestCase(PixelArtConverter.StoryManifestRelativePath)]
        [TestCase(PixelArtConverter.EnemiesManifestRelativePath)]
        public void M4Manifests_ExistAndHaveValidEntries(string manifestRelativePath)
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var fullPath = Path.Combine(projectRoot, manifestRelativePath);
            Assert.That(File.Exists(fullPath), Is.True, $"Missing M4 manifest: '{manifestRelativePath}'.");

            var json = File.ReadAllText(fullPath);
            var manifest = JsonUtility.FromJson<ManifestStub>(json);
            Assert.That(manifest, Is.Not.Null, $"Failed to parse '{manifestRelativePath}'.");
            Assert.That(manifest.entries, Is.Not.Null, $"Manifest '{manifestRelativePath}' must contain an 'entries' array.");

            for (var i = 0; i < manifest.entries.Length; i++)
            {
                var entry = manifest.entries[i];
                Assert.That(string.IsNullOrWhiteSpace(entry.source), Is.False, $"Entry {i} in '{manifestRelativePath}' is missing 'source'.");
                Assert.That(string.IsNullOrWhiteSpace(entry.target), Is.False, $"Entry {i} in '{manifestRelativePath}' is missing 'target'.");
                Assert.That(entry.target.StartsWith("Assets/_Project/Art/", StringComparison.Ordinal), Is.True, $"Entry {i} target must live under Assets/_Project/Art/.");
                Assert.That(entry.width, Is.GreaterThan(0), $"Entry {i} must have positive width.");
                Assert.That(entry.height, Is.GreaterThan(0), $"Entry {i} must have positive height.");
            }
        }

        [Test]
        public void ApprovedM4Assets_HaveExactSizeBinaryAlphaAndLockedPalette()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var palette = PlayerArtLayout.LoadPaletteRgbSet(projectRoot);
            var failures = new StringBuilder();

            for (var i = 0; i < s_approvedM4Assets.Length; i++)
            {
                var spec = s_approvedM4Assets[i];
                var fullPath = Path.Combine(projectRoot, spec.AssetPath);
                if (!File.Exists(fullPath))
                {
                    failures.AppendLine($"Missing PNG: {spec.AssetPath}");
                    continue;
                }

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    if (!tex.LoadImage(File.ReadAllBytes(fullPath), markNonReadable: false))
                    {
                        failures.AppendLine($"Failed to decode PNG: {spec.AssetPath}");
                        continue;
                    }

                    if (tex.width != spec.Width || tex.height != spec.Height)
                    {
                        failures.AppendLine(
                            $"Size mismatch for {spec.AssetPath}: expected {spec.Width}x{spec.Height}, got {tex.width}x{tex.height}.");
                        continue;
                    }

                    var pixels = tex.GetPixels32();
                    var badAlpha = 0;
                    var badColor = 0;
                    var opaque = 0;
                    string firstBadColor = null;

                    for (var p = 0; p < pixels.Length; p++)
                    {
                        var c = pixels[p];
                        if (c.a != 0 && c.a != 255)
                        {
                            badAlpha++;
                            continue;
                        }

                        if (c.a == 0)
                        {
                            continue;
                        }

                        opaque++;
                        if (!palette.Contains(AngkorWarLayout.PackRgb(c)))
                        {
                            badColor++;
                            if (firstBadColor == null)
                            {
                                firstBadColor = $"#{c.r:x2}{c.g:x2}{c.b:x2}";
                            }
                        }
                    }

                    if (opaque == 0)
                    {
                        failures.AppendLine($"{spec.AssetPath} has zero opaque pixels.");
                    }

                    if (badAlpha > 0)
                    {
                        failures.AppendLine($"{spec.AssetPath} has {badAlpha} semi-transparent pixel(s).");
                    }

                    if (badColor > 0)
                    {
                        failures.AppendLine($"{spec.AssetPath} has {badColor} off-palette pixel(s) (first: {firstBadColor}).");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
        }
    }
}
