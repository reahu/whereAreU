using System;
using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Gameplay.Backdrop;
using WhereAreU.Gameplay.Cutscene;
using WhereAreU.Gameplay.Player;

namespace WhereAreU.Editor.Story
{
    /// <summary>
    /// Creates the opening cutscene's sound slots, step list and stage in <c>Level_01</c>.
    /// Every part is made once and never overwritten, so it can be changed freely in the Editor.
    /// </summary>
    internal static class OpeningCutsceneSetup
    {
        internal const string DefinitionPath = "Assets/_Project/Data/Cutscenes/Cutscene_Opening.asset";

        private const string SpritesFolder = "Assets/_Project/Art/Sprites/Story";
        private const string FireSpritePath = "Assets/_Project/Art/Backgrounds/AngkorWar/FX/SPR_AngkorWar_Fire_Wall_{0:00}.png";
        private const int FireFrameCount = 6;
        private const string DefaultCameraName = "Main Camera";
        private const string LightName = "Global Light 2D";

        private const float StageBottomY = -2f;
        private const float CourtyardHalfWidth = 20f;
        private const float CourtyardTopY = 10f;
        private const float FireBaseY = 3.6f;
        private const float FireScale = 2f;
        private const int CutsceneCameraPriority = 10;

        private static readonly string[] s_sounds =
        {
            "PageTurn", "Marching", "DoorOpen", "DoorBar", "Gong", "CrowdPanic", "DistantFire",
        };

        internal static string SoundPath(string soundName)
        {
            return $"Assets/_Project/Audio/SFX/Story/SFX_Story_{soundName}.asset";
        }

        /// <summary>
        /// Creates empty sound slots, ready for audio files. Returns the number created.
        /// </summary>
        internal static int EnsureSoundSlots()
        {
            var created = 0;
            foreach (var soundName in s_sounds)
            {
                var path = SoundPath(soundName);
                if (AssetDatabase.LoadAssetAtPath<SoundDefinition>(path) == null)
                {
                    AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SoundDefinition>(), path);
                    created++;
                }
            }

            return created;
        }

        /// <summary>
        /// Creates the step list. Returns true when it was created.
        /// </summary>
        internal static bool EnsureDefinition()
        {
            if (AssetDatabase.LoadAssetAtPath<CutsceneDefinition>(DefinitionPath) != null)
            {
                return false;
            }

            var definition = ScriptableObject.CreateInstance<CutsceneDefinition>();
            definition.SetSteps(OpeningCutsceneScript.Build());
            AssetDatabase.CreateAsset(definition, DefinitionPath);
            return true;
        }

        /// <summary>
        /// Builds the library, courtyard, actors, player and camera in the level. Returns true when they were built.
        /// </summary>
        internal static bool EnsureStage(string scenePath, string cameraRigPrefabPath, string playerPrefabPath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (UnityEngine.Object.FindAnyObjectByType<CutsceneDirector>(FindObjectsInactive.Include) != null)
            {
                return false;
            }

            var defaultCamera = GameObject.Find(DefaultCameraName);
            if (defaultCamera != null)
            {
                UnityEngine.Object.DestroyImmediate(defaultCamera);
            }

            var courtyard = BuildCourtyard();
            var bounds = BuildCameraBounds();
            BuildCameraRig(cameraRigPrefabPath, bounds);
            var player = InstantiatePrefab(playerPrefabPath);
            player.transform.position = new Vector3(0f, 0.5f, 0f);

            var opening = new GameObject("Opening");
            var library = new GameObject("Library");
            library.transform.SetParent(opening.transform, false);
            library.transform.position = new Vector3(OpeningCutsceneScript.LibraryX, 0f, 0f);
            AddSprite("Back", library.transform, PicturePath("Library"), new Vector2(0f, StageBottomY), SortingLayers.Background, 0);
            AddDesks(library.transform);

            var director = opening.AddComponent<CutsceneDirector>();
            var serialized = new SerializedObject(director);
            serialized.FindProperty("_definition").objectReferenceValue = LoadRequired<CutsceneDefinition>(DefinitionPath);
            serialized.FindProperty("_player").objectReferenceValue = player.GetComponent<PlayerMotor2D>();
            serialized.FindProperty("_camera").objectReferenceValue = BuildCutsceneCamera(opening.transform);
            serialized.FindProperty("_light").objectReferenceValue = PrepareLight();
            WriteReferences(serialized.FindProperty("_actors"), BuildActors(opening.transform));
            serialized.ApplyModifiedPropertiesWithoutUndo();

            courtyard.transform.SetAsFirstSibling();
            EditorSceneManager.SaveScene(scene, scenePath);
            return true;
        }

