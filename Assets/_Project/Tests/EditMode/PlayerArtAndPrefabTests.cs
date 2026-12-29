using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Backdrop;
using WhereAreU.Editor.Player;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Player;
using WhereAreU.Gameplay.Player.Skills;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Enforces Khmer player art rules (exact dimensions, binary alpha, locked hero palette,
    /// no unlisted PNGs, import defaults, and approved FrameRule consistency) plus
    /// <c>PF_Player.prefab</c> hierarchy and <see cref="PlayerAnimator"/> wiring.
    /// </summary>
    public sealed class PlayerArtAndPrefabTests
    {
        [Test]
        public void PlayerPalette_ExistsHasUniqueColorsAndIncludesAngkorPalette()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var colors = PlayerArtLayout.LoadPalette(projectRoot);
            var unique = PlayerArtLayout.LoadPaletteRgbSet(projectRoot);
            var angkor = AngkorWarLayout.LoadPalette(projectRoot);

            Assert.That(colors.Length, Is.GreaterThanOrEqualTo(angkor.Length),
                "Player palette must contain at least the Angkor palette colours.");
            Assert.That(unique.Count, Is.EqualTo(colors.Length),
                "Player palette must not contain duplicate colours.");

            for (var i = 0; i < angkor.Length; i++)
            {
                Assert.That(
                    unique.Contains(AngkorWarLayout.PackRgb(angkor[i])),
                    Is.True,
                    $"Player palette is missing Angkor colour #{angkor[i].r:x2}{angkor[i].g:x2}{angkor[i].b:x2}.");
            }
        }

        [Test]
        public void AllPlayerPngs_ExistAtExactSizeWithBinaryAlphaAndLockedPalette()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var palette = PlayerArtLayout.LoadPaletteRgbSet(projectRoot);
            var expectedPngs = PlayerArtLayout.GetAllExpectedPngs();
            var failures = new StringBuilder();

            Assert.That(expectedPngs.Count, Is.EqualTo(43), "Expected 43 player PNGs (14 locomotion + 25 action/skill + 4 hurt and down).");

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
                    var opaqueCount = 0;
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

                        if (c.a == 255)
                        {
                            opaqueCount++;
                            if (!palette.Contains(AngkorWarLayout.PackRgb(c)))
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
                    }

                    if (opaqueCount == 0)
                    {
                        failures.AppendLine($"Empty (fully transparent) PNG: {item.AssetPath}");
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
        public void PlayerSpritesFolder_ContainsNoUnlistedPngs()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var folderFull = Path.Combine(projectRoot, PlayerArtLayout.SpritesFolderAssetPath);
            Assert.That(Directory.Exists(folderFull), Is.True, $"Missing folder: {PlayerArtLayout.SpritesFolderAssetPath}");

            var expectedPaths = new HashSet<string>(StringComparer.Ordinal);
            var expectedPngs = PlayerArtLayout.GetAllExpectedPngs();
            for (var i = 0; i < expectedPngs.Count; i++)
            {
                expectedPaths.Add(expectedPngs[i].AssetPath);
            }

            var actualFiles = Directory.GetFiles(folderFull, "*.png", SearchOption.AllDirectories);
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
                "Found unlisted PNG(s) under player sprites folder:\n" + string.Join("\n", unlisted));
        }

        [Test]
        public void PlayerSprites_UseExpectedImportDefaults()
        {
            var expectedPngs = PlayerArtLayout.GetAllExpectedPngs();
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

                if (!Mathf.Approximately(importer.spritePixelsPerUnit, PlayerArtLayout.PixelsPerUnit))
                {
                    failures.AppendLine($"{path}: PPU={importer.spritePixelsPerUnit} (expected {PlayerArtLayout.PixelsPerUnit})");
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
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
        }

        [Test]
        public void ApprovedPlayerSequences_SatisfyFrameRuleConsistency()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var sequences = PlayerArtLayout.Sequences;
            var failures = new StringBuilder();

            for (var i = 0; i < sequences.Count; i++)
            {
                var seq = sequences[i];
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
                        failures.AppendLine($"{seq.StateName}: missing frame {f + 1} at {seq.GetFrameAssetPath(f)}");
                        loadedAll = false;
                        break;
                    }

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                    try
                    {
                        if (!tex.LoadImage(File.ReadAllBytes(fullPath), markNonReadable: false))
                        {
                            failures.AppendLine($"{seq.StateName}: failed to decode frame {f + 1}");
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

                var strictHeight = seq.Clip == PlayerClip.Idle || seq.Clip == PlayerClip.Run;
                ValidateFrameSequence(seq.StateName, frames, seq.Width, seq.Height, seq.FrameRule, strictHeight, failures);
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
        }

        [Test]
        public void PlayerPrefab_HasVisualAtColliderBottomAndWiredAnimatorClips()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.PlayerPrefabAssetPath);
            Assert.That(prefab != null, Is.True, $"Missing prefab at {PlayerArtLayout.PlayerPrefabAssetPath}.");

            Assert.That(prefab.GetComponent<SpriteRenderer>() == null, Is.True,
                "PF_Player root should not keep the placeholder SpriteRenderer once migrated to Visual child.");

            var collider = prefab.GetComponent<CapsuleCollider2D>();
            Assert.That(collider != null, Is.True, "PF_Player must have a CapsuleCollider2D.");
            Assert.That(collider.size.x, Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(collider.size.y, Is.EqualTo(1.0f).Within(1e-4f));

            var visual = prefab.transform.Find(PlayerArtLayout.VisualChildName);
            Assert.That(visual != null, Is.True, "PF_Player must have a 'Visual' child.");
            Assert.That(visual.localPosition.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(visual.localPosition.y, Is.EqualTo(-0.5f).Within(1e-4f),
                "Visual child must sit at collider bottom (y = -0.5) for BottomCenter sprites.");

            var sr = visual.GetComponent<SpriteRenderer>();
            Assert.That(sr != null, Is.True, "Visual child must have a SpriteRenderer.");
            Assert.That(sr.color, Is.EqualTo(Color.white), "Visual SpriteRenderer tint must be Color.white.");
            Assert.That(sr.sortingLayerName, Is.EqualTo(SortingLayers.Characters));
            Assert.That(sr.sprite != null, Is.True, "Visual SpriteRenderer must have an initial sprite assigned.");

            var animator = prefab.GetComponent<PlayerAnimator>();
            Assert.That(animator != null, Is.True, "PF_Player must have a PlayerAnimator.");
            Assert.That(ReferenceEquals(animator.TargetRenderer, sr), Is.True,
                "PlayerAnimator._spriteRenderer must point to Visual's SpriteRenderer.");

            var slashFx = visual.Find(PlayerArtLayout.SlashFxChildName);
            Assert.That(slashFx != null, Is.True, "PF_Player must have Visual/SlashFx child.");
            var slashSr = slashFx.GetComponent<SpriteRenderer>();
            Assert.That(slashSr != null, Is.True);
            Assert.That(slashSr.sortingLayerName, Is.EqualTo(SortingLayers.Effects));

            var actions = prefab.GetComponent<PlayerActions>();
            Assert.That(actions != null, Is.True, "PF_Player must have PlayerActions.");
            Assert.That(actions.Config != null, Is.True, "PlayerActions._config must be assigned.");

            var fx = prefab.GetComponent<PlayerFx>();
            Assert.That(fx != null, Is.True, "PF_Player must have PlayerFx.");
            Assert.That(ReferenceEquals(fx.SlashRenderer, slashSr), Is.True);
            Assert.That(fx.HitSparkPrefab != null, Is.True, "PlayerFx._hitSparkPrefab must be assigned.");
            Assert.That(fx.DashDustPrefab != null, Is.True, "PlayerFx._dashDustPrefab must be assigned.");

            var skills = prefab.GetComponent<PlayerSkills>();
            Assert.That(skills != null, Is.True, "PF_Player must have PlayerSkills.");
            Assert.That(skills.SlotCount, Is.EqualTo(2));
            Assert.That(skills.GetSlotDefinition(0) != null, Is.True, "PlayerSkills slot 0 must be assigned.");
            Assert.That(skills.GetSlotDefinition(1) != null, Is.True, "PlayerSkills slot 1 must be assigned.");
            Assert.That(skills.ThrownKnifePrefab != null, Is.True, "PlayerSkills._thrownKnifePrefab must be assigned.");

            var sequences = PlayerArtLayout.Sequences;
            for (var i = 0; i < sequences.Count; i++)
            {
                var seq = sequences[i];
                Assert.That(animator.TryGetClip(seq.Clip, out var entry), Is.True,
                    $"PlayerAnimator is missing clip entry for {seq.Clip}.");
                Assert.That(entry.Frames, Is.Not.Null, $"Clip {seq.Clip} has null Frames array.");
                Assert.That(entry.Frames.Length, Is.EqualTo(seq.FrameCount),
                    $"Clip {seq.Clip} expected {seq.FrameCount} frames.");
                Assert.That(entry.Fps, Is.GreaterThan(0f), $"Clip {seq.Clip} must have positive fps.");

                for (var f = 0; f < entry.Frames.Length; f++)
                {
                    Assert.That(entry.Frames[f] != null, Is.True,
                        $"Clip {seq.Clip} has a null sprite at frame index {f}.");
                }
            }
        }

        [Test]
        public void TrainingDummyPrefabAndSprites_MeetCombatAndArtSpecs()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var palette = PlayerArtLayout.LoadPaletteRgbSet(projectRoot);
            var dummySprites = PlayerArtLayout.DummySprites;

            for (var i = 0; i < dummySprites.Count; i++)
            {
                var spec = dummySprites[i];
                var fullPath = Path.Combine(projectRoot, spec.AssetPath);
                Assert.That(File.Exists(fullPath), Is.True, $"Missing dummy sprite: {spec.AssetPath}");

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    Assert.That(tex.LoadImage(File.ReadAllBytes(fullPath), markNonReadable: false), Is.True);
                    Assert.That(tex.width, Is.EqualTo(spec.Width));
                    Assert.That(tex.height, Is.EqualTo(spec.Height));

                    var pixels = tex.GetPixels32();
                    for (var p = 0; p < pixels.Length; p++)
                    {
                        var c = pixels[p];
                        Assert.That(c.a == 0 || c.a == 255, Is.True, $"Non-binary alpha in {spec.AssetPath}");
                        if (c.a == 255)
                        {
                            Assert.That(palette.Contains(AngkorWarLayout.PackRgb(c)), Is.True, $"Off-palette colour in {spec.AssetPath}");
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                var importer = AssetImporter.GetAtPath(spec.AssetPath) as TextureImporter;
                Assert.That(importer != null, Is.True);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(PlayerArtLayout.PixelsPerUnit).Within(1e-3f));
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
                Assert.That(settings.spriteMeshType, Is.EqualTo(SpriteMeshType.FullRect));
                Assert.That(settings.spriteAlignment, Is.EqualTo((int)SpriteAlignment.BottomCenter));
            }

            var combatConfig = AssetDatabase.LoadAssetAtPath<PlayerCombatConfig>(PlayerArtLayout.CombatConfigAssetPath);
            Assert.That(combatConfig != null, Is.True, $"Missing {PlayerArtLayout.CombatConfigAssetPath}.");

            var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.TrainingDummyPrefabAssetPath);
            Assert.That(dummyPrefab != null, Is.True, $"Missing {PlayerArtLayout.TrainingDummyPrefabAssetPath}.");
            Assert.That(dummyPrefab.layer, Is.EqualTo(Layers.Enemy));

            var col = dummyPrefab.GetComponent<BoxCollider2D>();
            Assert.That(col != null, Is.True);
            Assert.That(col.isTrigger, Is.True);

            var health = dummyPrefab.GetComponent<Health>();
            Assert.That(health != null, Is.True);
            Assert.That(health.Max, Is.GreaterThan(0));

            var dummy = dummyPrefab.GetComponent<TrainingDummy>();
            Assert.That(dummy != null, Is.True);
        }

        [Test]
        public void CombatVfxSpritesAndPrefabs_MeetArtImportAndNoRigidbodySpecs()
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var palette = PlayerArtLayout.LoadPaletteRgbSet(projectRoot);
            var vfxSprites = PlayerArtLayout.VfxSprites;
            var failures = new StringBuilder();

            for (var i = 0; i < vfxSprites.Count; i++)
            {
                var spec = vfxSprites[i];
                var fullPath = Path.Combine(projectRoot, spec.AssetPath);
                if (!File.Exists(fullPath))
                {
                    failures.AppendLine($"Missing VFX PNG: {spec.AssetPath}");
                    continue;
                }

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    if (!tex.LoadImage(File.ReadAllBytes(fullPath), markNonReadable: false) ||
                        tex.width != spec.Width ||
                        tex.height != spec.Height)
                    {
                        failures.AppendLine($"Size/decode mismatch for {spec.AssetPath}: expected {spec.Width}x{spec.Height}");
                        continue;
                    }

                    var pixels = tex.GetPixels32();
                    for (var p = 0; p < pixels.Length; p++)
                    {
                        var c = pixels[p];
                        if (c.a != 0 && c.a != 255)
                        {
                            failures.AppendLine($"Non-binary alpha in {spec.AssetPath}");
                            break;
                        }

                        if (c.a == 255 && !palette.Contains(AngkorWarLayout.PackRgb(c)))
                        {
                            failures.AppendLine($"Off-palette colour in {spec.AssetPath}");
                            break;
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                var importer = AssetImporter.GetAtPath(spec.AssetPath) as TextureImporter;
                if (importer == null)
                {
                    failures.AppendLine($"Missing TextureImporter for {spec.AssetPath}");
                    continue;
                }

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                var expectedAlignment = spec.CenterPivot ? (int)SpriteAlignment.Center : (int)SpriteAlignment.BottomCenter;
                if (!Mathf.Approximately(importer.spritePixelsPerUnit, PlayerArtLayout.PixelsPerUnit) ||
                    importer.filterMode != FilterMode.Point ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    settings.spriteMeshType != SpriteMeshType.FullRect ||
                    settings.spriteAlignment != expectedAlignment)
                {
                    failures.AppendLine($"Import defaults mismatch for {spec.AssetPath}");
                }
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());

            var hitSpark = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.HitSparkPrefabAssetPath);
            Assert.That(hitSpark != null, Is.True, $"Missing {PlayerArtLayout.HitSparkPrefabAssetPath}.");
            Assert.That(hitSpark.GetComponent<Rigidbody2D>() == null, Is.True, "PF_HitSpark must not have a Rigidbody2D.");
            Assert.That(hitSpark.GetComponent<OneShotSpriteFx>() != null, Is.True);

            var dashDust = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.DashDustPrefabAssetPath);
            Assert.That(dashDust != null, Is.True, $"Missing {PlayerArtLayout.DashDustPrefabAssetPath}.");
            Assert.That(dashDust.GetComponent<Rigidbody2D>() == null, Is.True, "PF_DashDust must not have a Rigidbody2D.");
            Assert.That(dashDust.GetComponent<OneShotSpriteFx>() != null, Is.True);

            var thrownKnife = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.ThrownKnifePrefabAssetPath);
            Assert.That(thrownKnife != null, Is.True, $"Missing {PlayerArtLayout.ThrownKnifePrefabAssetPath}.");
            Assert.That(thrownKnife.GetComponent<Rigidbody2D>() == null, Is.True, "PF_ThrownKnife must not have a Rigidbody2D.");
            Assert.That(thrownKnife.GetComponent<ThrownKnife>() != null, Is.True);

            var lungeDef = AssetDatabase.LoadAssetAtPath<LungeStrikeSkill>(PlayerArtLayout.LungeStrikeSkillAssetPath);
            Assert.That(lungeDef != null, Is.True, $"Missing {PlayerArtLayout.LungeStrikeSkillAssetPath}.");
            Assert.That(lungeDef.DisplayName, Is.EqualTo("Lunge Strike"));
            Assert.That(lungeDef.CooldownSeconds, Is.EqualTo(3.0f).Within(1e-3f));

            var knifeDef = AssetDatabase.LoadAssetAtPath<ThrowingKnifeSkill>(PlayerArtLayout.ThrowingKnifeSkillAssetPath);
            Assert.That(knifeDef != null, Is.True, $"Missing {PlayerArtLayout.ThrowingKnifeSkillAssetPath}.");
            Assert.That(knifeDef.DisplayName, Is.EqualTo("Throwing Knife"));
            Assert.That(knifeDef.CooldownSeconds, Is.EqualTo(1.2f).Within(1e-3f));
        }

        private static void ValidateFrameSequence(
            string key,
            Color32[][] frames,
            int width,
            int height,
            AngkorWarLayout.FrameRule rule,
            bool strictHeight,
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

            if (strictHeight && maxHeight - minHeight > 2)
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
