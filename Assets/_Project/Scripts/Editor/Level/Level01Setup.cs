using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhereAreU.Core.Common;
using WhereAreU.Editor.Danger;
using WhereAreU.Editor.Story;
using WhereAreU.Gameplay.Crowd;
using WhereAreU.Gameplay.Level;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Editor.Level
{
    /// <summary>
    /// Idempotent editor setup for <c>Level_01</c> (M3): attaches <see cref="PlayerCall"/> to
    /// <c>PF_Player</c> and builds areas B–F of <c>Level_01.unity</c> once (skipped whenever the
    /// scene already contains a <see cref="LevelExit"/>).
    /// </summary>
    public static class Level01Setup
    {
        internal const float LevelMinX = -20f;
        internal const float LevelMaxX = 175f;
        internal const float StageBottomY = -2f;
        internal const float StageTopY = 11.5f;
        internal const float BackgroundWalkwayY = 3.5f;
        private const string DefaultLevel01Path = "Assets/_Project/Scenes/Levels/Level_01.unity";
        private static readonly Color s_walkwayCrowdTint = new(0.60f, 0.54f, 0.62f, 1f);

        private const string PlaceholderSpritePath = "Assets/_Project/Art/Sprites/SPR_Placeholder_Square.png";
        private const string SkySpritePath = "Assets/_Project/Art/Cutscenes/Opening/SPR_Opening_Courtyard_Sky.png";
        private const string WallSpritePath = "Assets/_Project/Art/Cutscenes/Opening/SPR_Opening_Courtyard_Wall.png";
        private const string StorySpritesFolder = "Assets/_Project/Art/Sprites/Story";

        private static readonly Color s_upperSkyColor = new(51f / 255f, 32f / 255f, 58f / 255f, 1f);
        private static readonly Color s_stoneColor = new(90f / 255f, 74f / 255f, 69f / 255f, 1f);
        private static readonly Color s_stoneTopColor = new(176f / 255f, 154f / 255f, 122f / 255f, 1f);
        private static readonly Color s_canalRecessColor = new(46f / 255f, 38f / 255f, 41f / 255f, 1f);
        private static readonly Color s_pondWaterColor = new(31f / 255f, 42f / 255f, 58f / 255f, 0.88f);
        private static readonly Color s_pondSurfaceColor = new(62f / 255f, 85f / 255f, 104f / 255f, 0.95f);
        private static readonly Color s_roofColor = new(94f / 255f, 42f / 255f, 60f / 255f, 1f);
        private static readonly Color s_roofTrimColor = new(176f / 255f, 154f / 255f, 122f / 255f, 1f);
        private static readonly Color s_pillarColor = new(51f / 255f, 32f / 255f, 58f / 255f, 0.85f);
        private static readonly Color s_gateColor = new(68f / 255f, 57f / 255f, 63f / 255f, 1f);
        private static readonly Color s_gateGlowColor = new(240f / 255f, 102f / 255f, 42f / 255f, 0.30f);

        private static readonly string[] s_crowdLooks = { "StudentA", "StudentB", "StudentC", "Messenger" };

        /// <summary>
        /// Ensures <see cref="PlayerCall"/> is attached to <c>PF_Player.prefab</c>.
        /// Returns true when the component was added.
        /// </summary>
        internal static bool EnsurePlayerCanCall(GameObject player)
        {
            if (player.TryGetComponent<PlayerCall>(out _))
            {
                return false;
            }

            player.AddComponent<PlayerCall>();
            return true;
        }

        /// <summary>
        /// Builds areas B–F and Area A gameplay additions in <c>Level_01.unity</c> once.
        /// Does nothing if the scene already has a <see cref="LevelExit"/>.
        /// </summary>
        internal static bool EnsureLevel01(string scenePath)
        {
            if (!File.Exists(scenePath))
            {
                return false;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (UnityEngine.Object.FindAnyObjectByType<LevelExit>(FindObjectsInactive.Include) != null)
            {
                return false;
            }

            RemoveOldCourtyardRightWall();
            ExpandCameraBounds();

            var root = new GameObject("Level01_Greybox").transform;
            var square = LoadRequired<Sprite>(PlaceholderSpritePath);

            BuildRepeatedBackdrops(root, square);
            BuildAreaA(root);
            BuildAreaB(root, square);
            BuildAreaC(root, square);
            BuildAreaD(root, square);
            BuildAreaE(root, square);
            BuildAreaF(root, square);
            AddWalkwayCrowd(root);

            EditorSceneManager.SaveScene(scene, scenePath);
            return true;
        }

        /// <summary>
        /// One-time batch helper adding the raised background walkway crowd across Areas A–C
        /// (stopping cleanly at x = 85 before quiet Area D) to an existing <c>Level_01.unity</c>.
        /// </summary>
        public static void ApplyWalkwayCrowdBatch()
        {
            var scene = EditorSceneManager.OpenScene(DefaultLevel01Path, OpenSceneMode.Single);
            var existing = UnityEngine.Object.FindObjectsByType<CrowdZone>(FindObjectsInactive.Include);
            for (var i = 0; i < existing.Length; i++)
            {
                if (existing[i].FloorY > 2.5f)
                {
                    EditorApplication.Exit(0);
                    return;
                }
            }

            var rootObj = GameObject.Find("Level01_Greybox");
            var parent = rootObj != null ? rootObj.transform : null;
            AddWalkwayCrowd(parent);

            EditorSceneManager.SaveScene(scene, DefaultLevel01Path);
            EditorApplication.Exit(0);
        }

        /// <summary>
        /// One-time batch helper moving <c>HidingStudent_01</c> to x = 133 so the student hears Call
        /// from every point inside <c>Hint_Call</c>.
        /// </summary>
        public static void MoveHidingStudentTo133Batch()
        {
            var scene = EditorSceneManager.OpenScene(DefaultLevel01Path, OpenSceneMode.Single);
            var student = UnityEngine.Object.FindAnyObjectByType<HidingStudent>(FindObjectsInactive.Include);
            if (student != null)
            {
                var pos = student.transform.position;
                if (!Mathf.Approximately(pos.x, 133f))
                {
                    student.transform.position = new Vector3(133f, pos.y, pos.z);
                    EditorSceneManager.SaveScene(scene, DefaultLevel01Path);
                }
            }

            EditorApplication.Exit(0);
        }

        private static void AddWalkwayCrowd(Transform parent)
        {
            AddCrowdZone(
                "CrowdZone_Walkway",
                parent,
                minX: -20f,
                maxX: 85f,
                floorY: BackgroundWalkwayY,
                maxRunners: 7,
                minSpawnInterval: 0.7f,
                maxSpawnInterval: 1.55f,
                seed: 3141,
                sortingLayerName: SortingLayers.Background,
                sortingOrder: 23,
                runnerScale: 0.84f,
                tint: s_walkwayCrowdTint);
        }

        private static void RemoveOldCourtyardRightWall()
        {
            var courtyard = GameObject.Find("Courtyard");
            if (courtyard == null)
            {
                return;
            }

            var oldWall = courtyard.transform.Find("RightWall");
            if (oldWall != null)
            {
                UnityEngine.Object.DestroyImmediate(oldWall.gameObject);
            }
        }

        private static void ExpandCameraBounds()
        {
            var boundsObject = GameObject.Find("CameraBounds");
            if (boundsObject == null || !boundsObject.TryGetComponent<PolygonCollider2D>(out var polygon))
            {
                return;
            }

            polygon.SetPath(0, new[]
            {
                new Vector2(LevelMinX, StageBottomY),
                new Vector2(LevelMaxX, StageBottomY),
                new Vector2(LevelMaxX, StageTopY),
                new Vector2(LevelMinX, StageTopY),
            });
        }

        private static void BuildRepeatedBackdrops(Transform parent, Sprite square)
        {
            var backdrops = new GameObject("Backdrops").transform;
            backdrops.SetParent(parent, false);

            var skySprite = LoadRequired<Sprite>(SkySpritePath);
            var wallSprite = LoadRequired<Sprite>(WallSpritePath);

            // Repeat the 40-unit courtyard sky and wall across x = 20..180.
            var centers = new[] { 40f, 80f, 120f, 160f };
            for (var i = 0; i < centers.Length; i++)
            {
                var x = centers[i];
                AddSprite($"Sky_{i + 2:00}", backdrops, skySprite, new Vector2(x, -2f), Vector2.one, SortingLayers.Background, 0, Color.white);
                AddSprite($"Wall_{i + 2:00}", backdrops, wallSprite, new Vector2(x, -2f), Vector2.one, SortingLayers.Background, 20, Color.white);
            }

            // Fill upper dusk sky band (y = 9.0..13.5) across the whole level so jumping on the roof never reveals black.
            AddSprite(
                "UpperSkyFill",
                backdrops,
                square,
                new Vector2((LevelMinX + 180f) * 0.5f, 11.25f),
                new Vector2(200f, 4.5f),
                SortingLayers.Background,
                -1,
                s_upperSkyColor);
        }

        private static void BuildAreaA(Transform parent)
        {
            var area = new GameObject("AreaA_LibraryCourtyard").transform;
            area.SetParent(parent, false);

            // Lamp Checkpoint_01 at x = 17.
            SpawnPrefab(DangerSetup.CheckpointPrefabPath, "Checkpoint_01", area, new Vector2(17f, 0f));

            // Thick fleeing crowd across the flat courtyard.
            AddCrowdZone(
                "CrowdZone_AreaA",
                area,
                minX: -20f,
                maxX: 25f,
                floorY: 0f,
                maxRunners: 8,
                minSpawnInterval: 0.45f,
                maxSpawnInterval: 1.05f,
                seed: 1431);

            // Teach Run where Pich gets control (x = 10.2).
            AddHintZone("Hint_Move", area, new Vector2(12f, 2f), new Vector2(8f, 4f), "hint.move", HintAction.Move);
        }

        private static void BuildAreaB(Transform parent, Sprite square)
        {
            var area = new GameObject("AreaB_StorehouseCourt").transform;
            area.SetParent(parent, false);

            // Flat floor from x = 20 to the dry canal at x = 48.
            AddSolidBlock("Floor_B1", area, square, minX: 20f, maxX: 48f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);

            // Dry canal: 3.5 u wide (x = 48..51.5), 1.5 u deep (floor top at y = -1.5), safe and climbable both ways.
            AddSprite("Canal_Recess", area, square, new Vector2(49.75f, -0.75f), new Vector2(3.5f, 1.5f), SortingLayers.World, 2, s_canalRecessColor);
            AddSolidBlock("Floor_CanalBed", area, square, minX: 47.9f, maxX: 51.6f, minY: -3f, maxY: -1.5f, s_stoneColor, s_stoneTopColor);

            // Floor resumes x = 51.5..55.
            AddSolidBlock("Floor_B2", area, square, minX: 51.5f, maxX: 55f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);

            // Three storehouse steps up: 1.5 u, 2.5 u, and 2.75 u (each <= 2.75 u limit).
            AddSolidBlock("Step_150", area, square, minX: 28f, maxX: 31.5f, minY: 0f, maxY: 1.5f, s_stoneColor, s_stoneTopColor);
            AddSolidBlock("Step_250", area, square, minX: 34.5f, maxX: 38f, minY: 0f, maxY: 2.5f, s_stoneColor, s_stoneTopColor);
            AddSolidBlock("Step_275", area, square, minX: 41f, maxX: 44.5f, minY: 0f, maxY: 2.75f, s_stoneColor, s_stoneTopColor);

            // Thin fleeing crowd strictly on the flat part before the first step (x = 20..27.5).
            AddCrowdZone(
                "CrowdZone_AreaB",
                area,
                minX: -20f,
                maxX: 27.5f,
                floorY: 0f,
                maxRunners: 4,
                minSpawnInterval: 1.0f,
                maxSpawnInterval: 2.0f,
                seed: 2042);

            // Teach Jump approaching the first step.
            AddHintZone("Hint_Jump", area, new Vector2(25.5f, 2f), new Vector2(5f, 4f), "hint.jump", HintAction.Jump);
        }

        private static void BuildAreaC(Transform parent, Sprite square)
        {
            var area = new GameObject("AreaC_PondCourt").transform;
            area.SetParent(parent, false);

            // Flat approach x = 55..71.
            AddSolidBlock("Floor_C1", area, square, minX: 55f, maxX: 71f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);

            // One strip of stakes on flat ground, short enough to jump over.
            SpawnPrefab(DangerSetup.StakesPrefabPath, "Stakes_01", area, new Vector2(61f, 0f));

            // Teach Dash before the 6 u pond.
            AddHintZone("Hint_Dash", area, new Vector2(67.5f, 2f), new Vector2(6f, 4f), "hint.dash", HintAction.Dodge);

            // Pond: 6.0 u wide (x = 71..77), 1.5 u deep (safe, non-lethal, climbable both sides).
            AddSprite("Pond_Water", area, square, new Vector2(74f, -0.88f), new Vector2(6f, 1.24f), SortingLayers.World, 2, s_pondWaterColor);
            AddSprite("Pond_Surface", area, square, new Vector2(74f, -0.22f), new Vector2(6f, 0.14f), SortingLayers.Foreground, 1, s_pondSurfaceColor);
            AddSolidBlock("Floor_PondBed", area, square, minX: 70.9f, maxX: 77.1f, minY: -3f, maxY: -1.5f, s_stoneColor, s_stoneTopColor);

            // Floor resumes x = 77..85.
            AddSolidBlock("Floor_C2", area, square, minX: 77f, maxX: 85f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);
        }

        private static void BuildAreaD(Transform parent, Sprite square)
        {
            var area = new GameObject("AreaD_GuardCourt").transform;
            area.SetParent(parent, false);

            // Flat, empty, quiet guard court (no crowd).
            AddSolidBlock("Floor_D", area, square, minX: 85f, maxX: 120f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);

            // Lamp Checkpoint_02 at x = 88.
            SpawnPrefab(DangerSetup.CheckpointPrefabPath, "Checkpoint_02", area, new Vector2(88f, 0f));

            // Teach Attack before the first spearman.
            AddHintZone("Hint_Attack", area, new Vector2(93.5f, 2f), new Vector2(7f, 4f), "hint.attack", HintAction.Attack);

            // First spearman at x = 105.
            SpawnPrefab(DangerSetup.SpearmanPrefabPath, "Spearman_01", area, new Vector2(105f, 0f));
        }

        private static void BuildAreaE(Transform parent, Sprite square)
        {
            var area = new GameObject("AreaE_TwoWays").transform;
            area.SetParent(parent, false);

            // Ground path x = 120..155.
            AddSolidBlock("Floor_E", area, square, minX: 120f, maxX: 155f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);

            // Lamp Checkpoint_03 at x = 122.
            SpawnPrefab(DangerSetup.CheckpointPrefabPath, "Checkpoint_03", area, new Vector2(122f, 0f));

            // Teach Call right before the two ways, within 12 u of the hiding student on the roof.
            AddHintZone("Hint_Call", area, new Vector2(126f, 2f), new Vector2(6f, 4f), "hint.call", HintAction.Call);

            // Ground path: two spearmen 14 u apart (>= 12 u).
            SpawnPrefab(DangerSetup.SpearmanPrefabPath, "Spearman_02", area, new Vector2(134f, 0f));
            SpawnPrefab(DangerSetup.SpearmanPrefabPath, "Spearman_03", area, new Vector2(148f, 0f));

            // Decorative support pillars behind gameplay (no colliders).
            AddSprite("RoofPillar_01", area, square, new Vector2(130f, 2.5f), new Vector2(0.6f, 5.0f), SortingLayers.Background, 25, s_pillarColor);
            AddSprite("RoofPillar_02", area, square, new Vector2(140.5f, 2.5f), new Vector2(0.6f, 5.0f), SortingLayers.Background, 25, s_pillarColor);
            AddSprite("RoofPillar_03", area, square, new Vector2(150.5f, 2.5f), new Vector2(0.6f, 5.0f), SortingLayers.Background, 25, s_pillarColor);

            // Roof path at y = 5.5, reached by two steps of 2.75 u (clearance >= 2.35 u underneath).
            AddSolidBlock("RoofStep_01", area, square, minX: 124.5f, maxX: 128.0f, minY: 2.35f, maxY: 2.75f, s_roofColor, s_roofTrimColor);
            AddSolidBlock("RoofPath", area, square, minX: 129.0f, maxX: 151.5f, minY: 5.0f, maxY: 5.5f, s_roofColor, s_roofTrimColor);

            // Hiding student sitting on the roof (R8): at x = 133 so he hears Call from the entire Hint_Call zone (x = 123..129).
            AddHidingStudent("HidingStudent_01", area, new Vector2(133f, 5.5f));
        }

        private static void BuildAreaF(Transform parent, Sprite square)
        {
            var area = new GameObject("AreaF_OuterGate").transform;
            area.SetParent(parent, false);

            // Empty, calm outer gate court x = 155..176.
            AddSolidBlock("Floor_F", area, square, minX: 155f, maxX: 176f, minY: -3f, maxY: 0f, s_stoneColor, s_stoneTopColor);

            // Decorative outer gate archway at x = 170 (no colliders).
            AddSprite("OuterGate_LeftPillar", area, square, new Vector2(168.4f, 2.75f), new Vector2(0.8f, 5.5f), SortingLayers.Background, 25, s_gateColor);
            AddSprite("OuterGate_RightPillar", area, square, new Vector2(171.6f, 2.75f), new Vector2(0.8f, 5.5f), SortingLayers.Background, 25, s_gateColor);
            AddSprite("OuterGate_Lintel", area, square, new Vector2(170f, 5.8f), new Vector2(4.4f, 0.8f), SortingLayers.Background, 26, s_gateColor);
            AddSprite("OuterGate_Glow", area, square, new Vector2(170f, 2.5f), new Vector2(2.4f, 5.0f), SortingLayers.Background, 24, s_gateGlowColor);

            // Level exit trigger at x = 170.
            var exitObject = new GameObject("LevelExit") { layer = Layers.Trigger };
            exitObject.transform.SetParent(area, false);
            exitObject.transform.position = new Vector3(170f, 0f, 0f);
            var trigger = exitObject.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(2f, 5f);
            trigger.offset = new Vector2(0f, 2.5f);
            exitObject.AddComponent<LevelExit>();

            // New right wall of the level at x = 175.5.
            var wall = new GameObject("RightWall") { layer = Layers.World };
            wall.transform.SetParent(area, false);
            wall.transform.position = new Vector3(175.5f, 6f, 0f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 16f);
        }

        private static void AddSolidBlock(
            string name,
            Transform parent,
            Sprite square,
            float minX,
            float maxX,
            float minY,
            float maxY,
            Color bodyColor,
            Color topColor)
        {
            var width = maxX - minX;
            var height = maxY - minY;
            var center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);

            var block = new GameObject(name) { layer = Layers.World };
            block.transform.SetParent(parent, false);
            block.transform.position = center;
            block.AddComponent<BoxCollider2D>().size = new Vector2(width, height);

            AddSprite("Body", block.transform, square, Vector2.zero, new Vector2(width, height), SortingLayers.World, 5, bodyColor);

            var trimHeight = Mathf.Min(0.14f, height * 0.35f);
            AddSprite(
                "TopEdge",
                block.transform,
                square,
                new Vector2(0f, height * 0.5f - trimHeight * 0.5f),
                new Vector2(width, trimHeight),
                SortingLayers.World,
                6,
                topColor);
        }

        private static void AddHintZone(
            string name,
            Transform parent,
            Vector2 center,
            Vector2 size,
            string textKey,
            HintAction completeAction)
        {
            var zoneObject = new GameObject(name) { layer = Layers.Trigger };
            zoneObject.transform.SetParent(parent, false);
            zoneObject.transform.position = center;

            var collider = zoneObject.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = size;

            var zone = zoneObject.AddComponent<HintZone>();
            var serialized = new SerializedObject(zone);
            serialized.FindProperty("_textKey").stringValue = textKey;
            serialized.FindProperty("_completeAction").enumValueIndex = (int)completeAction;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddCrowdZone(
            string name,
            Transform parent,
            float minX,
            float maxX,
            float floorY,
            int maxRunners,
            float minSpawnInterval,
            float maxSpawnInterval,
            int seed,
            string sortingLayerName = SortingLayers.Characters,
            int sortingOrder = -8,
            float runnerScale = 1f,
            Color? tint = null)
        {
            var zoneObject = new GameObject(name) { layer = 0 };
            if (parent != null)
            {
                zoneObject.transform.SetParent(parent, false);
            }

            var zone = zoneObject.AddComponent<CrowdZone>();
            var serialized = new SerializedObject(zone);
            serialized.FindProperty("_minX").floatValue = minX;
            serialized.FindProperty("_maxX").floatValue = maxX;
            serialized.FindProperty("_floorY").floatValue = floorY;
            serialized.FindProperty("_maxRunners").intValue = maxRunners;
            serialized.FindProperty("_minSpawnInterval").floatValue = minSpawnInterval;
            serialized.FindProperty("_maxSpawnInterval").floatValue = maxSpawnInterval;
            serialized.FindProperty("_seed").intValue = seed;
            serialized.FindProperty("_sortingLayerName").stringValue = sortingLayerName;
            serialized.FindProperty("_sortingOrder").intValue = sortingOrder;
            serialized.FindProperty("_runnerScale").floatValue = runnerScale;
            if (tint.HasValue)
            {
                serialized.FindProperty("_tint").colorValue = tint.Value;
            }

            var looksProp = serialized.FindProperty("_looks");
            looksProp.arraySize = s_crowdLooks.Length;
            for (var i = 0; i < s_crowdLooks.Length; i++)
            {
                var frames = LoadStoryFrames(s_crowdLooks[i], "Run");
                var framesProp = looksProp.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(CrowdZone.RunnerLook.RunFrames));
                WriteReferences(framesProp, frames);
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddHidingStudent(string name, Transform parent, Vector2 position)
        {
            var studentObject = new GameObject(name) { layer = 0 };
            studentObject.transform.SetParent(parent, false);
            studentObject.transform.position = position;

            var sitFrames = LoadStoryFrames("StudentB", "Sit");
            var runFrames = LoadStoryFrames("StudentB", "Run");

            var renderer = studentObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sitFrames[0];
            renderer.sortingLayerName = SortingLayers.Characters;
            renderer.sortingOrder = -2;

            var student = studentObject.AddComponent<HidingStudent>();
            var serialized = new SerializedObject(student);
            WriteReferences(serialized.FindProperty("_sitFrames"), sitFrames);
            WriteReferences(serialized.FindProperty("_runFrames"), runFrames);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SpawnPrefab(string prefabPath, string name, Transform parent, Vector2 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(LoadRequired<GameObject>(prefabPath));
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.position = position;
        }

        private static SpriteRenderer AddSprite(
            string name,
            Transform parent,
            Sprite sprite,
            Vector2 localPosition,
            Vector2 localScale,
            string sortingLayer,
            int sortingOrder,
            Color color)
        {
            var spriteObject = new GameObject(name) { layer = 0 };
            spriteObject.transform.SetParent(parent, false);
            spriteObject.transform.localPosition = localPosition;
            spriteObject.transform.localScale = new Vector3(localScale.x, localScale.y, 1f);

            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = sortingOrder;
            renderer.color = color;
            return renderer;
        }

        private static Sprite[] LoadStoryFrames(string characterName, string clipName)
        {
            var frames = new List<Sprite>();
            while (true)
            {
                var path = $"{StorySpritesFolder}/SPR_Story_{characterName}_{clipName}_{frames.Count + 1:00}.png";
                if (!File.Exists(path))
                {
                    break;
                }

                frames.Add(LoadRequired<Sprite>(path));
            }

            if (frames.Count == 0)
            {
                throw new FileNotFoundException($"No '{clipName}' frames for '{characterName}'.", StorySpritesFolder);
            }

            return frames.ToArray();
        }

        private static void WriteReferences<T>(SerializedProperty arrayProp, IReadOnlyList<T> references)
            where T : UnityEngine.Object
        {
            arrayProp.arraySize = references.Count;
            for (var i = 0; i < references.Count; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = references[i];
            }
        }

        private static T LoadRequired<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException("Asset needed by Level01Setup is missing.", path);
        }
    }
}
