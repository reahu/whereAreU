using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using WhereAreU.Core.Audio;
using WhereAreU.Core.Common;
using WhereAreU.Core.Game;
using WhereAreU.Core.Input;
using WhereAreU.Core.Save;
using WhereAreU.Core.Scenes;
using WhereAreU.Core.Settings;
using WhereAreU.Core.Text;
using WhereAreU.Editor.Backdrop;
using WhereAreU.Editor.Player;
using WhereAreU.Editor.Danger;
using WhereAreU.Editor.Level;
using WhereAreU.Editor.Story;
using WhereAreU.Editor.Text;
using WhereAreU.Gameplay.Backdrop;
using WhereAreU.Gameplay.Camera;
using WhereAreU.Gameplay.Combat;
using WhereAreU.Gameplay.Interaction;
using WhereAreU.Gameplay.Player;
using WhereAreU.Gameplay.Player.Skills;
using WhereAreU.UI;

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
        private const string SandboxMovementScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Movement.unity";
        private const string PlaceholderSpritePath = "Assets/_Project/Art/Sprites/SPR_Placeholder_Square.png";
        private const string PlayerConfigPath = "Assets/_Project/Data/Config/PlayerConfig_Default.asset";
        private const string CameraRigPrefabPath = "Assets/_Project/Prefabs/Systems/PF_CameraRig.prefab";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/PF_Player.prefab";
        private const string MainMixerPath = "Assets/_Project/Audio/Mixers/MainMixer.mixer";
        private const string GameThemePath = "Assets/_Project/UI/Theme/GameTheme.tss";
        private const string PanelSettingsPath = "Assets/_Project/UI/PanelSettings.asset";
        private const string UIRootUxmlPath = "Assets/_Project/UI/Screens/UIRoot.uxml";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";
        private const string UrpSpriteLitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat";
        private const string UrpSpriteUnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        private const string UIChildName = "[UI]";
        private const int UIReferenceWidth = 1920;
        private const int UIReferenceHeight = 1080;
        private const float UIMatchWidthOrHeight = 0.5f;

        private const int PixelArtPpu = 64;
        private const int ReferenceResolutionX = 1280;
        private const int ReferenceResolutionY = 720;
        private const float DefaultOrthoSize = ReferenceResolutionY / (2f * PixelArtPpu);

        private static readonly string[] s_requiredFolders =
        {
            "Assets/_Project/Art/Sprites",
            "Assets/_Project/Art/Sprites/Player",
            "Assets/_Project/Art/Sprites/Props",
            "Assets/_Project/Art/Sprites/Enemies",
            "Assets/_Project/Art/UI",
            "Assets/_Project/Art/Sprites/Story",
            "Assets/_Project/Art/Cutscenes/Opening",
            "Assets/_Project/Art/Animations",
            "Assets/_Project/Art/Tilesets",
            "Assets/_Project/Art/Materials",
            "Assets/_Project/Art/VFX",
            "Assets/_Project/Art/VFX/Player",
            "Assets/_Project/Art/Fonts",
            "Assets/_Project/Audio/Music",
            "Assets/_Project/Audio/SFX",
            "Assets/_Project/Audio/SFX/Story",
            "Assets/_Project/Audio/Mixers",
            "Assets/_Project/Data/Config",
            "Assets/_Project/Data/Config/Skills",
            "Assets/_Project/Data/Cutscenes",
            "Assets/_Project/Data/Text",
            "Assets/_Project/Prefabs/Characters",
            "Assets/_Project/Prefabs/Combat",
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
            "Assets/_Project/UI/Dev",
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
            (Layers.Enemy, Layers.EnemyName),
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
            EnsureKhmerFontAssets(ref counters);
            EnsurePanelSettings(ref counters);
            CountChanges(StoryTextImporter.EnsureTable() ? 1 : 0, ref counters);
            EnsureSystemsPrefab(ref counters);
            EnsureMainMenuSceneAndBuildSettings(ref counters);
            EnsurePlaceholderSprite(ref counters);
            EnsureAngkorWarBackdropArt(ref counters);
            EnsureAngkorWarSpriteAtlas(ref counters);
            EnsurePlayerConfig(ref counters);
            EnsurePlayerCombatConfig(ref counters);
            EnsureSkillAssets(ref counters);
            EnsurePlayerArt(ref counters);
            EnsureCombatArt(ref counters);
            EnsureCombatFxPrefabs(ref counters);
            EnsureThrownKnifePrefab(ref counters);
            EnsureCameraRigPrefab(ref counters);
            EnsurePlayerPrefab(ref counters);
            EnsureTrainingDummyPrefab(ref counters);
            EnsureAngkorWarBackdropPrefab(ref counters);
            EnsureSandboxMovementScene(ref counters);
            EnsureSandboxAngkorWarScene(ref counters);
            EnsureSandboxKhmerTextScene(ref counters);
            EnsureOpeningCutscene(ref counters);
            CountChanges(DangerSetup.EnsureAll(CameraRigPrefabPath, PlayerPrefabPath), ref counters);
            CountChanges(Level01Setup.EnsureLevel01(Level01ScenePath) ? 1 : 0, ref counters);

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
            modified |= EnsureComponent<ProgressHost>(root);
            modified |= EnsureComponent<SettingsHost>(root);
            modified |= EnsureComponent<TextHost>(root);
            modified |= EnsureComponent<SceneLoader>(root);
            modified |= EnsureComponent<GameFlow>(root);

            if (root.TryGetComponent<AudioService>(out var audioService))
            {
                modified |= TryAssignAudioMixer(audioService);
            }

            modified |= AssignTextTable(root.GetComponent<TextHost>());
            modified |= EnsureUIChild(root);

            return modified;
        }

        private static bool AssignTextTable(TextHost host)
        {
            var serialized = new SerializedObject(host);
            var tableProp = serialized.FindProperty("_table");
            if (tableProp.objectReferenceValue != null)
            {
                return false;
            }

            tableProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextTable>(StoryTextImporter.TablePath);
            return serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureOpeningCutscene(ref SetupCounters counters)
        {
            var created = OpeningCutsceneSetup.EnsureSoundSlots();
            created += OpeningCutsceneSetup.EnsureDefinition() ? 1 : 0;
            created += OpeningCutsceneSetup.EnsureStage(Level01ScenePath, CameraRigPrefabPath, PlayerPrefabPath) ? 1 : 0;
            CountChanges(created, ref counters);
        }

        private static void CountChanges(int created, ref SetupCounters counters)
        {
            if (created > 0)
            {
                counters.Created += created;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static void EnsureKhmerFontAssets(ref SetupCounters counters)
        {
            var created = KhmerTextSetup.EnsureFontAssets();
            if (created > 0)
            {
                counters.Created += created;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static void EnsureSandboxKhmerTextScene(ref SetupCounters counters)
        {
            if (KhmerTextSetup.EnsureTestScene(PanelSettingsPath))
            {
                counters.Created++;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static void EnsurePanelSettings(ref SetupCounters counters)
        {
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(GameThemePath);
            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            var expectedResolution = new Vector2Int(UIReferenceWidth, UIReferenceHeight);

            if (existing == null)
            {
                var created = ScriptableObject.CreateInstance<PanelSettings>();
                created.themeStyleSheet = theme;
                created.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                created.referenceResolution = expectedResolution;
                created.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                created.match = UIMatchWidthOrHeight;

                AssetDatabase.CreateAsset(created, PanelSettingsPath);
                counters.Created++;
                return;
            }

            var changed = false;
            if (theme != null && existing.themeStyleSheet != theme)
            {
                existing.themeStyleSheet = theme;
                changed = true;
            }

            if (existing.scaleMode != PanelScaleMode.ScaleWithScreenSize)
            {
                existing.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                changed = true;
            }

            if (existing.referenceResolution != expectedResolution)
            {
                existing.referenceResolution = expectedResolution;
                changed = true;
            }

            if (existing.screenMatchMode != PanelScreenMatchMode.MatchWidthOrHeight)
            {
                existing.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                changed = true;
            }

            if (!Mathf.Approximately(existing.match, UIMatchWidthOrHeight))
            {
                existing.match = UIMatchWidthOrHeight;
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(existing);
                counters.Updated++;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static bool EnsureUIChild(GameObject root)
        {
            var modified = false;
            var uiTransform = root.transform.Find(UIChildName);
            GameObject uiObject;

            if (uiTransform == null)
            {
                uiObject = new GameObject(UIChildName);
                uiObject.transform.SetParent(root.transform, false);
                modified = true;
            }
            else
            {
                uiObject = uiTransform.gameObject;
            }

            modified |= EnsureComponent<UIDocument>(uiObject);
            modified |= EnsureComponent<UIRouter>(uiObject);
            modified |= EnsureComponent<EventSystem>(uiObject);
            modified |= EnsureComponent<InputSystemUIInputModule>(uiObject);

            if (uiObject.TryGetComponent<UIDocument>(out var uiDocument))
            {
                var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
                var uiRootAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UIRootUxmlPath);

                if (panelSettings != null && uiDocument.panelSettings != panelSettings)
                {
                    uiDocument.panelSettings = panelSettings;
                    modified = true;
                }

                if (uiRootAsset != null && uiDocument.visualTreeAsset != uiRootAsset)
                {
                    uiDocument.visualTreeAsset = uiRootAsset;
                    modified = true;
                }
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

        private static void EnsurePlaceholderSprite(ref SetupCounters counters)
        {
            if (File.Exists(PlaceholderSpritePath))
            {
                var existingTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(PlaceholderSpritePath);
                var existingSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
                var importer = AssetImporter.GetAtPath(PlaceholderSpritePath) as TextureImporter;
                var sizeMatches = existingTexture != null &&
                                  existingTexture.width == PixelArtPpu &&
                                  existingTexture.height == PixelArtPpu;
                var ppuMatches = importer != null &&
                                 Mathf.Approximately(importer.spritePixelsPerUnit, PixelArtPpu);
                var spriteRectMatches = existingSprite != null &&
                                        Mathf.Approximately(existingSprite.rect.width, PixelArtPpu) &&
                                        Mathf.Approximately(existingSprite.rect.height, PixelArtPpu);

                if (sizeMatches && ppuMatches && spriteRectMatches)
                {
                    counters.Unchanged++;
                    return;
                }

                if (!sizeMatches)
                {
                    WriteWhiteSquarePng(PlaceholderSpritePath, PixelArtPpu);
                    AssetDatabase.ImportAsset(PlaceholderSpritePath, ImportAssetOptions.ForceSynchronousImport);
                    importer = AssetImporter.GetAtPath(PlaceholderSpritePath) as TextureImporter;
                }

                if (importer != null)
                {
                    var reimport = false;
                    if (!Mathf.Approximately(importer.spritePixelsPerUnit, PixelArtPpu))
                    {
                        importer.spritePixelsPerUnit = PixelArtPpu;
                        reimport = true;
                    }

                    if (importer.spriteImportMode == SpriteImportMode.Multiple && !spriteRectMatches)
                    {
                        var serializedImporter = new SerializedObject(importer);
                        var spritesProp = serializedImporter.FindProperty("m_SpriteSheet.m_Sprites");
                        if (spritesProp != null && spritesProp.arraySize > 0)
                        {
                            var rectProp = spritesProp.GetArrayElementAtIndex(0).FindPropertyRelative("m_Rect");
                            if (rectProp != null)
                            {
                                rectProp.rectValue = new Rect(0f, 0f, PixelArtPpu, PixelArtPpu);
                                serializedImporter.ApplyModifiedPropertiesWithoutUndo();
                                reimport = true;
                            }
                        }
                    }

                    if (reimport)
                    {
                        importer.SaveAndReimport();
                    }
                }

                counters.Updated++;
                return;
            }

            WriteWhiteSquarePng(PlaceholderSpritePath, PixelArtPpu);
            AssetDatabase.ImportAsset(PlaceholderSpritePath, ImportAssetOptions.ForceSynchronousImport);
            counters.Created++;
        }

        private static void WriteWhiteSquarePng(string assetPath, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            try
            {
                var pixels = new Color[size * size];
                for (var i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = Color.white;
                }

                texture.SetPixels(pixels);
                texture.Apply();

                var pngBytes = texture.EncodeToPNG();
                File.WriteAllBytes(assetPath, pngBytes);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static void EnsureAngkorWarBackdropArt(ref SetupCounters counters)
        {
            var projectRoot = AngkorWarLayout.GetProjectRoot();
            var createdAny = false;

            var folders = AngkorWarLayout.RequiredArtFolders;
            for (var i = 0; i < folders.Count; i++)
            {
                var fullFolder = Path.Combine(projectRoot, folders[i]);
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
            }

            var expectedCount = AngkorWarLayout.GetAllExpectedPngs().Count;
            var createdPngs = BackdropPlaceholderGenerator.GenerateMissing(projectRoot);
            if (createdPngs > 0)
            {
                counters.Created += createdPngs;
                createdAny = true;
            }

            counters.Unchanged += expectedCount - createdPngs;

            if (createdAny)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void EnsureAngkorWarSpriteAtlas(ref SetupCounters counters)
        {
            var created = false;
            if (!File.Exists(AngkorWarLayout.AtlasAssetPath))
            {
                var folderObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AngkorWarLayout.ArtRootAssetPath);
                if (folderObj == null)
                {
                    throw new InvalidOperationException(
                        $"Could not load Angkor War art folder '{AngkorWarLayout.ArtRootAssetPath}' for sprite atlas packing.");
                }

                var atlas = new SpriteAtlasAsset();
                atlas.Add(new[] { folderObj });
                SpriteAtlasAsset.Save(atlas, AngkorWarLayout.AtlasAssetPath);
                AssetDatabase.ImportAsset(AngkorWarLayout.AtlasAssetPath, ImportAssetOptions.ForceSynchronousImport);
                created = true;
            }

            var importer = AssetImporter.GetAtPath(AngkorWarLayout.AtlasAssetPath) as SpriteAtlasImporter;
            if (importer == null)
            {
                if (created)
                {
                    counters.Created++;
                }
                else
                {
                    counters.Unchanged++;
                }

                return;
            }

            var packing = importer.packingSettings;
            var texture = importer.textureSettings;
            var platform = importer.GetPlatformSettings("DefaultTexturePlatform");

            var needsUpdate =
                packing.padding != 2 ||
                packing.enableRotation ||
                packing.enableTightPacking ||
                texture.filterMode != FilterMode.Point ||
                texture.generateMipMaps ||
                !texture.sRGB ||
                platform.maxTextureSize != 4096 ||
                platform.textureCompression != TextureImporterCompression.Uncompressed;

            if (needsUpdate)
            {
                packing.padding = 2;
                packing.enableRotation = false;
                packing.enableTightPacking = false;
                importer.packingSettings = packing;

                texture.filterMode = FilterMode.Point;
                texture.generateMipMaps = false;
                texture.sRGB = true;
                importer.textureSettings = texture;

                platform.maxTextureSize = 4096;
                platform.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SetPlatformSettings(platform);

                importer.SaveAndReimport();
            }

            if (created)
            {
                counters.Created++;
            }
            else if (needsUpdate)
            {
                counters.Updated++;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static void EnsureAngkorWarBackdropPrefab(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(AngkorWarLayout.PrefabAssetPath) == null)
            {
                var temp = new GameObject("PF_Backdrop_AngkorWar");
                try
                {
                    EnsureAngkorWarBackdropHierarchy(temp);
                    PrefabUtility.SaveAsPrefabAsset(temp, AngkorWarLayout.PrefabAssetPath);
                    counters.Created++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(temp);
                }

                return;
            }

            var root = PrefabUtility.LoadPrefabContents(AngkorWarLayout.PrefabAssetPath);
            try
            {
                var modified = EnsureAngkorWarBackdropHierarchy(root);
                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, AngkorWarLayout.PrefabAssetPath);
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

        private static bool EnsureAngkorWarBackdropHierarchy(GameObject root)
        {
            var modified = false;

            if (!root.TryGetComponent<ParallaxRig>(out _))
            {
                var rig = root.AddComponent<ParallaxRig>();
                var serializedRig = new SerializedObject(rig);
                serializedRig.FindProperty("_anchorCameraPosition").vector2Value = Vector2.zero;
                serializedRig.ApplyModifiedPropertiesWithoutUndo();
                modified = true;
            }

            var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(AngkorWarLayout.EmberSpriteAssetPath);
            var layers = AngkorWarLayout.Layers;
            for (var i = 0; i < layers.Count; i++)
            {
                var spec = layers[i];
                var childTransform = root.transform.Find(spec.ChildName);
                if (childTransform == null)
                {
                    var childGo = new GameObject(spec.ChildName);
                    childGo.transform.SetParent(root.transform, false);
                    childGo.transform.localPosition = new Vector3(spec.DefaultLocalPosition.x, spec.DefaultLocalPosition.y, 0f);

                    var parallaxLayer = childGo.AddComponent<ParallaxLayer>();
                    var serializedLayer = new SerializedObject(parallaxLayer);
                    serializedLayer.FindProperty("_follow").vector2Value = spec.Follow;
                    serializedLayer.FindProperty("_loopX").boolValue = spec.LoopX;
                    serializedLayer.FindProperty("_autoScrollX").floatValue = spec.AutoScrollX;
                    serializedLayer.FindProperty("_pixelSnap").boolValue = true;
                    serializedLayer.FindProperty("_pixelsPerUnit").intValue = AngkorWarLayout.PixelsPerUnit;
                    serializedLayer.FindProperty("_referenceViewWidth").floatValue = AngkorWarLayout.ReferenceViewWidthUnits;
                    serializedLayer.ApplyModifiedPropertiesWithoutUndo();

                    if (spec.HasLayerSprite)
                    {
                        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spec.AssetPath);
                        var sr = childGo.AddComponent<SpriteRenderer>();
                        sr.sprite = sprite;
                        sr.sortingLayerName = spec.SortingLayer;
                        sr.sortingOrder = spec.SortingOrder;
                        sr.color = new Color(1f, 1f, 1f, spec.RendererAlpha);

                        if (spec.LoopX && sprite != null && sprite.pixelsPerUnit > 0f)
                        {
                            var tileW = sprite.rect.width / sprite.pixelsPerUnit;
                            var tileH = sprite.rect.height / sprite.pixelsPerUnit;
                            sr.drawMode = SpriteDrawMode.Tiled;
                            sr.tileMode = SpriteTileMode.Continuous;
                            sr.size = new Vector2(
                                ParallaxLayer.ComputeTiledWidth(tileW, AngkorWarLayout.ReferenceViewWidthUnits),
                                tileH);
                        }
                    }

                    childTransform = childGo.transform;
                    modified = true;
                }
                else if (string.Equals(spec.ChildName, "FarArmies", StringComparison.Ordinal) &&
                         Mathf.Approximately(childTransform.localPosition.y, -3.4f))
                {
                    var pos = childTransform.localPosition;
                    childTransform.localPosition = new Vector3(pos.x, spec.DefaultLocalPosition.y, pos.z);
                    modified = true;
                }
                else if (string.Equals(spec.ChildName, "BattleLine", StringComparison.Ordinal) &&
                         Mathf.Approximately(childTransform.localPosition.y, -3.8f))
                {
                    var pos = childTransform.localPosition;
                    childTransform.localPosition = new Vector3(pos.x, spec.DefaultLocalPosition.y, pos.z);
                    modified = true;
                }

                if (spec.HasFill && childTransform.Find("Fill") == null && fillSprite != null)
                {
                    var fillGo = new GameObject("Fill");
                    fillGo.transform.SetParent(childTransform, false);
                    fillGo.transform.localPosition = new Vector3(0f, -20f, 0f);

                    var spriteWidthUnits = fillSprite.rect.width / fillSprite.pixelsPerUnit;
                    var spriteHeightUnits = fillSprite.rect.height / fillSprite.pixelsPerUnit;
                    var layerWidthUnits = spec.Width / (float)AngkorWarLayout.PixelsPerUnit;
                    var fillWidthUnits = spec.LoopX
                        ? ParallaxLayer.ComputeTiledWidth(layerWidthUnits, AngkorWarLayout.ReferenceViewWidthUnits)
                        : layerWidthUnits;

                    fillGo.transform.localScale = new Vector3(
                        fillWidthUnits / spriteWidthUnits,
                        20f / spriteHeightUnits,
                        1f);

                    var fillSr = fillGo.AddComponent<SpriteRenderer>();
                    fillSr.sprite = fillSprite;
                    fillSr.sortingLayerName = spec.SortingLayer;
                    fillSr.sortingOrder = spec.SortingOrder;
                    fillSr.color = ComputeFillTintForEmberSprite(spec.FillHex);
                    modified = true;
                }
            }

            if (root.transform.Find("BackdropGlobalLight") == null)
            {
                var lightGo = new GameObject("BackdropGlobalLight");
                lightGo.transform.SetParent(root.transform, false);
                var light2D = lightGo.AddComponent<Light2D>();
                light2D.lightType = Light2D.LightType.Global;
                light2D.color = new Color(1f, 0.94f, 0.86f, 1f);
                light2D.intensity = 1f;
                light2D.targetSortingLayers = new[] { SortingLayer.NameToID(SortingLayers.Background) };
                modified = true;
            }

            modified |= EnsureAngkorWarBattleAmbience(root);
            modified |= EnsureAngkorWarFiresAndSmoke(root);
            modified |= EnsureAngkorWarArmiesAndArrows(root);
            modified |= EnsureAngkorWarBattleCombat(root);
            modified |= EnsureAngkorWarEmbers(root);

            return modified;
        }

        private static bool EnsureAngkorWarBattleAmbience(GameObject root)
        {
            if (root.TryGetComponent<BattleAmbience>(out _))
            {
                return false;
            }

            var ambience = root.AddComponent<BattleAmbience>();
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MainMixerPath);
            if (mixer != null)
            {
                var sfxGroups = mixer.FindMatchingGroups("SFX");
                if (sfxGroups != null && sfxGroups.Length > 0)
                {
                    var serialized = new SerializedObject(ambience);
                    serialized.FindProperty("_sfxMixerGroup").objectReferenceValue = sfxGroups[0];
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            return true;
        }

        private static bool EnsureAngkorWarFiresAndSmoke(GameObject root)
        {
            var temple = root.transform.Find("Temple");
            if (temple == null)
            {
                return false;
            }

            var modified = false;
            var fireFrames = LoadSequenceSprites("Fire_Wall", isUnit: false);
            var bgSortingLayerId = SortingLayer.NameToID(SortingLayers.Background);
            var firePositions = new[]
            {
                new Vector2(-9.5f, 1.55f),
                new Vector2(-6.0f, 2.2f),
                new Vector2(-1.8f, 1.85f),
                new Vector2(3.2f, 2.35f),
                new Vector2(8.4f, 1.65f),
            };

            for (var i = 0; i < firePositions.Length; i++)
            {
                var fireName = $"Fire_{i + 1:D2}";
                if (temple.Find(fireName) != null)
                {
                    continue;
                }

                var fireGo = new GameObject(fireName);
                fireGo.transform.SetParent(temple, false);
                fireGo.transform.localPosition = new Vector3(firePositions[i].x, firePositions[i].y, 0f);

                var sr = fireGo.AddComponent<SpriteRenderer>();
                sr.sprite = fireFrames.Length > 0 ? fireFrames[0] : null;
                sr.sortingLayerName = SortingLayers.Background;
                sr.sortingOrder = -79;

                var flipbook = fireGo.AddComponent<SpriteFlipbook>();
                ConfigureFlipbook(flipbook, fireFrames, 8f, randomStart: true);

                var pointLight = fireGo.AddComponent<Light2D>();
                pointLight.lightType = Light2D.LightType.Point;
                pointLight.color = new Color(1f, 0.7f, 0.28f, 1f);
                pointLight.intensity = 1.15f;
                pointLight.pointLightInnerRadius = 0.6f;
                pointLight.pointLightOuterRadius = 3.5f;
                pointLight.falloffIntensity = 0.6f;
                pointLight.targetSortingLayers = new[] { bgSortingLayerId };

                var flicker = fireGo.AddComponent<FireFlicker>();
                var serializedFlicker = new SerializedObject(flicker);
                serializedFlicker.FindProperty("_minIntensity").floatValue = 0.8f;
                serializedFlicker.FindProperty("_maxIntensity").floatValue = 1.5f;
                serializedFlicker.FindProperty("_frequency").floatValue = 6f;
                serializedFlicker.ApplyModifiedPropertiesWithoutUndo();

                modified = true;
            }

            var smokeSprite = LoadSingleFxSprite("SmokePuff");
            var litMaterial = AssetDatabase.LoadAssetAtPath<Material>(UrpSpriteLitMaterialPath);
            var smokePositions = new[]
            {
                new Vector2(-9.5f, 2.0f),
                new Vector2(-1.8f, 2.3f),
                new Vector2(8.4f, 2.1f),
            };

            for (var i = 0; i < smokePositions.Length; i++)
            {
                var smokeName = $"SmokeColumns_{i + 1:D2}";
                if (temple.Find(smokeName) != null)
                {
                    continue;
                }

                var smokeGo = new GameObject(smokeName);
                smokeGo.transform.SetParent(temple, false);
                smokeGo.transform.localPosition = new Vector3(smokePositions[i].x, smokePositions[i].y, 0f);

                var ps = smokeGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.prewarm = true;
                main.playOnAwake = true;
                main.duration = 6f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.27f, 0.22f, 0.25f, 0.55f),
                    new Color(0.42f, 0.36f, 0.36f, 0.35f));
                main.maxParticles = 45;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;

                var emission = ps.emission;
                emission.rateOverTime = 7f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 12f;
                shape.radius = 0.25f;
                shape.rotation = new Vector3(-90f, 0f, 0f);

                var velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(-0.55f, -0.25f);
                velocity.y = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
                velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.2f));

                var colorOverLife = ps.colorOverLifetime;
                colorOverLife.enabled = true;
                var smokeGrad = new Gradient();
                smokeGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.2f), new GradientAlphaKey(0f, 1f) });
                colorOverLife.color = smokeGrad;

                ConfigureParticleSpriteAndRenderer(ps, smokeSprite, litMaterial, SortingLayers.Background, -79);
                modified = true;
            }

            return modified;
        }

        private static bool EnsureAngkorWarArmiesAndArrows(GameObject root)
        {
            var modified = false;

            var farArmies = root.transform.Find("FarArmies");
            if (farArmies != null)
            {
                const float FarY = 0.85f;
                // B4: Siamese advance from the left (X < 0); Khmer hold the right (X > 0).
                modified |= EnsureBackdropUnit(farArmies, "SiamRow_01", "SiamRow_March", new Vector2(-20f, FarY), -60, 6f, true, -21f, -19f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "SiamRow_02", "SiamRow_March", new Vector2(-13f, FarY), -60, 6f, true, -14f, -12f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "SiamRow_03", "SiamRow_March", new Vector2(-7f, FarY), -60, 6f, true, -8f, -6f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "SiamRow_04", "SiamRow_March", new Vector2(-3f, FarY), -60, 6f, true, -4f, -1.8f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "SiamElephantFar_01", "SiamElephantFar_Walk", new Vector2(-16f, FarY), -60, 6f, true, -17.5f, -14.5f, 0.35f);
                modified |= EnsureBackdropUnit(farArmies, "SiamElephantFar_02", "SiamElephantFar_Walk", new Vector2(-5f, FarY), -60, 6f, true, -6.5f, -3.5f, 0.35f);
                modified |= EnsureBackdropUnit(farArmies, "SiamBannerFar_01", "SiamBanner_Wave", new Vector2(-11f, FarY), -60, 7f, true);
                modified |= EnsureBackdropUnit(farArmies, "SiamBannerFar_02", "SiamBanner_Wave", new Vector2(-2.2f, FarY), -60, 7f, true);

                modified |= EnsureBackdropUnit(farArmies, "KhmerRow_01", "KhmerRow_March", new Vector2(3f, FarY), -60, 6f, false, 1.8f, 4f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "KhmerRow_02", "KhmerRow_March", new Vector2(7f, FarY), -60, 6f, false, 6f, 8f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "KhmerRow_03", "KhmerRow_March", new Vector2(13f, FarY), -60, 6f, false, 12f, 14f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "KhmerRow_04", "KhmerRow_March", new Vector2(20f, FarY), -60, 6f, false, 19f, 21f, 0.25f);
                modified |= EnsureBackdropUnit(farArmies, "KhmerElephantFar_01", "KhmerElephantFar_Walk", new Vector2(5f, FarY), -60, 6f, false, 3.5f, 6.5f, 0.35f);
                modified |= EnsureBackdropUnit(farArmies, "KhmerElephantFar_02", "KhmerElephantFar_Walk", new Vector2(16f, FarY), -60, 6f, false, 14.5f, 17.5f, 0.35f);
                modified |= EnsureBackdropUnit(farArmies, "KhmerBannerFar_01", "KhmerBanner_Wave", new Vector2(2.2f, FarY), -60, 7f, false);
                modified |= EnsureBackdropUnit(farArmies, "KhmerBannerFar_02", "KhmerBanner_Wave", new Vector2(11f, FarY), -60, 7f, false);
            }

            var battleLine = root.transform.Find("BattleLine");
            if (battleLine != null)
            {
                const float NearY = 0.25f;
                // Siamese attackers (left side, X < 0; walkers stay strictly < -0.7).
                modified |= EnsureBackdropUnit(battleLine, "SiamSpear_01", "SiamSpear_Fight", new Vector2(-22f, NearY), -50, 7f, true, -23.2f, -20.8f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "SiamSpear_02", "SiamSpear_Fight", new Vector2(-14f, NearY), -50, 7f, true, -15.2f, -12.8f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "SiamSpear_03", "SiamSpear_Fight", new Vector2(-7.5f, NearY), -50, 7f, true, -8.7f, -6.3f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "SiamSpear_04", "SiamSpear_Fight", new Vector2(-3.5f, NearY), -50, 7f, true, -4.5f, -2.4f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "SiamSpear_05", "SiamSpear_Fight", new Vector2(-1.6f, NearY), -50, 7f, true, -2.4f, -0.8f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "SiamArcher_01", "SiamArcher_Shoot", new Vector2(-18f, NearY), -50, 6f, true);
                modified |= EnsureBackdropUnit(battleLine, "SiamArcher_02", "SiamArcher_Shoot", new Vector2(-10f, NearY), -50, 6f, true);
                modified |= EnsureBackdropUnit(battleLine, "SiamArcher_03", "SiamArcher_Shoot", new Vector2(-5f, NearY), -50, 6f, true);
                modified |= EnsureBackdropUnit(battleLine, "SiamElephant_01", "SiamElephant_Walk", new Vector2(-16f, NearY), -51, 6f, true, -18f, -14f, 0.4f);
                modified |= EnsureBackdropUnit(battleLine, "SiamElephant_02", "SiamElephant_Walk", new Vector2(-6f, NearY), -51, 6f, true, -8f, -3.5f, 0.4f);
                modified |= EnsureBackdropUnit(battleLine, "SiamBanner_01", "SiamBanner_Wave", new Vector2(-8.5f, NearY), -50, 7f, true);

                // Khmer defenders (right side, X > 0; walkers stay strictly > +0.7).
                modified |= EnsureBackdropUnit(battleLine, "KhmerSpear_01", "KhmerSpear_Fight", new Vector2(1.6f, NearY), -50, 7f, false, 0.8f, 2.4f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "KhmerSpear_02", "KhmerSpear_Fight", new Vector2(3.5f, NearY), -50, 7f, false, 2.4f, 4.5f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "KhmerSpear_03", "KhmerSpear_Fight", new Vector2(7.5f, NearY), -50, 7f, false, 6.3f, 8.7f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "KhmerSpear_04", "KhmerSpear_Fight", new Vector2(14f, NearY), -50, 7f, false, 12.8f, 15.2f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "KhmerSpear_05", "KhmerSpear_Fight", new Vector2(22f, NearY), -50, 7f, false, 20.8f, 23.2f, 0.45f);
                modified |= EnsureBackdropUnit(battleLine, "KhmerArcher_01", "KhmerArcher_Shoot", new Vector2(5f, NearY), -50, 6f, false);
                modified |= EnsureBackdropUnit(battleLine, "KhmerArcher_02", "KhmerArcher_Shoot", new Vector2(10f, NearY), -50, 6f, false);
                modified |= EnsureBackdropUnit(battleLine, "KhmerArcher_03", "KhmerArcher_Shoot", new Vector2(18f, NearY), -50, 6f, false);
                modified |= EnsureBackdropUnit(battleLine, "KhmerElephant_01", "KhmerElephant_Walk", new Vector2(15f, NearY), -51, 6f, false, 13f, 17f, 0.4f);
                modified |= EnsureBackdropUnit(battleLine, "KhmerBallista_01", "KhmerBallista_Idle", new Vector2(6.5f, NearY), -51, 6f, false);
                modified |= EnsureBackdropUnit(battleLine, "KhmerBanner_01", "KhmerBanner_Wave", new Vector2(8.5f, NearY), -50, 7f, false);

                // Arrow volleys from each side (Background -55, Sprite-Unlit-Default).
                var arrowSprite = LoadSingleFxSprite("Arrow");
                var unlitMaterial = AssetDatabase.LoadAssetAtPath<Material>(UrpSpriteUnlitMaterialPath);
                modified |= EnsureArrowVolley(battleLine, "ArrowVolleys_Siam", new Vector2(-10f, NearY + 0.8f), shootsRight: true, arrowSprite, unlitMaterial);
                modified |= EnsureArrowVolley(battleLine, "ArrowVolleys_Khmer", new Vector2(10f, NearY + 0.8f), shootsRight: false, arrowSprite, unlitMaterial);
            }

            return modified;
        }

        private static bool EnsureAngkorWarBattleCombat(GameObject root)
        {
            var battleLine = root.transform.Find("BattleLine");
            if (battleLine == null)
            {
                return false;
            }

            var modified = false;

            // Step g: Fighters and patrolling spearmen migration (one-time per child).
            var siamReady = LoadSequenceSprites("SiamSpear_Fight", isUnit: true);
            var siamWalk = LoadSequenceSprites("SiamSpear_Walk", isUnit: true);
            var siamAttack = LoadSequenceSprites("SiamSpear_Attack", isUnit: true);
            var siamDie = LoadSequenceSprites("SiamSpear_Die", isUnit: true);

            var khmerReady = LoadSequenceSprites("KhmerSpear_Fight", isUnit: true);
            var khmerWalk = LoadSequenceSprites("KhmerSpear_Walk", isUnit: true);
            var khmerAttack = LoadSequenceSprites("KhmerSpear_Attack", isUnit: true);
            var khmerDie = LoadSequenceSprites("KhmerSpear_Die", isUnit: true);

            var zones = AngkorWarLayout.BattleZones.Zones;
            for (var z = 0; z < zones.Count; z++)
            {
                var zone = zones[z];
                modified |= EnsureZoneSideFighters(
                    battleLine,
                    z,
                    BattleSide.Siam,
                    zone.SiamFighters,
                    siamReady,
                    siamWalk,
                    siamAttack,
                    siamDie);
                modified |= EnsureZoneSideFighters(
                    battleLine,
                    z,
                    BattleSide.Khmer,
                    zone.KhmerFighters,
                    khmerReady,
                    khmerWalk,
                    khmerAttack,
                    khmerDie);
            }

            var patrolSpearmen = AngkorWarLayout.BattleZones.PatrolSpearmen;
            for (var i = 0; i < patrolSpearmen.Count; i++)
            {
                var patrolName = patrolSpearmen[i];
                var patrol = battleLine.Find(patrolName);
                if (patrol == null || !patrol.TryGetComponent<SpriteFlipbook>(out var flipbook))
                {
                    continue;
                }

                var serializedFlipbook = new SerializedObject(flipbook);
                var framesProp = serializedFlipbook.FindProperty("_frames");
                var usesFightFrames = false;
                if (framesProp != null && framesProp.arraySize > 0)
                {
                    var firstSprite = framesProp.GetArrayElementAtIndex(0).objectReferenceValue as Sprite;
                    if (firstSprite != null)
                    {
                        var path = AssetDatabase.GetAssetPath(firstSprite);
                        usesFightFrames = path.IndexOf("Spear_Fight", StringComparison.Ordinal) >= 0;
                    }
                }

                if (!usesFightFrames)
                {
                    continue;
                }

                var isSiam = patrolName.StartsWith("Siam", StringComparison.Ordinal);
                var walkFrames = isSiam ? siamWalk : khmerWalk;
                ConfigureFlipbook(flipbook, walkFrames, 7f, randomStart: true);
                if (walkFrames.Length > 0 && patrol.TryGetComponent<SpriteRenderer>(out var sr))
                {
                    sr.sprite = walkFrames[0];
                }

                if (patrol.TryGetComponent<BackdropWalker>(out var walker))
                {
                    var serializedWalker = new SerializedObject(walker);
                    serializedWalker.FindProperty("_pauseSeconds").floatValue = 0f;
                    serializedWalker.ApplyModifiedPropertiesWithoutUndo();
                }

                modified = true;
            }

            // Step h: BattleLineDirector on BattleLine.
            if (!battleLine.TryGetComponent<BattleLineDirector>(out _))
            {
                var director = battleLine.gameObject.AddComponent<BattleLineDirector>();
                ConfigureBattleLineDirector(director);
                modified = true;
            }

            // Step i: VolleyArcher migration on all BattleLine archers.
            var siamVolley = battleLine.Find("ArrowVolleys_Siam")?.GetComponent<ParticleSystem>();
            var khmerVolley = battleLine.Find("ArrowVolleys_Khmer")?.GetComponent<ParticleSystem>();
            var siamArcherFrames = LoadSequenceSprites("SiamArcher_Shoot", isUnit: true);
            var khmerArcherFrames = LoadSequenceSprites("KhmerArcher_Shoot", isUnit: true);

            for (var i = 0; i < battleLine.childCount; i++)
            {
                var child = battleLine.GetChild(i);
                var isSiamArcher = child.name.StartsWith("SiamArcher_", StringComparison.Ordinal);
                var isKhmerArcher = !isSiamArcher && child.name.StartsWith("KhmerArcher_", StringComparison.Ordinal);
                if (!isSiamArcher && !isKhmerArcher)
                {
                    continue;
                }

                if (child.TryGetComponent<VolleyArcher>(out _))
                {
                    continue;
                }

                if (child.TryGetComponent<SpriteFlipbook>(out var oldFlipbook))
                {
                    UnityEngine.Object.DestroyImmediate(oldFlipbook);
                }

                var archer = child.gameObject.AddComponent<VolleyArcher>();
                var serializedArcher = new SerializedObject(archer);
                serializedArcher.FindProperty("_volley").objectReferenceValue = isSiamArcher ? siamVolley : khmerVolley;
                WriteSpriteArrayProperty(
                    serializedArcher.FindProperty("_frames"),
                    isSiamArcher ? siamArcherFrames : khmerArcherFrames);
                serializedArcher.ApplyModifiedPropertiesWithoutUndo();
                modified = true;
            }

            return modified;
        }

        private static bool EnsureZoneSideFighters(
            Transform battleLine,
            int zoneIndex,
            BattleSide side,
            IReadOnlyList<string> fighterNames,
            Sprite[] readyFrames,
            Sprite[] walkFrames,
            Sprite[] attackFrames,
            Sprite[] dieFrames)
        {
            var modified = false;
            var isSiam = side == BattleSide.Siam;
            var lanes = AngkorWarLayout.BattleZones.Lanes;

            for (var i = 0; i < fighterNames.Count; i++)
            {
                var childName = fighterNames[i];
                var child = battleLine.Find(childName);
                if (child == null)
                {
                    var go = new GameObject(childName);
                    go.transform.SetParent(battleLine, false);
                    var createdSr = go.AddComponent<SpriteRenderer>();
                    createdSr.sprite = readyFrames.Length > 0 ? readyFrames[0] : null;
                    createdSr.sortingLayerName = SortingLayers.Background;
                    child = go.transform;
                    modified = true;
                }

                if (child.TryGetComponent<BattleSoldier>(out _))
                {
                    continue;
                }

                if (child.TryGetComponent<BackdropWalker>(out var oldWalker))
                {
                    UnityEngine.Object.DestroyImmediate(oldWalker);
                }

                if (child.TryGetComponent<SpriteFlipbook>(out var oldFlipbook))
                {
                    UnityEngine.Object.DestroyImmediate(oldFlipbook);
                }

                var soldier = child.gameObject.AddComponent<BattleSoldier>();
                var serialized = new SerializedObject(soldier);
                serialized.FindProperty("_side").enumValueIndex = (int)side;
                serialized.FindProperty("_zone").intValue = zoneIndex;
                WriteSpriteArrayProperty(serialized.FindProperty("_ready"), readyFrames);
                WriteSpriteArrayProperty(serialized.FindProperty("_walk"), walkFrames);
                WriteSpriteArrayProperty(serialized.FindProperty("_attack"), attackFrames);
                WriteSpriteArrayProperty(serialized.FindProperty("_die"), dieFrames);
                serialized.FindProperty("_readyFps").floatValue = 4f;
                serialized.FindProperty("_walkFps").floatValue = 7f;
                serialized.FindProperty("_attackFps").floatValue = 10f;
                serialized.FindProperty("_dieFps").floatValue = 8f;
                serialized.FindProperty("_spriteFacesRight").boolValue = isSiam;
                serialized.FindProperty("_pixelsPerUnit").intValue = AngkorWarLayout.PixelsPerUnit;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var isLaneDuellist = i < lanes.Count;
                var startPos = isLaneDuellist
                    ? AngkorWarLayout.BattleZones.GetStandPoint(zoneIndex, i, isSiam)
                    : AngkorWarLayout.BattleZones.GetReservePoint(zoneIndex, isSiam);
                var startOrder = isLaneDuellist
                    ? lanes[i].SortingOrder
                    : lanes[AngkorWarLayout.BattleZones.ReserveLaneIndex].SortingOrder;

                child.localPosition = new Vector3(startPos.x, startPos.y, 0f);
                if (child.TryGetComponent<SpriteRenderer>(out var sr))
                {
                    sr.sprite = readyFrames.Length > 0 ? readyFrames[0] : sr.sprite;
                    sr.sortingLayerName = SortingLayers.Background;
                    sr.sortingOrder = startOrder;
                }

                modified = true;
            }

            return modified;
        }

        private static void ConfigureBattleLineDirector(BattleLineDirector director)
        {
            var zones = AngkorWarLayout.BattleZones.Zones;
            var lanes = AngkorWarLayout.BattleZones.Lanes;
            var serialized = new SerializedObject(director);

            var zoneCentersProp = serialized.FindProperty("_zoneCenters");
            zoneCentersProp.arraySize = zones.Count;
            for (var i = 0; i < zones.Count; i++)
            {
                zoneCentersProp.GetArrayElementAtIndex(i).floatValue = zones[i].CenterX;
            }

            var laneXProp = serialized.FindProperty("_laneXOffsets");
            var laneYProp = serialized.FindProperty("_laneYOffsetsPixels");
            var laneOrderProp = serialized.FindProperty("_laneSortingOrders");
            laneXProp.arraySize = lanes.Count;
            laneYProp.arraySize = lanes.Count;
            laneOrderProp.arraySize = lanes.Count;
            for (var i = 0; i < lanes.Count; i++)
            {
                laneXProp.GetArrayElementAtIndex(i).floatValue = lanes[i].XOffset;
                laneYProp.GetArrayElementAtIndex(i).intValue = lanes[i].YOffsetPixels;
                laneOrderProp.GetArrayElementAtIndex(i).intValue = lanes[i].SortingOrder;
            }

            serialized.FindProperty("_baseY").floatValue = AngkorWarLayout.BattleZones.BaseY;
            serialized.FindProperty("_pixelsPerUnit").intValue = AngkorWarLayout.PixelsPerUnit;
            serialized.FindProperty("_duelGap").floatValue = AngkorWarLayout.BattleZones.DuelGap;
            serialized.FindProperty("_reserveOffsetX").floatValue = AngkorWarLayout.BattleZones.ReserveOffsetX;
            serialized.FindProperty("_reserveLaneIndex").intValue = AngkorWarLayout.BattleZones.ReserveLaneIndex;
            serialized.FindProperty("_rearSpawnOffsetX").floatValue = AngkorWarLayout.BattleZones.RearSpawnOffsetX;
            serialized.FindProperty("_rearSpawnJitter").floatValue = AngkorWarLayout.BattleZones.RearSpawnJitter;
            serialized.FindProperty("_fallenSortingOrder").intValue = AngkorWarLayout.BattleZones.FallenSortingOrder;
            serialized.FindProperty("_downSeconds").floatValue = 2f;
            serialized.FindProperty("_fadeSeconds").floatValue = 1f;
            serialized.FindProperty("_killChance").floatValue = 0.22f;
            serialized.FindProperty("_siamKillBias").floatValue = 1f;
            serialized.FindProperty("_khmerKillBias").floatValue = 1f;
            serialized.FindProperty("_seed").intValue = 1431;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteSpriteArrayProperty(SerializedProperty prop, Sprite[] frames)
        {
            prop.arraySize = frames.Length;
            for (var i = 0; i < frames.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }
        }

        private static bool EnsureArrowVolley(
            Transform parent,
            string childName,
            Vector2 localPosition,
            bool shootsRight,
            Sprite arrowSprite,
            Material unlitMaterial)
        {
            if (parent.Find(childName) != null)
            {
                return false;
            }

            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 4.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7.5f, 9.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.06f);
            main.startColor = Color.white;
            main.gravityModifier = 0.55f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var burst = new ParticleSystem.Burst(shootsRight ? 0.5f : 2.5f, 12, 20, 1, 4.5f);
            emission.SetBursts(new[] { burst });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 1.5f;
            // Aim along an upward parabolic arc toward the opposing army.
            shape.rotation = shootsRight ? new Vector3(-38f, 90f, 0f) : new Vector3(-38f, -90f, 0f);

            var renderer = ConfigureParticleSpriteAndRenderer(ps, arrowSprite, unlitMaterial, SortingLayers.Background, -55);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.cameraVelocityScale = 0f;
            renderer.velocityScale = 0.02f;
            renderer.lengthScale = 3.2f;

            return true;
        }

        private static bool EnsureAngkorWarEmbers(GameObject root)
        {
            var embersLayer = root.transform.Find("Embers");
            if (embersLayer == null || embersLayer.Find("Embers_Particles") != null)
            {
                return false;
            }

            var go = new GameObject("Embers_Particles");
            go.transform.SetParent(embersLayer, false);
            go.transform.localPosition = new Vector3(0f, -5.5f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            // Keep foreground/effects alpha <= 0.35 (Rule 4) so gameplay contrast stays highest.
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.72f, 0.34f),
                new Color(0.94f, 0.4f, 0.16f, 0.28f));
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 0.5f, 0.1f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.4f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var emberSprite = LoadSingleFxSprite("Ember");
            var unlitMaterial = AssetDatabase.LoadAssetAtPath<Material>(UrpSpriteUnlitMaterialPath);
            ConfigureParticleSpriteAndRenderer(ps, emberSprite, unlitMaterial, SortingLayers.Effects, 0);

            return true;
        }

        private static bool EnsureBackdropUnit(
            Transform parent,
            string childName,
            string sequenceKey,
            Vector2 localPosition,
            int sortingOrder,
            float fps,
            bool spriteFacesRight,
            float? minX = null,
            float? maxX = null,
            float walkSpeed = 0f)
        {
            if (parent.Find(childName) != null)
            {
                return false;
            }

            var frames = LoadSequenceSprites(sequenceKey, isUnit: true);
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames.Length > 0 ? frames[0] : null;
            sr.sortingLayerName = SortingLayers.Background;
            sr.sortingOrder = sortingOrder;

            var flipbook = go.AddComponent<SpriteFlipbook>();
            ConfigureFlipbook(flipbook, frames, fps, randomStart: true);

            if (minX.HasValue && maxX.HasValue && walkSpeed > 0f)
            {
                var walker = go.AddComponent<BackdropWalker>();
                var serialized = new SerializedObject(walker);
                serialized.FindProperty("_minX").floatValue = minX.Value;
                serialized.FindProperty("_maxX").floatValue = maxX.Value;
                serialized.FindProperty("_speed").floatValue = walkSpeed;
                serialized.FindProperty("_pauseSeconds").floatValue = 0.8f;
                serialized.FindProperty("_startMovingRight").boolValue = spriteFacesRight;
                serialized.FindProperty("_spriteFacesRight").boolValue = spriteFacesRight;
                serialized.FindProperty("_enableBob").boolValue = true;
                serialized.FindProperty("_pixelsPerUnit").intValue = AngkorWarLayout.PixelsPerUnit;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return true;
        }

        private static void ConfigureFlipbook(SpriteFlipbook flipbook, Sprite[] frames, float fps, bool randomStart)
        {
            var serialized = new SerializedObject(flipbook);
            var framesProp = serialized.FindProperty("_frames");
            framesProp.arraySize = frames.Length;
            for (var i = 0; i < frames.Length; i++)
            {
                framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }

            serialized.FindProperty("_fps").floatValue = fps;
            serialized.FindProperty("_randomStart").boolValue = randomStart;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ParticleSystemRenderer ConfigureParticleSpriteAndRenderer(
            ParticleSystem ps,
            Sprite sprite,
            Material material,
            string sortingLayerName,
            int sortingOrder)
        {
            if (sprite != null)
            {
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Sprites;
                sheet.AddSprite(sprite);
            }

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingLayerName = sortingLayerName;
            renderer.sortingOrder = sortingOrder;
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            return renderer;
        }

        private static Sprite[] LoadSequenceSprites(string key, bool isUnit)
        {
            var sequences = isUnit ? AngkorWarLayout.Units : AngkorWarLayout.Fx;
            for (var i = 0; i < sequences.Count; i++)
            {
                if (!string.Equals(sequences[i].Key, key, StringComparison.Ordinal))
                {
                    continue;
                }

                var seq = sequences[i];
                var result = new Sprite[seq.FrameCount];
                for (var f = 0; f < seq.FrameCount; f++)
                {
                    result[f] = AssetDatabase.LoadAssetAtPath<Sprite>(seq.GetFrameAssetPath(f));
                }

                return result;
            }

            return Array.Empty<Sprite>();
        }

        private static Sprite LoadSingleFxSprite(string key)
        {
            var sprites = LoadSequenceSprites(key, isUnit: false);
            return sprites.Length > 0 ? sprites[0] : null;
        }

        private static Color ComputeFillTintForEmberSprite(string rrggbb)
        {
            var rgb = int.Parse(rrggbb, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var targetR = ((rgb >> 16) & 0xFF) / 255f;
            var targetG = ((rgb >> 8) & 0xFF) / 255f;
            var targetB = (rgb & 0xFF) / 255f;

            // Compensate for SPR_AngkorWar_Ember base colour (#fff4b8) so rendered pixels match target hex.
            const float BaseR = 255f / 255f;
            const float BaseG = 244f / 255f;
            const float BaseB = 184f / 255f;

            return new Color(
                Mathf.Clamp01(targetR / BaseR),
                Mathf.Clamp01(targetG / BaseG),
                Mathf.Clamp01(targetB / BaseB),
                1f);
        }

        private static void EnsureSandboxAngkorWarScene(ref SetupCounters counters)
        {
            if (File.Exists(AngkorWarLayout.SandboxSceneAssetPath))
            {
                var existingScene = EditorSceneManager.OpenScene(AngkorWarLayout.SandboxSceneAssetPath, OpenSceneMode.Single);
                var updated = false;

                var existingPlayer = GameObject.Find("PF_Player");
                if (existingPlayer != null &&
                    Mathf.Approximately(existingPlayer.transform.position.x, 0f) &&
                    Mathf.Approximately(existingPlayer.transform.position.y, 1.5f))
                {
                    existingPlayer.transform.position = new Vector3(0f, 0.5f, 0f);
                    updated = true;
                }

                updated |= EnsureTrainingDummyInScene("TrainingDummy_01", new Vector3(4f, 0f, 0f));
                updated |= EnsureTrainingDummyInScene("TrainingDummy_02", new Vector3(10f, 0f, 0f));

                if (updated)
                {
                    EditorSceneManager.SaveScene(existingScene, AngkorWarLayout.SandboxSceneAssetPath);
                    counters.Updated++;
                }
                else
                {
                    counters.Unchanged++;
                }

                return;
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var cameraRigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigPrefabPath);
            var backdropPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AngkorWarLayout.PrefabAssetPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Host scene Global Light 2D targets every sorting layer EXCEPT Background
            // because PF_Backdrop_AngkorWar owns the Background Global Light 2D.
            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.intensity = 1f;
            var nonBackgroundLayers = new List<int>(SortingLayers.Ordered.Count);
            for (var i = 0; i < SortingLayers.Ordered.Count; i++)
            {
                var layerName = SortingLayers.Ordered[i];
                if (!string.Equals(layerName, SortingLayers.Background, StringComparison.Ordinal))
                {
                    nonBackgroundLayers.Add(SortingLayer.NameToID(layerName));
                }
            }

            light2D.targetSortingLayers = nonBackgroundLayers.ToArray();

            // 120-unit wide floor and walls at +/-60.
            CreateSandboxSolid("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 1f), sprite);
            CreateSandboxSolid("LeftWall", new Vector3(-60.5f, 6.5f, 0f), new Vector3(1f, 15f, 1f), sprite);
            CreateSandboxSolid("RightWall", new Vector3(60.5f, 6.5f, 0f), new Vector3(1f, 15f, 1f), sprite);

            // Five platforms at heights 2-6 to showcase vertical parallax.
            CreateSandboxSolid("Platform_01", new Vector3(-24f, 2f, 0f), new Vector3(4f, 0.5f, 1f), sprite);
            CreateSandboxSolid("Platform_02", new Vector3(-8f, 3.5f, 0f), new Vector3(4f, 0.5f, 1f), sprite);
            CreateSandboxSolid("Platform_03", new Vector3(6f, 5f, 0f), new Vector3(4f, 0.5f, 1f), sprite);
            CreateSandboxSolid("Platform_04", new Vector3(20f, 3f, 0f), new Vector3(4f, 0.5f, 1f), sprite);
            CreateSandboxSolid("Platform_05", new Vector3(36f, 6f, 0f), new Vector3(4f, 0.5f, 1f), sprite);

            var boundsGo = new GameObject("CameraBounds");
            boundsGo.layer = Layers.Trigger;
            var boundsCollider = boundsGo.AddComponent<PolygonCollider2D>();
            boundsCollider.isTrigger = true;
            boundsCollider.SetPath(0, new[]
            {
                new Vector2(-60f, -1f),
                new Vector2(60f, -1f),
                new Vector2(60f, 14f),
                new Vector2(-60f, 14f),
            });

            if (backdropPrefab != null)
            {
                var backdropInstance = (GameObject)PrefabUtility.InstantiatePrefab(backdropPrefab);
                backdropInstance.transform.position = Vector3.zero;
            }

            if (cameraRigPrefab != null)
            {
                var rigInstance = (GameObject)PrefabUtility.InstantiatePrefab(cameraRigPrefab);
                rigInstance.transform.position = Vector3.zero;
                var confiner = rigInstance.GetComponentInChildren<CinemachineConfiner2D>();
                if (confiner != null)
                {
                    confiner.BoundingShape2D = boundsCollider;
                }
            }

            if (playerPrefab != null)
            {
                var playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerInstance.transform.position = new Vector3(0f, 0.5f, 0f);
            }

            EnsureTrainingDummyInScene("TrainingDummy_01", new Vector3(4f, 0f, 0f));
            EnsureTrainingDummyInScene("TrainingDummy_02", new Vector3(10f, 0f, 0f));

            EditorSceneManager.SaveScene(scene, AngkorWarLayout.SandboxSceneAssetPath);
            counters.Created++;
        }

        private static void EnsurePlayerConfig(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerConfigPath) != null)
            {
                counters.Unchanged++;
                return;
            }

            var config = ScriptableObject.CreateInstance<PlayerConfig>();
            AssetDatabase.CreateAsset(config, PlayerConfigPath);
            counters.Created++;
        }

        private static void EnsurePlayerCombatConfig(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<PlayerCombatConfig>(PlayerArtLayout.CombatConfigAssetPath) != null)
            {
                counters.Unchanged++;
                return;
            }

            var config = ScriptableObject.CreateInstance<PlayerCombatConfig>();
            AssetDatabase.CreateAsset(config, PlayerArtLayout.CombatConfigAssetPath);
            counters.Created++;
        }

        private static void EnsureSkillAssets(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<LungeStrikeSkill>(PlayerArtLayout.LungeStrikeSkillAssetPath) == null)
            {
                var lunge = ScriptableObject.CreateInstance<LungeStrikeSkill>();
                AssetDatabase.CreateAsset(lunge, PlayerArtLayout.LungeStrikeSkillAssetPath);
                counters.Created++;
            }
            else
            {
                counters.Unchanged++;
            }

            if (AssetDatabase.LoadAssetAtPath<ThrowingKnifeSkill>(PlayerArtLayout.ThrowingKnifeSkillAssetPath) == null)
            {
                var knife = ScriptableObject.CreateInstance<ThrowingKnifeSkill>();
                AssetDatabase.CreateAsset(knife, PlayerArtLayout.ThrowingKnifeSkillAssetPath);
                counters.Created++;
            }
            else
            {
                counters.Unchanged++;
            }
        }

        private static void EnsureThrownKnifePrefab(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.ThrownKnifePrefabAssetPath) != null)
            {
                counters.Unchanged++;
                return;
            }

            var knifeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerArtLayout.KnifeSpriteAssetPath);
            var root = new GameObject("PF_ThrownKnife");
            try
            {
                var sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = knifeSprite;
                sr.sortingLayerName = SortingLayers.Effects;
                sr.sortingOrder = 0;
                sr.color = Color.white;

                root.AddComponent<ThrownKnife>();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerArtLayout.ThrownKnifePrefabAssetPath);
                counters.Created++;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void EnsureCombatArt(ref SetupCounters counters)
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var expectedCount = PlayerArtLayout.DummySprites.Count + PlayerArtLayout.VfxSprites.Count;
            var createdPngs = PlayerPlaceholderGenerator.GenerateMissingDummySprites(projectRoot);
            createdPngs += PlayerPlaceholderGenerator.GenerateMissingCombatFx(projectRoot);
            if (createdPngs > 0)
            {
                counters.Created += createdPngs;
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            counters.Unchanged += expectedCount - createdPngs;
        }

        private static void EnsureCombatFxPrefabs(ref SetupCounters counters)
        {
            EnsureOneShotFxPrefab(
                PlayerArtLayout.HitSparkPrefabAssetPath,
                "PF_HitSpark",
                PlayerArtLayout.GetHitSparkAssetPaths(),
                fps: 24f,
                sortingLayer: SortingLayers.Effects,
                sortingOrder: 0,
                ref counters);

            EnsureOneShotFxPrefab(
                PlayerArtLayout.DashDustPrefabAssetPath,
                "PF_DashDust",
                PlayerArtLayout.GetDashDustAssetPaths(),
                fps: 18f,
                sortingLayer: SortingLayers.Characters,
                sortingOrder: -1,
                ref counters);
        }

        private static void EnsureOneShotFxPrefab(
            string prefabPath,
            string objectName,
            string[] frameAssetPaths,
            float fps,
            string sortingLayer,
            int sortingOrder,
            ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            {
                counters.Unchanged++;
                return;
            }

            var frames = LoadSpritesAtPaths(frameAssetPaths);
            var root = new GameObject(objectName);
            try
            {
                var sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = frames.Length > 0 ? frames[0] : null;
                sr.sortingLayerName = sortingLayer;
                sr.sortingOrder = sortingOrder;
                sr.color = Color.white;

                var fx = root.AddComponent<OneShotSpriteFx>();
                var serialized = new SerializedObject(fx);
                var framesProp = serialized.FindProperty("_frames");
                framesProp.arraySize = frames.Length;
                for (var i = 0; i < frames.Length; i++)
                {
                    framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }

                serialized.FindProperty("_fps").floatValue = fps;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                counters.Created++;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Sprite[] LoadSpritesAtPaths(string[] assetPaths)
        {
            var sprites = new Sprite[assetPaths.Length];
            for (var i = 0; i < assetPaths.Length; i++)
            {
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(assetPaths[i]);
            }

            return sprites;
        }

        private static void EnsureTrainingDummyPrefab(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.TrainingDummyPrefabAssetPath) != null)
            {
                counters.Unchanged++;
                return;
            }

            var idleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerArtLayout.DummyIdleSpriteAssetPath);
            var hitSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerArtLayout.DummyHitSpriteAssetPath);
            var burstSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerArtLayout.DummyBurstSpriteAssetPath);

            var root = new GameObject("PF_TrainingDummy");
            try
            {
                root.layer = Layers.Enemy;

                var collider = root.AddComponent<BoxCollider2D>();
                collider.isTrigger = true;
                collider.size = new Vector2(0.5f, 0.75f);
                collider.offset = new Vector2(0f, 0.375f);

                var health = root.AddComponent<Health>();
                var serializedHealth = new SerializedObject(health);
                serializedHealth.FindProperty("_max").intValue = 6;
                serializedHealth.ApplyModifiedPropertiesWithoutUndo();

                var visualGo = new GameObject("Visual");
                visualGo.layer = Layers.Enemy;
                visualGo.transform.SetParent(root.transform, false);
                visualGo.transform.localPosition = Vector3.zero;

                var sr = visualGo.AddComponent<SpriteRenderer>();
                sr.sprite = idleSprite;
                sr.sortingLayerName = SortingLayers.Characters;
                sr.sortingOrder = -1;
                sr.color = Color.white;

                var dummy = root.AddComponent<TrainingDummy>();
                var serializedDummy = new SerializedObject(dummy);
                serializedDummy.FindProperty("_spriteRenderer").objectReferenceValue = sr;
                serializedDummy.FindProperty("_idleSprite").objectReferenceValue = idleSprite;
                serializedDummy.FindProperty("_hitSprite").objectReferenceValue = hitSprite;
                serializedDummy.FindProperty("_burstSprite").objectReferenceValue = burstSprite;
                serializedDummy.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerArtLayout.TrainingDummyPrefabAssetPath);
                counters.Created++;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static bool EnsureTrainingDummyInScene(string instanceName, Vector3 position)
        {
            if (GameObject.Find(instanceName) != null)
            {
                return false;
            }

            var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.TrainingDummyPrefabAssetPath);
            if (dummyPrefab == null)
            {
                return false;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefab);
            instance.name = instanceName;
            instance.transform.position = position;
            return true;
        }

        private static void EnsureCameraRigPrefab(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigPrefabPath) != null)
            {
                var existingRoot = PrefabUtility.LoadPrefabContents(CameraRigPrefabPath);
                try
                {
                    var changed = false;
                    var existingPixelPerfect = existingRoot.GetComponentInChildren<PixelPerfectCamera>();
                    if (existingPixelPerfect != null)
                    {
                        if (existingPixelPerfect.assetsPPU != PixelArtPpu)
                        {
                            existingPixelPerfect.assetsPPU = PixelArtPpu;
                            changed = true;
                        }

                        if (existingPixelPerfect.refResolutionX != ReferenceResolutionX)
                        {
                            existingPixelPerfect.refResolutionX = ReferenceResolutionX;
                            changed = true;
                        }

                        if (existingPixelPerfect.refResolutionY != ReferenceResolutionY)
                        {
                            existingPixelPerfect.refResolutionY = ReferenceResolutionY;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(existingRoot, CameraRigPrefabPath);
                        counters.Updated++;
                    }
                    else
                    {
                        counters.Unchanged++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(existingRoot);
                }

                return;
            }

            var root = new GameObject("PF_CameraRig");
            try
            {
                var mainCamGo = new GameObject("Main Camera");
                mainCamGo.tag = "MainCamera";
                mainCamGo.transform.SetParent(root.transform, false);
                mainCamGo.transform.localPosition = new Vector3(0f, 0f, -10f);

                var cam = mainCamGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = DefaultOrthoSize;
                cam.backgroundColor = new Color(0.11f, 0.12f, 0.16f, 1f);
                mainCamGo.AddComponent<AudioListener>();
                mainCamGo.AddComponent<UniversalAdditionalCameraData>();
                mainCamGo.AddComponent<CinemachineBrain>();

                var pixelPerfect = mainCamGo.AddComponent<PixelPerfectCamera>();
                pixelPerfect.assetsPPU = PixelArtPpu;
                pixelPerfect.refResolutionX = ReferenceResolutionX;
                pixelPerfect.refResolutionY = ReferenceResolutionY;

                var vcamGo = new GameObject("CinemachineCamera");
                vcamGo.transform.SetParent(root.transform, false);
                vcamGo.transform.localPosition = new Vector3(0f, 0f, -10f);

                var vcam = vcamGo.AddComponent<CinemachineCamera>();
                var lens = vcam.Lens;
                lens.OrthographicSize = DefaultOrthoSize;
                vcam.Lens = lens;

                var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
                composer.Damping = new Vector3(0.35f, 0.35f, 0f);
                vcamGo.AddComponent<CinemachineConfiner2D>();
                vcamGo.AddComponent<CinemachinePixelPerfect>();
                vcamGo.AddComponent<CameraFollowBinder>();

                PrefabUtility.SaveAsPrefabAsset(root, CameraRigPrefabPath);
                counters.Created++;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void EnsurePlayerArt(ref SetupCounters counters)
        {
            var projectRoot = PlayerArtLayout.GetProjectRoot();
            var fullFolder = Path.Combine(projectRoot, PlayerArtLayout.SpritesFolderAssetPath);
            var createdAny = false;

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

            var expectedCount = PlayerArtLayout.GetAllExpectedPngs().Count;
            var createdPngs = PlayerPlaceholderGenerator.GenerateMissing(projectRoot);
            if (createdPngs > 0)
            {
                counters.Created += createdPngs;
                createdAny = true;
            }

            counters.Unchanged += expectedCount - createdPngs;

            if (createdAny)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void EnsurePlayerPrefab(ref SetupCounters counters)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                var config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerConfigPath);
                var root = new GameObject("PF_Player");
                try
                {
                    root.layer = Layers.Player;

                    var body = root.AddComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;

                    var collider = root.AddComponent<CapsuleCollider2D>();
                    collider.size = new Vector2(0.8f, 1.0f);

                    var motor = root.AddComponent<PlayerMotor2D>();
                    if (config != null)
                    {
                        var serializedMotor = new SerializedObject(motor);
                        serializedMotor.FindProperty("_config").objectReferenceValue = config;
                        serializedMotor.ApplyModifiedPropertiesWithoutUndo();
                    }

                    root.AddComponent<PlayerController>();
                    root.AddComponent<PlayerAnimator>();
                    root.AddComponent<Interactor2D>();

                    EnsurePlayerVisualAndAnimator(root);

                    PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                    counters.Created++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }

                return;
            }

            var existingRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var modified = EnsurePlayerVisualAndAnimator(existingRoot);
                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(existingRoot, PlayerPrefabPath);
                    counters.Updated++;
                }
                else
                {
                    counters.Unchanged++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(existingRoot);
            }
        }

        private static bool EnsurePlayerVisualAndAnimator(GameObject root)
        {
            var modified = false;
            var placeholderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
            var idleSprites = LoadPlayerSequenceSprites(PlayerClip.Idle);
            var idleFirst = idleSprites.Length > 0 ? idleSprites[0] : null;

            var visualTransform = root.transform.Find(PlayerArtLayout.VisualChildName);
            var rootSr = root.GetComponent<SpriteRenderer>();

            // One-time migration when PF_Player still uses the placeholder square on the root
            // or does not yet have a Visual child positioned at collider bottom (0, -0.5, 0).
            var hasPlaceholderRoot = rootSr != null &&
                                     (placeholderSprite == null || ReferenceEquals(rootSr.sprite, placeholderSprite));

            if (visualTransform == null)
            {
                var visualGo = new GameObject(PlayerArtLayout.VisualChildName);
                visualGo.layer = root.layer;
                visualGo.transform.SetParent(root.transform, false);
                visualGo.transform.localPosition = PlayerArtLayout.VisualLocalPosition;

                var visualSr = visualGo.AddComponent<SpriteRenderer>();
                visualSr.sprite = idleFirst;
                visualSr.sortingLayerName = SortingLayers.Characters;
                visualSr.sortingOrder = 0;
                visualSr.color = Color.white;

                visualTransform = visualGo.transform;
                modified = true;

                if (rootSr != null && hasPlaceholderRoot)
                {
                    UnityEngine.Object.DestroyImmediate(rootSr);
                }
            }
            else if (hasPlaceholderRoot)
            {
                UnityEngine.Object.DestroyImmediate(rootSr);
                modified = true;
            }

            if (!visualTransform.TryGetComponent<SpriteRenderer>(out var targetSr))
            {
                targetSr = visualTransform.gameObject.AddComponent<SpriteRenderer>();
                targetSr.sprite = idleFirst;
                targetSr.sortingLayerName = SortingLayers.Characters;
                targetSr.sortingOrder = 0;
                targetSr.color = Color.white;
                modified = true;
            }
            else if (targetSr.sprite == null && idleFirst != null)
            {
                targetSr.sprite = idleFirst;
                modified = true;
            }

            if (root.TryGetComponent<PlayerAnimator>(out var playerAnimator))
            {
                modified |= EnsurePlayerAnimatorWired(playerAnimator, targetSr);
            }

            // Ensure Visual/SlashFx child on Effects sorting layer.
            var slashTransform = visualTransform.Find(PlayerArtLayout.SlashFxChildName);
            SpriteRenderer slashSr;
            if (slashTransform == null)
            {
                var slashGo = new GameObject(PlayerArtLayout.SlashFxChildName);
                slashGo.layer = root.layer;
                slashGo.transform.SetParent(visualTransform, false);
                slashGo.transform.localPosition = Vector3.zero;
                slashSr = slashGo.AddComponent<SpriteRenderer>();
                slashSr.sortingLayerName = SortingLayers.Effects;
                slashSr.sortingOrder = 0;
                slashSr.color = Color.white;
                slashSr.enabled = false;
                modified = true;
            }
            else if (!slashTransform.TryGetComponent(out slashSr))
            {
                slashSr = slashTransform.gameObject.AddComponent<SpriteRenderer>();
                slashSr.sortingLayerName = SortingLayers.Effects;
                slashSr.sortingOrder = 0;
                slashSr.color = Color.white;
                slashSr.enabled = false;
                modified = true;
            }

            // Ensure PlayerActions wired to PlayerCombatConfig_Default.
            if (!root.TryGetComponent<PlayerActions>(out var playerActions))
            {
                playerActions = root.AddComponent<PlayerActions>();
                modified = true;
            }

            var combatConfig = AssetDatabase.LoadAssetAtPath<PlayerCombatConfig>(PlayerArtLayout.CombatConfigAssetPath);
            if (combatConfig != null)
            {
                var serializedActions = new SerializedObject(playerActions);
                var cfgProp = serializedActions.FindProperty("_config");
                if (cfgProp.objectReferenceValue == null)
                {
                    cfgProp.objectReferenceValue = combatConfig;
                    serializedActions.ApplyModifiedPropertiesWithoutUndo();
                    modified = true;
                }
            }

            // Ensure PlayerFx wired to SlashFx, slash sprite arrays, and pooled FX prefabs.
            if (!root.TryGetComponent<PlayerFx>(out var playerFx))
            {
                playerFx = root.AddComponent<PlayerFx>();
                modified = true;
            }

            modified |= EnsurePlayerFxWired(playerFx, slashSr);

            // Ensure PlayerSkills with 2 starter skill slots and PF_ThrownKnife prefab.
            if (!root.TryGetComponent<PlayerSkills>(out var playerSkills))
            {
                playerSkills = root.AddComponent<PlayerSkills>();
                modified = true;
            }

            modified |= EnsurePlayerSkillsWired(playerSkills);
            modified |= DangerSetup.EnsurePlayerCanBeHurt(root);
            modified |= Level01Setup.EnsurePlayerCanCall(root);

            return modified;
        }

        private static bool EnsurePlayerSkillsWired(PlayerSkills playerSkills)
        {
            var serialized = new SerializedObject(playerSkills);
            var changed = false;

            var slotsProp = serialized.FindProperty("_slots");
            if (slotsProp.arraySize < 2)
            {
                slotsProp.arraySize = 2;
                changed = true;
            }

            var slot0 = slotsProp.GetArrayElementAtIndex(0);
            if (slot0.objectReferenceValue == null)
            {
                var lunge = AssetDatabase.LoadAssetAtPath<PlayerSkillDefinition>(PlayerArtLayout.LungeStrikeSkillAssetPath);
                if (lunge != null)
                {
                    slot0.objectReferenceValue = lunge;
                    changed = true;
                }
            }

            var slot1 = slotsProp.GetArrayElementAtIndex(1);
            if (slot1.objectReferenceValue == null)
            {
                var knife = AssetDatabase.LoadAssetAtPath<PlayerSkillDefinition>(PlayerArtLayout.ThrowingKnifeSkillAssetPath);
                if (knife != null)
                {
                    slot1.objectReferenceValue = knife;
                    changed = true;
                }
            }

            var knifePrefabProp = serialized.FindProperty("_thrownKnifePrefab");
            if (knifePrefabProp.objectReferenceValue == null)
            {
                var knifeGo = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.ThrownKnifePrefabAssetPath);
                if (knifeGo != null && knifeGo.TryGetComponent<ThrownKnife>(out var knifeComp))
                {
                    knifePrefabProp.objectReferenceValue = knifeComp;
                    changed = true;
                }
            }

            if (changed)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed;
        }

        private static bool EnsurePlayerFxWired(PlayerFx playerFx, SpriteRenderer slashSr)
        {
            var serialized = new SerializedObject(playerFx);
            var changed = false;

            var slashProp = serialized.FindProperty("_slashRenderer");
            if (slashProp.objectReferenceValue == null && slashSr != null)
            {
                slashProp.objectReferenceValue = slashSr;
                changed = true;
            }

            changed |= EnsureSpriteArrayFilled(serialized.FindProperty("_slash1Frames"), PlayerArtLayout.GetSlashFxAssetPaths("Slash1"));
            changed |= EnsureSpriteArrayFilled(serialized.FindProperty("_slash2Frames"), PlayerArtLayout.GetSlashFxAssetPaths("Slash2"));
            changed |= EnsureSpriteArrayFilled(serialized.FindProperty("_slash3Frames"), PlayerArtLayout.GetSlashFxAssetPaths("Slash3"));
            changed |= EnsureSpriteArrayFilled(serialized.FindProperty("_slashAirFrames"), PlayerArtLayout.GetSlashFxAssetPaths("SlashAir"));

            var sparkProp = serialized.FindProperty("_hitSparkPrefab");
            if (sparkProp.objectReferenceValue == null)
            {
                var sparkGo = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.HitSparkPrefabAssetPath);
                if (sparkGo != null && sparkGo.TryGetComponent<OneShotSpriteFx>(out var sparkFx))
                {
                    sparkProp.objectReferenceValue = sparkFx;
                    changed = true;
                }
            }

            var dustProp = serialized.FindProperty("_dashDustPrefab");
            if (dustProp.objectReferenceValue == null)
            {
                var dustGo = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerArtLayout.DashDustPrefabAssetPath);
                if (dustGo != null && dustGo.TryGetComponent<OneShotSpriteFx>(out var dustFx))
                {
                    dustProp.objectReferenceValue = dustFx;
                    changed = true;
                }
            }

            if (changed)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed;
        }

        private static bool EnsureSpriteArrayFilled(SerializedProperty arrayProp, string[] assetPaths)
        {
            var needsFill = arrayProp.arraySize == 0;
            if (!needsFill)
            {
                for (var i = 0; i < arrayProp.arraySize; i++)
                {
                    if (arrayProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    {
                        needsFill = true;
                        break;
                    }
                }
            }

            if (!needsFill)
            {
                return false;
            }

            var sprites = LoadSpritesAtPaths(assetPaths);
            arrayProp.arraySize = sprites.Length;
            for (var i = 0; i < sprites.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }

            return true;
        }

        private static bool EnsurePlayerAnimatorWired(PlayerAnimator animator, SpriteRenderer targetRenderer)
        {
            var serialized = new SerializedObject(animator);
            var changed = false;

            var srProp = serialized.FindProperty("_spriteRenderer");
            if (srProp.objectReferenceValue == null && targetRenderer != null)
            {
                srProp.objectReferenceValue = targetRenderer;
                changed = true;
            }

            var clipsProp = serialized.FindProperty("_clips");
            var sequences = PlayerArtLayout.Sequences;

            for (var s = 0; s < sequences.Count; s++)
            {
                var seq = sequences[s];
                var existingIndex = FindClipEntryIndex(clipsProp, seq.Clip);
                if (existingIndex < 0)
                {
                    var newIndex = clipsProp.arraySize;
                    clipsProp.InsertArrayElementAtIndex(newIndex);
                    var entryProp = clipsProp.GetArrayElementAtIndex(newIndex);
                    PopulateClipEntry(entryProp, seq, LoadPlayerSequenceSprites(seq.Clip));
                    changed = true;
                    continue;
                }

                // Never overwrite tuned values; only fill if the frames array is empty or has a missing sprite.
                var existingEntry = clipsProp.GetArrayElementAtIndex(existingIndex);
                var framesProp = existingEntry.FindPropertyRelative("Frames");
                var hasMissingSprite = framesProp.arraySize == 0;
                if (!hasMissingSprite)
                {
                    for (var f = 0; f < framesProp.arraySize; f++)
                    {
                        if (framesProp.GetArrayElementAtIndex(f).objectReferenceValue == null)
                        {
                            hasMissingSprite = true;
                            break;
                        }
                    }
                }

                if (hasMissingSprite)
                {
                    var sprites = LoadPlayerSequenceSprites(seq.Clip);
                    framesProp.arraySize = sprites.Length;
                    for (var f = 0; f < sprites.Length; f++)
                    {
                        framesProp.GetArrayElementAtIndex(f).objectReferenceValue = sprites[f];
                    }

                    changed = true;
                }
            }

            if (changed)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed;
        }

        private static int FindClipEntryIndex(SerializedProperty clipsProp, PlayerClip clip)
        {
            var targetId = (int)clip;
            for (var i = 0; i < clipsProp.arraySize; i++)
            {
                var entry = clipsProp.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("Clip").intValue == targetId)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void PopulateClipEntry(
            SerializedProperty entryProp,
            PlayerArtLayout.SequenceSpec seq,
            Sprite[] sprites)
        {
            entryProp.FindPropertyRelative("Clip").intValue = (int)seq.Clip;
            entryProp.FindPropertyRelative("Fps").floatValue = seq.Fps;
            entryProp.FindPropertyRelative("Loop").boolValue = seq.Loop;

            var framesProp = entryProp.FindPropertyRelative("Frames");
            framesProp.arraySize = sprites.Length;
            for (var f = 0; f < sprites.Length; f++)
            {
                framesProp.GetArrayElementAtIndex(f).objectReferenceValue = sprites[f];
            }
        }

        private static Sprite[] LoadPlayerSequenceSprites(PlayerClip clip)
        {
            if (!PlayerArtLayout.TryGetSequence(clip, out var seq))
            {
                return Array.Empty<Sprite>();
            }

            var result = new Sprite[seq.FrameCount];
            for (var f = 0; f < seq.FrameCount; f++)
            {
                result[f] = AssetDatabase.LoadAssetAtPath<Sprite>(seq.GetFrameAssetPath(f));
            }

            return result;
        }

        private static void EnsureSandboxMovementScene(ref SetupCounters counters)
        {
            if (File.Exists(SandboxMovementScenePath))
            {
                var existingScene = EditorSceneManager.OpenScene(SandboxMovementScenePath, OpenSceneMode.Single);
                var updated = false;
                updated |= EnsureTrainingDummyInScene("TrainingDummy_01", new Vector3(-4f, 0f, 0f));
                updated |= EnsureTrainingDummyInScene("TrainingDummy_02", new Vector3(-8f, 0f, 0f));

                if (updated)
                {
                    EditorSceneManager.SaveScene(existingScene, SandboxMovementScenePath);
                    counters.Updated++;
                }
                else
                {
                    counters.Unchanged++;
                }

                return;
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var cameraRigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigPrefabPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.intensity = 1f;

            CreateSandboxSolid("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 1f), sprite);
            CreateSandboxSolid("LeftWall", new Vector3(-15.5f, 4.5f, 0f), new Vector3(1f, 10f, 1f), sprite);
            CreateSandboxSolid("RightWall", new Vector3(15.5f, 4.5f, 0f), new Vector3(1f, 10f, 1f), sprite);

            var boundsGo = new GameObject("CameraBounds");
            boundsGo.layer = Layers.Trigger;
            var boundsCollider = boundsGo.AddComponent<PolygonCollider2D>();
            boundsCollider.isTrigger = true;
            boundsCollider.SetPath(0, new[]
            {
                new Vector2(-15f, -1f),
                new Vector2(15f, -1f),
                new Vector2(15f, 11f),
                new Vector2(-15f, 11f),
            });

            if (cameraRigPrefab != null)
            {
                var rigInstance = (GameObject)PrefabUtility.InstantiatePrefab(cameraRigPrefab);
                rigInstance.transform.position = Vector3.zero;
                var confiner = rigInstance.GetComponentInChildren<CinemachineConfiner2D>();
                if (confiner != null)
                {
                    confiner.BoundingShape2D = boundsCollider;
                }
            }

            if (playerPrefab != null)
            {
                var playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerInstance.transform.position = new Vector3(0f, 0.5f, 0f);
            }

            var interactableGo = new GameObject("DebugInteractable");
            interactableGo.layer = Layers.Interactable;
            interactableGo.transform.position = new Vector3(3.5f, 0.5f, 0f);
            var interactableSprite = interactableGo.AddComponent<SpriteRenderer>();
            interactableSprite.sprite = sprite;
            interactableSprite.sortingLayerName = SortingLayers.World;
            interactableSprite.color = new Color(0.95f, 0.78f, 0.25f, 1f);
            var interactableCollider = interactableGo.AddComponent<BoxCollider2D>();
            interactableCollider.isTrigger = true;
            interactableGo.AddComponent<DebugInteractable>();

            EnsureTrainingDummyInScene("TrainingDummy_01", new Vector3(-4f, 0f, 0f));
            EnsureTrainingDummyInScene("TrainingDummy_02", new Vector3(-8f, 0f, 0f));

            EditorSceneManager.SaveScene(scene, SandboxMovementScenePath);
            counters.Created++;
        }

        private static void CreateSandboxSolid(string objectName, Vector3 position, Vector3 scale, Sprite sprite)
        {
            var go = new GameObject(objectName);
            go.layer = Layers.World;
            go.transform.position = position;
            go.transform.localScale = scale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = SortingLayers.World;
            sr.color = new Color(0.28f, 0.31f, 0.38f, 1f);

            go.AddComponent<BoxCollider2D>();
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
