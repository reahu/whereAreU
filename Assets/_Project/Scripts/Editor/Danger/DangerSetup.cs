using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Story;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Enemies;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Editor.Danger
{
    /// <summary>
    /// Creates the spearman, the stakes, the lamp and the practice scene <c>Sandbox_Combat</c>.
    /// Every part is made once and never overwritten, so it can be changed freely in the Editor.
    /// </summary>
    internal static class DangerSetup
    {
        internal const string SpearmanConfigPath = "Assets/_Project/Data/Config/SpearmanConfig_Default.asset";
        internal const string SpearmanPrefabPath = "Assets/_Project/Prefabs/Characters/PF_Spearman.prefab";
        internal const string StakesPrefabPath = "Assets/_Project/Prefabs/Environment/PF_Stakes.prefab";
        internal const string CheckpointPrefabPath = "Assets/_Project/Prefabs/Environment/PF_Checkpoint.prefab";
        internal const string CombatScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Combat.unity";
        internal const string EnemySpritesFolder = "Assets/_Project/Art/Sprites/Enemies";
        internal const string PropsFolder = "Assets/_Project/Art/Sprites/Props";

        private const int PlayerHearts = 5;
        private const int SpearmanHealth = 4;
        private const float SpearmanGravityScale = 5f;

        /// <summary>
        /// Creates everything that is missing. Returns the number of assets created.
        /// </summary>
        internal static int EnsureAll(string cameraRigPrefabPath, string playerPrefabPath)
        {
            var created = 0;
            created += EnsureSpearmanConfig() ? 1 : 0;
            created += EnsurePrefab(SpearmanPrefabPath, BuildSpearman) ? 1 : 0;
            created += EnsurePrefab(StakesPrefabPath, BuildStakes) ? 1 : 0;
            created += EnsurePrefab(CheckpointPrefabPath, BuildCheckpoint) ? 1 : 0;
            created += EnsureCombatScene(cameraRigPrefabPath, playerPrefabPath) ? 1 : 0;
            return created;
        }

        /// <summary>
        /// Gives the player prefab hearts. Returns true when something was added.
        /// </summary>
        internal static bool EnsurePlayerCanBeHurt(GameObject player)
        {
            var isModified = false;
            if (!player.TryGetComponent<Health>(out _))
            {
                SetMaxHealth(player.AddComponent<Health>(), PlayerHearts);
                isModified = true;
            }

            if (!player.TryGetComponent<PlayerVitals>(out _))
            {
                player.AddComponent<PlayerVitals>();
                isModified = true;
            }

            return isModified;
        }

        private static bool EnsureSpearmanConfig()
        {
            if (AssetDatabase.LoadAssetAtPath<SpearmanConfig>(SpearmanConfigPath) != null)
            {
                return false;
            }

            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SpearmanConfig>(), SpearmanConfigPath);
            return true;
        }

        private static bool EnsurePrefab(string path, System.Action<GameObject> build)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                return false;
            }

            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                build(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildSpearman(GameObject root)
        {
            root.layer = Layers.Enemy;

            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = SpearmanGravityScale;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;

            // He stands on the ground but never blocks the player: only the spear is dangerous.
            body.excludeLayers = ~Layers.Mask(Layers.World);

            var collider = root.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.55f, 0.86f);
            collider.offset = new Vector2(0f, 0.43f);

            SetMaxHealth(root.AddComponent<Health>(), SpearmanHealth);

            var spearman = new SerializedObject(root.AddComponent<Spearman>());
            spearman.FindProperty("_config").objectReferenceValue = LoadRequired<SpearmanConfig>(SpearmanConfigPath);
            spearman.ApplyModifiedPropertiesWithoutUndo();

            var idle = LoadFrames("Idle");
            var visual = AddSprite("Visual", root.transform, idle[0], Vector2.zero, SortingLayers.Characters, -1);
            var markSprite = LoadRequired<Sprite>($"{EnemySpritesFolder}/SPR_Enemy_NoticeMark_01.png");
            var mark = AddSprite("NoticeMark", root.transform, markSprite, new Vector2(0f, 1.05f), SortingLayers.Effects, 0);
            mark.enabled = false;

            var animator = new SerializedObject(root.AddComponent<SpearmanAnimator>());
            animator.FindProperty("_renderer").objectReferenceValue = visual;
            animator.FindProperty("_noticeMark").objectReferenceValue = mark;
            WriteFrames(animator, "_idle", idle);
            WriteFrames(animator, "_walk", LoadFrames("Walk"));
            WriteFrames(animator, "_windup", LoadFrames("Windup"));
            WriteFrames(animator, "_thrust", LoadFrames("Thrust"));
            WriteFrames(animator, "_recover", LoadFrames("Recover"));
            WriteFrames(animator, "_hurt", LoadFrames("Hurt"));
            WriteFrames(animator, "_down", LoadFrames("Down"));
            animator.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildStakes(GameObject root)
        {
            root.layer = Layers.Trigger;
            var sprite = LoadRequired<Sprite>($"{PropsFolder}/SPR_Hazard_Stakes_01.png");
            AddSprite("Visual", root.transform, sprite, Vector2.zero, SortingLayers.World, 1);

            // Smaller than the picture, so a near miss is a miss.
            var trigger = root.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(0.8f, 0.3f);
            trigger.offset = new Vector2(0f, 0.15f);
            root.AddComponent<Hazard>();
        }

        private static void BuildCheckpoint(GameObject root)
        {
            root.layer = Layers.Trigger;
            var unlit = LoadRequired<Sprite>($"{PropsFolder}/SPR_Checkpoint_Lamp_Unlit_01.png");
            var visual = AddSprite("Visual", root.transform, unlit, Vector2.zero, SortingLayers.World, 0);

            var trigger = root.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1f, 2f);
            trigger.offset = new Vector2(0f, 1f);

            var checkpoint = new SerializedObject(root.AddComponent<Checkpoint>());
            checkpoint.FindProperty("_renderer").objectReferenceValue = visual;
            checkpoint.FindProperty("_unlit").objectReferenceValue = unlit;
            checkpoint.FindProperty("_lit").objectReferenceValue = LoadRequired<Sprite>($"{PropsFolder}/SPR_Checkpoint_Lamp_Lit_01.png");
            checkpoint.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool EnsureCombatScene(string cameraRigPrefabPath, string playerPrefabPath)
        {
            if (File.Exists(CombatScenePath))
            {
                return false;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // The same evening light as the courtyard in Level_01.
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = OpeningCutsceneScript.FireNight;
            OpeningCutsceneSetup.LightEverySortingLayer(light);

            OpeningCutsceneSetup.BuildCourtyard();
            OpeningCutsceneSetup.BuildCameraRig(cameraRigPrefabPath, OpeningCutsceneSetup.BuildCameraBounds());

            Spawn(playerPrefabPath, "PF_Player", new Vector2(-14f, 0.5f));
            Spawn(CheckpointPrefabPath, "Checkpoint_01", new Vector2(-11f, 0f));
            Spawn(StakesPrefabPath, "Stakes_01", new Vector2(-6f, 0f));
            Spawn(CheckpointPrefabPath, "Checkpoint_02", new Vector2(-2.5f, 0f));
            Spawn(SpearmanPrefabPath, "Spearman_01", new Vector2(8f, 0f));

            EditorSceneManager.SaveScene(scene, CombatScenePath);
            return true;
        }

        private static void Spawn(string prefabPath, string name, Vector2 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(LoadRequired<GameObject>(prefabPath));
            instance.name = name;
            instance.transform.position = position;
        }

        private static void SetMaxHealth(Health health, int max)
        {
            var serialized = new SerializedObject(health);
            serialized.FindProperty("_max").intValue = max;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SpriteRenderer AddSprite(
            string name,
            Transform parent,
            Sprite sprite,
            Vector2 localPosition,
            string sortingLayer,
            int sortingOrder)
        {
            var spriteObject = new GameObject(name) { layer = parent.gameObject.layer };
            spriteObject.transform.SetParent(parent, false);
            spriteObject.transform.localPosition = localPosition;
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private static Sprite[] LoadFrames(string clip)
        {
            var frames = new List<Sprite>();
            while (true)
            {
                var path = $"{EnemySpritesFolder}/SPR_Spearman_{clip}_{frames.Count + 1:00}.png";
                if (!File.Exists(path))
                {
                    break;
                }

                frames.Add(LoadRequired<Sprite>(path));
            }

            return frames.Count > 0
                ? frames.ToArray()
                : throw new FileNotFoundException($"No '{clip}' frames for the spearman.", EnemySpritesFolder);
        }

        private static void WriteFrames(SerializedObject target, string field, Sprite[] frames)
        {
            var arrayProp = target.FindProperty(field);
            arrayProp.arraySize = frames.Length;
            for (var i = 0; i < frames.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }
        }

        private static T LoadRequired<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException("Asset needed by the danger setup is missing.", path);
        }
    }
}
