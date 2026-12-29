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
    /// Single source of truth for the Khmer protagonist's sprite sequences, dimensions,
    /// asset paths, palette loading, and frame consistency rules.
    /// </summary>
    public static class PlayerArtLayout
    {
        public const int PixelsPerUnit = 64;
        public const int SpriteWidth = 64;
        public const int SpriteHeight = 64;
        public const int ActionSpriteWidth = 96;
        public const int ActionSpriteHeight = 64;
        public const int StandingFigureHeight = 54;

        public const string SpritesFolderAssetPath = "Assets/_Project/Art/Sprites/Player";
        public const string PropsFolderAssetPath = "Assets/_Project/Art/Sprites/Props";
        public const string PlayerVfxFolderAssetPath = "Assets/_Project/Art/VFX/Player";
        public const string PaletteRelativePath = "ArtSource/Player/palette.hex";
        public const string ManifestRelativePath = "ArtSource/Player/manifest.json";
        public const string SourceRootRelativePath = "ArtSource/Player";
        public const string PlayerPrefabAssetPath = "Assets/_Project/Prefabs/Characters/PF_Player.prefab";
        public const string CombatConfigAssetPath = "Assets/_Project/Data/Config/PlayerCombatConfig_Default.asset";
        public const string LungeStrikeSkillAssetPath = "Assets/_Project/Data/Config/Skills/SkillDef_LungeStrike.asset";
        public const string ThrowingKnifeSkillAssetPath = "Assets/_Project/Data/Config/Skills/SkillDef_ThrowingKnife.asset";
        public const string TrainingDummyPrefabAssetPath = "Assets/_Project/Prefabs/Combat/PF_TrainingDummy.prefab";
        public const string HitSparkPrefabAssetPath = "Assets/_Project/Prefabs/Combat/PF_HitSpark.prefab";
        public const string DashDustPrefabAssetPath = "Assets/_Project/Prefabs/Combat/PF_DashDust.prefab";
        public const string ThrownKnifePrefabAssetPath = "Assets/_Project/Prefabs/Combat/PF_ThrownKnife.prefab";
        public const string VisualChildName = "Visual";
        public const string SlashFxChildName = "SlashFx";

        public const string DummyIdleSpriteAssetPath = "Assets/_Project/Art/Sprites/Props/SPR_TrainingDummy_Idle_01.png";
        public const string DummyHitSpriteAssetPath = "Assets/_Project/Art/Sprites/Props/SPR_TrainingDummy_Hit_01.png";
        public const string DummyBurstSpriteAssetPath = "Assets/_Project/Art/Sprites/Props/SPR_TrainingDummy_Burst_01.png";
        public const int DummyWidth = 32;
        public const int DummyHeight = 48;

        public const string KnifeSpriteAssetPath = "Assets/_Project/Art/VFX/Player/SPR_FX_Knife_01.png";

        public static readonly Vector3 VisualLocalPosition = new(0f, -0.5f, 0f);

        /// <summary>
        /// Specification for one player sprite animation sequence (one PNG per frame).
        /// </summary>
        public readonly struct SequenceSpec
        {
            public PlayerClip Clip { get; }
            public string StateName { get; }
            public int FrameCount { get; }
            public float Fps { get; }
            public bool Loop { get; }
            public int Width { get; }
            public int Height { get; }
            public AngkorWarLayout.FrameRule FrameRule { get; }

            public SequenceSpec(
                PlayerClip clip,
                string stateName,
                int frameCount,
                float fps,
                bool loop,
                int width,
                int height,
                AngkorWarLayout.FrameRule frameRule = AngkorWarLayout.FrameRule.None)
            {
                Clip = clip;
                StateName = stateName;
                FrameCount = frameCount;
                Fps = fps;
                Loop = loop;
                Width = width;
                Height = height;
                FrameRule = frameRule;
            }

            /// <summary>
            /// Returns the asset path for a 0-based frame index using 1-based <c>_NN</c> suffixes.
            /// </summary>
            public string GetFrameAssetPath(int frameIndex)
            {
                if (frameIndex < 0 || frameIndex >= FrameCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(frameIndex));
                }

                return $"{SpritesFolderAssetPath}/SPR_Player_Khmer_{StateName}_{frameIndex + 1:D2}.png";
            }
        }

        /// <summary>
        /// Flattened description of an expected player sprite PNG under <see cref="SpritesFolderAssetPath"/>.
        /// </summary>
        public readonly struct ExpectedPng
        {
            public string AssetPath { get; }
            public PlayerClip Clip { get; }
            public string StateName { get; }
            public int Width { get; }
            public int Height { get; }
            public int FrameIndex { get; }
            public int FrameCount { get; }

            public ExpectedPng(
                string assetPath,
                PlayerClip clip,
                string stateName,
                int width,
                int height,
                int frameIndex,
                int frameCount)
            {
                AssetPath = assetPath;
                Clip = clip;
                StateName = stateName;
                Width = width;
                Height = height;
                FrameIndex = frameIndex;
                FrameCount = frameCount;
            }
        }

        private static readonly SequenceSpec[] s_sequences =
        {
            new(PlayerClip.Idle, "Idle", 4, 5f, true, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.Run, "Run", 6, 10f, true, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.Jump, "Jump", 2, 10f, false, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.Free),
            new(PlayerClip.Fall, "Fall", 2, 8f, true, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.Free),
            new(PlayerClip.Attack1, "Attack1", 4, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.Attack2, "Attack2", 4, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.Attack3, "Attack3", 4, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.AirAttack, "AirAttack", 4, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Free),
            new(PlayerClip.Dodge, "Dodge", 3, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.SkillLunge, "SkillLunge", 3, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.SkillThrow, "SkillThrow", 3, 12f, false, ActionSpriteWidth, ActionSpriteHeight, AngkorWarLayout.FrameRule.Grounded),
            new(PlayerClip.Hurt, "Hurt", 2, 6f, false, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.Free),
            new(PlayerClip.Down, "Down", 2, 8f, false, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.Free),
        };

        private static readonly CombatSpriteSpec[] s_vfxSprites =
        {
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash1_01.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash1_02.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash1_03.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash2_01.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash2_02.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash2_03.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash3_01.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash3_02.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_Slash3_03.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_SlashAir_01.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_SlashAir_02.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_SlashAir_03.png", ActionSpriteWidth, ActionSpriteHeight, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_HitSpark_01.png", 24, 24, centerPivot: true),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_HitSpark_02.png", 24, 24, centerPivot: true),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_HitSpark_03.png", 24, 24, centerPivot: true),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_DashDust_01.png", 32, 16, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_DashDust_02.png", 32, 16, centerPivot: false),
            new($"{PlayerVfxFolderAssetPath}/SPR_FX_DashDust_03.png", 32, 16, centerPivot: false),
            new(KnifeSpriteAssetPath, 16, 8, centerPivot: true),
        };

        /// <summary>
        /// Expected code-drawn combat VFX sprites under <see cref="PlayerVfxFolderAssetPath"/>.
        /// </summary>
        public static IReadOnlyList<CombatSpriteSpec> VfxSprites => s_vfxSprites;

        /// <summary>
        /// Returns the 3 slash FX asset paths for an attack key (<c>Slash1</c>, <c>Slash2</c>, <c>Slash3</c>, <c>SlashAir</c>).
        /// </summary>
        public static string[] GetSlashFxAssetPaths(string slashKey)
        {
            return new[]
            {
                $"{PlayerVfxFolderAssetPath}/SPR_FX_{slashKey}_01.png",
                $"{PlayerVfxFolderAssetPath}/SPR_FX_{slashKey}_02.png",
                $"{PlayerVfxFolderAssetPath}/SPR_FX_{slashKey}_03.png",
            };
        }

        public static string[] GetHitSparkAssetPaths() => new[]
        {
            $"{PlayerVfxFolderAssetPath}/SPR_FX_HitSpark_01.png",
            $"{PlayerVfxFolderAssetPath}/SPR_FX_HitSpark_02.png",
            $"{PlayerVfxFolderAssetPath}/SPR_FX_HitSpark_03.png",
        };

        public static string[] GetDashDustAssetPaths() => new[]
        {
            $"{PlayerVfxFolderAssetPath}/SPR_FX_DashDust_01.png",
            $"{PlayerVfxFolderAssetPath}/SPR_FX_DashDust_02.png",
            $"{PlayerVfxFolderAssetPath}/SPR_FX_DashDust_03.png",
        };

        /// <summary>
        /// Specification for a non-player combat sprite (props and FX).
        /// </summary>
        public readonly struct CombatSpriteSpec
        {
            public string AssetPath { get; }
            public int Width { get; }
            public int Height { get; }
            public bool CenterPivot { get; }

            public CombatSpriteSpec(string assetPath, int width, int height, bool centerPivot)
            {
                AssetPath = assetPath;
                Width = width;
                Height = height;
                CenterPivot = centerPivot;
            }
        }

        private static readonly CombatSpriteSpec[] s_dummySprites =
        {
            new(DummyIdleSpriteAssetPath, DummyWidth, DummyHeight, centerPivot: false),
            new(DummyHitSpriteAssetPath, DummyWidth, DummyHeight, centerPivot: false),
            new(DummyBurstSpriteAssetPath, DummyWidth, DummyHeight, centerPivot: false),
        };

        /// <summary>
        /// Expected training dummy sprites under <see cref="PropsFolderAssetPath"/>.
        /// </summary>
        public static IReadOnlyList<CombatSpriteSpec> DummySprites => s_dummySprites;

        /// <summary>
        /// Ordered player sprite sequences.
        /// </summary>
        public static IReadOnlyList<SequenceSpec> Sequences => s_sequences;

        /// <summary>
        /// Looks up a player sprite sequence by state name (e.g. <c>"Idle"</c>).
        /// </summary>
        public static bool TryGetSequence(string stateName, out SequenceSpec spec)
        {
            for (var i = 0; i < s_sequences.Length; i++)
            {
                if (string.Equals(s_sequences[i].StateName, stateName, StringComparison.Ordinal))
                {
                    spec = s_sequences[i];
                    return true;
                }
            }

            spec = default;
            return false;
        }

        /// <summary>
        /// Looks up a player sprite sequence by <see cref="PlayerClip"/>.
        /// </summary>
        public static bool TryGetSequence(PlayerClip clip, out SequenceSpec spec)
        {
            for (var i = 0; i < s_sequences.Length; i++)
            {
                if (s_sequences[i].Clip == clip)
                {
                    spec = s_sequences[i];
                    return true;
                }
            }

            spec = default;
            return false;
        }

        /// <summary>
        /// Returns every expected player sprite PNG under <see cref="SpritesFolderAssetPath"/>.
        /// </summary>
        public static IReadOnlyList<ExpectedPng> GetAllExpectedPngs()
        {
            var result = new List<ExpectedPng>(16);
            for (var i = 0; i < s_sequences.Length; i++)
            {
                var seq = s_sequences[i];
                for (var frame = 0; frame < seq.FrameCount; frame++)
                {
                    result.Add(new ExpectedPng(
                        seq.GetFrameAssetPath(frame),
                        seq.Clip,
                        seq.StateName,
                        seq.Width,
                        seq.Height,
                        frame,
                        seq.FrameCount));
                }
            }

            return result;
        }

        /// <summary>
        /// Resolves the project root folder (the parent of <see cref="Application.dataPath"/>).
        /// </summary>
        public static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        /// <summary>
        /// Loads the locked player RGB palette from <see cref="PaletteRelativePath"/>.
        /// </summary>
        public static Color32[] LoadPalette(string projectRoot)
        {
            return LoadPaletteFromRelativePath(projectRoot, PaletteRelativePath);
        }

        /// <summary>
        /// Loads an RGB hex palette from any project-relative path.
        /// </summary>
        public static Color32[] LoadPaletteFromRelativePath(string projectRoot, string paletteRelativePath)
        {
            var palettePath = Path.Combine(projectRoot, paletteRelativePath);
            if (!File.Exists(palettePath))
            {
                throw new FileNotFoundException($"Palette file not found at '{palettePath}'.", palettePath);
            }

            var lines = File.ReadAllLines(palettePath);
            var colors = new List<Color32>(lines.Length);

            for (var i = 0; i < lines.Length; i++)
            {
                var raw = lines[i].Trim();
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }

                if (raw.StartsWith("#", StringComparison.Ordinal))
                {
                    raw = raw.Substring(1);
                }

                if (raw.Length != 6 || !int.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                {
                    throw new FormatException(
                        $"Invalid hex colour '{lines[i]}' at line {i + 1} in '{palettePath}'. Expected RRGGBB.");
                }

                var r = (byte)((rgb >> 16) & 0xFF);
                var g = (byte)((rgb >> 8) & 0xFF);
                var b = (byte)(rgb & 0xFF);
                colors.Add(new Color32(r, g, b, 255));
            }

            return colors.ToArray();
        }

        /// <summary>
        /// Loads the locked player palette as a set of 24-bit packed RGB keys for O(1) validation.
        /// </summary>
        public static HashSet<int> LoadPaletteRgbSet(string projectRoot)
        {
            var colors = LoadPalette(projectRoot);
            var set = new HashSet<int>();
            for (var i = 0; i < colors.Length; i++)
            {
                set.Add(AngkorWarLayout.PackRgb(colors[i]));
            }

            return set;
        }
    }
}
