using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering.Universal;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Core.Game;
using WhereAreU.Core.Input;
using WhereAreU.Core.Save;
using WhereAreU.Core.Scenes;
using WhereAreU.Core.Settings;

namespace WhereAreU.Editor
{
    /// <summary>
    /// Idempotent project setup tool that ensures folder layout, layers, sorting layers,
    /// <c>Resources/Systems.prefab</c>, and build scenes match project conventions.
    /// </summary>
    public static class ProjectSetup
    {
        private const string SystemsPrefabPath = "Assets/_Project/Resources/Systems.prefab";
        private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string Level01ScenePath = "Assets/_Project/Scenes/Levels/Level_01.unity";
        private const string MainMixerPath = "Assets/_Project/Audio/Mixers/MainMixer.mixer";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";

        private static readonly string[] s_requiredFolders =
        {
            "Assets/_Project/Art/Sprites",
            "Assets/_Project/Art/Animations",
            "Assets/_Project/Art/Tilesets",
            "Assets/_Project/Art/Materials",
            "Assets/_Project/Art/VFX",
            "Assets/_Project/Art/Fonts",
            "Assets/_Project/Audio/Music",
            "Assets/_Project/Audio/SFX",
            "Assets/_Project/Audio/Mixers",
            "Assets/_Project/Data/Config",
            "Assets/_Project/Prefabs/Characters",
            "Assets/_Project/Prefabs/Environment",
            "Assets/_Project/Prefabs/Interactables",
            "Assets/_Project/Prefabs/Systems",
            "Assets/_Project/Resources",
            "Assets/_Project/Scenes/Levels",
            "Assets/_Project/Scenes/Sandbox",
            "Assets/_Project/Scripts/Runtime/Core",
            "Assets/_Project/Scripts/Runtime/Gameplay",
            "Assets/_Project/Scripts/Runtime/UI",
            "Assets/_Project/Scripts/Editor",
            "Assets/_Project/Settings/Input",
            "Assets/_Project/Tests/EditMode",
            "Assets/_Project/Tests/PlayMode",
            "Assets/_Project/UI/Screens",
            "Assets/_Project/UI/Styles",
            "Assets/_Project/UI/Theme",
        };

        private static readonly (int Index, string Name)[] s_requiredLayers =
        {
            (Layers.Player, Layers.PlayerName),
            (Layers.World, Layers.WorldName),
            (Layers.Interactable, Layers.InteractableName),
            (Layers.Trigger, Layers.TriggerName),
        };

        private static readonly Dictionary<string, string> s_scenePathsByName = new()
        {
            { SceneNames.MainMenu, MainMenuScenePath },
            { SceneNames.Level_01, Level01ScenePath },
        };

        private struct SetupCounters
        {
            public int Created;
            public int Updated;
            public int Unchanged;
        }

        /// <summary>
        /// Runs project setup from the Unity Editor menu.
        /// </summary>
        [MenuItem("Tools/Where Are U/Run Project Setup")]
        public static void Run()
        {
            var counters = new SetupCounters();

            var createdFolders = EnsureFolders(ref counters);
            if (createdFolders)
            {
                AssetDatabase.Refresh();
            }

            EnsureLayersAndSortingLayers(ref counters);
            EnsureSystemsPrefab(ref counters);
            EnsureMainMenuSceneAndBuildSettings(ref counters);

            if (createdFolders || counters.Created > 0 || counters.Updated > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Log.Info(
                $"[ProjectSetup] Summary: created={counters.Created}, updated={counters.Updated}, unchanged={counters.Unchanged}");
        }

        /// <summary>
        /// Command-line batch-mode entry point invoked by <c>Tools/verify.ps1</c>.
        /// </summary>
        public static void RunBatch()
        {
            var success = false;
            try
            {
                Run();
                success = true;
            }
            catch (Exception ex)
            {
                Log.Exception(ex);
            }
            finally
            {
                EditorApplication.Exit(success ? 0 : 1);
            }
        }

        private static bool EnsureFolders(ref SetupCounters counters)
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var createdAny = false;

            for (var i = 0; i < s_requiredFolders.Length; i++)
            {
                var relativeFolder = s_requiredFolders[i];
                var fullFolder = Path.Combine(projectRoot, relativeFolder);

                if (!Directory.Exists(fullFolder))
                {
                    Directory.CreateDirectory(fullFolder);
                    counters.Created++;
                    createdAny = true;
                }
                else
                {
                    counters.Unchanged++;
                }

                var hasRealEntries = HasNonGitkeepEntries(fullFolder);
                var gitkeepPath = Path.Combine(fullFolder, ".gitkeep");
                if (!hasRealEntries && !File.Exists(gitkeepPath))
                {
                    File.WriteAllText(gitkeepPath, string.Empty);
                    counters.Created++;
                }
            }

            return createdAny;
        }

