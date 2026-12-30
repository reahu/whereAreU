using System;
using UnityEditor;
using UnityEngine;

namespace WhereAreU.Editor.Import
{
    /// <summary>
    /// Applies pixel-art (64 PPU, Point filter, uncompressed, no mipmaps) sprite import defaults
    /// on first import for textures placed under <c>Assets/_Project/Art/</c>, and Full Rect mesh,
    /// 4096 max texture size, plus bottom-centre pivot for textures under <c>Assets/_Project/Art/Backgrounds/</c>
    /// and <c>Assets/_Project/Art/Cutscenes/</c>.
    /// </summary>
    public sealed class SpriteImportDefaults : AssetPostprocessor
    {
        private const string ArtRootPrefix = "Assets/_Project/Art/";
        private const string BackgroundsRootPrefix = "Assets/_Project/Art/Backgrounds/";
        private const string PlayerSpritesRootPrefix = "Assets/_Project/Art/Sprites/Player/";
        private const string PropsSpritesRootPrefix = "Assets/_Project/Art/Sprites/Props/";
        private const string StorySpritesRootPrefix = "Assets/_Project/Art/Sprites/Story/";
        private const string EnemySpritesRootPrefix = "Assets/_Project/Art/Sprites/Enemies/";
        private const string CutscenesRootPrefix = "Assets/_Project/Art/Cutscenes/";
        private const string PlayerVfxRootPrefix = "Assets/_Project/Art/VFX/Player/";
        private const float DefaultPixelsPerUnit = 64f;
        private const int BackgroundsMaxTextureSize = 4096;

        private void OnPreprocessTexture()
        {
            if (!assetImporter.importSettingsMissing)
            {
                return;
            }

            var normalizedPath = assetPath.Replace('\\', '/');
            if (!normalizedPath.StartsWith(ArtRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = DefaultPixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            if (normalizedPath.StartsWith(BackgroundsRootPrefix, StringComparison.OrdinalIgnoreCase) ||
                normalizedPath.StartsWith(CutscenesRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                importer.maxTextureSize = BackgroundsMaxTextureSize;
                ApplyFullRectPivot(importer, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            }
            else if (normalizedPath.StartsWith(PlayerSpritesRootPrefix, StringComparison.OrdinalIgnoreCase) ||
                     normalizedPath.StartsWith(PropsSpritesRootPrefix, StringComparison.OrdinalIgnoreCase) ||
                     normalizedPath.StartsWith(StorySpritesRootPrefix, StringComparison.OrdinalIgnoreCase) ||
                     normalizedPath.StartsWith(EnemySpritesRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                ApplyFullRectPivot(importer, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            }
            else if (normalizedPath.StartsWith(PlayerVfxRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var fileName = System.IO.Path.GetFileName(normalizedPath);
                var isCentered = fileName.StartsWith("SPR_FX_HitSpark", StringComparison.OrdinalIgnoreCase) ||
                                 fileName.StartsWith("SPR_FX_Knife", StringComparison.OrdinalIgnoreCase);
                if (isCentered)
                {
                    ApplyFullRectPivot(importer, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
                }
                else
                {
                    ApplyFullRectPivot(importer, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
                }
            }
        }

        private static void ApplyFullRectPivot(TextureImporter importer, SpriteAlignment alignment, Vector2 pivot)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)alignment;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
        }
    }
}
