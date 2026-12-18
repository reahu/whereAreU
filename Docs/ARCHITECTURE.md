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
- **Main character:** The playable protagonist (`Assets/_Project/Prefabs/Characters/PF_Player.prefab`, sorting layer `Characters`) is **Khmer** (set during the 15th-century Angkor War). Visual design keeps the player unmistakably readable and higher-contrast than the compressed dawn backdrop and distant armies (see `Docs/KHMER_PLAYER_PLAN.md`).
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

### Battle Line

`BattleLineDirector` (on `PF_Backdrop_AngkorWar/BattleLine`) drives decorative melee duels, deaths, and reinforcements on top of a pure C# simulation (`BattleSim`) wrapped in a `Backdrop.Battle` `ProfilerMarker` with 0 B GC allocation per frame and no runtime `Instantiate`/`Destroy`. Soldiers are recycled continuously; each `BattleSoldier` and `VolleyArcher` is the sole driver of its `SpriteRenderer` (Rule 9: never combined with `SpriteFlipbook` or `BackdropWalker`).

#### Soldier States

| State | Clip | Behaviour |
|---|---|---|
| `Reserve` | Ready (loop, 4 fps) | Waits at `zoneCenter ± 2.6` until a lane on its side opens, then transitions to `Advance`. |
| `Advance` | Walk (loop, 7 fps) | Walks at `_walkSpeed` (0.9 u/s) to its target lane stand point (`→ Duel`) or reserve point (`→ Reserve`). |
| `Duel` | Ready (loop, 4 fps) | Holds its lane stand point; when the PRNG attack timer expires and an opposing duellist is active, transitions to `Attack`. |
| `Attack` | Attack (once, 10 fps) | Resolves hit on frame 3 (index 2). Kills send the opponent to `Dying` (capped at one soldier out per side per zone); non-lethal hits send the opponent to `Stagger`. |
| `Stagger` | Ready (held) | Slides 2 px away from the enemy over 0.12 s and returns over 0.12 s (`→ Duel`). |
| `Dying` | Die (once, 8 fps) | Drops sorting order to `-53` (behind living units and elephants) and plays the fall clip (`→ Down`). |
| `Down` | Die (last frame) | Lies on the ground for `_downSeconds` (default 2 s) before `Fading`. |
| `Fading` | Die (last frame) | Fades alpha `1 → 0` over `_fadeSeconds` (default 1 s), then jumps to the rear spawn (`→ Respawn`). |
| `Respawn` | Walk (loop, 7 fps) | Fades alpha `0 → 1` over 0.6 s while marching forward from `zoneCenter ± 6` (±0.5 jitter), then `Advance`s into an open lane or the reserve point. |

Archers use `VolleyArcher`, which reads the burst time and loop duration from `ArrowVolleys_Siam` / `ArrowVolleys_Khmer` at `Start` and selects frame `0..3` via `ParallaxMath.VolleyShootFrame` with a deterministic ±0.1 s per-archer offset.

#### Add a Fighter

1. Edit `AngkorWarLayout.BattleZones` in `Assets/_Project/Scripts/Editor/Backdrop/AngkorWarLayout.cs` to add the fighter's child name under the target zone's `SiamFighters` or `KhmerFighters` (and adjust lanes/centres if needed).
2. Run **Tools ▸ Where Are U ▸ Run Project Setup** (or `Tools/verify.ps1`). `ProjectSetup` migrates or creates only children that lack `BattleSoldier`, wires all four clips (`Ready`, `Walk`, `Attack`, `Die`), and leaves already-tuned components untouched.

#### Add a Sprite Strip to the Manifest

