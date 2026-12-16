# "Where are u" — Restructure Plan

**Executor:** Antigravity agent. **Approver:** the project owner.

Work **one phase at a time**. At the end of every phase:
1. run `Tools/verify.ps1` (from Phase 0 on),
2. commit,
3. report to the owner in the format in §6,
4. tick the phase in §7, and
5. **stop and wait for the owner's go-ahead** before you start the next phase.

---

## 0. Hard rules (read before touching anything)

1. **Unity version is 6000.7.0f1**: `C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe`. 6000.0.28f1 is also installed. Never open or run this project with it.
2. **Close the Unity Editor before you** move, rename or delete files under `Assets/` from outside Unity, edit anything in `ProjectSettings/` or any `.meta` file, or run Unity in batch mode. If `Get-Process Unity -ErrorAction SilentlyContinue` returns anything, stop and ask the owner to close the Editor.
3. **Every asset and folder under `Assets/` has a `.meta` file. Move, rename and delete them together**: `Foo.png` with `Foo.png.meta`, folder `Bar/` with `Bar.meta`. All references use the GUID stored in the `.meta`. If it is lost, references break without any error message. Never invent, copy or edit GUIDs. Use `git mv` so that history follows the file.
4. **Do not hand-write or hand-edit** Unity YAML (`.unity`, `.prefab`, `.asset`, `.controller`, `.anim`, `.mixer`). Create or change those files through the editor script `ProjectSetup` (Phase 3), run in batch mode, or list the change as a **HUMAN STEP** for the owner. The only allowed exceptions are those this plan names: one path in `EditorBuildSettings.asset`, two fields in `ProjectSettings`, importer fields in one `.meta`, and the `.inputactions` JSON.
5. **Never touch** `Library/`, `Temp/`, `UserSettings/`, `*.csproj` or `*.slnx`. Unity regenerates them. `Logs/` is only for verify logs.
6. **Domain reload is disabled** (Project Settings ▸ Editor ▸ Enter Play Mode Options). Static fields and static events **keep their values from one Editor Play session to the next**. Every type with mutable static state must reset it in a method marked `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` (pattern in §Phase 3). Keep the setting as it is; it gives fast iteration.
7. **Use Unity 6 APIs**: `Rigidbody2D.linearVelocity` / `linearDamping` / `bodyType` (not `velocity` / `drag` / `isKinematic`). `FindFirstObjectByType` / `FindAnyObjectByType` (not `FindObjectOfType`). `Physics2D.OverlapCircle(point, radius, ContactFilter2D, List<Collider2D>)` (not `*NonAlloc`). `Awaitable` or awaited `AsyncOperation` for async work.
8. **Never use `?.` or `??` on `UnityEngine.Object` types.** A destroyed object compares equal to null only through Unity's `==` overload.
9. **Scope is the foundation only.** The game design is not decided. Do not invent mechanics, enemies, story, levels or art. Do not add Asset Store or third-party packages without asking.
10. **Do not delete anything this plan does not list.** If you find something unexpected, stop and ask.

---

## 1. Current state (analysis, 2026-12-16)

| Area | Finding | Action |
|---|---|---|
| Code | **No game code.** The only C# is the template tutorial: `Assets/TutorialInfo/` (`Readme.cs`, `Editor/ReadmeEditor.cs`) plus `Assets/Readme.asset`. | Delete (Phase 1) |
| Engine | Unity 6000.7.0f1, URP 2D Renderer, Physics Core 2D settings asset, gravity (0, −9.81), fixed timestep 0.02 | Keep |
| Input | New Input System only (`activeInputHandler: 1`). Template asset `InputSystem_Actions.inputactions`. Player map: Move, Look, Attack, Interact, Crouch, Jump, Previous, Next, Sprint. UI map: Navigate, Submit, Cancel, Point, Click, … Control schemes: Keyboard&Mouse, Gamepad, Touch, Joystick, XR. Assigned as project-wide actions. No C# wrapper. | Rename, generate wrapper, wrap in `InputReader` (Phase 4) |
| Scenes | One `SampleScene` (orthographic Main Camera, size 5, + Global Light 2D). It is the only scene in Build Settings. | Move and rename, add MainMenu (Phases 2–3) |
| Folders | Flat template layout (`Assets/Scenes`, `Assets/Settings`) | `_Project/` layout (Phase 2) |
| Assemblies | None: everything compiles into `Assembly-CSharp`. Root namespace is empty. | asmdefs + `WhereAreU` namespace (Phase 3) |
| Editor settings | Force Text serialization ✓, Visible Meta Files ✓, domain reload **off** | Keep; enforce rule 6 |
| Packages | Template ships 3D and unused packages: Visual Scripting, AI Navigation, AI Inference, Collab Proxy, and modules cloth / terrain / terrainphysics / vehicles / wind / umbra / tetgen / xr / ai / video / unityanalytics / adaptiveperformance. **Cinemachine is missing.** `com.unity.modules.physics` (3D) is a dependency of UI Elements and **must stay**. | Trim and add (Phase 1) |
| Player settings | `companyName: DefaultCompany`. This name is part of `Application.persistentDataPath`, the save-file folder. | Set before save code ships (Phase 1) |
| Version control | No git repo, no `.gitignore`. git 2.43 and git-lfs 3.4 are installed. | Phase 0 |

---

## 2. Decisions to ask the owner

Ask D3–D7 at the start of Phase 0. If the owner says "use defaults", use the ★ options. D1 and D2 have **no default** and must be answered before Phase 6.