        private static Light2D PrepareLight()
        {
            var light = GameObject.Find(LightName).GetComponent<Light2D>();
            LightEverySortingLayer(light);
            return light;
        }

        /// <summary>
        /// Makes a light reach every sorting layer. Sprites on a layer without light are black.
        /// </summary>
        internal static void LightEverySortingLayer(Light2D light)
        {
            light.targetSortingLayers = Array.ConvertAll(SortingLayer.layers, layer => layer.id);
        }

        /// <summary>
        /// Builds the palace courtyard: sky, fires, wall, floor and side walls, 40 units wide around x = 0.
        /// </summary>
        internal static GameObject BuildCourtyard()
        {
            var courtyard = new GameObject("Courtyard");
            var bottom = new Vector2(0f, StageBottomY);
            AddSprite("Sky", courtyard.transform, PicturePath("Courtyard_Sky"), bottom, SortingLayers.Background, 0);
            AddSprite("Wall", courtyard.transform, PicturePath("Courtyard_Wall"), bottom, SortingLayers.Background, 20);

            // Behind the wall, and thicker towards the gate: that is the way home.
            var fires = new[] { -3.4f, 0.7f, 3.1f, 4.6f, 6.9f, 8.4f, 9.7f, 10.9f, 18.7f };
            for (var i = 0; i < fires.Length; i++)
            {
                AddFire($"Fire_{i + 1:00}", courtyard.transform, new Vector2(fires[i], FireBaseY));
            }

            AddSolid("Floor", courtyard.transform, new Vector2(0f, -1f), new Vector2(CourtyardHalfWidth * 2f, 2f));
            AddSolid("LeftWall", courtyard.transform, new Vector2(-CourtyardHalfWidth - 0.5f, 6f), new Vector2(1f, 12f));
            AddSolid("RightWall", courtyard.transform, new Vector2(CourtyardHalfWidth + 0.5f, 6f), new Vector2(1f, 12f));
            return courtyard;
        }

        internal static PolygonCollider2D BuildCameraBounds()
        {
            var bounds = new GameObject("CameraBounds") { layer = Layers.Trigger }.AddComponent<PolygonCollider2D>();
            bounds.isTrigger = true;
            bounds.SetPath(0, new[]
            {
                new Vector2(-CourtyardHalfWidth, StageBottomY),
                new Vector2(CourtyardHalfWidth, StageBottomY),
                new Vector2(CourtyardHalfWidth, CourtyardTopY),
                new Vector2(-CourtyardHalfWidth, CourtyardTopY),
            });
            return bounds;
        }

        internal static void BuildCameraRig(string cameraRigPrefabPath, Collider2D bounds)
        {
            var rig = InstantiatePrefab(cameraRigPrefabPath);
            var confiner = rig.GetComponentInChildren<CinemachineConfiner2D>();
            confiner.BoundingShape2D = bounds;
            PrefabUtility.RecordPrefabInstancePropertyModifications(confiner);

            // The cutscene camera ends where the gameplay camera starts, so a cut is invisible.
            // A blend would sweep across the whole level after a skip.
            var brain = rig.GetComponentInChildren<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(brain);

            // Show the same 20 x 11.25 units on every screen. Without this, 1080p shows only 15 x 8.4 units.
            var pixelPerfect = rig.GetComponentInChildren<PixelPerfectCamera>();
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;
            PrefabUtility.RecordPrefabInstancePropertyModifications(pixelPerfect);
        }

