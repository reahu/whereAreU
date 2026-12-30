using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Common;
using WhereAreU.Core.Save;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Enemies;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Checks the spearman, hazard, lamp, their art and <c>Sandbox_Combat</c> for mistakes an edit could introduce.
    /// </summary>
    public sealed class DangerContentTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Combat.unity";
        private const string PlayerPath = "Assets/_Project/Prefabs/Characters/PF_Player.prefab";
        private const string SpearmanPath = "Assets/_Project/Prefabs/Characters/PF_Spearman.prefab";
        private const string StakesPath = "Assets/_Project/Prefabs/Environment/PF_Stakes.prefab";
        private const string CheckpointPath = "Assets/_Project/Prefabs/Environment/PF_Checkpoint.prefab";
        private const string ConfigPath = "Assets/_Project/Data/Config/SpearmanConfig_Default.asset";
        private const string PlayerConfigPath = "Assets/_Project/Data/Config/PlayerCombatConfig_Default.asset";
        private const float PixelsPerUnit = 64f;

        private static readonly string[] s_artFolders =
        {
            "Assets/_Project/Art/Sprites/Enemies",
            "Assets/_Project/Art/Sprites/Props",
            "Assets/_Project/Art/UI",
        };

        [Test]
        public void SpearmanConfig_KeepsTheFightFair()
        {
            var config = Load<SpearmanConfig>(ConfigPath);
            var settings = config.Settings;
            Assert.That(settings.WindupSeconds, Is.GreaterThanOrEqualTo(0.4f), "The warning is too short to react to.");

            var combat = Load<PlayerCombatConfig>(PlayerConfigPath);
            var comboSeconds = 0f;
            for (var step = 1; step <= 3; step++)
            {
                var attack = combat.GetAttackSpec(step);
                comboSeconds += attack.StartupSeconds + attack.ActiveSeconds + attack.HitStopSeconds;
            }

            Assert.That(settings.RecoverSeconds, Is.GreaterThan(comboSeconds), "One dodge must earn one full combo.");

            var spearReach = config.SpearOffset.x + config.SpearSize.x * 0.5f;
            Assert.That(spearReach, Is.GreaterThan(settings.AttackRange - 0.4f), "He would start attacks that cannot reach.");
        }

        [Test]
        public void SpearmanPrefab_NeverBlocksThePlayerAndHasAllFrames()
        {
            var prefab = Load<GameObject>(SpearmanPath);
            Assert.That(prefab.layer, Is.EqualTo(Layers.Enemy));

            var body = prefab.GetComponent<Rigidbody2D>();
            Assert.That(body.excludeLayers.value & Layers.Mask(Layers.Player), Is.Not.Zero, "Touching him must not matter.");
            Assert.That(body.excludeLayers.value & Layers.Mask(Layers.World), Is.Zero, "He must stand on the ground.");

            var animator = new SerializedObject(prefab.GetComponent<SpearmanAnimator>());
            foreach (var clip in new[] { "_idle", "_walk", "_windup", "_thrust", "_recover", "_hurt", "_down" })
            {
                var frames = animator.FindProperty(clip);
                Assert.That(frames.arraySize, Is.GreaterThan(0), clip);
                for (var i = 0; i < frames.arraySize; i++)
                {
                    Assert.That(frames.GetArrayElementAtIndex(i).objectReferenceValue != null, Is.True, $"{clip}[{i}]");
                }
            }
        }

        [Test]
        public void OneFullCombo_BeatsASpearman()
        {
            var combat = Load<PlayerCombatConfig>(PlayerConfigPath);
            var comboDamage = Enumerable.Range(1, 3).Sum(step => combat.GetAttackSpec(step).Damage);
            var health = new SerializedObject(Load<GameObject>(SpearmanPath).GetComponent<Health>());
            Assert.That(health.FindProperty("_max").intValue, Is.EqualTo(comboDamage));
        }

        [Test]
        public void PlayerPrefab_HasFiveHearts()
        {
            var prefab = Load<GameObject>(PlayerPath);
            Assert.That(prefab.GetComponent<PlayerVitals>() != null, Is.True);
            var health = new SerializedObject(prefab.GetComponent<Health>());
            Assert.That(health.FindProperty("_max").intValue, Is.EqualTo(5));
        }

        [TestCase(StakesPath, typeof(Hazard))]
        [TestCase(CheckpointPath, typeof(Checkpoint))]
        public void TouchPrefab_IsATrigger(string path, Type component)
        {
            var prefab = Load<GameObject>(path);
            Assert.That(prefab.layer, Is.EqualTo(Layers.Trigger));
            Assert.That(prefab.GetComponent<Collider2D>().isTrigger, Is.True);
            Assert.That(prefab.GetComponent(component) != null, Is.True);
        }

        [Test]
        public void Art_IsSharpPixelArt()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", s_artFolders);
            Assert.That(guids, Is.Not.Empty);
            foreach (var path in guids.Select(AssetDatabase.GUIDToAssetPath))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(PixelsPerUnit), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True, path);
                    Assert.That(texture.GetPixels32().All(pixel => pixel.a is 0 or 255), Is.True, $"{path} has half transparent pixels.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }
        }

        [Test]
        public void SandboxCombat_IsLitAndLampNamesAreUnique()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                var light = roots.SelectMany(root => root.GetComponentsInChildren<Light2D>())
                    .Single(found => found.lightType == Light2D.LightType.Global);
                Assert.That(light.targetSortingLayers, Is.EquivalentTo(SortingLayer.layers.Select(layer => layer.id)));

                var lamps = roots.SelectMany(root => root.GetComponentsInChildren<Checkpoint>()).Select(lamp => lamp.name).ToArray();
                Assert.That(lamps, Has.Length.EqualTo(2));
                Assert.That(lamps, Is.Unique);
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<Spearman>()).Count(), Is.EqualTo(1));
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<Hazard>()).Count(), Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void GameProgress_IsSavedAndReadBack()
        {
            var folder = Path.Combine(Path.GetTempPath(), "WhereAreU_ProgressTests_" + Guid.NewGuid().ToString("N"));
            try
            {
                var saves = new JsonSaveService(folder);
                saves.Save(GameProgress.SlotName, new GameProgress("Level_01", "Checkpoint_02"));

                Assert.That(saves.TryLoad<GameProgress>(GameProgress.SlotName, out var loaded), Is.True);
                Assert.That(loaded.Scene, Is.EqualTo("Level_01"));
                Assert.That(loaded.CheckpointId, Is.EqualTo("Checkpoint_02"));
                Assert.That(loaded.Version, Is.EqualTo(GameProgress.CurrentVersion));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, recursive: true);
                }
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset != null, Is.True, $"Missing {path}.");
            return asset;
        }
    }
}
