# "Where are u" — Architecture Guide

This is the living architecture reference for **Where are u** (Unity `6000.7.0f1`, 2D URP, Side-View Platformer, 64 PPU Pixel Art at `1280×720` reference resolution, UI Toolkit).

---

## 1. Assembly Architecture & Dependency Rule

```mermaid
flowchart LR
    Core["WhereAreU.Core"]
    Gameplay["WhereAreU.Gameplay"]
    UI["WhereAreU.UI"]
    Editor["WhereAreU.Editor"]
    EditTests["WhereAreU.Tests.EditMode"]
    PlayTests["WhereAreU.Tests.PlayMode"]

    InputSys["Unity.InputSystem"]
    CM["Unity.Cinemachine"]
    URP["Unity.RenderPipelines.Universal.*"]
    TestRunner["Unity TestRunner + NUnit"]

    Core --> InputSys
    Gameplay --> Core
    Gameplay --> CM
    UI --> Core

    Editor --> Core
    Editor --> Gameplay
    Editor --> UI
    Editor --> CM
    Editor --> InputSys
    Editor --> URP

    EditTests --> Core
    EditTests --> Gameplay
    EditTests --> UI
    EditTests --> Editor
    EditTests --> TestRunner

    PlayTests --> Core
    PlayTests --> Gameplay
    PlayTests --> UI
    PlayTests --> TestRunner
```

**Hard boundary:** `WhereAreU.Gameplay` and `WhereAreU.UI` **never** reference each other. All cross-boundary communication goes through:
- Typed struct events in `WhereAreU.Core.Events.EventBus<T>` (`GameEvents.cs`), and
- Service interfaces registered in `WhereAreU.Core.Services` (`IGameFlow`, `IScreenFader`, `IAudioService`, `ISaveService`, `SettingsService`, `InputReader`, `SceneLoader`).

---

## 2. Game Flow State Machine

```mermaid
stateDiagram-v2
    [*] --> Boot : GameBootstrapper instantiates [Systems]
    Boot --> MainMenu : Active scene is MainMenu
    Boot --> Playing : Active scene is Level_* or Sandbox_*
    MainMenu --> Playing : StartNewGame() -> Load Level_01
    Playing --> Paused : PausePressed / TogglePause()
    Paused --> Playing : CancelPressed / TogglePause()
    Paused --> MainMenu : ReturnToMainMenu() -> Load MainMenu
    MainMenu --> [*] : QuitGame()
```

- **Playing:** `Time.timeScale = 1`, `InputReader.EnableGameplayInput()`.
- **Paused:** `Time.timeScale = 0`, `InputReader.EnableUIInput()`.
- **MainMenu:** `Time.timeScale = 1`, `InputReader.EnableUIInput()`.
- **Pressing Play in any scene works:** `GameBootstrapper` instantiates `Resources/Systems.prefab` during `BeforeSceneLoad` and calls `DontDestroyOnLoad`. `Boot` inspects the active scene name so developers can press Play directly in `Level_01` or `Sandbox_Movement`.

---

## 3. Core Building Blocks

| Component | Location | Responsibility |
|---|---|---|
| `GameBootstrapper` | `Core/Bootstrap` | Loads `Resources/Systems.prefab` on `BeforeSceneLoad` and marks it `DontDestroyOnLoad`. |
| `Services` | `Core/Services` | Static service registry (`Register`, `Get`, `TryGet`, `Unregister`), reset on `SubsystemRegistration`. |
| `EventBus<T>` / `EventBusRegistry` | `Core/Events` | Allocation-light typed `struct` pub/sub for discrete notifications (never per-frame). |
| `StateMachine` / `IState` | `Core/StateMachine` | Generic FSM queuing re-entrant transitions requested during `Enter`/`Exit`. |
| `InputReader` / `InputHost` | `Core/Input` | Plain C# facade over generated `GameInput.cs`, exposing typed events and exclusive Player/UI map switching. |
| `GameFlow` (`IGameFlow`) | `Core/Game` | Application lifecycle FSM controlling `Time.timeScale`, input maps, and `GameStateChanged`. |
| `SceneLoader` / `IScreenFader` | `Core/Scenes` | Async `Awaitable` scene loading with fade transitions and concurrent-load rejection. |
| `AudioService` (`IAudioService`) | `Core/Audio` | Dual-source unscaled music crossfade, pooled SFX voices (steal oldest), mixer routing. |
| `JsonSaveService` (`ISaveService`) | `Core/Save` | Atomic `.tmp` write + `.bak` rollback + versioned `IVersionedSaveData.Migrate()` in `<persistentDataPath>/saves`. |
| `SettingsService` / `SettingsHost` | `Core/Settings` | Persists `GameSettings` in slot `settings`, applies audio/display settings at boot, raises `SettingsChanged`. |
| `Log` | `Core/Common` | `[Conditional]` logging wrapper (`Info`/`Warn` stripped in release builds; `Error`/`Exception` always active). |

---