        private static CinemachineCamera BuildCutsceneCamera(Transform parent)
        {
            var cameraObject = new GameObject("OpeningCamera");
            cameraObject.transform.SetParent(parent, false);
            cameraObject.transform.position = new Vector3(OpeningCutsceneScript.LibraryX, OpeningCutsceneScript.CameraY, -10f);
            var camera = cameraObject.AddComponent<CinemachineCamera>();
            camera.Priority.Value = CutsceneCameraPriority;
            var lens = camera.Lens;
            lens.OrthographicSize = 5.625f;
            camera.Lens = lens;
            cameraObject.AddComponent<CinemachinePixelPerfect>();
            return camera;
        }

        private static List<CutsceneActor> BuildActors(Transform opening)
        {
            var root = new GameObject("Actors").transform;
            root.SetParent(opening, false);

            var actors = new List<CutsceneActor>
            {
                AddActor(root, "door", "Door", 0, (CutsceneClip.Idle, "Closed", 0f), (CutsceneClip.Open, "Open", 0f)),
                AddActor(root, "professor", "Professor", 1, Idle, Walk, Sit),
                AddActor(root, "student_a", "StudentA", 2, Idle, Run, Sit),
                AddActor(root, "student_b", "StudentB", 2, Idle, Run, Sit),
                AddActor(root, "student_c", "StudentC", 2, Idle, Run, Sit),
                AddActor(root, "captain", "Captain", 3, Idle, Walk),
                AddActor(root, "guard", "Guard", 4, Idle, Walk, (CutsceneClip.SitWounded, "SitWounded", 1f)),
                AddActor(root, "friend", "Friend", 5, Idle, Walk, Run, Sit),
                AddActor(root, "hero", "Hero", 6, Idle, Walk, Run, Sit),
                AddActor(root, "messenger", "Messenger", 7, Idle, Run, (CutsceneClip.Talk, "Talk", 5f)),
            };

            // Every other person passes in front of the main characters.
            var crowdLooks = new[] { "StudentA", "Messenger", "StudentC", "StudentB" };
            for (var i = 0; i < OpeningCutsceneScript.CrowdCount; i++)
            {
                var order = i % 2 == 0 ? 0 : 10;
                actors.Add(AddActor(root, OpeningCutsceneScript.CrowdId(i), crowdLooks[i % crowdLooks.Length], order, Idle, Run));
            }

            // The door is part of the room, so it is the only actor visible before the first step.
            actors[0].GetComponent<SpriteRenderer>().enabled = true;
            actors[0].transform.position = new Vector3(OpeningCutsceneScript.LibraryDoorX, 0f, 0f);
            return actors;
        }

        private static (CutsceneClip Clip, string Art, float Fps) Idle => (CutsceneClip.Idle, "Idle", 2f);

        private static (CutsceneClip Clip, string Art, float Fps) Walk => (CutsceneClip.Walk, "Walk", 7f);

        private static (CutsceneClip Clip, string Art, float Fps) Run => (CutsceneClip.Run, "Run", 12f);

        private static (CutsceneClip Clip, string Art, float Fps) Sit => (CutsceneClip.Sit, "Sit", 1f);

