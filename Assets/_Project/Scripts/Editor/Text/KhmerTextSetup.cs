using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace WhereAreU.Editor.Text
{
    /// <summary>
    /// Creates the Khmer font assets and the <c>Sandbox_KhmerText</c> scene used to check Khmer rendering by eye.
    /// Every step runs only when its asset is missing.
    /// </summary>
    internal static class KhmerTextSetup
    {
        internal const string RegularFontPath = "Assets/_Project/Art/Fonts/NotoSansKhmer-Regular.ttf";
        internal const string BoldFontPath = "Assets/_Project/Art/Fonts/NotoSansKhmer-Bold.ttf";
        internal const string RegularFontAssetPath = "Assets/_Project/Art/Fonts/FA_NotoSansKhmer_Regular.asset";
        internal const string BoldFontAssetPath = "Assets/_Project/Art/Fonts/FA_NotoSansKhmer_Bold.asset";
        internal const string TestScreenPath = "Assets/_Project/UI/Dev/KhmerTextTest.uxml";
        internal const string TestScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_KhmerText.unity";

        private const int SamplingPointSize = 90;
        private const int AtlasPadding = 9;
        private const int AtlasSize = 1024;
        private const int BoldWeightIndex = 7;
        private const float TestScreenSortingOrder = 100f;

        /// <summary>
        /// Creates the regular and bold dynamic font assets. Returns the number created.
        /// </summary>
        internal static int EnsureFontAssets()
        {
            var created = 0;
            var bold = EnsureFontAsset(BoldFontPath, BoldFontAssetPath, ref created);
            var regular = EnsureFontAsset(RegularFontPath, RegularFontAssetPath, ref created);

            if (regular != null && bold != null && regular.fontWeightTable[BoldWeightIndex].regularTypeface != bold)
            {
                regular.fontWeightTable[BoldWeightIndex].regularTypeface = bold;
                EditorUtility.SetDirty(regular);
            }

            return created;
        }

        /// <summary>
        /// Creates the Khmer text test scene. Returns true when the scene was created.
        /// </summary>
        internal static bool EnsureTestScene(string panelSettingsPath)
        {
            if (File.Exists(TestScenePath))
            {
                return false;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<UnityEngine.Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;

            var document = new GameObject("KhmerTextTest").AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(TestScreenPath);
            document.sortingOrder = TestScreenSortingOrder;

            EditorSceneManager.SaveScene(scene, TestScenePath);
            return true;
        }

        private static FontAsset EnsureFontAsset(string fontPath, string fontAssetPath, ref int created)
        {
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(fontAssetPath);
            if (existing != null)
            {
                return existing;
            }

            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null)
            {
                throw new FileNotFoundException("Khmer font file is missing.", fontPath);
            }

            var fontAsset = FontAsset.CreateFontAsset(
                font,
                SamplingPointSize,
                AtlasPadding,
                GlyphRenderMode.SDFAA,
                AtlasSize,
                AtlasSize,
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);
            fontAsset.name = Path.GetFileNameWithoutExtension(fontAssetPath);
            AssetDatabase.CreateAsset(fontAsset, fontAssetPath);

            fontAsset.material.name = $"{fontAsset.name} Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            for (var i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                fontAsset.atlasTextures[i].name = $"{fontAsset.name} Atlas {i}";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[i], fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            created++;
            return fontAsset;
        }
    }
}