## 4. Gameplay & Art Defaults

- **Camera view (D1):** Side-view platformer. `PlayerConfig` derives `Gravity`, `JumpVelocity`, and `GravityScale` from `JumpHeight` and `TimeToApex`. `PlayerMotor2D` processes all physics in `FixedUpdate` via `Rigidbody2D.linearVelocity`, with coyote time (`0.1 s`), jump buffer (`0.1 s`), jump cut on release, and `IsTouching(ContactFilter2D)` ground checks filtered to layer `World` (`45°–135°`).
- **Art style (D2):** Pixel art at **64 PPU**, reference resolution **1280×720** (`PF_CameraRig` uses URP `PixelPerfectCamera` + `CinemachinePixelPerfect` + `CinemachinePositionComposer` + `CinemachineConfiner2D`).
- **Sprite import defaults:** `SpriteImportDefaults` (`AssetPostprocessor`) configures textures placed under `Assets/_Project/Art/` **on first import only** (`Sprite`, `64 PPU`, mipmaps off, `Point` filter, uncompressed).
- **Interaction:** `Interactor2D` queries `Physics2D.OverlapCircle` on `Layers.Interactable` in `FixedUpdate` using a reused `List<Collider2D>` and raises `InteractionTargetChanged` only when the closest `IInteractable` changes.

---

## 5. Domain Reload Off — The Static-Reset Rule

Enter Play Mode Options has **Domain Reload disabled** for fast Editor iteration. As a result, static fields and static events **persist across Editor Play sessions**.

