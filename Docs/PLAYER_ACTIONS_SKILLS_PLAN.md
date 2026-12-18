# "Where are u": Player Actions and Skills Plan

**Executor:** Antigravity agent. **Approver:** the project owner.
**Entry point for all player work.** The player has three parts: the **main character**, its **actions** and its **skills**. `Docs/KHMER_PLAYER_PLAN.md` builds the main character. This plan adds actions and skills, and §2 sets the order of both plans. Never start a phase while another phase has uncommitted work.

Work in the same loop as the earlier plans. Do **one phase at a time**, then:
1. run `Tools/verify.ps1`,
2. commit,
3. report in the format in §11,
4. tick the phase in §12 (or in the Khmer plan's §8), and
5. **stop and wait for the owner's go-ahead.**

Paths are relative to `Assets/_Project/` unless they start with `ArtSource/`, `Docs/`, `Tools/` or `Logs/`. Those four are at the project root.

---

## What we are building

1. **Main character:** the animated Khmer protagonist from `Docs/KHMER_PLAYER_PLAN.md` (identity still, then Idle / Run / Jump / Fall). That plan stands, with the amendments in §2.1.
2. **Actions:** what the player does besides walking and jumping:
   - a 3-hit ground combo and an air attack with the weapon chosen in A1;
   - an evasive dash (A2);
   - optional extra movement (A3).
3. **Skills:** two special techniques on their own buttons, each with a cooldown, shown on the HUD (S1, S2).
4. **Something to hit:** a training dummy (`PF_TrainingDummy`) in both sandboxes, so every hit can be tested and felt before enemies exist.

**Out of scope:** enemies and enemy AI, the player taking damage (unless A5 = yes), skill unlocks and progression, damage numbers, camera shake, and audio clips. Configs get optional `SoundDefinition` slots, left empty.

---

## 0. Rules

1. **Earlier rules still apply:** Khmer Player Plan §0, and through it Restructure Plan §0, §3.4, §3.5 and Backdrop Plan §0. In particular:
   - Close the Unity Editor before touching files from outside Unity.
   - Never hand-write Unity YAML. Prefabs, scenes and assets come from `ProjectSetup`.
   - Replace art in place. Never rename or delete a PNG or its `.meta`.
   - Binary alpha (0 or 255), 64 PPU, `Point` filter, uncompressed, no mipmaps.
2. **These mechanics are commissioned.** Restructure rule 9 ("do not invent mechanics") is lifted only for what this plan and the owner's §1 answers describe. Invent nothing else: no enemies, no story, no extra skills.
3. **Never touch `Time.timeScale`.** `GameFlow` owns it for pausing. Hitstop is local: it freezes the attack's own timeline and clip, never the world.
4. **Logic runs on time, not on art.** Every window (startup, active, recovery, invulnerability, cooldown) is a number of seconds in a ScriptableObject config. The animator maps phases to frames (§6.2), so retiming never desyncs the art, and art never changes gameplay.
5. **One arbiter.** Only `PlayerActionLogic` decides which action may start. Attacks, the dodge and skills never start each other directly.
6. **Deterministic, testable core.** Like `BattleSim`, `PlayerActionLogic` is plain C# with no `UnityEngine.Object`, stepped with a fixed `dt`. The same input script always gives the same state trace.
7. **0 B of GC allocation per frame** from player and combat code. Pools are filled in `Awake`. **No `Instantiate` or `Destroy` after `Awake`.** No LINQ, closures, boxing or string building in per-frame paths.
8. **No mutable static state.** Domain reload is off. `static readonly` hashes and `ProfilerMarker`s are fine. Swing ids are per instance.
9. **Movement is unchanged while no action runs.** `PlayerMotor2D` then behaves exactly as today: `SandboxMovementTests` pass unchanged and no `PlayerConfig_Default` value is edited. New fields may be added.
10. **Grounded and respectful.** Skills are trained martial techniques of a 15th-century Khmer fighter, nothing supernatural, unless the owner says otherwise. No blood, no gore, no gunpowder, no plate armour. Hits read through pose, flash, spark and shove.
11. **Input changes go through the `.inputactions` JSON only.** This is the allowed exception used in Restructure Phase 4.
    - Use a fresh `[guid]::NewGuid()` for every new action and binding id.
    - Never hand-edit `GameInput.cs`.
    - Add the new `On<Action>` methods to `InputReader` **before** editing the JSON. The project then compiles both before and after Unity regenerates the wrapper.

---

## 1. Decisions to ask the owner (start of Phase A)

Ask these **in the same message** as the Khmer plan's P1 and P3–P5 (its Phase A, step 1), so the owner decides everything at once. A1 replaces the Khmer plan's P2, because the identity still must already carry the weapon.

★ marks the default to use if the owner says "use defaults". Record the answers in this table.

| ID | Question | Options | Affects | Decision |
|---|---|---|---|---|
| A1 | Main weapon? (replaces Khmer P2) | ★ **Short sword** in the leading hand: about 1.1 u reach, clear arcs / **Unarmed, Bokator-style**: elbows, knees and kicks, about 0.8 u reach / **Spear**: about 1.5 u reach, slower thrusts | identity still, attack poses, hitboxes, action canvas width | Short sword (★) |
| A2 | Evasive move? | ★ **Dash**: a 0.18 s burst of about 2.5 u, on the ground and once per jump in the air, invulnerable throughout / **Roll**: ground only, 0.35 s, about 2.8 u, invulnerable for the middle 0.25 s / **None** | §4.4, Dodge clip | Dash (★) |
| A3 | Extra movement? (any number) | ★ **None for now** / **Crouch** / **Wall slide and wall jump** (§4.7) | motor, clips, tests | None for now (★) |
| A4 | Controls? | ★ **The map in §4.1** / the owner's own map | `.inputactions` | Default §4.1 map (★) |
| A5 | Can the player be hurt yet? | ★ **Not yet**: `Health` is built for targets only; hurt and death come with the first enemy plan / **Yes**: 5 HP, hurt knockback and invulnerability, death and respawn, a spike hazard in the sandbox, hearts on the HUD (§4.8) | scope of Phases B–C | Not yet (★) |
| S1 | Which two starter skills? | ★ **Lunge Strike + Throwing Knife** (§5.2) / any two of: Lunge Strike; Throwing Knife; **Rising Strike** (upward launcher that lifts the player about 1.5 u); **Ground Slam** (air only: plunge straight down, hit on landing); **Krama Lash** (the scarf snaps out 2.5 u for a light hit) | §5.2, skill clips | Lunge Strike + Throwing Knife (★) |
| S2 | What limits skills? | ★ **Cooldowns only** / **Focus**: 3 pips, +1 per landed melee swing, each skill costs 1 pip plus a short cooldown (§5.3) | §5.3, HUD | Cooldowns only (★) |

---

## 2. Order of work

### 2.1 Amendments to the Khmer Player Plan (already applied)

These edits are already in `Docs/KHMER_PLAYER_PLAN.md`:
- Its decisions are asked together with §1 here.
- **P2 (weapon)** is decided by A1 here. The identity still (its Phase B) shows that weapon at rest.
- **`PlayerAnimator`** (its Phase A) keeps its clips in one table keyed by a `PlayerClip` enum, so this plan can append action clips without restructuring it.
- Its "Out of scope" line points here for combat.

### 2.2 Order across both plans

**Code never waits on art.** If the image tool is unavailable (as happened in Battle Line Phase D), report `BLOCKED` for that art step, continue with the next code step, and come back to the art later.

| Step | Plan | Phase | Needs |
|---|---|---|---|
| 1 | Khmer | A: decisions (with §1 here), art layout, placeholders, sprite-clip animator | — |
| 2 | this | A: hit model, training dummy, input, action logic | step 1 |
| 3 | this | B: attacks and dodge in game | step 2 |
| 4 | this | C: skills and HUD | step 3 |
| 5 | Khmer | B: identity still, with the A1 weapon | step 1 |
| 6 | Khmer | C: locomotion strips | step 5 |
| 7 | this | D: action and skill strips | steps 4 and 6 |
| 8 | Khmer D, then this E | docs, tuning, performance | all of the above |

The owner may move the art steps (5 and 6) earlier, for example between steps 2 and 4. It is still one phase at a time.

---

## 3. Current state (analysis, 2026-12-18)

- **Input** (`Settings/Input/GameInput.inputactions`, Player map):
  - `Attack` (Mouse Left, Enter, Gamepad West), `Interact` (E, Gamepad North; Hold), `Crouch` (C, Gamepad East), `Sprint` (Left Shift, Left Stick Press), `Previous` / `Next` (1 / 2, D-pad), plus `Move`, `Look`, `Jump` and `Pause`.
  - `InputReader` already raises `AttackPressed`, `SprintChanged` and `CrouchChanged`, but **nothing subscribes to them**.
  - There is no Dodge or Skill action.
- **`PlayerController`** binds only Jump. Its state machine sets `CurrentState` to Idle, Move, Jump or Fall.
- **`PlayerMotor2D`** cannot override velocity, suspend gravity, lock facing or block a jump. `FacingDirection` follows move input in `FixedUpdate`. The move input is private.
- **`PlayerAnimator`** flips the sprite and feeds an optional `Animator`. The Khmer plan's Phase A replaces it with the sprite-clip driver.
- **Player root:** the 0.8 × 1.0 capsule is centred on the root, so **the feet are at local y −0.5**. Every hitbox offset below is local to the root.
- **Layers:** Player 6, World 7, Interactable 8, Trigger 9. Layer 10 onward is free. Every layer pair collides (the 2D collision matrix is all on).
- **Nothing can be hit:** there is no health, no damage type and no enemy.
- **HUD** (`HudScreen`): only the interaction prompt.
- **Audio:** `IAudioService.PlaySfx(SoundDefinition, Vector3?)` exists.
- **Sandboxes:**
  - `Sandbox_Movement`: floor 30 u wide with its top at y 0; `DebugInteractable` at x 3.5.
  - `Sandbox_AngkorWar`: floor 120 u wide with its top at y 0, five platforms; the player spawns at (0, 0.5).
  - Both are created only if missing. `EnsureSandboxAngkorWarScene` already shows the "open the existing scene, patch it, save it" pattern.

---

## 4. Actions

### 4.1 Controls (A4 ★)

Every existing binding stays.

| Action | Keyboard & mouse | Gamepad | Status |
|---|---|---|---|
| Attack | **J**, Mouse Left, Enter | West | exists; add `<Keyboard>/j` |
| Dodge | **K** | **Right Shoulder** | new Button action |
| Skill 1 | **U**, Mouse Right | **Right Trigger** | new Button action |
| Skill 2 | **I** | **Left Trigger** | new Button action |

- `Move`, `Jump`, `Interact` and `Pause` do not change. `Sprint` stays unused. `Crouch` is used only if A3 includes Crouch.
- `InputReader` gains the events `DodgePressed`, `Skill1Pressed` and `Skill2Pressed`, raised on `performed`, with the methods `OnDodge`, `OnSkill1` and `OnSkill2`.
- `PlayerController` subscribes to `AttackPressed`, `DodgePressed`, `Skill1Pressed` and `Skill2Pressed` the same paired way it handles Jump, and forwards them to `PlayerActions`.

### 4.2 How actions run

- `PlayerActionLogic` holds the one current action: `None`, `Attack` (step 1–3), `AirAttack`, `Dodge` or `Skill` (slot 0 or 1).
- Every action has three phases: **startup → active → recovery**. Damage and invulnerability happen only in the phases that the tables below name.
- **Input buffer:** a press that cannot start now is kept for 0.15 s and starts the moment it can. Only one press is buffered; the newest wins.
- **Cancels:**
  - Attack recovery can be cancelled into the next attack, the dodge, a skill or a jump.
  - The dodge and skills cannot be cancelled.
  - Nothing cancels a startup or active phase, except the hurt reaction if A5 = yes.
- **Facing** is locked from the start of an action to its end. If a direction is held when the press starts the action, the player turns to it first.
- **Landing** ends an air attack at once and returns to locomotion.
- The logic ticks in `FixedUpdate`, in step with physics. The controller queues presses from `Update`. It uses scaled time, so pausing freezes everything.

### 4.3 Attacks (A1 = short sword ★)

These numbers are the defaults in `PlayerCombatConfig_Default`. Offsets are local to the root and mirrored by facing.

| Step | When | Startup / active / recovery (s) | Movement | Hitbox centre; size (u) | Damage | Knockback (u/s) | Hitstop (s) |
|---|---|---|---|---|---|---|---|
| Attack 1: rising slash | grounded | 0.07 / 0.07 / 0.14 | stop; 2 u/s forward during active | (0.65, 0.05); (1.0, 0.8) | 1 | 2 | 0.05 |
| Attack 2: back-slash | grounded, chained | 0.07 / 0.07 / 0.14 | as Attack 1 | (0.65, 0.05); (1.0, 0.8) | 1 | 2 | 0.05 |
| Attack 3: overhead finisher | grounded, chained | 0.10 / 0.10 / 0.20 | stop; 3 u/s forward during active | (0.75, 0.10); (1.3, 1.0) | 2 | 6 | 0.08 |
| Air attack | airborne | 0.06 / 0.06 / 0.12 | air control and gravity as normal | (0.55, −0.10); (1.1, 1.0) | 1 | 2 | 0.04 |

- **Chain:** a press buffered during Attack 1 or 2 starts the next step as soon as the current active phase ends, skipping recovery. After Attack 3, or if no press comes within 0.30 s after a recovery ends, the chain resets to step 1.
- **One hit per target per swing.** Each swing gets a new per-instance swing id. The targets already hit in this swing go in a fixed array of 8.
- **Query:** only during active, `Physics2D.OverlapBox(centre, size, 0, filter, List<Collider2D>)` on layer `Enemy`, triggers included, with a reused list.
- **Other A1 choices:**
  - Unarmed: every hitbox is 0.3 u shorter, with its centre 0.15 u closer. Damage is unchanged.
  - Spear: every hitbox is 0.4 u longer, with its centre 0.2 u further out and its height 0.3 u less. Every startup is 0.03 s longer.

### 4.4 Dodge (A2 = dash ★)

| Setting | Default |
|---|---|
| Phases | startup 0.03 s, active 0.12 s, recovery 0.03 s; the player moves during all three |
| Speed | 14 u/s horizontal; gravity off and vertical speed 0 for the whole dash |
| Direction | the held move direction, otherwise facing |
| Invulnerable | the whole dash (`PlayerActions.IsInvulnerable`; it only matters if A5 = yes) |
| Cooldown | 0.35 s from the end of the dash |
| In the air | once per jump; reset on landing |
| End | horizontal speed is clamped to `PlayerConfig.MaxSpeed` |

The dash passes through dummies, which are triggers. Walls stop it as normal physics.

**If A2 = roll:** ground only; startup 0.05 s, active 0.25 s, recovery 0.05 s; 8 u/s; invulnerable during active only; gravity stays on; cooldown 0.2 s.

### 4.5 Hit model

- `HitInfo` (readonly struct): `Damage`, `Knockback` (Vector2 in u/s, signed by facing), `HitStopSeconds`, `SwingId`.
- `IDamageable`: `bool ReceiveHit(in HitInfo hit)`. It returns false when the hit does not land, for example on an invulnerable target.
- `Health` (MonoBehaviour, implements `IDamageable`): `_max`, `Current`, `event Action<HitInfo> Damaged`, `event Action Depleted`, `ResetToFull()`. These are plain C# events with paired subscriptions.
- **When a hit lands,** the attacker:
  - freezes its own action timeline for `HitStopSeconds`, so the clip holds the strike frame;
  - shows a pooled hit spark at `Collider2D.ClosestPoint` on the target;
  - plays the step's `SoundDefinition` through `IAudioService` if one is assigned. None is assigned by default.

### 4.6 Training dummy

`Prefabs/Combat/PF_TrainingDummy.prefab`: a bamboo post wrapped in straw and rope, 32 × 48 px, with its bottom-centre pivot on the ground.
- Layer `Enemy`; a trigger `BoxCollider2D` of 0.5 × 0.75 u standing on the pivot; `Health` with max 6; `TrainingDummy`, which is the only thing that drives the dummy's SpriteRenderer.
- **Reaction (code only, no art):**
  - On a hit: tint `(1, 0.55, 0.55)` for 0.08 s, shove the sprite 2 px along the knockback over 0.06 s and back over 0.10 s, and show `Hit`.
  - When depleted: show `Burst` (straw bursting out) for 1 s, then `ResetToFull()`. The dummy never disappears.
  - It refills to full 2 s after the last hit.
- **Read-only counters** for tests and tuning: `HitsTaken`, `DamageTaken` (per instance).
- **Placement** by `ProjectSetup`, if missing:
  - `Sandbox_Movement`: `TrainingDummy_01` at (−4, 0) and `TrainingDummy_02` at (−8, 0), on the left, away from the path the interactable test walks.
  - `Sandbox_AngkorWar`: at (4, 0) and (10, 0).

### 4.7 Extra movement (only if A3)

Both are motor features. Add their numbers to `PlayerConfig` as new fields with these defaults; existing fields stay untouched.
- **Crouch:**
  - Hold Crouch while grounded and not in an action: horizontal speed 0, capsule 0.8 × 0.6 with offset (0, −0.2).
  - On release, the player stands up only if an `OverlapBox` the size of the full capsule finds no `World` collider.
  - Clip `Crouch`: 2 frames, loop, 4 fps. An attack from a crouch is Attack 1 with its hitbox 0.3 u lower.
- **Wall slide and wall jump:**
  - The player slides when airborne, falling and pushing into a `World` wall (contact normal within 10° of horizontal). Fall speed is then capped at 2 u/s.
  - Jump launches away from the wall at (7, `JumpVelocity` × 0.9) u/s. Move input is ignored for 0.12 s.
  - Clip `WallSlide`: 2 frames, loop, 6 fps.

### 4.8 Player hurt (only if A5 = yes)

- The player gets `Health` with max 5. `PlayerActions` ignores every hit while `IsInvulnerable`.
- **Hurt:**
  - It cancels any action and pushes the player away at (5, 4) u/s, with input ignored for 0.3 s.
  - The player is then invulnerable for 1.0 s, with the renderer blinking at 10 Hz.
  - Clip `Hurt`: 2 frames.
- **Death:** at 0 HP, input turns off. After 1 s the player respawns at the spot where they were at `Start`, with full health. There is no extra death animation; `Hurt` is held.
- **`Hazard`** (`Gameplay/Combat/`): a trigger that hits the player for 1 on entry. Add one code-drawn spike strip, `Hazard_Spikes`, to `Sandbox_Movement` at x 8.
- **Events** in `GameEvents.cs`: `PlayerHealthChanged(current, max)` and `PlayerDied`. The HUD shows hearts.

---

## 5. Skills

### 5.1 Framework

- **`PlayerSkillDefinition`** (abstract ScriptableObject):
  - Fields: `_displayName`, `_cooldownSeconds`, `_usableInAir`, `_oncePerAirtime`, startup / active / recovery seconds, and an optional `SoundDefinition`.
  - `ISkillRunner CreateRunner(SkillContext context)` is called **once per slot, in `Awake`**.
- **`ISkillRunner`:** `Begin()`, `FixedTick(float dt, ActionPhase phase)`, `End()`. A runner never decides timing. `PlayerActionLogic` runs the phases and the cooldown (rule 5).
- **`SkillContext`:** what a runner needs (the motor, the hit helper on `PlayerActions`, facing, the FX and knife pools). It is built once.
- **`PlayerSkills`** (MonoBehaviour): `_slots` (2 definitions), the runners, and the HUD readout (§5.4).
- **To add a skill later:** subclass `PlayerSkillDefinition` and write its runner, create its asset in `ProjectSetup`, and assign it to a slot. Phase E documents this recipe.

### 5.2 Starter skills (S1 ★)

| Skill | Startup / active / recovery (s) | What happens | Damage | Cooldown | In the air |
|---|---|---|---|---|---|
| **Lunge Strike** | 0.08 / 0.20 / 0.12 | A low coil, then a straight thrust forward at 15 u/s (3 u) with gravity off. Invulnerable during active. Every target the swept box passes is hit once. Walls stop it. | 2, knockback 6 | 3.0 s | yes, once per jump |
| **Throwing Knife** | 0.10 / 0.04 / 0.16 | When active starts, a knife leaves the hand at (0.45, 0.15) and flies straight at 16 u/s for up to 10 u. It hits the first `Enemy` and vanishes, or stops on `World`. On the ground the player stands still to throw; in the air, air control stays. | 1, knockback 2 | 1.2 s | yes |

- **Lunge sweep:** in each `FixedUpdate` of active, one `OverlapBox` covers the body (0.9 u high) plus the distance moved in that step.
- **Knives:**
  - `PF_ThrownKnife` pool of 3. It is filled in `Awake` at the scene root, not as children of the player, and destroyed in the owner's `OnDestroy`.
  - Each `FixedUpdate`, a knife moves with `Physics2D.Raycast(origin, direction, filter, List<RaycastHit2D>, step)` on `World | Enemy`.
  - If all 3 knives are in flight, the throw still plays but no knife appears.
- **Other S1 choices:** write their rows in this table in the same shape, and get the owner's OK on the numbers before Phase C.

### 5.3 Focus (only if S2 = Focus)

- `PlayerFocus`: 0–3 pips, starting at 3. +1 when a melee swing lands (once per swing, not per target).
- Each skill costs 1 pip, and every skill cooldown drops to 0.5 s.
- With 0 pips, a skill press does nothing: no clip, and it is not buffered.
- The HUD shows the 3 pips. `IPlayerSkillReadout` gains `FocusPips` and `MaxFocusPips`.

### 5.4 Skill HUD

`WhereAreU.UI` cannot reference `WhereAreU.Gameplay`, so the HUD reads an interface in Core.
- `Core/Player/IPlayerSkillReadout.cs` (namespace `WhereAreU.Core.Player`): `int SlotCount`, `string GetSlotName(int slot)`, `float GetCooldown01(int slot)` (1 = just used, 0 = ready).
- `PlayerSkills` registers itself with `Services.Register<IPlayerSkillReadout>` in `OnEnable` and unregisters in `OnDisable`.
- `HudScreen` gets a skill bar at the bottom left with two slots. Each slot shows its key hint (`U` / `I`, static text in the UXML), the skill name, and a dark overlay whose height is `GetCooldown01` × 100 %.
- **Polling:** one `schedule.Execute(...).Every(50)` item, created in the constructor, resumed in `OnShow` and paused in `OnHide`. On each tick:
  - if there is no readout yet, call `Services.TryGet` again (the player may spawn after the HUD shows) and keep the bar hidden;
  - set the names only when the readout instance changes;
  - set an overlay only when its value has changed by more than 0.01.
- Styles go in `Common.uss` (`hud-skill`, `hud-skill__overlay`, …). Element names are kebab-case (`skill-slot-0`, …).

---

## 6. Animation and art

### 6.1 New player sequences

Every frame is `Art/Sprites/Player/SPR_Player_Khmer_<State>_<NN>.png`: facing right, bottom-centre pivot, binary alpha, colours from the Khmer plan's palette, and the same figure as the approved identity still.

**Action canvas.** Actions reach past the body, so they use a wider canvas of the same height:
- **96 × 64 px** for the sword or unarmed (A1), **128 × 64 px** for the spear;
- if Khmer P3 = 48 × 48: 72 × 48 and 96 × 48.

In frame 1 the body's centre line sits on the canvas centre column, which is the pivot. That keeps `flipX` mirroring around the feet.

| Sequence | Frames | Poses, frame 1 → last | FrameRule |
|---|---|---|---|
| `Attack1` | 4 | wind-up, blade low behind · rising slash (**hit**) · follow-through high · back to guard | Grounded |
| `Attack2` | 4 | wind-up, blade high · back-slash downward (**hit**) · follow-through low · back to guard | Grounded |
| `Attack3` | 4 | big overhead wind-up, leaning back · overhead chop with a step in (**hit**) · deep follow-through, low stance · rise to guard | Grounded |
| `AirAttack` | 4 | wind-up in the air · forward-down arc (**hit**) · follow-through · tuck | Free |
| `Dodge` | 3 | low lean forward · fully stretched dash, krama trailing straight back · catch | Grounded |
| `SkillLunge` | 3 | deep coil, blade drawn back · full thrust, body nearly horizontal (**hit**) · recover | Grounded |
| `SkillThrow` | 3 | arm cocked back · arm fully forward, hand open (**release**) · follow-through | Grounded |

That is 25 PNGs. A3 and A5 add `Crouch` (2), `WallSlide` (2) and `Hurt` (2).

- **Unarmed (A1):** Attack 1 a jab-elbow, Attack 2 a knee, Attack 3 a spinning elbow or flying knee, air attack a diving kick.
- **Spear (A1):** two thrusts and a sweeping finisher.

### 6.2 Phase-to-frame mapping

`PlayerAnimMath.PhasedFrame(phase, timeInPhase, phaseDuration, frameCount)`:
- frame 1 (index 0) during **startup**;
- frame 2 (index 1) during **active**, which is the hit frame;
- the remaining frames split **recovery** evenly;
- it clamps at the last frame.

`PlayerAnimator` plays the action clip through this mapping whenever `PlayerActions.CurrentAction != None`, and the locomotion clip otherwise. Hitstop freezes the action timeline, so the clip holds the strike frame by itself. As in the Khmer plan, `sprite` and `flipX` are written only when they change.

This assumes Khmer P5 = ★ (the sprite-clip driver). If the owner chose an `AnimatorController`, stop and ask before Phase B: action states would then need driving every frame with `Animator.Play(hash, 0, normalizedTime)` from this same mapping, so that rule 4 still holds.

### 6.3 Effects and dummy art (drawn by code)

`PlayerPlaceholderGenerator` draws these pixel-exact. They stay final unless the owner asks for painted ones. All use the palette and binary alpha.

| Asset | Frames | Size (px) | Pivot | Look | Sorting |
|---|---|---|---|---|---|
| `Art/VFX/Player/SPR_FX_Slash<1\|2\|3\|Air>_<NN>` | 3 each | same as the action canvas | bottom centre | a crescent arc in ivory with a gold edge, covering that step's hitbox, thinning over 3 frames | `Effects` |
| `Art/VFX/Player/SPR_FX_HitSpark_<NN>` | 3 | 24 × 24 | centre | 4-point star, then a cross, then dots | `Effects` |
| `Art/VFX/Player/SPR_FX_DashDust_<NN>` | 3 | 32 × 16 | bottom centre | 3 puffs drifting back | `Characters`, order −1 |
| `Art/VFX/Player/SPR_FX_Knife_01` | 1 | 16 × 8 | centre | a small blade with a wrapped grip | `Effects` |
| `Art/Sprites/Props/SPR_TrainingDummy_<Idle\|Hit\|Burst>_01` | 1 each | 32 × 48 | bottom centre | bamboo post with a straw body and rope wraps / the same, tilted / straw bursting out | `Characters`, order −1 |

The slash FX play on a `SlashFx` child of `Visual`, during active and recovery of each attack. Because it has the same canvas and pivot as the action frames, it lines up with the figure; its `flipX` follows facing.

### 6.4 Placeholder frames (Phase B)

Until Phase D, the generator derives every action frame pixel-exactly from `SPR_Player_Khmer_Idle_01.png` (the Khmer Phase A placeholder, or the approved art), pasted onto the action canvas:

| Sequence | Derived frames |
|---|---|
| Attack 1–3 | idle moved toward facing by 0, 3, 2 and 1 px; Attack 3 also sinks 2 px on frames 2–3 |
| AirAttack | the `Fall` frame moved 0, 3, 2 and 1 px |
| Dodge | idle moved forward 2 px and sunk 3 px; frame 2 moved 4 px |
| SkillLunge | sunk 4 px · moved 6 px · moved 2 px |
| SkillThrow | moved back 1 px · forward 2 px · 0 |

With the slash FX on top, attacks read clearly even on placeholders. These frames are also the fallback for any strip that fails in Phase D: `PlayerPlaceholderGenerator.RegenerateDerivedInPlace("<State>")` restores them.

---

## 7. Runtime code

### Core (`Scripts/Runtime/Core/`)

- `Common/Layers.cs`: `Enemy = 10`, `EnemyName = "Enemy"`.
- `Player/IPlayerSkillReadout.cs` (§5.4).
- `Input/InputReader.cs`: Dodge, Skill 1 and Skill 2 (§4.1).
- `Events/GameEvents.cs`: only if A5 = yes (`PlayerHealthChanged`, `PlayerDied`).

### Gameplay (`Scripts/Runtime/Gameplay/`)

| File | Kind | Responsibility |
|---|---|---|
| `Combat/HitInfo.cs` | readonly struct | §4.5 |
| `Combat/IDamageable.cs` | interface | §4.5 |
| `Combat/Health.cs` | MonoBehaviour | §4.5 |
| `Combat/TrainingDummy.cs` | MonoBehaviour | §4.6 |
| `Combat/OneShotSpriteFx.cs` | MonoBehaviour | plays a `Sprite[]` once at a set fps, then deactivates; used by sparks and dust |
| `Combat/ThrownKnife.cs` | MonoBehaviour | flight and hit (§5.2) |
| `Combat/Hazard.cs` | MonoBehaviour | only if A5 = yes |
| `Player/PlayerAction.cs` | enum | `None, Attack, AirAttack, Dodge, Skill` (+ `Hurt` if A5) |
| `Player/ActionPhase.cs` | enum | `Startup, Active, Recovery` |
| `Player/PlayerActionLogic.cs` | plain C# | The arbiter: state, phases, chain, buffer, cooldowns, airtime flags, hitstop freeze. **In:** presses, grounded, move X, `dt`. **Out:** action, step or slot, phase, time in phase, facing, `IsInvulnerable`, and "active started / ended this step" flags. |
| `Player/PlayerCombatConfig.cs` | ScriptableObject | every number in §4.3–4.4, plus the buffer and chain-reset times; `[Tooltip]`, `[Min]`, and `OnValidate` keeps every phase above 0 |
| `Player/AttackSpec.cs` | serializable struct | one row of §4.3 |
| `Player/MotorConstraints.cs` | struct | `InputScale`, `HasOverrideVelocity`, `OverrideVelocity`, `IgnoreGravity`, `LockFacing`, `BlockJump`. `MotorConstraints.None` is today's behaviour. |
| `Player/PlayerMotor2D.cs` | change | adds `SetConstraints(in MotorConstraints)`, `SetFacing(int)` and a `MoveInputX` getter; with `None`, nothing changes (rule 9) |
| `Player/PlayerActions.cs` | MonoBehaviour | Owns `PlayerActionLogic`; queues presses; sets motor constraints per phase; runs hitbox queries and hitstop; shows sparks. Exposes `CurrentAction`, `CurrentStep`, `Phase`, `TimeInPhase`, `IsInvulnerable`, and `RequestAttack()`, `RequestDodge()`, `RequestSkill(int)`, which the controller and the tests call. Wraps its work in a `ProfilerMarker` named `Player.Actions`. |
| `Player/PlayerController.cs` | change | binds the new input events (§4.1) |
| `Player/PlayerAnimator.cs` | change | action clips through `PhasedFrame` (§6.2) |
| `Player/PlayerAnimMath.cs` | static, pure | `PhasedFrame` |
| `Player/PlayerFx.cs` | MonoBehaviour | the slash child, a spark pool (4) and a dust pool (2), filled in `Awake` |
| `Player/Skills/PlayerSkillDefinition.cs`, `ISkillRunner.cs`, `SkillContext.cs`, `PlayerSkills.cs` | framework | §5.1 |
| `Player/Skills/LungeStrikeSkill.cs`, `ThrowingKnifeSkill.cs` | definition + runner | §5.2, or the S1 choices |
| `Player/PlayerFocus.cs` | MonoBehaviour | only if S2 = Focus |

### UI

- `UI/Screens/HudScreen.uxml`, `Scripts/Runtime/UI/Screens/HudScreen.cs` and `UI/Styles/Common.uss` (§5.4).

---

## 8. Editor tooling

### `PlayerArtLayout` (from Khmer Phase A)

Add the sequences in §6.1 with their canvas sizes and FrameRules, the FX and dummy sprites in §6.3, and the strip entries for `ArtSource/Player/manifest.json`.

### `PlayerPlaceholderGenerator`

- The derived action frames (§6.4) and `RegenerateDerivedInPlace(string state)`.
- The code-drawn FX and dummy sprites (§6.3).
- It never overwrites an existing PNG. The one exception is `RegenerateDerivedInPlace`, which overwrites the bytes in place and keeps the `.meta`.

### `SpriteImportDefaults`

Add rules for `Art/VFX/Player/` and `Art/Sprites/Props/`: `FullRect` mesh, with the pivots listed in §6.3.

### Contact sheets

Extend the Khmer Phase A player contact sheet to the new sequences. On attack and skill sheets:
- draw the config hitbox as a 1 px red outline on the hit frame;
- add a second row with the slash FX laid over the frames at 50 %.

The owner can then see whether art, effect and hitbox agree. Output: `Logs/preview/player/<State>.png`.

### `ProjectSetup` (new steps)

All of them are idempotent and never overwrite tuned values.
1. **Folders:** add `Prefabs/Combat`, `Data/Config/Skills`, `Art/VFX/Player` and `Art/Sprites/Props` to the setup's folder list.
2. **Layer:** add `(Layers.Enemy, Layers.EnemyName)` to `s_requiredLayers`.
3. **Config assets,** created if missing: `Data/Config/PlayerCombatConfig_Default.asset`; `Data/Config/Skills/SkillDef_LungeStrike.asset` and `SkillDef_ThrowingKnife.asset` (or the S1 choices).
4. **Prefabs,** created if missing: `Prefabs/Combat/PF_TrainingDummy`, `PF_ThrownKnife`, `PF_HitSpark` and `PF_DashDust`.
5. **`PF_Player` migration,** each item only if missing:
   - `PlayerActions` (config wired), `PlayerSkills` (both slots wired), `PlayerFx` (pool prefabs wired);
   - the `Visual/SlashFx` child on sorting layer `Effects`;
   - the new `PlayerAnimator` clips, wired only where a clip is still empty.
6. **Sandboxes:** open each existing sandbox scene, add the dummies (§4.6) and, if A5 = yes, `Hazard_Spikes`, but only where no object of that name exists. Then save.

---

## 9. Tests

### EditMode: `PlayerActionLogicTests` (default config, `dt` 0.02)

1. A grounded press runs Attack 1 for 0.07 s startup, 0.07 s active and 0.14 s recovery, then returns to `None`. `IsInvulnerable` stays false.
2. A press during Attack 1's active starts Attack 2 on the step where active ends; the same for 2 → 3. After Attack 3, a press starts Attack 1 only after Attack 3's recovery.
3. A press 0.31 s after a recovery ends starts Attack 1, not Attack 2.
4. A press while airborne starts the air attack. Landing during it returns to `None` on that step.
5. A press during startup is buffered and starts when allowed. A press older than 0.15 s is dropped.
6. Dodge:
   - it starts from `None` and from attack recovery, but not from startup or active (there it is buffered);
   - the player is invulnerable for all of it;
   - a second dodge is refused until 0.35 s after the first one ends;
   - only one air dodge is allowed until landing.
7. Skills:
   - a skill is refused during its cooldown and during a dodge;
   - it cancels attack recovery;
   - its cooldown starts when the cast starts, and `GetCooldown01` falls linearly from 1 to 0.
8. A 0.05 s hitstop delays the end of the attack by exactly 0.05 s.
9. Running one scripted input sequence twice gives identical traces.
10. If S2 = Focus: pips are gained, capped and spent, and a skill is refused at 0 pips.

### EditMode: `PlayerAnimMathTests`

`PhasedFrame` returns index 0 in startup and 1 in active, splits recovery over the remaining frames for 3- and 4-frame clips, and clamps at the last frame.

### EditMode: config, prefabs and art

These extend the Khmer plan's `PlayerArtAndPrefabTests`, plus `ProjectConfigTests` and `InputReaderTests`.
- `Layers.Enemy` matches the project's layer settings.
- `PF_Player` has:
  - `PlayerActions` with its config set;
  - `PlayerSkills` with 2 non-null slots;
  - `PlayerFx` with its pool prefabs set;
  - `Visual/SlashFx` on `Effects`;
  - every action clip filled, with no null sprite.
- `PF_TrainingDummy` is on layer `Enemy`, with a trigger collider, `Health` with max > 0, and `TrainingDummy`.
- `PF_ThrownKnife`, `PF_HitSpark` and `PF_DashDust` exist and have no `Rigidbody2D`.
- Every new PNG passes the art checks:
  - exact size, binary alpha, palette colours only;
  - import defaults: `64 PPU`, `Point`, uncompressed, `FullRect`, the §6.3 pivot;
  - approved sequences meet their FrameRule.
- The Player map has `Dodge`, `Skill1` and `Skill2` with the §4.1 bindings, and `Attack` includes `<Keyboard>/j`.

### PlayMode: `PlayerCombatPlayModeTests`

These run in `Sandbox_Movement` with `PlayerController` disabled. They call `PlayerActions` directly, the way `SandboxMovementTests` drives the motor.
1. Standing 0.8 u right of a dummy, facing it, three buffered attacks give the dummy `DamageTaken` = 4 and `HitsTaken` = 3.
2. Attacking while facing away deals no damage.
3. A ground dash moves the player at least 2.2 u within 0.25 s. An air dash changes y by less than 0.05 u during active.
4. Lunge Strike through a dummy adds exactly 1 to `HitsTaken`, and the player ends on the far side.
5. Throwing Knife:
   - thrown at a dummy 5 u away, it adds 1 to `DamageTaken` within 0.6 s;
   - every knife is inactive again within 1 s;
   - a knife thrown at a wall deactivates on contact and deals no damage.
6. Pausing through `IGameFlow` during an attack freezes it: the attack is in the same phase after 0.2 s of real time.
7. `SandboxMovementTests` still pass unchanged. `LogAssert.NoUnexpectedReceived()` holds throughout.

---

## 10. Phases

### Phase A: Hit model, dummy, input, action logic

Starts after Khmer Phase A.
1. Record the §1 answers. They were asked together with Khmer Phase A.
2. Build the combat basics:
   - the `Enemy` layer;
   - `HitInfo`, `IDamageable`, `Health`, `TrainingDummy` and `OneShotSpriteFx`;
   - the dummy sprites and `PF_TrainingDummy`, placed in both sandboxes.
3. Input:
   - add the `InputReader` methods and events first, then edit the `.inputactions` JSON (§4.1, rule 11);
   - run verify, then check that `git diff` shows `GameInput.cs` regenerated with `Dodge`, `Skill1` and `Skill2`;
   - if it was not regenerated, add a **HUMAN STEP**: in Unity, select `GameInput.inputactions` and press Apply.
4. Add `PlayerActionLogic`, `PlayerCombatConfig` and its asset, `PlayerAnimMath`, and their EditMode tests. Nothing calls them yet.
5. Run verify twice, to confirm setup is idempotent.
6. Commit: `feat(combat): hit model, training dummy, input actions and action logic`.

### Phase B: Attacks and dodge in game

1. Add `MotorConstraints` and the `PlayerMotor2D` changes. `SandboxMovementTests` must still pass.
2. Add `PlayerActions` and `PlayerFx`, wire the controller, and add the action clips to the animator.
3. Generate the derived action frames (§6.4) and the code-drawn FX (§6.3). Add the contact sheets with the hitbox overlay.
4. Build the A3 and A5 extras, if chosen.
5. Add PlayMode tests 1–3, 6 and 7.
6. Run verify with `-Preview`. Commit: `feat(player): attack combo, air attack and dodge`.
7. **HUMAN STEP** (10 minutes): play `Sandbox_Movement` and hit the dummies. Check:
   - whether the combo rhythm feels right;
   - whether the dash goes far enough;
   - whether the slash matches what gets hit.

   Suggest numbers in the report.

### Phase C: Skills and HUD

1. Build the skill framework (§5.1), the two S1 skills and the knife pool.
2. Add `IPlayerSkillReadout` and the HUD skill bar.
3. If S2 = Focus, add `PlayerFocus` and the pips.
4. Add PlayMode tests 4 and 5, and EditMode tests 7 and 10.
5. Run verify with `-Preview`. Commit: `feat(player): skills, cooldowns and skill HUD`.
6. **HUMAN STEP** (5 minutes): play both sandboxes. Check that the skills read clearly over the battle and that the HUD stays legible.

### Phase D: Action and skill art

Needs the identity still approved (Khmer Phase B) and, preferably, the locomotion strips (Khmer Phase C), so that every new strip can use them as references.

Work in groups, in order. After each group:
1. convert the art and run the art audit;
2. run verify with `-Preview`;
3. commit and report with the contact sheets;
4. **wait for the owner's approval** before starting the next group.

If the owner rejects a group, redo its strips; do not patch over them.

| Group | Contents | Commit |
|---|---|---|
| D1 | Attack1, Attack2, Attack3 | `art(player): combo attacks` |
| D2 | AirAttack and Dodge (+ the A3 / A5 clips) | `art(player): air attack and dodge` |
| D3 | the two skill sequences | `art(player): skills` |

**How to generate a strip.** This is the same method as Battle Line Phase D.
- **References:** attach `ArtSource/Player/src_player_khmer_idle.png` to every request, and `src_anim_player_khmer_run.png` once it exists.
- **One strip per sequence:** all the poses in one image, never one pose per image. Use this prompt:

  > Horizontal sprite strip, exactly N frames, of THIS SAME character: identical face, hair or headgear, krama, outfit, colours, proportions, size and weapon. Pure side view facing right. One pose per equal-width cell; the figure the same height in every cell; feet on the same ground line except in air poses. Flat #FF00FF background. No shadow, no ground, no text, no grid lines, no motion blur, no speed lines, no slash effect, no blood.

  Then add the §6.1 pose list for that sequence, and the rule "15th-century Khmer: no gunpowder, no plate armour".
- **No slash in the figure.** The code-drawn FX (§6.3) draw the arcs, so the figure stays clean and the arcs match the hitboxes.
- **Saving:** save each strip as `ArtSource/Player/src_anim_player_khmer_<state>.png`. Add one strip entry to `ArtSource/Player/manifest.json` with:
  - `frames`;
  - the action canvas size;
  - `figureHeight` equal to the locomotion strips (54 by default);
  - `alignFeet` true, except false for `AirAttack`.
- **Approval:** convert the strip, set its FrameRule, run the art audit, and inspect `Logs/preview/player/<State>.png`. On the hit frame the red hitbox outline must cover the blade, fist or spear tip. If it does not, report the mismatch. The owner decides whether to redo the strip or move the hitbox; never retime the action to fit the art (rule 4).
- **Limit:** make at most 3 attempts per strip. If a strip still fails the consistency checks, or shows a different person:
  - restore its derived frames with `RegenerateDerivedInPlace("<State>")`. Never delete a PNG to do this: Unity then deletes its `.meta` too, and every reference to it breaks;
  - set its FrameRule back to `None`;
  - list it in the report as owner art work.

  The game never depends on the art succeeding.

### Phase E: Tune, performance, docs

1. **HUMAN STEP** (10 minutes): tune `PlayerCombatConfig_Default` and the skill assets in the Inspector. Suggest numbers in the report. Setup never overwrites the tuned values.
2. **HUMAN STEP** (5 minutes): open the Profiler in `Sandbox_AngkorWar`, then attack, dash and use both skills for 10 s. `Player.Actions` must stay under 0.05 ms, with 0 B of GC allocation per frame from player code.
3. Add a "Player actions and skills" section to `Docs/ARCHITECTURE.md`. It covers:
   - the action table, the three phases and the cancel rules;
   - the hit model;
   - how to add an attack step;
   - how to add a skill (§5.1);
   - how art maps to phases (§6.2).

   Do the Khmer plan's Phase D in the same pass.
4. Run verify with `-Preview`.
5. Commit: `docs(player): actions and skills`.
6. Tick §12 here and §8 in the Khmer plan.

---

## 11. Report format (end of every phase or art group)

```text
Phase X: <name>: DONE | BLOCKED | AWAITING ART APPROVAL
Changed:         <files/folders added, changed, deleted>
Verify:          compile ✓/✗ · EditMode x/y · PlayMode x/y
Feel numbers:    combo length (s) · dash distance (u) · skill cooldowns (s)   (or "n/a")
Previews:        Logs/preview/player/*.png (or "n/a")
Fallback states: <sequences still on derived frames, or "none">
Human steps:     <pending steps for the owner, or "none">
Questions:       <decisions needed, or "none">
Commit:          <hash> <message>
```

---

## 12. Progress

- [x] Phase A: Hit model, dummy, input, action logic
- [x] Phase B: Attacks and dodge in game
- [x] Phase C: Skills and HUD
- [x] Phase D: Action and skill art (D1 / D2 / D3)
- [ ] Phase E: Tune, performance, docs