| ID | Question | Options | Affects |
|---|---|---|---|
| D1 | Camera view? | Side-view (platformer: gravity, jump) / Top-down (no gravity, 4- or 8-direction) | Phase 6: motor, physics, sorting |
| D2 | Art style? | Pixel art (PPU 16 or 32?) / HD (painted or vector) | Phase 6: camera, sprite import |
| D3 | Runtime UI technology? | ★ UI Toolkit (UXML/USS text files the agent can write) / uGUI | Phase 7 |
| D4 | Keep the Unity AI packages (`com.unity.ai.assistant` + generators)? | ★ Keep / Remove | Phase 1 |
| D5 | Version control? | ★ Git + LFS / Unity Version Control | Phases 0–1 |
| D6 | Company name for Player Settings? | free text | Phase 1 (save path) |
| D7 | Target platforms? | ★ Windows PC (keyboard + gamepad) / add Mobile / add WebGL | Phase 1 packages, Phase 4 input |

---

## 3. Target architecture

### 3.1 Folder layout

```
Assets/
├─ _Project/                       ← everything we own; the underscore keeps it at the top
│  ├─ Art/        Sprites/ Animations/ Tilesets/ Materials/ VFX/ Fonts/
│  ├─ Audio/      Music/ SFX/ Mixers/
│  ├─ Data/       Config/          ← ScriptableObject instances (PlayerConfig_Default.asset …)
│  ├─ Prefabs/    Characters/ Environment/ Interactables/ Systems/
│  ├─ Resources/  Systems.prefab   ← the ONLY thing in Resources
│  ├─ Scenes/     MainMenu.unity  Levels/Level_01.unity  Sandbox/ (dev only, not in build)
│  ├─ Scripts/
│  │  ├─ Runtime/
│  │  │  ├─ Core/       WhereAreU.Core.asmdef
│  │  │  ├─ Gameplay/   WhereAreU.Gameplay.asmdef
│  │  │  └─ UI/         WhereAreU.UI.asmdef
│  │  └─ Editor/        WhereAreU.Editor.asmdef
│  ├─ Settings/   URP + Renderer2D + Volume + PhysicsCore2D + scene templates, Input/GameInput.inputactions
│  ├─ Tests/      EditMode/ (WhereAreU.Tests.EditMode.asmdef)   PlayMode/ (WhereAreU.Tests.PlayMode.asmdef)
│  └─ UI/         Screens/*.uxml  Styles/*.uss  Theme/GameTheme.tss  PanelSettings.asset
├─ Plugins/       ← create only when a native or 3rd-party DLL is needed
└─ ThirdParty/    ← create only when an Asset Store import arrives
Docs/  Tools/     ← outside Assets/, so Unity ignores them
```

Git does not track empty folders. Put an empty `.gitkeep` in each empty folder; Unity ignores dot-files. `ProjectSetup` (Phase 3) recreates the folder skeleton, so the layout cannot drift.

### 3.2 Assemblies and the dependency rule

```
WhereAreU.Core      → Unity.InputSystem
WhereAreU.Gameplay  → WhereAreU.Core, Unity.Cinemachine
WhereAreU.UI        → WhereAreU.Core
WhereAreU.Editor    → Core, Gameplay, UI            (Editor platform only)
WhereAreU.Tests.EditMode → Core, Gameplay, UI, Editor + test runner
WhereAreU.Tests.PlayMode → Core, Gameplay, UI + test runner
```

**Gameplay and UI never reference each other.** They talk through `EventBus` events and through service interfaces defined in Core (`IGameFlow`, `IScreenFader`, `IAudioService`, …). Every event that crosses that boundary is declared in `Core/Events/GameEvents.cs`.

### 3.3 Core building blocks

| Piece | Location | Responsibility |
|---|---|---|
| `GameBootstrapper` | Core/Bootstrap | Before the first scene loads, instantiates `Resources/Systems.prefab` and calls `DontDestroyOnLoad`. Works when Play is pressed in **any** scene. |
| `Services` | Core/Services | Small static registry (`Register<T>`, `Get<T>`, `TryGet<T>`), reset on SubsystemRegistration. Systems register themselves in `Awake`. Use it instead of a singleton per class. |
| `EventBus<T>` | Core/Events | Typed `struct` events for notifications between systems (state changed, player spawned, prompt changed). **Not** for per-frame data. |
| `StateMachine` | Core/StateMachine | Generic `IState` (`Enter`, `Exit`, `Tick`, `FixedTick`). Used by game flow and by the player. |
| `InputReader` | Core/Input | Plain C# wrapper around the generated `GameInput` class. Exposes C# events and current values, and switches between the Player and UI maps. Registered as a service. |
| `GameFlow` (`IGameFlow`) | Core/Game | Owns the game state machine: Boot → MainMenu → Playing ⇄ Paused → MainMenu. Controls `Time.timeScale` and the active input map. Raises `GameStateChanged`. |
| `SceneLoader` | Core/Scenes | Async scene loads with a fade (through `IScreenFader`). Scene names come from `SceneNames` constants. |
| `AudioService` (`IAudioService`) | Core/Audio | Music with crossfade, pooled SFX sources, mixer volume parameters |
| `SaveService` (`ISaveService`) | Core/Save | Versioned JSON in `persistentDataPath`, written atomically |
| `SettingsService` | Core/Settings | Player settings (volumes, …), stored through SaveService |
| `Log` | Core/Common | `[Conditional]` logging wrapper. Verbose logs are stripped from release builds. |

### 3.4 Code conventions (encoded in `.editorconfig` in Phase 0)

