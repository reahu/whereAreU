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
        public const int StandingFigureHeight = 54;

        public const string SpritesFolderAssetPath = "Assets/_Project/Art/Sprites/Player";
        public const string PaletteRelativePath = "ArtSource/Player/palette.hex";
        public const string ManifestRelativePath = "ArtSource/Player/manifest.json";
        public const string SourceRootRelativePath = "ArtSource/Player";
        public const string PlayerPrefabAssetPath = "Assets/_Project/Prefabs/Characters/PF_Player.prefab";
        public const string VisualChildName = "Visual";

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
            new(PlayerClip.Idle, "Idle", 4, 5f, true, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.None),
            new(PlayerClip.Run, "Run", 6, 10f, true, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.None),
            new(PlayerClip.Jump, "Jump", 2, 10f, false, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.None),
            new(PlayerClip.Fall, "Fall", 2, 8f, true, SpriteWidth, SpriteHeight, AngkorWarLayout.FrameRule.None),
        };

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