        private static CutsceneActor AddActor(
            Transform parent,
            string id,
            string artName,
            int sortingOrder,
            params (CutsceneClip Clip, string Art, float Fps)[] clips)
        {
            var actorObject = new GameObject(id);
            actorObject.transform.SetParent(parent, false);
            actorObject.transform.position = new Vector3(OpeningCutsceneScript.LibraryX, 0f, 0f);

            var renderer = actorObject.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = SortingLayers.Characters;
            renderer.sortingOrder = sortingOrder;
            renderer.enabled = false;

            var actor = actorObject.AddComponent<CutsceneActor>();
            var serialized = new SerializedObject(actor);
            serialized.FindProperty("_id").stringValue = id;
            var clipsProp = serialized.FindProperty("_clips");
            clipsProp.arraySize = clips.Length;
            for (var i = 0; i < clips.Length; i++)
            {
                var frames = LoadFrames(artName, clips[i].Art);
                var entry = clipsProp.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative(nameof(CutsceneActor.ClipEntry.Clip)).intValue = (int)clips[i].Clip;
                entry.FindPropertyRelative(nameof(CutsceneActor.ClipEntry.Fps)).floatValue = clips[i].Fps;
                WriteReferences(entry.FindPropertyRelative(nameof(CutsceneActor.ClipEntry.Frames)), frames);
                if (i == 0)
                {
                    renderer.sprite = frames[0];
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return actor;
        }

        private static void AddDesks(Transform library)
        {
            var desks = new[]
            {
                OpeningCutsceneScript.ProfessorX + 0.9f,
                OpeningCutsceneScript.StudentAX - 0.9f,
                (OpeningCutsceneScript.FriendX + OpeningCutsceneScript.HeroSeatX) * 0.5f,
                (OpeningCutsceneScript.StudentBX + OpeningCutsceneScript.StudentCX) * 0.5f,
            };
            for (var i = 0; i < desks.Length; i++)
            {
                var localPosition = new Vector2(desks[i] - OpeningCutsceneScript.LibraryX, -0.1f);
                AddSprite($"Desk_{i + 1:00}", library, $"{SpritesFolder}/SPR_Story_Desk_01.png", localPosition, SortingLayers.Foreground, 0);
            }
        }

        private static void AddFire(string name, Transform parent, Vector2 position)
        {
            var frames = new Sprite[FireFrameCount];
            for (var i = 0; i < frames.Length; i++)
            {
                frames[i] = LoadRequired<Sprite>(string.Format(FireSpritePath, i + 1));
            }

            var renderer = AddSprite(name, parent, string.Format(FireSpritePath, 1), position, SortingLayers.Background, 10);
            renderer.transform.localScale = new Vector3(FireScale, FireScale, 1f);
            var flipbook = renderer.gameObject.AddComponent<SpriteFlipbook>();
            var serialized = new SerializedObject(flipbook);
            WriteReferences(serialized.FindProperty("_frames"), frames);
            serialized.FindProperty("_fps").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SpriteRenderer AddSprite(
            string name,
            Transform parent,
            string spritePath,
            Vector2 localPosition,
            string sortingLayer,
            int sortingOrder)
        {
            var spriteObject = new GameObject(name);
            spriteObject.transform.SetParent(parent, false);
            spriteObject.transform.localPosition = localPosition;
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sprite = LoadRequired<Sprite>(spritePath);
            renderer.sortingLayerName = sortingLayer;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private static void AddSolid(string name, Transform parent, Vector2 center, Vector2 size)
        {
            var solid = new GameObject(name) { layer = Layers.World };
            solid.transform.SetParent(parent, false);
            solid.transform.position = center;
            solid.AddComponent<BoxCollider2D>().size = size;
        }

        private static GameObject InstantiatePrefab(string path)
        {
            return (GameObject)PrefabUtility.InstantiatePrefab(LoadRequired<GameObject>(path));
        }

        private static Sprite[] LoadFrames(string artName, string clipName)
        {
            var frames = new List<Sprite>();
            while (true)
            {
                var path = $"{SpritesFolder}/SPR_Story_{artName}_{clipName}_{frames.Count + 1:00}.png";
                if (!File.Exists(path))
                {
                    break;
                }

                frames.Add(LoadRequired<Sprite>(path));
            }

            if (frames.Count == 0)
            {
                throw new FileNotFoundException($"No '{clipName}' art for '{artName}'.", SpritesFolder);
            }

            return frames.ToArray();
        }

        private static string PicturePath(string pictureName)
        {
            return $"{OpeningCutsceneScript.PicturesFolder}/SPR_Opening_{pictureName}.png";
        }

        private static void WriteReferences<T>(SerializedProperty arrayProp, IReadOnlyList<T> references) where T : UnityEngine.Object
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
            return asset != null ? asset : throw new FileNotFoundException("Opening cutscene asset is missing.", path);
        }
    }
}