- Namespaces mirror folders: `WhereAreU.Core.Events`, `WhereAreU.Gameplay.Player`, …
- One public type per file; the file name equals the type name.
- Serialized fields use `[SerializeField] private float _moveSpeed;`. **No public fields.** Properties are PascalCase. Private fields are `_camelCase`, static fields `s_camelCase`, constants PascalCase.
- Use `[RequireComponent]`. Cache components in `Awake`. Use `TryGetComponent`. No `GetComponent`, `Find*` or `Camera.main` inside `Update`.
- Subscribe in `OnEnable` and unsubscribe in `OnDisable`, always as a pair. Plain C# subscribers unsubscribe in `Dispose`.
- Physics goes in `FixedUpdate`. Input reading and visuals go in `Update`.
- Animator parameters are `static readonly int` hashes (`Animator.StringToHash`).
- No magic strings: use the `Layers`, `SortingLayers` and `SceneNames` constants.
- Tunable numbers live in ScriptableObject configs (`PlayerConfig`), never hard-coded.
- Serialized fields carry `[Tooltip]`, `[Header]` and `[Min]` / `[Range]`. Invariants are enforced in `OnValidate`.
- No `async void` except Unity entry points. Cancel async work with `destroyCancellationToken`.
- Every public type gets an XML doc comment. Comments explain *why*, not *what*.
- Logging goes through `Log`, never through `Debug.Log` directly.

### 3.5 Asset naming

| Asset | Pattern | Example |
|---|---|---|
| Prefab | `PF_<Name>` | `PF_Player` |
| Scene | `<Name>` / `Level_<NN>` / `Sandbox_<Topic>` | `Level_01`, `Sandbox_Movement` |
| ScriptableObject asset | `<Type>_<Variant>` | `PlayerConfig_Default` |
| Sprite / sheet | `SPR_<Owner>_<Name>` | `SPR_Player_Idle` |
| Animation clip / controller | `ANIM_<Owner>_<Action>` / `AC_<Owner>` | `ANIM_Player_Run`, `AC_Player` |
| Audio | `SFX_<Name>_<NN>` / `MUS_<Name>` | `SFX_Footstep_01` |
| Material | `MAT_<Name>` | `MAT_SpriteLit` |
| Tile / palette | `TILE_<Set>_<Name>` / `PAL_<Set>` | `TILE_Forest_Grass` |
| UI | `<Name>Screen.uxml`, `<Name>.uss` | `PauseScreen.uxml` |

---

## 4. Phases

Each phase has a goal, tasks, HUMAN STEPS (things the owner does in the Unity Editor), acceptance criteria, and a commit.

### Phase 0: Safety net and tooling

**Goal:** the project is under version control and one command verifies it.

1. Ask the owner D3–D7 (§2).
2. Confirm the Unity Editor is closed (rule 2).
3. `git init -b main`.
4. Create `.gitignore` (standard Unity ignore). It must ignore at least: `/[Ll]ibrary/ /[Tt]emp/ /[Oo]bj/ /[Bb]uild/ /[Bb]uilds/ /[Ll]ogs/ /[Uu]ser[Ss]ettings/ /[Mm]emoryCaptures/ /[Rr]ecordings/ .vs/ .idea/ *.csproj *.sln *.slnx *.suo *.user *.userprefs *.pidb *.booproj *.unityproj *.apk *.aab *.unitypackage *.app crashlytics-build.properties`. Keep `.vscode/` tracked.
5. Create `.gitattributes`:
   - `* text=auto`.
   - Unity YAML (`*.unity *.prefab *.asset *.meta *.controller *.anim *.mat *.mixer *.physicsMaterial2D *.overrideController *.playable *.spriteatlasv2`): `text merge=unityyamlmerge eol=lf`.
   - LFS (`filter=lfs diff=lfs merge=lfs -text`) for `*.png *.jpg *.jpeg *.psd *.psb *.aseprite *.ase *.tga *.tif *.tiff *.exr *.wav *.mp3 *.ogg *.aif *.aiff *.ttf *.otf *.fbx *.mp4 *.mov`.
   - Then run `git lfs install --local`.
6. Configure Unity Smart Merge in the **local** git config only:
   `git config merge.unityyamlmerge.name "Unity SmartMerge"` and
   `git config merge.unityyamlmerge.driver '"C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Data/Tools/UnityYAMLMerge.exe" merge -p %O %B %A %A'`.
7. Baseline commit: `chore: baseline Unity 6 2D URP template`. Check that `git ls-files` contains nothing from `Library/`, `Temp/`, `Logs/`, `UserSettings/`, and no `*.csproj`.
8. Create `.editorconfig` at the root: 4-space indentation, CRLF-agnostic, the naming rules from §3.4 as `dotnet_naming_rule` entries (private fields `_camelCase`, static `s_camelCase`), `csharp_style_var_*` = `true:suggestion`, braces required. Mark the generated wrapper as generated code:
   `[Assets/_Project/Scripts/Runtime/Core/Input/GameInput.cs]` → `generated_code = true`.
9. Create `Tools/verify.ps1` (spec in §5). For now it only does the import and compile step.
10. Run `Tools/verify.ps1`. It must pass on the untouched template.
11. Commit: `chore: add editorconfig and verify script`.

**Acceptance:** `git status` is clean, verify passes, and no generated or cache files are tracked.

### Phase 1: Remove template clutter, trim packages

