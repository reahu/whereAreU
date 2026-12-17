using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Editor.Backdrop
{
    /// <summary>
    /// Single source of truth for the Angkor War parallax backdrop: layer specifications,
    /// unit/FX sprite sequences, asset paths, and locked palette loading.
    /// </summary>
    public static class AngkorWarLayout
    {
        public const int PixelsPerUnit = 64;
        public const int ReferenceResolutionX = 1280;
        public const int ReferenceResolutionY = 720;
        public const float ReferenceViewWidthUnits = 20f;
        public const float ReferenceViewHeightUnits = 11.25f;

        public const string ArtRootAssetPath = "Assets/_Project/Art/Backgrounds/AngkorWar";
        public const string LayersFolderAssetPath = "Assets/_Project/Art/Backgrounds/AngkorWar/Layers";
        public const string UnitsFolderAssetPath = "Assets/_Project/Art/Backgrounds/AngkorWar/Units";
        public const string FxFolderAssetPath = "Assets/_Project/Art/Backgrounds/AngkorWar/FX";
        public const string PaletteRelativePath = "ArtSource/AngkorWar/palette.hex";

        public const string PrefabAssetPath = "Assets/_Project/Prefabs/Environment/PF_Backdrop_AngkorWar.prefab";
        public const string AtlasAssetPath = "Assets/_Project/Art/Backgrounds/AngkorWar/ATLAS_AngkorWar.spriteatlasv2";
        public const string SandboxSceneAssetPath = "Assets/_Project/Scenes/Sandbox/Sandbox_AngkorWar.unity";
        public const string EmberSpriteAssetPath = "Assets/_Project/Art/Backgrounds/AngkorWar/FX/SPR_AngkorWar_Ember.png";

        /// <summary>
        /// Specification for a single parallax layer child in <c>PF_Backdrop_AngkorWar</c>.
        /// </summary>
        public readonly struct LayerSpec
        {
            public string Id { get; }
            public string ChildName { get; }
            public string SortingLayer { get; }
            public int SortingOrder { get; }
            public Vector2 Follow { get; }
            public int Width { get; }
            public int Height { get; }
            public bool LoopX { get; }
            public float AutoScrollX { get; }
            public float RendererAlpha { get; }
            public Vector2 DefaultLocalPosition { get; }
            public string FillHex { get; }

            public bool HasLayerSprite => Width > 0 && Height > 0;
            public bool HasFill => !string.IsNullOrEmpty(FillHex);

            public string AssetPath => HasLayerSprite
                ? $"{LayersFolderAssetPath}/SPR_AngkorWar_{ChildName}.png"
                : string.Empty;

            public LayerSpec(
                string id,
                string childName,
                string sortingLayer,
                int sortingOrder,
                Vector2 follow,
                int width,
                int height,
                bool loopX,
                float autoScrollX,
                Vector2 defaultLocalPosition,
                string fillHex = null,
                float rendererAlpha = 1f)
            {
                Id = id;
                ChildName = childName;
                SortingLayer = sortingLayer;
                SortingOrder = sortingOrder;
                Follow = follow;
                Width = width;
                Height = height;
                LoopX = loopX;
                AutoScrollX = autoScrollX;
                DefaultLocalPosition = defaultLocalPosition;
                FillHex = fillHex;
                RendererAlpha = rendererAlpha;
            }
        }

        /// <summary>
        /// Specification for a unit or FX sprite sequence (one PNG per frame).
        /// </summary>
        public readonly struct SpriteSequenceSpec
        {
            public string Key { get; }
            public string FolderAssetPath { get; }
            public int FrameCount { get; }
            public int Width { get; }
            public int Height { get; }
            public bool IsUnit { get; }

            public SpriteSequenceSpec(
                string key,
                string folderAssetPath,
                int frameCount,
                int width,
                int height,
                bool isUnit)
            {
                Key = key;
                FolderAssetPath = folderAssetPath;
                FrameCount = frameCount;
                Width = width;
                Height = height;
                IsUnit = isUnit;
            }

            /// <summary>
            /// Returns the asset path for a 0-based frame index. Multi-frame sequences use 1-based <c>_NN</c> suffixes.
            /// </summary>
            public string GetFrameAssetPath(int frameIndex)
            {
                if (frameIndex < 0 || frameIndex >= FrameCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(frameIndex));
                }

                return FrameCount == 1
                    ? $"{FolderAssetPath}/SPR_AngkorWar_{Key}.png"
                    : $"{FolderAssetPath}/SPR_AngkorWar_{Key}_{frameIndex + 1:D2}.png";
            }
        }

        /// <summary>
        /// Flattened description of an expected PNG file under <see cref="ArtRootAssetPath"/>.
        /// </summary>
        public readonly struct ExpectedPng
        {
            public string AssetPath { get; }
            public int Width { get; }
            public int Height { get; }
            public string Category { get; }
            public string Key { get; }
            public int FrameIndex { get; }
            public int FrameCount { get; }

            public ExpectedPng(
                string assetPath,
                int width,
                int height,
                string category,
                string key,
                int frameIndex,
                int frameCount)
            {
                AssetPath = assetPath;
                Width = width;
                Height = height;
                Category = category;
                Key = key;
                FrameIndex = frameIndex;
                FrameCount = frameCount;
            }
        }

        private static readonly string[] s_requiredArtFolders =
        {
            LayersFolderAssetPath,
            UnitsFolderAssetPath,
            FxFolderAssetPath,
        };

        private static readonly LayerSpec[] s_layers =
        {
            new("L0", "Sky", SortingLayers.Background, -100, new Vector2(1f, 1f), 1280, 720, false, 0f, new Vector2(0f, -5.625f)),
            new("L1", "FarSmoke", SortingLayers.Background, -90, new Vector2(0.97f, 1f), 2560, 360, true, -0.15f, new Vector2(0f, -1.5f)),
            new("L2", "Temple", SortingLayers.Background, -80, new Vector2(0.92f, 0.97f), 2048, 576, false, 0f, new Vector2(3f, -4.9f), "7a3f2d"),
            new("L3", "Moat", SortingLayers.Background, -70, new Vector2(0.85f, 0.95f), 1280, 256, true, 0f, new Vector2(0f, -4.5f), "1f2a3a"),
            new("L4", "FarArmies", SortingLayers.Background, -60, new Vector2(0.75f, 0.9f), 0, 0, false, 0f, new Vector2(0f, -3.4f)),
            new("L5", "BattleLine", SortingLayers.Background, -50, new Vector2(0.6f, 0.85f), 0, 0, false, 0f, new Vector2(0f, -3.8f)),
            new("L6", "GroundHaze", SortingLayers.Background, -40, new Vector2(0.5f, 0.8f), 1280, 192, true, 0f, new Vector2(0f, -5.625f), "262029"),
            new("F1", "NearSmoke", SortingLayers.Foreground, 0, new Vector2(-0.15f, 0f), 1280, 360, true, -0.4f, new Vector2(0f, -5f), null, 0.3f),
            new("F2", "Embers", SortingLayers.Effects, 0, new Vector2(1f, 1f), 0, 0, false, 0f, Vector2.zero),
        };

        private static readonly SpriteSequenceSpec[] s_units =
        {
            new("KhmerSpear_Fight", UnitsFolderAssetPath, 4, 48, 48, true),
            new("SiamSpear_Fight", UnitsFolderAssetPath, 4, 48, 48, true),
            new("KhmerArcher_Shoot", UnitsFolderAssetPath, 4, 48, 48, true),
            new("SiamArcher_Shoot", UnitsFolderAssetPath, 4, 48, 48, true),
            new("KhmerElephant_Walk", UnitsFolderAssetPath, 6, 112, 112, true),
            new("SiamElephant_Walk", UnitsFolderAssetPath, 6, 112, 112, true),
            new("KhmerBallista_Idle", UnitsFolderAssetPath, 4, 112, 112, true),
            new("KhmerElephantFar_Walk", UnitsFolderAssetPath, 4, 56, 56, true),
            new("SiamElephantFar_Walk", UnitsFolderAssetPath, 4, 56, 56, true),
            new("KhmerRow_March", UnitsFolderAssetPath, 4, 192, 32, true),
            new("SiamRow_March", UnitsFolderAssetPath, 4, 192, 32, true),
            new("KhmerBanner_Wave", UnitsFolderAssetPath, 4, 32, 64, true),
            new("SiamBanner_Wave", UnitsFolderAssetPath, 4, 32, 64, true),
        };

        private static readonly SpriteSequenceSpec[] s_fx =
        {
            new("Fire_Wall", FxFolderAssetPath, 6, 48, 64, false),
            new("Arrow", FxFolderAssetPath, 1, 6, 2, false),
            new("Ember", FxFolderAssetPath, 1, 2, 2, false),
            new("SmokePuff", FxFolderAssetPath, 1, 16, 16, false),
        };

        /// <summary>
        /// Asset-relative art subfolders required for Angkor War backdrop sprites.
        /// </summary>
        public static IReadOnlyList<string> RequiredArtFolders => s_requiredArtFolders;

        /// <summary>
        /// Ordered parallax layer specifications.
        /// </summary>
        public static IReadOnlyList<LayerSpec> Layers => s_layers;

        /// <summary>
        /// Unit sprite sequences for L4 and L5 armies.
        /// </summary>
        public static IReadOnlyList<SpriteSequenceSpec> Units => s_units;

        /// <summary>
        /// FX sprite sequences (fire flipbooks and particle sprites).
        /// </summary>
        public static IReadOnlyList<SpriteSequenceSpec> Fx => s_fx;

        /// <summary>
        /// Returns every expected PNG asset under <see cref="ArtRootAssetPath"/>.
        /// </summary>
        public static IReadOnlyList<ExpectedPng> GetAllExpectedPngs()
        {
            var result = new List<ExpectedPng>(71);

            for (var i = 0; i < s_layers.Length; i++)
            {
                var layer = s_layers[i];
                if (!layer.HasLayerSprite)
                {
                    continue;
                }

                result.Add(new ExpectedPng(
                    layer.AssetPath,
                    layer.Width,
                    layer.Height,
                    "Layer",
                    layer.ChildName,
                    0,
                    1));
            }

            AppendSequences(result, s_units, "Unit");
            AppendSequences(result, s_fx, "FX");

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
        /// Loads the locked RGB palette from <see cref="PaletteRelativePath"/>.
        /// </summary>
        public static Color32[] LoadPalette(string projectRoot)
        {
            var palettePath = Path.Combine(projectRoot, PaletteRelativePath);
            if (!File.Exists(palettePath))
            {
                throw new FileNotFoundException($"Angkor War palette file not found at '{palettePath}'.", palettePath);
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
        /// Packs an opaque RGB colour into a 24-bit integer key (<c>0xRRGGBB</c>).
        /// </summary>
        public static int PackRgb(Color32 color)
        {
            return (color.r << 16) | (color.g << 8) | color.b;
        }

        /// <summary>
        /// Loads the locked palette as a set of 24-bit packed RGB keys for O(1) validation.
        /// </summary>
        public static HashSet<int> LoadPaletteRgbSet(string projectRoot)
        {
            var colors = LoadPalette(projectRoot);
            var set = new HashSet<int>();
            for (var i = 0; i < colors.Length; i++)
            {
                set.Add(PackRgb(colors[i]));
            }

            return set;
        }

        private static void AppendSequences(
            List<ExpectedPng> target,
            SpriteSequenceSpec[] sequences,
            string category)
        {
            for (var i = 0; i < sequences.Length; i++)
            {
                var seq = sequences[i];
                for (var frame = 0; frame < seq.FrameCount; frame++)
                {
                    target.Add(new ExpectedPng(
                        seq.GetFrameAssetPath(frame),
                        seq.Width,
                        seq.Height,
                        category,
                        seq.Key,
                        frame,
                        seq.FrameCount));
                }
            }
        }
    }
}
