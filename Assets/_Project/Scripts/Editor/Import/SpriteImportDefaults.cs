using System;
using UnityEditor;
using UnityEngine;

namespace WhereAreU.Editor.Import
{
    /// <summary>
    /// Applies pixel-art (64 PPU, Point filter, uncompressed, no mipmaps) sprite import defaults
    /// on first import for textures placed under <c>Assets/_Project/Art/</c>, and Full Rect mesh,
    /// 4096 max texture size, plus bottom-centre pivot for textures under <c>Assets/_Project/Art/Backgrounds/</c>.
    /// </summary>
    public sealed class SpriteImportDefaults : AssetPostprocessor
    {
        private const string ArtRootPrefix = "Assets/_Project/Art/";
        private const string BackgroundsRootPrefix = "Assets/_Project/Art/Backgrounds/";
        private const string PlayerSpritesRootPrefix = "Assets/_Project/Art/Sprites/Player/";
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

            if (normalizedPath.StartsWith(BackgroundsRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                importer.maxTextureSize = BackgroundsMaxTextureSize;
                ApplyFullRectBottomCenter(importer);
            }
            else if (normalizedPath.StartsWith(PlayerSpritesRootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                ApplyFullRectBottomCenter(importer);
            }
        }

        private static void ApplyFullRectBottomCenter(TextureImporter importer)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            settings.spritePivot = new Vector2(0.5f, 0f);
            importer.SetTextureSettings(settings);
        }
    }
}