1. Delete `Assets/TutorialInfo/` + `Assets/TutorialInfo.meta`, and `Assets/Readme.asset` + `Assets/Readme.asset.meta`.
2. Edit `Packages/manifest.json` and **remove** these entries:
   `com.unity.visualscripting`, `com.unity.ai.navigation`, `com.unity.ai.inference`, `com.unity.modules.ai`, `com.unity.modules.cloth`, `com.unity.modules.terrain`, `com.unity.modules.terrainphysics`, `com.unity.modules.vehicles`, `com.unity.modules.wind`, `com.unity.modules.umbra`, `com.unity.modules.tetgen`, `com.unity.modules.xr`, `com.unity.modules.video`, `com.unity.modules.unityanalytics`.
   - Also remove `com.unity.collab-proxy` if D5 = Git.
   - Also remove `com.unity.modules.adaptiveperformance` unless D7 includes Mobile.
   - Also remove `com.unity.ai.assistant` if D4 = Remove.
   - Also remove `com.unity.ide.rider` unless the owner uses Rider. The owner uses VS Code, which needs `com.unity.ide.visualstudio`; keep that one.
   - **Keep everything else.** In particular keep `com.unity.modules.physics`: UI Elements depends on it.
   - Do not edit `packages-lock.json`; Unity regenerates it.
3. `ProjectSettings/EditorSettings.asset`: set `m_ProjectGenerationRootNamespace: WhereAreU`.
4. `ProjectSettings/ProjectSettings.asset`: set `companyName` to the D6 answer. Leave `productName` as is unless the owner asks for a change.
5. **HUMAN STEP:** open the project in Unity 6000.7.0f1 and let it resolve packages. Then Window ▸ Package Manager ▸ Unity Registry ▸ **Cinemachine** ▸ Install (version 3.x). Close Unity. The agent then checks that `manifest.json` contains `com.unity.cinemachine` with major version 3.
6. Run verify, then commit: `chore: remove template content and unused packages`.

**Acceptance:** zero compile errors, the removed packages are gone, and Cinemachine 3.x is installed.

### Phase 2: Folder structure and asset moves

1. Create `Assets/_Project/` and only the subfolders needed for the moves below. The rest comes from `ProjectSetup` in Phase 3. Do not write folder `.meta` files by hand; Unity generates them on the next import.
2. Moves, with Unity closed, using `git mv`, each **with its `.meta`**:
   - `Assets/Settings/` + `Assets/Settings.meta` → `Assets/_Project/Settings/` + `Assets/_Project/Settings.meta`
   - `Assets/_Project/Settings/InputSystem_Actions.inputactions` (+ `.meta`) → `Assets/_Project/Settings/Input/GameInput.inputactions` (+ `.meta`)
   - `Assets/Scenes/SampleScene.unity` (+ `.meta`) → `Assets/_Project/Scenes/Levels/Level_01.unity` (+ `.meta`)
   - Then delete the now-empty `Assets/Scenes/` + `Assets/Scenes.meta`.
3. In `ProjectSettings/EditorBuildSettings.asset`, change the scene `path` to `Assets/_Project/Scenes/Levels/Level_01.unity`. The GUID stays `8c9cfa26abfee488c85f1582747f6a02`; do not change it.
4. Run verify. In `Logs/verify-compile.log`, check that there is no `missing`, `Broken text PPtr` or `could not be found` related to the moved assets. Check that `git status` shows **renames**, not delete + add.
5. **HUMAN STEP**, about 2 minutes:
   - Open Unity, open `Level_01`, press Play. The camera renders and the console has no errors.
   - Project Settings ▸ Graphics still shows `UniversalRP`.
   - Project Settings ▸ Input System Package shows `GameInput` as the project-wide actions.
   - Close Unity.
6. Commit: `refactor: adopt _Project folder layout`.

### Phase 3: Assemblies, Core framework, ProjectSetup

**3.1 Assembly definitions.** Write them as JSON. Example for Core:
```json
{
  "name": "WhereAreU.Core",
  "rootNamespace": "WhereAreU.Core",
  "references": ["Unity.InputSystem"],
  "autoReferenced": true
}
```
- Gameplay: references `WhereAreU.Core` and `Unity.Cinemachine`.
- UI: references `WhereAreU.Core`.
- Editor: references Core, Gameplay and UI, with `"includePlatforms": ["Editor"]`.
- Test assemblies use the standard test settings: `"references": ["UnityEngine.TestRunner", "UnityEditor.TestRunner", …project asmdefs]`, `"overrideReferences": true`, `"precompiledReferences": ["nunit.framework.dll"]`, `"autoReferenced": false`, `"defineConstraints": ["UNITY_INCLUDE_TESTS"]`. EditMode also gets `"includePlatforms": ["Editor"]`.

**3.2 Core code.** The paths below are relative to `Assets/_Project/Scripts/Runtime/Core/`.

- `Events/IEvent.cs`, `Events/EventBus.cs`, `Events/EventBusRegistry.cs`, `Events/GameEvents.cs`. This is the static-reset pattern; copy its shape:
  ```csharp
  public static class EventBus<T> where T : struct, IEvent
  {
      static readonly List<Action<T>> s_handlers = new();
      static EventBus() => EventBusRegistry.Register(Clear);   // runs once per closed type

      public static void Subscribe(Action<T> handler)   { if (!s_handlers.Contains(handler)) s_handlers.Add(handler); }
      public static void Unsubscribe(Action<T> handler) => s_handlers.Remove(handler);

      public static void Raise(in T evt)
      {
          foreach (var handler in s_handlers.ToArray())     // snapshot: handlers may (un)subscribe while raising
          {
              try { handler(evt); }
              catch (Exception e) { Debug.LogException(e); } // one bad handler must not break the others
          }
      }
      static void Clear() => s_handlers.Clear();
  }

  static class EventBusRegistry
  {
      // NEVER clear this list. With domain reload off, static constructors do not run again,
      // so a cleared list would never be refilled.
      static readonly List<Action> s_clearActions = new();
      internal static void Register(Action clear) => s_clearActions.Add(clear);

      [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
      static void ClearAll() { foreach (var clear in s_clearActions) clear(); }
  }
  ```
  The first events in `GameEvents.cs`, all `readonly struct : IEvent`:
  - `GameStateChanged(GameState From, GameState To)`
  - `SceneLoadStarted(string Scene)`
  - `SceneLoadCompleted(string Scene)`
  - `PlayerSpawned(Transform Player)`
  - `PlayerDespawned`
  - `InteractionTargetChanged(bool HasTarget, string Prompt)`
  - `SettingsChanged`