1. Save a horizontal pose strip on flat `#FF00FF` under `ArtSource/AngkorWar/src_anim_<side>_<unit>_<state>.png`.
2. In `ArtSource/AngkorWar/manifest.json`, replace any per-frame entries for that sequence with one strip entry using `{NN}` in `target` (expanded to `01..frames`), `frames`, `slice` (`"grid"` or `"gaps"`), `figureHeight` (one uniform scale across the whole strip, e.g. `44` for infantry), and `alignFeet` (`true` for grounded loops/attacks, `false` for `Die`).
3. Run `WhereAreU.Editor.Art.PixelArtConverter.RunBatch` (or **Tools ▸ Where Are U ▸ Convert Angkor War Pixel Art**). Frame 1's foot anchor sets one shared horizontal offset for the entire strip so authored lunges are preserved.
4. Raise the sequence's `FrameRule` (`Grounded` or `Free`) in `AngkorWarLayout.s_units`, then run `Tools/verify.ps1 -Preview` and inspect `Logs/preview/units/<Key>.png` (4× frames + 40% onion skin) and `Logs/preview/battle_*.png`. If a strip fails consistency checks, restore its derived fallback in place with `BackdropPlaceholderGenerator.RegenerateDerivedInPlace("<Key>")` and reset `FrameRule` to `None`.

#### Deterministic Seed

`BattleLineDirector._seed` (default `1431`) seeds an instance-owned `BattleRandom` (xorshift32) inside `BattleSim` — `UnityEngine.Random` is never used. The same seed replays identical attack timings, kill outcomes, and reinforcement spawn jitter across PlayMode runs, `BackdropPreviewCapture` strips, and `BattleSimTests`. Change `_seed` on the prefab Inspector to vary the battle choreography while staying repeatable.

---

## 8. Khmer Player Character & Art Pipeline