        private static bool HasNonGitkeepEntries(string directoryPath)
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directoryPath))
            {
                var name = Path.GetFileName(entry);
                if (!string.Equals(name, ".gitkeep", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void EnsureLayersAndSortingLayers(ref SetupCounters counters)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(TagManagerPath);
            if (assets == null || assets.Length == 0)
            {
                throw new InvalidOperationException($"Could not load {TagManagerPath}.");
            }

            var tagManager = new SerializedObject(assets[0]);
            var changed = false;

            var layersProp = tagManager.FindProperty("layers");
            for (var i = 0; i < s_requiredLayers.Length; i++)
            {
                var (index, name) = s_requiredLayers[i];
                var element = layersProp.GetArrayElementAtIndex(index);
                if (!string.Equals(element.stringValue, name, StringComparison.Ordinal))
                {
                    element.stringValue = name;
                    changed = true;
                    counters.Updated++;
                }
                else
                {
                    counters.Unchanged++;
                }
            }

            var sortingLayersProp = tagManager.FindProperty("m_SortingLayers");
            if (!SortingLayersMatchExpected(sortingLayersProp))
            {
                RebuildSortingLayers(sortingLayersProp);
                changed = true;
                counters.Updated++;
            }
            else
            {
                counters.Unchanged++;
            }

            if (changed)
            {
                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static bool SortingLayersMatchExpected(SerializedProperty sortingLayersProp)
        {
            if (sortingLayersProp.arraySize != SortingLayers.Ordered.Count)
            {
                return false;
            }

            for (var i = 0; i < SortingLayers.Ordered.Count; i++)
            {
                var element = sortingLayersProp.GetArrayElementAtIndex(i);
                var name = element.FindPropertyRelative("name").stringValue;
                var uniqueId = element.FindPropertyRelative("uniqueID").uintValue;
                var expectedName = SortingLayers.Ordered[i];

                if (!string.Equals(name, expectedName, StringComparison.Ordinal))
                {
                    return false;
                }

                if (!string.Equals(expectedName, SortingLayers.Default, StringComparison.Ordinal) && uniqueId == 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static void RebuildSortingLayers(SerializedProperty sortingLayersProp)
        {
            var existingIds = new Dictionary<string, uint>(StringComparer.Ordinal);
            var existingLocked = new Dictionary<string, bool>(StringComparer.Ordinal);
            var usedIds = new HashSet<uint> { 0u };

            for (var i = 0; i < sortingLayersProp.arraySize; i++)
            {
                var element = sortingLayersProp.GetArrayElementAtIndex(i);
                var name = element.FindPropertyRelative("name").stringValue;
                var uniqueId = element.FindPropertyRelative("uniqueID").uintValue;
                var locked = element.FindPropertyRelative("locked").boolValue;
                existingIds[name] = uniqueId;
                existingLocked[name] = locked;
                usedIds.Add(uniqueId);
            }

            sortingLayersProp.ClearArray();
            sortingLayersProp.arraySize = SortingLayers.Ordered.Count;

            for (var i = 0; i < SortingLayers.Ordered.Count; i++)
            {
                var expectedName = SortingLayers.Ordered[i];
                var element = sortingLayersProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("name").stringValue = expectedName;

                uint id;
                if (string.Equals(expectedName, SortingLayers.Default, StringComparison.Ordinal))
                {
                    id = 0u;
                }
                else if (existingIds.TryGetValue(expectedName, out var existingId) && existingId != 0u)
                {
                    id = existingId;
                }
                else
                {
                    id = GenerateUniqueSortingLayerId(expectedName, usedIds);
                    usedIds.Add(id);
                }

                element.FindPropertyRelative("uniqueID").uintValue = id;
                element.FindPropertyRelative("locked").boolValue =
                    existingLocked.TryGetValue(expectedName, out var isLocked) && isLocked;
            }
        }

        private static uint GenerateUniqueSortingLayerId(string name, HashSet<uint> usedIds)
        {
            // FNV-1a 32-bit hash for deterministic, non-zero sorting layer IDs across runs.
            var hash = 2166136261u;
            for (var i = 0; i < name.Length; i++)
            {
                hash ^= name[i];
                hash *= 16777619u;
            }

            if (hash == 0u)
            {
                hash = 1u;
            }

            while (usedIds.Contains(hash))
            {
                hash++;
                if (hash == 0u)
                {
                    hash = 1u;
                }
            }

            return hash;
        }

        private static void EnsureSystemsPrefab(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SystemsPrefabPath) == null)
            {
                var temp = new GameObject("Systems");
                try
                {
                    EnsureSystemsComponents(temp);
                    PrefabUtility.SaveAsPrefabAsset(temp, SystemsPrefabPath);
                    counters.Created++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(temp);
                }

                return;
            }

            var root = PrefabUtility.LoadPrefabContents(SystemsPrefabPath);
            try
            {
                var modified = EnsureSystemsComponents(root);
                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, SystemsPrefabPath);
                    counters.Updated++;
                }
                else
                {
                    counters.Unchanged++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool EnsureSystemsComponents(GameObject root)
        {
            var modified = false;
            modified |= EnsureComponent<InputHost>(root);
            modified |= EnsureComponent<SaveHost>(root);
            modified |= EnsureComponent<AudioService>(root);
            modified |= EnsureComponent<SettingsHost>(root);
            modified |= EnsureComponent<SceneLoader>(root);
            modified |= EnsureComponent<GameFlow>(root);

            if (root.TryGetComponent<AudioService>(out var audioService))
            {
                modified |= TryAssignAudioMixer(audioService);
            }

            return modified;
        }

        private static bool TryAssignAudioMixer(AudioService audioService)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MainMixerPath);
            if (mixer == null)
            {
                return false;
            }

            var musicGroups = mixer.FindMatchingGroups("Music");
            var sfxGroups = mixer.FindMatchingGroups("SFX");
            var musicGroup = musicGroups != null && musicGroups.Length > 0 ? musicGroups[0] : null;
            var sfxGroup = sfxGroups != null && sfxGroups.Length > 0 ? sfxGroups[0] : null;

            var serialized = new SerializedObject(audioService);
            var changed = false;

            var mixerProp = serialized.FindProperty("_mixer");
            if (mixerProp.objectReferenceValue != mixer)
            {
                mixerProp.objectReferenceValue = mixer;
                changed = true;
            }

            var musicProp = serialized.FindProperty("_musicMixerGroup");
            if (musicGroup != null && musicProp.objectReferenceValue != musicGroup)
            {
                musicProp.objectReferenceValue = musicGroup;
                changed = true;
            }

            var sfxProp = serialized.FindProperty("_sfxMixerGroup");
            if (sfxGroup != null && sfxProp.objectReferenceValue != sfxGroup)
            {
                sfxProp.objectReferenceValue = sfxGroup;
                changed = true;
            }

            if (changed)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed;
        }

        private static bool EnsureComponent<T>(GameObject target) where T : Component
        {
            if (target.TryGetComponent<T>(out _))
            {
                return false;
            }

            target.AddComponent<T>();
            return true;
        }

        private static void EnsureMainMenuSceneAndBuildSettings(ref SetupCounters counters)
        {
            if (!File.Exists(MainMenuScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                cameraGo.transform.position = new Vector3(0f, 0f, -10f);
                var camera = cameraGo.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.backgroundColor = new Color(0.11f, 0.12f, 0.16f, 1f);
                cameraGo.AddComponent<AudioListener>();
                cameraGo.AddComponent<UniversalAdditionalCameraData>();

                var lightGo = new GameObject("Global Light 2D");
                var light2D = lightGo.AddComponent<Light2D>();
                light2D.lightType = Light2D.LightType.Global;
                light2D.intensity = 1f;

                EditorSceneManager.SaveScene(scene, MainMenuScenePath);
                counters.Created++;
            }
            else
            {
                counters.Unchanged++;
            }

            var desiredScenes = new EditorBuildSettingsScene[SceneNames.BuildOrder.Count];
            for (var i = 0; i < SceneNames.BuildOrder.Count; i++)
            {
                var sceneName = SceneNames.BuildOrder[i];
                if (!s_scenePathsByName.TryGetValue(sceneName, out var path))
                {
                    throw new InvalidOperationException($"No scene path configured for BuildOrder entry '{sceneName}'.");
                }

                desiredScenes[i] = new EditorBuildSettingsScene(path, true);
            }

            if (!BuildSettingsMatch(EditorBuildSettings.scenes, desiredScenes))
            {
                EditorBuildSettings.scenes = desiredScenes;
                counters.Updated++;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static bool BuildSettingsMatch(EditorBuildSettingsScene[] current, EditorBuildSettingsScene[] desired)
        {
            if (current == null || current.Length != desired.Length)
            {
                return false;
            }

            for (var i = 0; i < desired.Length; i++)
            {
                if (current[i].enabled != desired[i].enabled)
                {
                    return false;
                }

                if (!string.Equals(current[i].path, desired[i].path, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