- `Services/Services.cs`: `Register<T>(T) where T : class` (throws if it is already registered), `Get<T>()` (throws with a clear message naming the missing service), `TryGet<T>(out T)`, `Unregister<T>(T)`, and `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] static void Reset()`.
- `Bootstrap/GameBootstrapper.cs`:
  ```csharp
  static class GameBootstrapper
  {
      [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
      static void Boot()
      {
          var prefab = Resources.Load<GameObject>("Systems");
          if (prefab == null) { Debug.LogError("[Boot] Resources/Systems.prefab missing. Run Tools ▸ Where Are U ▸ Run Project Setup."); return; }
          var systems = Object.Instantiate(prefab);
          systems.name = "[Systems]";
          Object.DontDestroyOnLoad(systems);
      }
  }
  ```
  The systems' `Awake` runs inside `Instantiate`, so every service is registered before any scene object's `Awake`.
- `StateMachine/IState.cs`, `StateMachine/StateMachine.cs`:
  - `ChangeState(IState next)` calls `Exit` on the current state, then `Enter` on `next`, then raises the C# event `StateChanged`.
  - A `ChangeState` call made during `Enter` or `Exit` is queued, not re-entered.
  - `Tick(float dt)` and `FixedTick(float dt)` forward to the current state.
- `Common/Layers.cs` (`Player = 6, World = 7, Interactable = 8, Trigger = 9`, plus a `Mask(...)` helper), `Common/SortingLayers.cs` (`Background, Default, World, Characters, Foreground, Effects`), `Common/SceneNames.cs` (`MainMenu`, `Level_01`, and `BuildOrder = { MainMenu, Level_01 }`), and `Common/Log.cs` (`Info` / `Warn` marked `[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]`; `Error` is always compiled in).

**3.3 Editor tool `Scripts/Editor/Setup/ProjectSetup.cs`.**
- It provides the menu item `Tools ▸ Where Are U ▸ Run Project Setup`, plus `public static void RunBatch()` for the command line. `RunBatch` calls `Run()` inside try/catch, then `EditorApplication.Exit(success ? 0 : 1)`.
- **Every step is idempotent.** A second run changes nothing, and the log ends with a summary of `created / updated / unchanged`.
- Steps in v1:
  - a. Ensure the folder skeleton from §3.1 exists, with a `.gitkeep` in each empty folder.
  - b. Ensure the layers (6 Player, 7 World, 8 Interactable, 9 Trigger) and the sorting layers in the order `Background, Default, World, Characters, Foreground, Effects`. Do this with `SerializedObject` on `AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]`. New sorting layers get a unique non-zero `uniqueID`.
  - c. Ensure `Resources/Systems.prefab` exists. Add any missing components with `PrefabUtility.LoadPrefabContents` → modify → `SaveAsPrefabAsset` → `UnloadPrefabContents`. Later phases add components to it.
  - d. Ensure `Scenes/MainMenu.unity` exists, created with `EditorSceneManager.NewScene` if missing (camera + Global Light 2D). Ensure `EditorBuildSettings.scenes` equals `SceneNames.BuildOrder`.
  - e. Each later phase appends its own steps here.

**3.4 Tests (EditMode).**
- EventBus: subscribe, raise, unsubscribe; unsubscribe during raise; one handler throwing does not stop the others; `ClearAll` empties every bus.
- Services: register, get, a missing service throws, a duplicate throws, reset.
- StateMachine: enter and exit order; a change requested inside `Enter` is queued.
- `Layers` constants match `LayerMask.NameToLayer`.
- Build Settings match `SceneNames.BuildOrder`.

**3.5** Extend `verify.ps1` so it runs `ProjectSetup.RunBatch` and the EditMode tests. Run verify **twice**. After the second run, `git status --porcelain` must show no new changes (idempotency check). Commit: `feat(core): assemblies, bootstrap, services, event bus, state machine, project setup`.

### Phase 4: Input

1. Edit the importer fields in `Assets/_Project/Settings/Input/GameInput.inputactions.meta` (allowed exception):
   - `generateWrapperCode: 1`
   - `wrapperCodePath: Assets/_Project/Scripts/Runtime/Core/Input/GameInput.cs`
   - `wrapperClassName: GameInput`
   - `wrapperCodeNamespace: WhereAreU.Core.Input`

   Run verify and check that `GameInput.cs` was generated. Fallback **HUMAN STEP**: select the asset in Unity, tick *Generate C# Class*, and Apply. Never hand-edit `GameInput.cs`.
2. Edit the `.inputactions` JSON (allowed exception) to add a **`Pause`** Button action to the Player map:
   - Bindings: `<Keyboard>/escape` with groups `Keyboard&Mouse`, and `<Gamepad>/start` with groups `Gamepad`.
   - Use a fresh GUID (`[guid]::NewGuid()`) for the action `id` and for every binding `id`.
   - Do not remove the existing actions; that waits for D1.