`Assets/_Project/Prefabs/Characters/PF_Player.prefab` separates physics (root `Rigidbody2D` + `0.8 × 1.0` `CapsuleCollider2D`, layer `Player`) from visuals (`Visual` child at local `(0, -0.5, 0)` sitting flush on the capsule's bottom contact point, plus `Visual/SlashFx` on sorting layer `Effects`).

- **Palette & Import Rules:** All player sprites under `Assets/_Project/Art/Sprites/Player/`, props under `Art/Sprites/Props/`, and combat VFX under `Art/VFX/Player/` use `64 PPU`, `Point` filter, uncompressed, no mipmaps, `FullRect` mesh, binary alpha (`0` or `255`), and strictly the 40-colour palette in `ArtSource/Player/palette.hex` (the 32 Angkor War colours plus 8 bright Khmer hero accents). `SpriteImportDefaults` applies `BottomCenter` pivot for player/prop/slash/dust sprites and `Center` pivot for hit sparks and thrown knives on first import.
- **Zero-GC Sprite-Clip Driver (`PlayerAnimator`):** Stores every sequence in a single serialized `ClipEntry[]` table indexed by `PlayerClip` (`Idle`, `Run`, `Jump`, `Fall`, `Attack1`, `Attack2`, `Attack3`, `AirAttack`, `Dodge`, `SkillLunge`, `SkillThrow`), built into an O(1) array in `Awake()`. Updates `SpriteRenderer.sprite` and `flipX` only when they change (0 B GC/frame). Optional Unity `Animator` parameter forwarding remains supported.
- **Conversion & Audit:** Raw horizontal strips live in `ArtSource/Player/` (referencing `src_player_khmer_idle.png`) and are described in `ArtSource/Player/manifest.json` (`slice`: `"grid"`, `"gaps"`, or `"components"`, optional `alignFeet` and `alignAnchor`). Run **Tools ▸ Where Are U ▸ Convert Khmer Player Pixel Art** (`PixelArtConverter.RunBatchPlayer`) to overwrite target PNGs in place without touching `.meta` GUIDs. `PlayerArtAndPrefabTests` verifies dimensions, binary alpha, palette lock, import defaults, `FrameRule` (`Grounded` / `Free`), and prefab wiring. `PlayerContactSheet.Write()` (also invoked by `Tools/verify.ps1 -Preview`) writes 4× + 40% onion-skin sheets to `Logs/preview/player/<State>.png`, adding 1 px red hitbox outlines on attack hit frames and a 50% slash-FX row.

---

## 9. Player Actions and Skills

Combat and movement actions live under `WhereAreU.Gameplay.Player` (`PlayerActionLogic`, `PlayerActions`, `PlayerCombatConfig`, `PlayerFx`, `PlayerSkills`) and `WhereAreU.Gameplay.Combat` (`HitInfo`, `IDamageable`, `Health`, `TrainingDummy`, `OneShotSpriteFx`, `ThrownKnife`).

### Action Table, Three Phases & Cancel Rules

`PlayerActionLogic` is the single deterministic, plain-C# arbiter (no `UnityEngine.Object`, stepped at fixed `dt`). Every action runs through three timed phases — **Startup → Active → Recovery** — configured in `PlayerCombatConfig_Default.asset` and the skill `ScriptableObject` assets (logic never depends on art frame counts).

| Action | Trigger | Startup / Active / Recovery (s) | Movement & Defence | Notes |
|---|---|---|---|---|
| `Attack` step 1 (Rising Slash) | `J` / LMB / Enter / West (grounded) | `0.07 / 0.07 / 0.14` | Stop; `2 u/s` forward during Active | `1 dmg`, `2 u/s` kb, `0.05 s` hitstop |
| `Attack` step 2 (Back-Slash) | Chained from step 1 | `0.07 / 0.07 / 0.14` | Stop; `2 u/s` forward during Active | `1 dmg`, `2 u/s` kb, `0.05 s` hitstop |
| `Attack` step 3 (Overhead Finisher) | Chained from step 2 | `0.10 / 0.10 / 0.20` | Stop; `3 u/s` forward during Active | `2 dmg`, `6 u/s` kb, `0.08 s` hitstop |
| `AirAttack` | Attack while airborne | `0.06 / 0.06 / 0.12` | Normal air control & gravity | `1 dmg`, `2 u/s` kb, `0.04 s` hitstop; landing cancels immediately |
| `Dodge` (Dash) | `K` / RB | `0.03 / 0.12 / 0.03` | `14 u/s` horizontal, gravity off, invulnerable all 3 phases | `0.35 s` cooldown after end; 1 air dash per jump; end clamps X to `MaxSpeed` |
| `Skill` slot 0 (`Lunge Strike`) | `U` / RMB / RT | `0.08 / 0.20 / 0.12` | Coil, then `15 u/s` thrust, gravity off, invulnerable during Active | Swept `OverlapBox` (`2 dmg`, `6 u/s` kb), `3.0 s` cooldown, once per airtime |
| `Skill` slot 1 (`Throwing Knife`) | `I` / LT | `0.10 / 0.04 / 0.16` | Still on ground; air control kept airborne | Pooled raycast knife (`16 u/s`, `10 u`, `1 dmg`), `1.2 s` cooldown |

- **Input buffer:** A single newest press that cannot start immediately is buffered for `0.15 s` (`_inputBufferSeconds`) and fires the moment an allowed window opens. Refusals while idle (cooldown or airtime limit) are not buffered.
- **Cancels & chaining:**
  - A buffered Attack during Attack 1 or 2 skips recovery and chains immediately on the step Active ends. Combo resets to step 1 after Attack 3 or `0.30 s` idle after recovery.
  - Attack recovery can be cancelled into the next attack (steps 1–2 only), `Dodge`, a `Skill`, or `Jump`.
  - `Dodge` and `Skill` cannot be cancelled. Nothing cancels Startup or Active.
  - Facing turns to held move input when an action starts and stays locked until the action ends.
- **Motor constraints & pause:** `PlayerActions` (`[DefaultExecutionOrder(-10)]`, wrapped in `ProfilerMarker("Player.Actions")`) applies `MotorConstraints` to `PlayerMotor2D` each `FixedUpdate`. When idle (`MotorConstraints.None`), `PlayerMotor2D` runs unchanged. Because actions tick in `FixedUpdate` without touching `Time.timeScale`, `GameFlow` pausing freezes actions cleanly.

### Hit Model & Pooling

- `HitInfo` (readonly struct: `Damage`, `Knockback`, `HitStopSeconds`, `SwingId`) is delivered through `IDamageable.ReceiveHit(in HitInfo)` (implemented by `Health`).
- **One hit per target per swing:** Each swing increments an instance-owned `SwingId` and tracks hit `IDamageable` targets in a fixed `IDamageable[8]` array. Queries use reused `List<Collider2D>` / `List<RaycastHit2D>` buffers on `Layers.Enemy` (index 10, triggers included).
- **Local hitstop:** Landing a hit freezes only `PlayerActionLogic`'s own timeline for `HitStopSeconds` (never `Time.timeScale`), holding the strike pose while spawning a pooled hit spark (`PlayerFx`, 4 sparks + 2 dash dust) at `Collider2D.ClosestPoint` and playing an optional `SoundDefinition` via `IAudioService`.
- **Zero runtime allocation:** Hit sparks, dash dust, and the 3 `PF_ThrownKnife` projectiles (`PlayerSkills`) are instantiated at scene root in `Awake()` and destroyed in `OnDestroy()`.
- **Skill HUD decoupling:** `PlayerSkills` implements `WhereAreU.Core.Player.IPlayerSkillReadout` and registers with `Services` in `OnEnable` / `OnDisable`. `HudScreen` polls via a single `schedule.Execute(...).Every(50)` item (paused when hidden) and updates cooldown overlay heights only when changed by `> 0.01`.

### How Art Maps to Phases (`PlayerAnimMath.PhasedFrame`)

Whenever `PlayerActions.CurrentAction != PlayerAction.None`, `PlayerAnimator` ignores fps timers and selects the clip frame purely from phase progress:

- **Startup** → frame `0` (wind-up)
- **Active** → frame `1` (strike / release frame; local hitstop holds this frame automatically)
- **Recovery** → remaining frames (`2 .. frameCount - 1`) split evenly across `phaseDuration` and clamped at the last frame.

Retiming any window in `PlayerCombatConfig` or a skill asset never desyncs art, and changing art frame counts never alters gameplay timing.

### Add an Attack Step

1. Add an `AttackSpec` field to `PlayerCombatConfig` (clamped in `OnValidate()`), expose it in `GetAttackSpec(int step)`, and add its `ActionTiming` to `PlayerActionLogic.Config` and `PlayerActionLogic` chain limit.
2. Append a new `PlayerClip` enum value, add its `SequenceSpec` (`96 × 64` px) to `PlayerArtLayout.s_sequences`, and map the step in `PlayerAnimator.ResolveActionClip()` and `PlayerFx.GetSlashFrames()`.
3. Add its derived fallback shift in `PlayerPlaceholderGenerator` and optional slash FX, then run **Tools ▸ Where Are U ▸ Run Project Setup** (or `Tools/verify.ps1 -Preview`).

### Add a Skill

1. Create a subclass of `PlayerSkillDefinition` under `Assets/_Project/Scripts/Runtime/Gameplay/Player/Skills/` with `[CreateAssetMenu]`, default timings, and a nested `ISkillRunner` (`Begin`, `FixedTick`, `End`) returned by `CreateRunner(SkillContext)` (called once in `Awake()`). Never manage cooldowns or phase durations inside the runner — `PlayerActionLogic` owns them.
2. Append its `PlayerClip` value and `SequenceSpec` in `PlayerArtLayout` (or reuse an existing clip).
3. Create its `.asset` under `Assets/_Project/Data/Config/Skills/` (or ensure it in `ProjectSetup.EnsureSkillAssets`) and assign it to a slot on `PF_Player`'s `PlayerSkills` component. `IPlayerSkillReadout` and `HudScreen` pick up the new name and cooldown automatically.
