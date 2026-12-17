# Where are u

A 2D side-view pixel-art game built on **Unity 6 (`6000.7.0f1`)** with the Universal Render Pipeline (2D Renderer), Cinemachine 3, the new Input System, and UI Toolkit.

## Requirements & Opening the Project

- **Unity Editor:** `6000.7.0f1` (`C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe`). Do not open the project with any other Unity version.
- **Git + Git LFS:** Binary assets (sprites, audio, fonts) are tracked with Git LFS. Run `git lfs pull` after cloning.
- **Opening the project:** Open this folder via Unity Hub targeting `6000.7.0f1`.
- **Re-syncing generated project setup:** In Unity, run **Tools ▸ Where Are U ▸ Run Project Setup** (idempotent).

## Verification (`Tools/verify.ps1`)

Close the Unity Editor before running batch-mode verification (Unity locks the project while open).

From Windows PowerShell 5.1 at the repository root:

```powershell
# Full run: ProjectSetup + compile check + EditMode tests + PlayMode tests
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\verify.ps1

# Compile and ProjectSetup only
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\verify.ps1 -SkipTests

# Compile + EditMode tests only (skip PlayMode)
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\verify.ps1 -SkipPlayMode
```

Logs and NUnit XML reports are written to `Logs/` (git-ignored).

## Folder Map

```text
Assets/
└─ _Project/                      # All project-owned assets and code
   ├─ Art/                        # Sprites, Animations, Tilesets, Materials, VFX, Fonts (64 PPU pixel art)
   ├─ Audio/                      # Music, SFX, Mixers (MainMixer.mixer)
   ├─ Data/Config/                # ScriptableObject configs (PlayerConfig_Default.asset, ...)
   ├─ Prefabs/                    # Characters (PF_Player), Environment, Interactables, Systems (PF_CameraRig)
   ├─ Resources/                  # Systems.prefab ONLY (bootstrapped automatically before scene load)
   ├─ Scenes/                     # MainMenu.unity, Levels/Level_01.unity, Sandbox/ (dev only, not in build)
   ├─ Scripts/
   │  ├─ Runtime/
   │  │  ├─ Core/                 # WhereAreU.Core.asmdef (events, services, input, game flow, scenes, audio, save, settings)
   │  │  ├─ Gameplay/             # WhereAreU.Gameplay.asmdef (player motor/controller/animator, camera, interaction)
   │  │  └─ UI/                   # WhereAreU.UI.asmdef (UI Toolkit screens, router, fader)
   │  └─ Editor/                  # WhereAreU.Editor.asmdef (ProjectSetup, SpriteImportDefaults)
   ├─ Settings/                   # URP 2D, PhysicsCore2D, Input/GameInput.inputactions
   ├─ Tests/                      # EditMode/ and PlayMode/ NUnit test assemblies
   └─ UI/                         # Screens/*.uxml, Styles/Common.uss, Theme/GameTheme.tss, PanelSettings.asset
Docs/                             # Architecture and planning documents
Tools/                            # verify.ps1 automation
```

## I want to add… → put it here

| I want to add… | Put it here | Notes |
|---|---|---|
| A service | `Assets/_Project/Scripts/Runtime/Core/<Domain>/` | Define an interface in Core, register in `Awake()` via `Services.Register<T>`, unregister in `OnDestroy()`, and add the host component to `Systems.prefab` in `ProjectSetup`. |
| An event | `Assets/_Project/Scripts/Runtime/Core/Events/GameEvents.cs` | Declare a `public readonly struct ... : IEvent`. Subscribe in `OnEnable()`, unsubscribe in `OnDisable()`. |
| A UI screen | `Assets/_Project/UI/Screens/<Name>Screen.uxml` + `Assets/_Project/Scripts/Runtime/UI/Screens/<Name>Screen.cs` | Reference the UXML in `UIRoot.uxml`, subclass `UIScreen`, wire into `UIRouter`. UI may only reference `WhereAreU.Core`. |
| A level | `Assets/_Project/Scenes/Levels/Level_<NN>.unity` | Add the scene constant to `SceneNames.cs` and register its path in `ProjectSetup.cs`, then run **Run Project Setup** to update Build Settings. |
| A sound | `Assets/_Project/Audio/SFX/` or `Music/` + `SoundDefinition` asset | Create via **Assets ▸ Create ▸ Where Are U ▸ Audio ▸ Sound Definition** and play through `Services.Get<IAudioService>()`. |
| An interactable | `Assets/_Project/Scripts/Runtime/Gameplay/Interaction/` + prefab in `Prefabs/Interactables/` | Implement `IInteractable`, put the collider on layer `Layers.Interactable` (layer 8), and mark trigger if non-solid. |

See [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md) for assembly rules, domain-reload guidelines, and step-by-step recipes.