3. `Core/Input/InputReader.cs`: a plain C# class implementing `GameInput.IPlayerActions` and `IDisposable`.
   - Events: `Move(Vector2)`, `JumpPressed`, `JumpReleased`, `AttackPressed`, `InteractPressed`, `SprintChanged(bool)`, `CrouchChanged(bool)`, `PausePressed`. Also `CancelPressed`, by subscribing directly to `_input.UI.Cancel.performed`.
   - State: `MoveValue`, `IsSprinting`, `IsCrouching`, `IsGameplayEnabled`, `IsUIEnabled`.
   - Methods: `EnableGameplayInput()` (Player map on, UI map off), `EnableUIInput()` (the reverse), `DisableAll()`.
   - Gameplay code **only** uses `InputReader`. It never uses `InputSystem.actions` or `Keyboard.current` directly.
4. `Core/Input/InputHost.cs`: a MonoBehaviour on the Systems prefab. In `Awake` it creates the `InputReader` and registers it. In `OnDestroy` it unregisters it and calls `Dispose`. Add it to the Systems prefab through ProjectSetup.
5. Tests: map switching flips `IsGameplayEnabled` / `IsUIEnabled`, and `Dispose` disables all maps.
6. Verify, then commit: `feat(input): generated GameInput wrapper and InputReader service`.

### Phase 5: Core systems

1. **`Core/Game/GameFlow.cs`** (`IGameFlow`), on the Systems prefab.
   - States: `Boot`, `MainMenu`, `Playing`, `Paused`.
   - API: `StartNewGame()`, `ReturnToMainMenu()`, `TogglePause()`, `QuitGame()`.
   - **The Boot state looks at the active scene.** MainMenu → `MainMenu`; any other scene (level or Sandbox) → `Playing`. That way, pressing Play inside any level works in the Editor.
   - Paused: `Time.timeScale = 0` and the UI input map. Playing: `timeScale = 1` and the gameplay map.
   - Raises `GameStateChanged`. Listens to `InputReader.PausePressed` and `CancelPressed`.
2. **`Core/Scenes/SceneLoader.cs`**.
   - API: `Awaitable LoadAsync(string sceneName)`. It rejects a second load while one is already running.
   - Sequence: raise `SceneLoadStarted` → `IScreenFader.FadeOut` (through `Services.TryGet`; skip it if no fader is registered) → `await SceneManager.LoadSceneAsync(scene)` → raise `SceneLoadCompleted` → `FadeIn`.
   - Uses `destroyCancellationToken`.
3. **`Core/Audio/AudioService.cs`** (`IAudioService`).
   - API: `PlayMusic(AudioClip, float fadeSeconds)`, `StopMusic(float fadeSeconds)`, `PlaySfx(SoundDefinition, Vector3? position = null)`, `SetVolume(AudioChannel, float linear01)`.
   - Music uses two AudioSources that crossfade. SFX use a pool of N sources (from config, default 16); when the pool is full, steal the oldest.
   - Fades use unscaled time, so they still work while paused.
   - Convert volume to decibels with `20 * log10(max(v, 0.0001))`.
   - `SoundDefinition` is a ScriptableObject: clips[], volume, pitch range, mixer group.
   - The service must run without a mixer; in that case it logs a single warning.
   - **HUMAN STEP:** create `Audio/Mixers/MainMixer.mixer` with groups Master ▸ Music and Master ▸ SFX. Expose the parameters with exactly these names: `MasterVolume`, `MusicVolume`, `SfxVolume`. ProjectSetup then assigns the mixer and groups to AudioService if it finds them.
4. **`Core/Save/`**.
   - `ISaveService`: `Save<T>(slot, data)`, `TryLoad<T>(slot, out data)`, `Exists(slot)`, `Delete(slot)`.
   - `JsonSaveService` is plain C# and takes its root folder in the constructor so tests can use a temp directory. Files live at `<persistentDataPath>/saves/<slot>.json`.
   - Writes go to `.tmp`, then replace the real file, keeping a `.bak`.
   - Every save type carries `int Version` and goes through a `Migrate` step.
   - A corrupt file falls back to `.bak`, and failing that returns `false`. It never throws into gameplay.
5. **`Core/Settings/SettingsService.cs`**: `GameSettings` (master, music and SFX volume, fullscreen), stored in slot `settings`. It is applied to AudioService at boot and raises `SettingsChanged`.
6. ProjectSetup: add GameFlow, SceneLoader, AudioService and the settings and save hosts to the Systems prefab.
7. Tests:
   - Save round-trip in a temp directory; corrupt file → `.bak` is used; migration from version 0.
   - Decibel conversion boundaries.
   - SceneLoader rejects a concurrent load (PlayMode).
   - GameFlow: pause toggles `timeScale` and the input map (PlayMode).
8. Verify, then commit: `feat(core): game flow, scene loading, audio, save, settings`.

### Phase 6: Gameplay foundation (**requires D1 and D2**)