Every class in `Assets/_Project/Scripts` with mutable static state **must** reset it in a method marked:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
private static void ResetStaticState()
{
    s_myCache.Clear();
}
```

For generic static classes like `EventBus<T>`, static constructors do not re-run when domain reload is off; register each closed type's `Clear` delegate once into a never-cleared `EventBusRegistry` list, and iterate that list on `SubsystemRegistration`.

### Additional Code Rules

- **Unity 6 APIs:** Use `Rigidbody2D.linearVelocity` / `linearDamping` / `bodyType`, `FindAnyObjectByType`, `Physics2D.OverlapCircle(..., ContactFilter2D, List<Collider2D>)`, and `Awaitable`.
- **No `?.` or `??` on `UnityEngine.Object`:** Always check `obj != null` so Unity's destroyed-object overload runs.
- **No `public` fields on `MonoBehaviour`s:** Use `[SerializeField] private Type _field;` with `[Header]`, `[Tooltip]`, `[Min]`/`[Range]`, and `OnValidate()`.
- **No `Debug.Log` outside `Log.cs`:** Always log through `WhereAreU.Core.Common.Log`.
- **Paired subscriptions:** Subscribe in `OnEnable`, unsubscribe in `OnDisable`; plain C# subscribers unsubscribe in `Dispose`.

---

## 6. Recipes

### Add a Service

1. Define an interface in `Assets/_Project/Scripts/Runtime/Core/<Domain>/IMyService.cs`.
2. Implement the service (prefer a plain C# class with a thin `MonoBehaviour` host when testable without Unity lifecycle).
3. In the host's `Awake()`, call `Services.Register<IMyService>(instance)`. In `OnDestroy()`, call `Services.Unregister<IMyService>(instance)` and `Dispose()` if applicable.
4. Register the component in `ProjectSetup.EnsureSystemsComponents` (`Assets/_Project/Scripts/Editor/Setup/ProjectSetup.cs`) and run **Tools ▸ Where Are U ▸ Run Project Setup**.
5. Consumers resolve it with `Services.Get<IMyService>()` or `Services.TryGet<IMyService>(out var svc)` (from `Start()`/`OnEnable()` for sibling systems on `[Systems]`).

### Add an Event

1. Add a `public readonly struct MyEvent : IEvent` in `Assets/_Project/Scripts/Runtime/Core/Events/GameEvents.cs`.
2. Raise it with `EventBus<MyEvent>.Raise(new MyEvent(...));`.
3. Subscribe in `OnEnable()` (`EventBus<MyEvent>.Subscribe(OnMyEvent)`) and unsubscribe in `OnDisable()` (`EventBus<MyEvent>.Unsubscribe(OnMyEvent)`).

### Add a UI Screen

1. Create `Assets/_Project/UI/Screens/<Name>Screen.uxml` using kebab-case element `name` attributes and styles from `Common.uss`.
2. Add `<ui:Template>` and `<ui:Instance name="<name>-screen" class="screen-slot" />` to `Assets/_Project/UI/Screens/UIRoot.uxml`.
3. Create `Assets/_Project/Scripts/Runtime/UI/Screens/<Name>Screen.cs` deriving from `UIScreen`. Store queried element names as `private const string` fields, bind callbacks in the constructor, and unbind them in `Dispose()`.
4. Construct, hide, and route the screen in `UIRouter.cs` (using `GameStateChanged` for base screens or `PushModal` / `PopModal` for overlays).

### Add a Scene

1. Create the scene under `Assets/_Project/Scenes/Levels/Level_<NN>.unity` (or `Sandbox/Sandbox_<Topic>.unity` for dev-only sandboxes).
2. For build scenes:
   - Add a `public const string` to `SceneNames.cs` and include it in `SceneNames.BuildOrder`.
   - Map its path in `ProjectSetup.s_scenePathsByName`.
   - Run **Tools ▸ Where Are U ▸ Run Project Setup** (or `Tools/verify.ps1`) to update Build Settings and verify `ProjectConfigTests` + `BuildScenesSmokeTests`.
3. Drop `PF_CameraRig`, `PF_Player`, and a `CameraBounds` trigger (`PolygonCollider2D` on layer `Trigger`) into playable level scenes.

---

## 7. Backdrops

Side-scrolling parallax backdrops (such as `Assets/_Project/Prefabs/Environment/PF_Backdrop_AngkorWar.prefab`) live under `WhereAreU.Gameplay.Backdrop` and are strictly decorative (no `Collider2D`, no `Rigidbody2D`, and no gameplay layers).

### How Follow Factors Work

`ParallaxRig` on the prefab root collects child `ParallaxLayer` components once in `Awake()` and drives them in lockstep with the camera (`CinemachineCore.CameraUpdatedEvent` when a `CinemachineBrain` is present, or `LateUpdate()` as a fallback), wrapped in a `Backdrop.Parallax` `ProfilerMarker` with 0 B GC allocation per frame.

Each layer computes its position from its authored anchor (`_anchorCameraPosition` on the rig) and the camera displacement:

```text
layerPosition = anchor + (cameraPosition - anchorCameraPosition) * follow
```

- **`follow = 0`:** fixed in world space, moving at the same speed as platforms and the player.
- **`follow = 1`:** locked to the camera, as if infinitely far away (e.g. `Sky` and `Embers`).
- **`0 < follow < 1`:** distant midground/background layers (`FarSmoke`, `Temple`, `Moat`, `FarArmies`, `BattleLine`, `GroundHaze`); values closer to 1 feel farther away.
- **`follow < 0`:** foreground parallax in front of gameplay (e.g. `NearSmoke` at `-0.15 / 0`), kept at `alpha <= 0.35` so gameplay stays highest contrast.

Looping layers (`_loopX = true`) use `SpriteDrawMode.Tiled` sized to `(ceil(20 / tileWidth) + 2) * tileWidth` and wrap around `cameraX` via `ParallaxMath.WrapX`. Solid horizon layers carry a `Fill` child stretched 20 units downward so vertical jumps never reveal a gap.

### Lighting & Host Scenes

- `PF_Backdrop_AngkorWar` owns its own `Global Light 2D` (`BackdropGlobalLight`) and fire point lights, all targeting **only** the `Background` sorting layer.
- Any scene hosting a backdrop prefab must set its own `Global Light 2D` `targetSortingLayers` to every sorting layer **except** `Background` (two global lights on the same sorting layer emit a URP warning and fail smoke tests).

### Replace Art in Place

All backdrop PNGs under `Assets/_Project/Art/Backgrounds/AngkorWar/` are packed into `ATLAS_AngkorWar.spriteatlasv2`, use `64 PPU`, `Point` filtering, `Full Rect` mesh, bottom-centre pivot, binary alpha (`0` or `255`), and strictly the 32 colours in `ArtSource/AngkorWar/palette.hex` (enforced by `AngkorWarArtAuditTests`).

To replace any sprite with hand-painted Aseprite art or a newly generated source:

1. Close the Unity Editor.
2. **Overwrite the target PNG's bytes under the exact same file name** — never delete, rename, or regenerate its `.meta` file, so every prefab and flipbook GUID reference survives intact.
   - If converting from high-resolution art in `ArtSource/AngkorWar/`, update `ArtSource/AngkorWar/manifest.json` and run `WhereAreU.Editor.Art.PixelArtConverter.RunBatch` (or **Tools ▸ Where Are U ▸ Convert Angkor War Pixel Art**).
3. Run `Tools/verify.ps1 -Preview` to confirm the art audit passes and inspect the updated captures in `Logs/preview/angkorwar_*.png`.

### Add a Layer

1. Add a new `LayerSpec` entry to `AngkorWarLayout.s_layers` in `Assets/_Project/Scripts/Editor/Backdrop/AngkorWarLayout.cs` (using `SortingLayers` constants, follow factors, pixel dimensions, looping, drift, and optional bottom fill hex).
2. Add a placeholder drawing branch for the new layer name in `BackdropPlaceholderGenerator.cs` (or supply the finished palette-locked PNG at `Layers/SPR_AngkorWar_<ChildName>.png`).
3. Run **Tools ▸ Where Are U ▸ Run Project Setup** (or `Tools/verify.ps1 -Preview`). `ProjectSetup` generates any missing placeholder PNG and appends only missing children to `PF_Backdrop_AngkorWar.prefab` without overwriting tuned inspector values.
