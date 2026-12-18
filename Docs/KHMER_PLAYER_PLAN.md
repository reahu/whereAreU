# "Where are u": Khmer Main Character Plan

**Executor:** Antigravity agent. **Approver:** the project owner.
**Starts after:** `Docs/BATTLE_LINE_COMBAT_PLAN.md` code & docs (commit `bbaa283`). Never start a phase while another phase has uncommitted work.
**Part of the player work:** this plan builds the main character. `Docs/PLAYER_ACTIONS_SKILLS_PLAN.md` adds actions and skills, and it is the entry point: its §2 sets the order of both plans.

Work in the same loop as the earlier plans. Do **one phase at a time**, then:
1. run `Tools/verify.ps1`,
2. commit,
3. report in the format in §7,
4. tick the phase in §8, and
5. **stop and wait for the owner's go-ahead.**

Paths are relative to `Assets/_Project/` unless they start with `ArtSource/`, `Docs/`, `Tools/` or `Logs/`. Those four are at the project root.

---

## What we are building

Today `PF_Player.prefab` is a cyan placeholder square (`SPR_Placeholder_Square.png`) with `PlayerMotor2D`, `PlayerController` (`Idle / Move / Jump / Fall`), `PlayerAnimator`, `Interactor2D`, and a `0.8 × 1.0` `CapsuleCollider2D`.

This plan replaces the placeholder square with an animated **Khmer main character**:
1. **Identity & Readability:** a historically grounded 15th-century Khmer protagonist whose silhouette and colours pop cleanly against the dawn Angkor War backdrop and distant armies.
2. **Locomotion Animation:** real pixel-art frames for `Idle`, `Run`, `Jump`, and `Fall` (plus optional `Land`), aligned so the feet sit flush on platforms with zero vertical jitter.
3. **Pipeline & Tests:** reuses the `PixelArtConverter` sprite-strip pipeline, contact sheets, pixel-exact fallback frames, and automated EditMode/PlayMode tests.

**Out of scope here:** player combat, actions, skills and health/damage (all in `Docs/PLAYER_ACTIONS_SKILLS_PLAN.md`), inventory, dialogue UI, and player SFX clips (audio hooks may be stubbed only if requested later).

---

## 0. Rules

1. **Earlier rules still apply.** Restructure Plan §0, §3.4, §3.5 and Backdrop Plan §0 hold:
   - Close the Unity Editor before modifying files from outside Unity.
   - Never hand-write Unity YAML; build or migrate `PF_Player.prefab` only in `ProjectSetup`.
   - Replace art in place (keep PNG file names and `.meta` GUIDs intact after Phase A).
   - Binary alpha only (`0` or `255`); crisp `64 PPU`, `Point` filter, uncompressed, no mipmaps.