1. **`Gameplay/Player/PlayerConfig.cs`** (ScriptableObject).
   - Common: max speed, acceleration, deceleration.
   - Side-view only: jump height and time-to-apex (derive gravity and jump velocity from these; don't hand-tune them), coyote time (0.1 s), jump buffer (0.1 s), max fall speed, jump-cut multiplier on release.
   - Clamp values in `OnValidate`.
2. **`Gameplay/Player/PlayerMotor2D.cs`**, `[RequireComponent(typeof(Rigidbody2D))]`.
   - Exposes intents only: `SetMoveInput(Vector2)`, `RequestJump()`, `ReleaseJump()`. All physics happens in `FixedUpdate` through `linearVelocity`.
   - `Reset()` sets interpolation to Interpolate, collision detection to Continuous, and freezes rotation.
   - Side-view: ground check with `Rigidbody2D.IsTouching(ContactFilter2D)`, filtered to the `World` layer and a normal angle of 45–135°. Gravity scale comes from the config.
   - Top-down: `gravityScale = 0` on the body (leave global gravity alone), diagonal input normalized, velocity moved toward the target with `Vector2.MoveTowards`.
3. **`Gameplay/Player/PlayerController.cs`**.
   - Reads `InputReader` (from Services) in `Update` and passes intents to the motor.
   - Owns a player StateMachine: Idle / Move / Jump / Fall for side-view, Idle / Move for top-down.
   - Raises `PlayerSpawned` in `Start` and `PlayerDespawned` in `OnDestroy`.
4. **`Gameplay/Player/PlayerAnimator.cs`**: drives Animator parameters through hashes (`Speed`, `IsGrounded`, `VerticalSpeed` for side-view; `MoveX`, `MoveY` for top-down) and flips the sprite to face the movement. It does nothing if no controller is assigned yet; the art does not exist.
5. **Camera.**
   - `Gameplay/Camera/CameraFollowBinder.cs` listens to `PlayerSpawned` and sets `CinemachineCamera.Follow`. When the bounds change, it invalidates the confiner's cache.
   - ProjectSetup builds `Prefabs/Systems/PF_CameraRig`:
     - Main Camera with `CinemachineBrain`.
     - `CinemachineCamera` with `CinemachinePositionComposer` (light damping), `CinemachineConfiner2D` and `CameraFollowBinder`.
     - If D2 = pixel art: also the URP `PixelPerfectCamera` on the Main Camera (assets PPU = D2, reference resolution 320×180 for 16 PPU or 640×360 for 32 PPU) and the `CinemachinePixelPerfect` extension.
   - Each level gets a `CameraBounds` object: a `PolygonCollider2D` set as trigger, on the Trigger layer.
6. **Sprite import defaults: `Scripts/Editor/Import/SpriteImportDefaults.cs`** (an `AssetPostprocessor`).
   - `OnPreprocessTexture` applies only under `Assets/_Project/Art/`, and **only on first import** (`assetImporter.importSettingsMissing`), so it never overrides the owner's manual tweaks.
   - Settings: texture type Sprite, PPU from D2, mipmaps off. Pixel art: Point filter, no compression. HD: Bilinear filter, high-quality compression.
7. **Top-down only (D1):**
   - **HUMAN STEP:** in `Renderer2D.asset`, set Transparency Sort Mode = Custom Axis (0, 1, 0).
   - Characters use a `SortingGroup` with the sprite pivot at the bottom-center.
8. **Interaction.**
   - `Gameplay/Interaction/IInteractable.cs`: `string Prompt { get; }`, `bool CanInteract(Interactor2D by)`, `void Interact(Interactor2D by)`.
   - `Interactor2D`, on the player:
     - In `FixedUpdate`, calls `Physics2D.OverlapCircle` with a cached `ContactFilter2D` (Interactable layer, triggers included) and a reused `List<Collider2D>`.
     - Picks the nearest target that `CanInteract`.
     - Raises `InteractionTargetChanged` **only when the target changes**.
     - Calls `Interact` on `InteractPressed`.
   - `DebugInteractable`, which only logs, exists for the Sandbox scene alone.
9. ProjectSetup:
   - Create `SPR_Placeholder_Square.png`, 32×32 white, written with `Texture2D.EncodeToPNG`.
   - Create `Data/Config/PlayerConfig_Default.asset`.
   - Create `Prefabs/Characters/PF_Player`: Rigidbody2D, CapsuleCollider2D, SpriteRenderer on sorting layer Characters with the placeholder sprite, layer Player, motor, controller, animator bridge, interactor.
   - Create `Scenes/Sandbox/Sandbox_Movement.unity`: a floor and walls (World layer, placeholder sprites), PF_Player, PF_CameraRig, CameraBounds, one DebugInteractable.
10. **HUMAN STEP:** in `Level_01`, delete the old Main Camera and drop in `PF_CameraRig` and `PF_Player`.
11. PlayMode tests in `Sandbox_Movement`, driving `PlayerMotor2D` intents directly (no device simulation):
    - Moving right for 0.5 s increases x.
    - Side-view: the player is grounded after landing, and a jump increases y.
    - The interactor raises `InteractionTargetChanged` when the player walks into range.
12. Verify, then commit: `feat(gameplay): player motor/controller, camera rig, interaction, import defaults`.

### Phase 7: UI (UI Toolkit, if D3 = ★)

1. Text assets the agent writes:
   - `UI/Theme/GameTheme.tss` = `@import url("unity-theme://default");` + `@import url("../Styles/Common.uss");`
   - `UI/Styles/Common.uss`: design tokens as custom properties (`--color-bg`, `--color-primary`, `--font-size-m`, `--space-m`, …) and a `.screen` / `.screen--hidden` pair with an opacity transition.
   - `UI/Screens/UIRoot.uxml`, built from `<ui:Template>` + `<ui:Instance>` of `MainMenuScreen.uxml`, `HudScreen.uxml`, `PauseScreen.uxml`, `SettingsScreen.uxml` and `LoadingFade.uxml`.
   - Element names are kebab-case (`start-button`, `music-slider`). In C# they are `const string` fields.
2. ProjectSetup:
   - Create `UI/PanelSettings.asset` (`ScriptableObject.CreateInstance<PanelSettings>()`) with the theme set to `GameTheme.tss`, scale mode Scale With Screen Size, reference resolution 1920×1080, match 0.5.
   - Add a `[UI]` child to the Systems prefab with a `UIDocument` (PanelSettings + UIRoot.uxml), `UIRouter`, and an `EventSystem` + `InputSystemUIInputModule` for gamepad navigation.
3. Code in `Scripts/Runtime/UI/`:
   - `UIScreen`: an abstract plain C# class. It takes its root `VisualElement` and binds its elements in the constructor. It has `Show()` and `Hide()` (toggling the class and `DisplayStyle`) and `OnShow` / `OnHide` hooks. On `Show` it focuses the first focusable element, so gamepads work.
   - `UIRouter` (MonoBehaviour):
     - Builds the screens in `OnEnable`.
     - Shows the right screen on `GameStateChanged`.
     - Keeps a stack so Settings can open over MainMenu or Pause, and `CancelPressed` pops it.
   - Screens:
     - `MainMenuScreen`: Start, Settings, Quit, all calling `IGameFlow`.
     - `HudScreen`: the interaction prompt from `InteractionTargetChanged`.
     - `PauseScreen`: Resume, Settings, Main Menu.
     - `SettingsScreen`: volume sliders wired to `SettingsService`.
     - `ScreenFader`: implements `IScreenFader` using the `LoadingFade` element, waits on unscaled time, and registers itself in Services.
   - UI depends only on Core interfaces and events, never on Gameplay.
4. PlayMode tests:
   - Booting into MainMenu shows the main menu.
   - `IGameFlow.StartNewGame()` → `Level_01` is loaded and the HUD is visible.
   - Pause → the pause screen is visible and `timeScale` is 0; resume restores both.
5. Verify, then commit: `feat(ui): UI Toolkit screens, router, fader, settings`.

### Phase 8: Quality pass

1. A PlayMode smoke test loads every Build Settings scene, waits 10 frames, and calls `LogAssert.NoUnexpectedReceived()`.
2. **Static-state audit.** Grep `Assets/_Project/Scripts` for `static`. Every mutable static must have a SubsystemRegistration reset, or be `const` or immutable `readonly`. List the findings in the report.
3. **Banned-API audit.** Grep for `FindObjectOfType`, `.velocity` on Rigidbody2D, `SendMessage`, `GameObject.Find`, `Camera.main` inside `Update`, `public` fields on MonoBehaviours, and `Debug.Log` outside `Log`. Review `?.` and `??` on Unity objects by hand.
4. Full verify. `ProjectSetup` must be idempotent (a second run leaves `git status` clean), all tests must pass, and there must be zero `warning CS` lines pointing into `Assets/_Project`.
5. **HUMAN STEP**, a 10-minute play checklist:
   - MainMenu → Start → move, jump and interact in Sandbox and Level_01.
   - Pause, resume, change volume.
   - Return to the main menu, then quit.
   - **Press Play twice in a row.** There must be no duplicate `[Systems]` and no event that fires twice. This is the domain-reload check.
6. Commit, then tag `v0.1.0-foundation`.

### Phase 9: Documentation

1. Root `README.md`:
   - What the project is, the Unity version, and how to open it.
   - How to run `Tools/verify.ps1`.
   - The folder map.
   - A table titled **"I want to add… → put it here"**: a service, an event, a screen, a level, a sound, an interactable.
2. `Docs/ARCHITECTURE.md`: §3 of this plan as a living document. Add Mermaid diagrams for the assembly graph and the game-flow states. Spell out the static-reset rule and recipes for adding a service, an event, a UI screen and a scene.
3. Tick every box in §7. Commit: `docs: README and architecture guide`.

---

## 5. `Tools/verify.ps1` specification

Windows PowerShell 5.1. It exits with 0 on success and 1 on failure, and prints one line per step.

1. Refuse to run if a `Unity` process is running (rule 2).
2. `$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'`; `$Proj` = the folder above the script.
3. Run Unity with `Start-Process -FilePath $Unity -ArgumentList … -Wait -PassThru -NoNewWindow`. `Unity.exe` is a GUI program, so a plain `&` call does not wait. **PowerShell 5.1 does not quote `-ArgumentList` items.** The project path contains spaces, so wrap paths in embedded quotes: ``"-projectPath", "`"$Proj`""``.
4. **Compile step:** `-batchmode -nographics -quit -projectPath "<Proj>" -logFile "<Proj>\Logs\verify-compile.log"`. From Phase 3 on, also pass `-executeMethod WhereAreU.Editor.ProjectSetup.RunBatch`. The step fails if the exit code is not 0, or if the log matches `error CS\d+` or `Scripts have compiler errors`.
5. **Test steps,** from Phase 3 on (skip with `-SkipTests`, and PlayMode alone with `-SkipPlayMode`): `-batchmode -nographics -projectPath "<Proj>" -runTests -testPlatform EditMode -testResults "<Proj>\Logs\results-editmode.xml" -logFile "<Proj>\Logs\verify-editmode.log"`. **Do not pass `-quit` with `-runTests`.** Repeat with PlayMode. Load the result XML with `[xml]`; the step fails if `test-run.failed` > 0 or `test-run.total` = 0.
6. If batch mode fails on licensing, stop and ask the owner to open the project once in the Editor.

---

## 6. Report format (end of every phase)

```
Phase N: <name>: DONE | BLOCKED
Changed:        <files/folders added, moved, deleted>
Verify:         compile ✓/✗ · EditMode x/y · PlayMode x/y
Human steps:    <pending steps for the owner, or "none">
Questions:      <decisions needed, or "none">
Commit:         <hash> <message>
```

---

## 7. Progress

- [x] Phase 0: Safety net and tooling
- [ ] Phase 1: Remove template clutter, trim packages
- [ ] Phase 2: Folder structure and asset moves
- [ ] Phase 3: Assemblies, Core framework, ProjectSetup
- [ ] Phase 4: Input
- [ ] Phase 5: Core systems
- [ ] Phase 6: Gameplay foundation (needs D1, D2)
- [ ] Phase 7: UI
- [ ] Phase 8: Quality pass
- [ ] Phase 9: Documentation
