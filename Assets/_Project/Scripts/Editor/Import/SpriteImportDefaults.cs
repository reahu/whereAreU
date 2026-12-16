using System;
using UnityEditor;
using UnityEngine;

namespace WhereAreU.Editor.Import
{
    /// <summary>
    /// Applies pixel-art (32 PPU, Point filter, uncompressed, no mipmaps) sprite import defaults
    /// on first import for textures placed under <c>Assets/_Project/Art/</c>.
    /// </summary>
    public sealed class SpriteImportDefaults : AssetPostprocessor
    {
        private const string ArtRootPrefix = "Assets/_Project/Art/";
        private const float DefaultPixelsPerUnit = 32f;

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
            importer.spritePixelsPerUnit = DefaultPixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