2. **Readability beats everything.** The player is rendered on sorting layer `Characters` (lit by the scene's non-Background `Global Light 2D`) and must stay the highest-contrast, easiest-to-track figure on screen over `PF_Backdrop_AngkorWar`.
3. **Historical grounding (Angkor, 15th century).** Khmer traditional silhouette (wrapped `sampot`, krama/sash accent, historical tunic/armour or civilian garb per P1). No gunpowder, no European plate armour, no modern clothing.
4. **0 B GC allocation per frame** in player visual/animation code.
5. **No mutable static state** (Domain Reload is off; static `Animator.StringToHash` / `ProfilerMarker` constants are allowed).
6. **Physics unchanged.** Keep `CapsuleCollider2D` (`0.8 × 1.0`), `PlayerMotor2D`, and `SandboxMovementTests` passing without changing movement feel unless explicitly requested. (The actions plan adds motor constraints that apply only while an action runs.)

---

## 1. Decisions to ask the owner (start of Phase A)

Ask these **in the same message** as `Docs/PLAYER_ACTIONS_SKILLS_PLAN.md` §1, so the owner decides everything at once. Its A1 (weapon) replaces P2.

★ marks the default to use if the owner says "use defaults". Record the answers in this table.

| ID | Question | Options | Affects | Decision |
|---|---|---|---|---|
| P1 | Who is the Khmer main character? | ★ **Khmer scout / messenger** (agile, light cloth + crimson krama scarf that trails on movement, bare-headed or headband — distinct from helmeted backdrop soldiers) / **Khmer royal warrior** (tiered golden Angkor crown/helmet, ornate gold-and-crimson armour) / **Khmer civilian / traveller** (simple sampot and tunic, searching through the siege) | §3 silhouette, art prompts | Khmer scout / messenger (★) |
| P2 | Does the character carry a weapon/prop in locomotion? | **Moved:** decided by A1 in `Docs/PLAYER_ACTIONS_SKILLS_PLAN.md`, because the actions plan needs the weapon. Locomotion frames show the A1 weapon at rest (sheathed at the hip, or carried for a spear); unarmed shows empty hands. | §3, §4 poses, identity still | see A1 |
| P3 | Sprite canvas size & height (at 64 PPU)? | ★ **64 × 64 px**, standing figure ~54 px tall (~0.84 u — reads slightly larger and clearer than 48 × 48 backdrop soldiers and fits the `1.0 u` collider cleanly) / **48 × 48 px**, standing figure ~44 px tall (same scale as backdrop infantry) | `PlayerArtLayout`, collider alignment | 64 × 64 px, ~54 px figure (★) |
| P4 | Player colour palette? | ★ **Angkor palette + bright Khmer hero accents** (crisp warm ivory, vivid crimson krama, luminous gold trim, deep ink outline so the player pops against the muted dawn backdrop) / **Strictly locked to `ArtSource/AngkorWar/palette.hex`** | `ArtSource/Player/palette.hex`, art audit | Angkor palette + bright Khmer hero accents (★) |
| P5 | Animation driver? | ★ **Zero-GC sprite-clip driver (`PlayerAnimator` updated to play `Sprite[]` clips directly from `PlayerController.CurrentState`, optional `Animator` still supported)** — no `.anim`/`.controller` YAML bloat, pixel-snapped, deterministic / **Unity `AnimatorController` + `.anim` clips** generated in `ProjectSetup` | §5 runtime, `ProjectSetup` | Zero-GC sprite-clip driver (★) |

---

## 2. Current state (analysis, 2026-12-18)

- **`Assets/_Project/Prefabs/Characters/PF_Player.prefab`** (built in `ProjectSetup.EnsurePlayerPrefab`):
  - Layer `Layers.Player`, `Rigidbody2D` (Interpolate, Continuous, FreezeRotation), `CapsuleCollider2D` (`size = (0.8, 1.0)`, centered at local `(0, 0)` so feet are at local `y = -0.5`).
  - Root `SpriteRenderer` (`SortingLayers.Characters`, cyan tint `(0.25, 0.8, 0.95, 1)`, `SPR_Placeholder_Square.png`).
  - `PlayerMotor2D` (wired to `PlayerConfig_Default.asset`), `PlayerController`, `PlayerAnimator`, `Interactor2D`.
- **`PlayerController`** tracks `CurrentState` (`Idle`, `Move`, `Jump`, `Fall`).
- **`PlayerAnimator`** currently flips `_spriteRenderer.flipX = _motor.FacingDirection < 0` and pushes `Speed`, `IsGrounded`, `VerticalSpeed` to an optional `Animator`.
- **`SpriteImportDefaults`** automatically applies `64 PPU`, `Point` filter, uncompressed, no mipmaps on first import for anything under `Assets/_Project/Art/`. Textures under `Art/Sprites/Player/` should use `FullRect` mesh and `BottomCenter` pivot so feet align directly with `Visual.localPosition = (0, -0.5, 0)`.

---

## 3. Art direction & readability

- **Identity still:** `ArtSource/Player/src_player_khmer_idle.png`, pure side view **facing right (+X)** (matching `PlayerAnimator` where `flipX = FacingDirection < 0`).
- **Distinguishing the player from backdrop Khmer soldiers:**
  - Backdrop Khmer soldiers wear muted gold/red and stand at `48 × 48` px on `Background` (`-50..-48`) behind haze.
  - The Khmer protagonist stands on `Characters` (`0`), crisp and un-hazed, with a distinctive silhouette (e.g., flowing crimson `krama` scarf / distinctive hair or headgear per P1) and higher value contrast so the player is immediately found in peripheral vision during fast platforming.
- **No gore, no modern gear, no gunpowder, no plate armour.**

---

## 4. Animation spec

All frames go under `Assets/_Project/Art/Sprites/Player/SPR_Player_Khmer_<State>_<NN>.png`, with bottom-centre pivot, binary alpha (`0` or `255`), facing **right (+X)**.

| Sequence | Frames | Playback | Poses | FrameRule |
|---|---|---|---|---|
| `Idle` | 4 | loop, 5 fps | calm alert stance, subtle breathing rise/settle, slight krama/cloth sway | `Grounded` |
| `Run` | 6 | loop, 10 fps | contact, down, passing, high-point, opposite contact, opposite passing (energetic forward lean) | `Grounded` |
| `Jump` | 2 | once, 10 fps (clamp) | upward launch (knee tucked, arms driving up) → rising stretch | `Free` |
| `Fall` | 2 | loop/clamp, 8 fps | downward descent (legs reaching toward ground, scarf trailing upward) → landing prep | `Free` |

Total: **14 PNGs** (4 sequences).

### 4.1 Placeholder / derived frames (Phase A)

Before final art lands in Phase C, `PlayerPlaceholderGenerator` generates clean 64×64 (or P3) Khmer silhouette placeholders using the player palette, with distinct poses per state so movement, facing flip, jump, and fall read immediately in `Sandbox_Movement` and `Sandbox_AngkorWar`.

---

## 5. Runtime, Editor tooling, and Tests

### Runtime (`Scripts/Runtime/Gameplay/Player/`)
- Update `PlayerAnimator` (if P5 ★):
  - Keep existing optional `Animator` support intact.
  - Keep the clips in **one serialized table indexed by a `PlayerClip` enum** (`Idle`, `Run`, `Jump`, `Fall` for now; the actions plan appends its action clips without restructuring). Each entry holds a `Sprite[]` and an fps (`5, 10, 10, 8`). Also add `SpriteRenderer _spriteRenderer` (pointing to child `Visual` if present, or root).
  - Read `PlayerController.CurrentState` (or `PlayerMotor2D` grounded/velocity directly) and pick the frame via `ParallaxMath.FlipbookFrame` (loops) / `ParallaxMath.OneShotFrame` (Jump), updating `sprite` and `flipX` **only when they change** (0 B GC/frame).
  - Reset per-state elapsed timer cleanly on state change.

### Editor (`Scripts/Editor/Player/` & `ProjectSetup`)
- `PlayerArtLayout`: single source of truth for player sprite paths, dimensions, palette path, and `FrameRule`s.
- `SpriteImportDefaults`: set `BottomCenter` pivot and `FullRect` mesh for `Assets/_Project/Art/Sprites/Player/` (on first import).
- `PlayerPlaceholderGenerator`: generates missing placeholder frames (never overwrites existing PNGs).
- Extend `PixelArtConverter` (or pass manifest path parameter) to convert `ArtSource/Player/manifest.json` using the exact same `ConvertStrip` uniform-scale + foot-anchor pipeline.
- Extend `UnitContactSheet` (or add `PlayerContactSheet.Write()`) to write `Logs/preview/player/<State>.png` (4× + 40% onion skin).
- `ProjectSetup` migration for `PF_Player.prefab`:
  - One-time migration when `PF_Player` still uses `SPR_Placeholder_Square.png`: move visuals to a `Visual` child at local `(0, -0.5, 0)` (bottom of the `0.8 × 1.0` capsule!), reset colour tint to `Color.white`, wire `PlayerAnimator` clips + `_spriteRenderer`, and remove the placeholder root `SpriteRenderer` (or keep root `SpriteRenderer` with bottom-aligned offset? A `Visual` child at `(0, -0.5, 0)` is cleaner because bottom-centre pivot sits directly at the collider's exact ground contact point!).
  - Never overwrite tuned Inspector values once migrated.

### Tests
- **EditMode (`PlayerArtAndPrefabTests`):**
  - All 14 player PNGs exist at exact dimensions, binary alpha, palette-locked, expected import defaults (`64 PPU`, `Point`, `Uncompressed`, `FullRect`, `BottomCenter`).
  - Approved sequences satisfy `FrameRule` (`Grounded` / `Free`).
  - `PF_Player.prefab` has `PlayerAnimator` with all 4 clips populated and no null sprites, `SpriteRenderer.color == Color.white`, `SortingLayers.Characters`, and `Visual` positioned at collider bottom (`y = -0.5`).
- **PlayMode (`SandboxMovementTests` + `PlayerAnimatorPlayModeTests`):**
  - Existing `SandboxMovementTests` continue to pass unchanged.
  - Standing still plays `Idle`, moving right/left switches to `Run` and flips `flipX` appropriately, jumping switches to `Jump` then `Fall`, 0 unexpected logs.

---

## 6. Phases

### Phase A: Decisions, layout, placeholders, runtime wiring
1. Ask the owner P1 and P3–P5 **together with** `Docs/PLAYER_ACTIONS_SKILLS_PLAN.md` §1 (A1 replaces P2) in one message, and record the answers in both tables.
2. Add `PlayerArtLayout`, `SpriteImportDefaults` rule for `Art/Sprites/Player/`, and `PlayerPlaceholderGenerator`.
3. Update `PlayerAnimator` for zero-GC clip playback and add `ProjectSetup` one-time migration for `PF_Player.prefab`.
4. Add EditMode and PlayMode tests.
5. Run `Tools/verify.ps1` twice (confirm clean idempotency).
6. Commit: `feat(player): khmer player art spec, placeholders, and animator`.

### Phase B: Identity still & hero palette
1. Generate `ArtSource/Player/src_player_khmer_idle.png` (matching P1, P3, P4, and the actions plan's A1 weapon shown at rest) and inspect against `Sandbox_AngkorWar` for silhouette clarity and contrast. Every action strip later uses this still as its reference, so the weapon must already be right here.
2. Get owner approval on the character identity before generating animation strips.
3. Commit: `art(player): khmer hero identity reference`.

### Phase C: Animation strips (`Idle`, `Run`, `Jump`, `Fall`)
1. Generate horizontal strips referencing `src_player_khmer_idle.png` (`src_anim_player_khmer_{idle,run,jump,fall}.png`).
2. Convert through `PixelArtConverter` (`ArtSource/Player/manifest.json`), raise `FrameRule`s, and inspect contact sheets (`Logs/preview/player/*.png`) + `Sandbox_AngkorWar` preview captures.
3. Run `Tools/verify.ps1 -Preview`.
4. Commit: `art(player): khmer player locomotion animations`.
5. **HUMAN STEP:** play `Sandbox_Movement` and `Sandbox_AngkorWar`, verifying feet align with floor/platforms, jump/fall transitions feel crisp, and the hero reads clearly over the battle line.

### Phase D: Polish & docs
1. Update `Docs/ARCHITECTURE.md` with player art/animation pipeline notes.
2. Run `Tools/verify.ps1 -Preview`.
3. Commit: `docs(player): document khmer player character pipeline`.

---

## 7. Report format (end of every phase)

```text
Phase X: <name>: DONE | BLOCKED | AWAITING ART APPROVAL
Changed:         <files/folders added, changed, deleted>
Verify:          compile ✓/✗ · EditMode x/y · PlayMode x/y
Previews:        Logs/preview/player/*.png, Logs/preview/angkorwar_*.png (or "n/a")
Fallback states: <sequences still on placeholders, or "none">
Human steps:     <pending steps for the owner, or "none">
Questions:       <decisions needed, or "none">
Commit:          <hash> <message>
```

---

## 8. Progress

- [x] Phase A: Decisions, layout, placeholders, runtime wiring
- [x] Phase B: Identity still & hero palette
- [ ] Phase C: Animation strips (Idle, Run, Jump, Fall)
- [ ] Phase D: Polish & docs
