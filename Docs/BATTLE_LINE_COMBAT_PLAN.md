# "Where are u": Battle Line Animation and Combat Plan

**Executor:** Antigravity agent. **Approver:** the project owner.
**Starts after:** every phase of `Docs/ANGKOR_WAR_BACKDROP_PLAN.md` (commit `161adbc`). Never start it while another phase has uncommitted work.

Work in the same loop as the earlier plans. Do **one phase at a time**, then:
1. run `Tools/verify.ps1`,
2. commit,
3. report in the format in §9,
4. tick the phase in §10, and
5. **stop and wait for the owner's go-ahead.**

Paths are relative to `Assets/_Project/` unless they start with `ArtSource/`, `Docs/`, `Tools/` or `Logs/`. Those four are at the project root.

## What we are building

Today the soldiers in `PF_Backdrop_AngkorWar` do not really animate. Every unit's frames (`*_01` … `*_04`) are byte-identical copies of one still, from the Backdrop Plan's D3 fallback. `BackdropWalker` keeps the two armies apart, so nobody ever reaches anybody.

This plan does two things:
1. **Animation:** gives the battle-line **spearmen and archers** real frames: ready, walk, attack and die. Archers draw and release in time with the arrow volleys.
2. **Combat:** makes the spearmen **fight and kill each other** in a melee zone where the two lines meet. A fallen soldier goes down, fades out and comes back from the rear as a reinforcement. The battle runs forever on the same objects.

It is still scenery: no colliders, no gameplay, no player interaction and no UI.

**Out of scope:** elephants, the ballista, banners and the far rows (L4), unless the owner picks K5. Also out of scope: any effect on the player, blood, and combat audio.

---

## 0. Rules

1. **Earlier rules still apply.** Backdrop Plan §0 holds, and through it Restructure Plan §0, §3.4 and §3.5. In particular:
   - The Editor must be closed when you touch files from outside Unity.
   - Never hand-write Unity YAML. Build and change the prefab only in `ProjectSetup`.
   - Replace art in place. Never rename or delete a PNG or its `.meta`.
   - Use only palette colours, with every pixel's alpha 0 or 255.
2. **Change to Backdrop rule 5:** soldiers may now die on screen. There is still **no blood** and no wound in any frame. K1 sets how long a fallen soldier stays visible.
3. **The budget does not grow.** The limits are 60 SpriteRenderers (the prefab has 52 today), 6 particle systems (all 6 are used, so add none), 400 `maxParticles` in total and 8 lights. Combat **recycles** soldiers: the dead soldier *is* the next reinforcement. Never call `Instantiate` or `Destroy` at runtime.
4. **0 B of GC allocation per frame** from battle code. That means no LINQ, closures, boxing or string building in per-frame paths. Size every array once, in `Awake`.
5. **The battle is deterministic.** All randomness comes from a seeded PRNG that belongs to the director instance, with the seed serialized. Never use `UnityEngine.Random`, which is global state. The same seed gives the same battle, so previews and tests repeat exactly.
6. **No mutable static state.** Domain reload is off. A `static readonly ProfilerMarker` is fine.
7. **Use scaled time** (`Time.deltaTime`), so the battle freezes when the game is paused.
8. **Nobody crosses the line.** A soldier never walks past its own stand point, and within a lane no soldier passes through an enemy.
9. **Each sprite has one driver.** A GameObject with `BattleSoldier` or `VolleyArcher` has no `SpriteFlipbook` and no `BackdropWalker`. A test enforces this.

---

## 1. Decisions to ask the owner (start of Phase A)

★ marks the default to use if the owner says "use defaults". Record the answers in this table.

| ID | Question | Options | Affects | Decision |
|---|---|---|---|---|
| K1 | How does a death read? (No blood in any option.) | ★ The soldier falls, lies 2 s, then fades out over 1 s / The soldier lies 5 s, then fades out over 1.5 s / The soldier fades out right after the fall (0.3 s) | `_downSeconds`, `_fadeSeconds` | ★ Fall, lie 2 s, then fade out over 1 s |
| K2 | Where do they fight? | ★ One melee zone at the centre of the battle line (local X 0, where the lines already meet), 3 duel lanes. It is on screen while the camera is within about ±25 units of the rig anchor / Three zones at local X −12, 0 and +12 with 1 lane each: fighting is visible across the whole level, but the armies mix, with Siamese soldiers deep in the Khmer half | §4.1, `BattleZones` | ★ One melee zone at the centre (local X 0), 3 duel lanes |
| K3 | Who is winning? | ★ Even: both sides lose about the same and the front holds / Khmer hold: the Siamese lose about 2 duels in 3 / Siamese press: the Khmer lose about 2 duels in 3 | `_killBias`, test 4 | ★ Even: both sides lose about the same and the front holds |
| K4 | Do arrows kill? | ★ No, the volleys stay decorative / Yes: about 1 volley in 3 downs one enemy in the melee zone | §4.4 | ★ No, the volleys stay decorative |
| K5 | What else gets animated? | ★ Only spearmen and archers / Also elephants (walk), far rows (march) and banners (wave), through the same frame pipeline. This adds art group D4 | Phase D | Also elephants (walk), far rows (march) and banners (wave) — adds art group D4 |

---

## 2. Current state (analysis, 2026-12-18)

- **`PF_Backdrop_AngkorWar/BattleLine`:** follow 0.6 / 0.85, units at local Y 0.25 (`NearY`), sorting layer Background, orders −50 (infantry) and −51 (elephants and ballista).
  - **Siamese, facing right:**
    - `SiamSpear_01` … `05` at X −22, −14, −7.5, −3.5 and −1.6, each with a `BackdropWalker`;
    - `SiamArcher_01` … `03` at −18, −10 and −5;
    - elephants at −16 and −6, and a banner at −8.5.
  - **Khmer, facing left:**
    - `KhmerSpear_01` … `05` at 1.6, 3.5, 7.5, 14 and 22;
    - `KhmerArcher_01` … `03` at 5, 10 and 18;
    - an elephant at 15, the ballista at 6.5 and a banner at 8.5.
  - **Arrow volleys:** `ArrowVolleys_Siam` (X −10) and `ArrowVolleys_Khmer` (X +10) loop every 4.5 s. Each fires one burst per loop, at 0.5 s and 2.5 s respectively.
- **Frames:** every unit frame is a copy of one still. `SpriteFlipbook` loops on `Time.time`. It cannot play a clip once or switch between clips.
- **Identity references:** `ArtSource/AngkorWar/src_unit_<side>_<unit>.png`. These are about 261 × 261 px on `#FF00FF`, and every new frame must show the same figure.
- **Placeholder generator:** `BackdropPlaceholderGenerator` throws on an unknown unit key, so every new key needs a branch.
- **Budget today:** 52 SpriteRenderers, 6 particle systems, 6 `Light2D`s.

---

## 3. Animation spec

Add these sequences to `AngkorWarLayout.Units`. Every frame is 48 × 48 px, with a bottom-centre pivot, palette colours only and alpha 0 or 255. Existing files are **replaced in place**; new files are added.

`<Side>` is `Khmer` or `Siam`.

| Sequence | Frames | Status | Plays | Poses |
|---|---|---|---|---|
| `<Side>Spear_Fight` | 4 | exists; redraw it | loop, 4 fps | **Ready** guard: spear levelled, a subtle weight shift. The file name stays (rule 1); the code calls this clip Ready. |
| `<Side>Spear_Walk` | 4 | new | loop, 7 fps | contact, passing, contact (other leg), passing |
| `<Side>Spear_Attack` | 4 | new | once, 10 fps | wind-up (spear pulled back), lunge (full extension), hold, recover. **Frame 3 (index 2) is the hit frame.** |
| `<Side>Spear_Die` | 4 | new | once, 8 fps, then hold the last frame | recoil (shield drops), knees buckle, falling backward away from the enemy, lying flat with the spear beside the body |
| `<Side>Archer_Shoot` | 4 | exists; redraw it | synced to the volley | nock, full draw (aimed about 35° up), release, lower the bow |

That makes 6 new sequences (24 PNGs) and 4 redrawn sequences (16 PNGs).

**Every frame:**
- shows the **same figure as the still**: the same side headgear silhouette (Backdrop Plan §2.3), colours, proportions and height (±1 px). Siamese face right; Khmer face left;
- in Ready, Walk, Attack and Shoot, keeps the feet on the same bottom row, so the figure never jitters vertically;
- has no blood, no wound and no weapon through a body. Getting hit reads as recoil.

**Hit reaction is code only (no art).** The struck soldier slides back 2 px over 0.12 s, then returns over 0.12 s, holding its Ready frame.

### 3.1 Derived placeholder frames (Phase A)

The real art lands in Phase D. Until then, the generator derives each new frame from the existing still `SPR_AngkorWar_<Side>Spear_Fight_01.png`, using **pixel-exact** operations only: shift, crop and nearest-neighbour rotation. These cannot create a colour outside the palette or partial alpha. These frames are also the permanent fallback for any state whose generated art fails (Phase D).

| Sequence | Derived frames |
|---|---|
| Walk | 1 and 3 are the still; 2 and 4 are the still moved up 1 px |
| Attack | the still moved toward the enemy by 0, 2, 3 and 1 px |
| Die | 1: moved 1 px away from the enemy. 2: sunk 4 px (bottom rows cropped). 3: rotated 45° away from the enemy, nearest-neighbour, about the feet. 4: rotated 90° away from the enemy (exact), lying on the bottom row |

The new frames do not exist yet, so the generator's "never overwrite" rule is untouched.

---

## 4. Combat design

### 4.1 Melee zone, lanes and roles

All of this is data in `AngkorWarLayout.BattleZones`, the single source of truth for `ProjectSetup`, the director and the tests.

- **Zone:** a centre X `c`, local to `BattleLine`.
- **Lanes:** each zone has *L* depth lanes. Each lane has its own duel, so pairs stand slightly in front of or behind each other and read as a crowd, not a queue.

  | Lane | Y offset (px) | Lane centre X | Sorting order |
  |---|---|---|---|
  | back | +4 | c − 0.4 | −50 |
  | middle | 0 | c | −49 |
  | front | −4 | c + 0.4 | −48 |

  With one lane (K2 alternative), use the middle row only.
- **Stand points:** in a lane, the Siamese duellist stands at `laneX − gap/2` and the Khmer at `laneX + gap/2`, with `gap` = 0.55 units (35 px). Spear tips overlap; bodies do not.
- **Reserve:** one soldier per side per zone waits at `c − 2.6` (Siamese) or `c + 2.6` (Khmer), in the middle lane, playing Ready.
- **Rear spawn:** `c − 6` or `c + 6`, ±0.5 of deterministic jitter.
- **Fallen soldiers:** sorting order −53, behind every living soldier and behind the elephants (−51).

**Who fights:**
- **K2 ★ (one zone, 3 lanes):** 4 spearmen per side, 3 duellists and 1 reserve.
  - Siamese: `SiamSpear_02` … `05`. Khmer: `KhmerSpear_01` … `04`. These are the spearmen nearest the centre.
  - `SiamSpear_01` and `KhmerSpear_05` keep patrolling with `BackdropWalker`, but switch to the Walk frames (§6, step g).
- **K2 alternative (three zones, 1 lane each):** 2 spearmen per side per zone, so 12 in all.
  - Add `SiamSpear_06` and `KhmerSpear_06`, bringing the total to 54 SpriteRenderers.
  - Assign the spearmen nearest each zone first, and write the assignment into `BattleZones`.

### 4.2 Soldier states

| State | Sprite | Movement | Next |
|---|---|---|---|
| `Reserve` | Ready, loop | stands at the reserve point | when a lane on its side is free → `Advance` to that stand point |
| `Advance` | Walk, loop | to the target point (X and lane Y) at `_walkSpeed` (0.9 u/s, under the 1 u/s rule) | on arrival → `Duel`, or `Reserve` if the target was the reserve point |
| `Duel` | Ready, loop | holds its stand point | when the attack timer (0.6–1.6 s, from the PRNG) runs out and the opponent is in `Duel`, `Attack` or `Stagger` → `Attack`. With no opponent, it stays in `Duel` and holds its ground |
| `Attack` | Attack, once | none (the lunge is in the art) | on the hit frame, resolve the hit (§4.3). At the end of the clip → `Duel` |
| `Stagger` | Ready, held | 2 px back and return, 0.12 s each way | → `Duel`, with an attack timer of at least 0.4 s |
| `Dying` | Die, once | none; sorting order becomes −53 | after the last frame → `Down` |
| `Down` | Die, last frame | none | after `_downSeconds` (K1) → `Fading` |
| `Fading` | Die, last frame | alpha 1 → 0 over `_fadeSeconds` (K1) | → `Respawn` |
| `Respawn` | Walk, loop | jumps to the rear spawn, alpha 0 → 1 over 0.6 s while walking; sorting order returns to the lane's value | → `Advance` to the reserve point |

**Facing:** always toward the enemy side. Nobody ever walks backward, because a soldier returns to the rear by fading out and respawning.

### 4.3 Hit resolution

On the attacker's hit frame:
1. If the opponent is not in `Duel`, `Attack` or `Stagger`, nothing happens.
2. Roll `killChance × bias(side)`. Set `_killChance` so that test 5 passes; about 0.12 is a starting point. K3 sets the bias: even is 1 / 1; "Khmer hold" is Khmer ×1.5 and Siamese ×0.75; "Siamese press" is the reverse.
3. **On success, unless the opponent's side already has a soldier out of the fight in this zone** (in `Dying` through `Respawn`):
   - the opponent goes to `Dying`;
   - the attacker returns to `Duel`, with a new timer of 0.8–1.4 s.
4. **Otherwise**, the opponent goes to `Stagger`.

The "one out per side per zone" rule keeps the front from ever emptying.

If both duellists attack at once, resolve them in soldier-index order. A soldier killed during its own attack never resolves its hit.

### 4.4 Arrows (only if K4 = yes)

At `Start`, the director reads each volley's burst time and loop length from its `ParticleSystem`. Each volley is expected to land `_arrowFlight` (1.8 s) after its burst. When it does, there is a 1-in-3 chance that the director downs one random enemy duellist in the zone, as in §4.3 step 3. Archers never die.

### 4.5 Archers

`VolleyArcher` shows the release frame (index 2) at the side's burst time:
- nock (frame 0) up to `burst − 0.6 s`;
- full draw (frame 1) from `burst − 0.35 s` to `burst`;
- release (frame 2) from `burst` to `burst + 0.2 s`;
- lower the bow (frame 3) until `burst + 0.5 s`;
- then back to frame 0.

Each archer gets a deterministic offset of ±0.1 s, hashed from its name, so the line does not move in lockstep.

---

## 5. Runtime code

The code goes in `Scripts/Runtime/Gameplay/Backdrop/`, namespace `WhereAreU.Gameplay.Backdrop`.

### `ParallaxMath` (additions)

- `int OneShotFrame(float timeInState, float fps, int frameCount)` returns the frame index and clamps at the last frame.
- `int VolleyShootFrame(float loopTime, float burstTime, float loopDuration, float offset)` implements §4.5. Handle a draw that wraps around the start of the loop.

### `BattleRandom`

A `struct` xorshift32 PRNG with `NextFloat()` (in [0, 1)) and `Range(min, max)`. A seed of 0 is replaced by a fixed non-zero constant.

### `BattleSim`

Plain C#, with no `UnityEngine.Object`, so the EditMode tests drive it directly.
- **Construction:** from a `BattleSim.Config` (zones, lanes, gap, reserve and rear offsets, speeds, timings, kill chance, side bias, seed) and a list of soldiers (side and zone).
- **State:** an array of `SoldierState` structs with these fields: side, zone, lane (−1 for the reserve), state, time in state, X, Y, target, attack timer, alpha, opponent index and sorting order.
- **`Step(float dt)`:** splits `dt` into sub-steps of at most 0.1 s, with at most 8 sub-steps. A frame hitch therefore never skips a hit frame or walks a soldier past its stand point.
- **Read API:**
  - `int Count`;
  - `ref readonly SoldierState Get(int i)`;
  - `int KillsOf(BattleSide side)`;
  - a fixed ring buffer of the last 64 `BattleEvent` structs (time, kind, soldier) for the tests.
- **No allocation** after the constructor.

### `BattleSoldier`

Marked `[RequireComponent(typeof(SpriteRenderer))]`. It has no `Update`.
- **Fields:** `_side` (`BattleSide { Siam, Khmer }`), `_zone`, `_ready`, `_walk`, `_attack` and `_die` (`Sprite[]`, one per clip), an fps per clip, and `_spriteFacesRight`.
- **`internal void Apply(in SoldierState s)`:**
  - picks the clip for the state, and the frame with `FlipbookFrame` (loops) or `OneShotFrame`;
  - writes `sprite`, `flipX`, `color` and `sortingOrder` only when they change;
  - snaps `transform.localPosition` with `ParallaxMath.SnapToPixel`.

### `BattleLineDirector`

It goes on the `BattleLine` GameObject.
- **`Awake`:** collects its `BattleSoldier` children once, ordered by sibling index (for determinism), and builds the `BattleSim`.
- **Fields:** the serialized config, with tooltips, and `_seed` (default 1431).
- **`Update`:** inside a `ProfilerMarker` named `Backdrop.Battle`, calls `sim.Step(Time.deltaTime)`, then `Apply` on each soldier.
- **`public void Simulate(float seconds, float step = 1f / 30f)`:** steps the battle and applies it, for previews and tests.
- **`public int KillsOf(BattleSide side)`.**
- **K4 = yes only:** references to the two arrow `ParticleSystem`s.

### `VolleyArcher`

Marked `[RequireComponent(typeof(SpriteRenderer))]`.
- **Fields:** `_volley` (`ParticleSystem`) and `_frames`.
- **`Start`:** caches the burst time (`emission.GetBurst(0).time`) and `main.duration`.
- **`Update`:** computes the frame with `VolleyShootFrame(_volley.time, …)` and assigns `sprite` only when it changes.

---

## 6. Editor tooling

### `AngkorWarLayout`

- **New sequences:** add the §3 sequences.
- **Frame rule:** add a `FrameRule` to each unit sequence:

  | Value | Meaning |
  |---|---|
  | `None` | stills are allowed |
  | `Grounded` | consecutive frames differ, the feet stay on one row, and the foot anchor and height stay steady |
  | `Free` | consecutive frames differ |

  Everything starts at `None`. A sequence is raised only when its art group is approved in Phase D, so the consistency tests check only approved art.
- **Zones:** add `BattleZones` (§4.1): centres, lanes, lane offsets and sorting orders, the reserve and rear offsets, and the fighter child names per side.

### `BackdropPlaceholderGenerator`

- Add the derived-frame branch for the new keys (§3.1).
- If the source still is missing, fall back to the block placeholder.
- It still never overwrites an existing PNG, except through the entry point below.
- Add `RegenerateDerivedInPlace(string key)`. It rewrites the derived frames of **one** sequence over the existing PNG bytes, keeping every `.meta` GUID. It is the Phase D fallback. Do not use `RegenerateAllInPlaceBatch` for this: it would also overwrite every finished frame.

### `PixelArtConverter`: sprite strips (Phase C)

Add these optional fields to a manifest entry. `JsonUtility` sets missing ints to 0, so treat `frames` ≤ 1 as a single image, as today.

| Field | Meaning |
|---|---|
| `frames` | The source is a horizontal strip of this many poses. `target` contains `{NN}`, which expands to `01` … `frames`. |
| `slice` | `"grid"` (default) cuts equal-width cells. `"gaps"` splits on fully keyed-out columns, and fails with a clear error if the count is not `frames`. |
| `figureHeight` | The target standing height in px (spearmen and archers: 44). **One scale for the whole strip**, from the tallest cell. Never scale per frame, because the figure would pulse. |
| `alignFeet` | After the alpha threshold, move each frame vertically so that its lowest opaque pixel sits on the bottom row. Use it for Ready, Walk, Attack and Shoot. |

**Horizontal placement:** apply **one offset for the whole strip**. Compute it from frame 1's foot anchor (the mean X of the opaque pixels in its bottom 4 rows), so that the anchor lands on column 24. Never align frames horizontally one by one, because that erases authored motion such as the lunge.

**Testability:** put the strip logic in a pure function, `ConvertStrip(Color32[] pixels, int width, int height, Entry entry, Color32[] palette) → Color32[][]`, so a test can call it without files.

### `UnitContactSheet` (new, `Scripts/Editor/Backdrop/`)

`Write()` produces, for every unit sequence, `Logs/preview/units/<Key>.png`:
- the frames side by side, at 4× with nearest-neighbour filtering, on mid-grey;
- one more cell with every frame overlaid at 40 % (onion skin), which makes jitter obvious.

It is plain `Texture2D` work with no rendering. Call it at the start of `BackdropPreviewCapture.RunBatch`, so `verify.ps1 -Preview` produces the sheets.

### `BackdropPreviewCapture`

- Before the existing captures, call `BattleLineDirector.Simulate(12f)`, so the soldiers are mid-fight.
- Add a **battle strip**: put the camera at the zone, then take 6 captures, simulating 0.5 s before each. Save them as `Logs/preview/battle_<n>.png`, plus a 2× copy of each.

### New `ProjectSetup` steps

These steps add only what is missing, plus **one-time migrations**. A migration runs only on a child that does not have its target component yet; after that, the child is never touched again.

- **g. Fighters:**
  - for each fighter named in `BattleZones` that has no `BattleSoldier`:
    - remove its `BackdropWalker` and `SpriteFlipbook`;
    - add a `BattleSoldier` with its clips, side and zone;
    - move it to its starting point: a lane stand point, or the reserve point.
  - create any fighter that is missing (K2 alternative only).
  - for each patrolling spearman whose `SpriteFlipbook` still uses the `_Fight` frames:
    - switch its flipbook to the `_Walk` frames at 7 fps;
    - set its walker's `_pauseSeconds` to 0.
- **h. Director:** add a `BattleLineDirector` to `BattleLine` if it is missing.
- **i. Archers:** for each `*Archer_0N` that has no `VolleyArcher`:
  - remove its `SpriteFlipbook`;
  - add a `VolleyArcher`, wired to its side's `ArrowVolleys_*` and to the Shoot frames.

---

## 7. Tests

### EditMode: `BattleSimTests` (default config, seed 1431, dt 1/60)

1. **Determinism:** two simulations with the same seed match exactly (event ring and positions) after 300 s. A different seed gives a different battle.
2. **No crossing (rule 8):** at every step, each soldier in a lane is on its own side of the lane centre, and no soldier is outside the range from its rear spawn to its stand point.
3. **Population:** the soldier count per side never changes, and at most one soldier per side per zone is out of the fight.
4. **Both sides kill:** in 300 s, each side gets at least 20 kills. The ratio matches K3: even is 0.75–1.33; a bias is 1.6–2.4.
5. **Rhythm:** across a zone, the mean time between kills is 3–6 s, and the longest gap is under 15 s.
6. **Recovery:** after every death, the soldier is back in `Reserve` or `Duel` within `die + down + fade + 8 s`.
7. **Hitches:** 600 steps of 0.5 s keep every invariant above.
8. **Zero allocation:** after a warm-up, `GC.GetAllocatedBytesForCurrentThread()` does not change across 10 000 steps.
9. **Frame math:**
   - `OneShotFrame` clamps at the last frame;
   - `VolleyShootFrame` shows the release frame within one frame of the burst time and frame 0 between volleys, including when the draw wraps around the start of the loop.

### EditMode: prefab (extend `BackdropWalkerAndBudgetTests`)

- The budget checks still pass.
- **Rule 9:** no GameObject has a `BattleSoldier` or `VolleyArcher` together with a `SpriteFlipbook` or `BackdropWalker`.
- Every `BattleSoldier` has all four clips with no null frames. Every `VolleyArcher` has a volley.

### EditMode: art (extend `AngkorWarArtAuditTests`)

- **`Grounded`:**
  - consecutive frames differ;
  - the lowest opaque row is the same in every frame;
  - the foot anchor drifts at most 2 px;
  - the opaque height varies at most 2 px.
- **`Free`:** consecutive frames differ.
- **`ConvertStrip`:** on a synthetic 4-cell strip built in the test, the strip gets one scale and one horizontal offset, and the feet land on the bottom row when `alignFeet` is set.

### PlayMode: `BattleLinePlayModeTests`

1. Instantiate the prefab in an empty scene with a plain Camera.
2. Call `director.Simulate(60f)`.
3. Check that both `KillsOf` values are above 0.
4. Wait 30 frames, then call `LogAssert.NoUnexpectedReceived()`.

The sandbox smoke test must stay clean.

---

## 8. Phases

### Phase A: Spec, layout, derived frames

1. Ask the owner K1–K5 and record the answers in §1.
2. In `AngkorWarLayout`, add the new sequences, `FrameRule` (`None` everywhere) and `BattleZones`.
3. Add the derived-frame branch to `BackdropPlaceholderGenerator` (§3.1).
4. Add `ParallaxMath.OneShotFrame` and its test.
5. Run verify twice. After the second run, `git status` must be clean.
6. Commit: `feat(backdrop): battle animation spec and derived frames`.

**Acceptance:** the art audit passes with the 24 new PNGs, and the prefab is unchanged.

### Phase B: Combat runtime

1. Write `BattleRandom`, `BattleSim`, `BattleSoldier`, `BattleLineDirector`, `VolleyArcher` and `ParallaxMath.VolleyShootFrame`.
2. Add `ProjectSetup` steps g–i.
3. Add the battle strip to `BackdropPreviewCapture`.
4. Write the §7 sim, prefab and PlayMode tests.
5. Run verify with `-Preview`, and put the battle-strip paths in the report.
6. Commit: `feat(backdrop): melee duels, deaths and reinforcements`.
7. **HUMAN STEP** (3 minutes): open `Sandbox_AngkorWar`, press Play and watch the centre for a minute. Check that:
   - duels happen and someone falls every few seconds;
   - the fallen fade out and reinforcements walk in from the rear;
   - nobody walks through the enemy line;
   - everything freezes when the game is paused.

   With derived frames, the attack is only a 2–3 px nudge and the death is a tip-over. That is expected until Phase D.

### Phase C: Frame pipeline

1. Add sprite-strip support to `PixelArtConverter` (§6).
2. Write `UnitContactSheet` and call it from `BackdropPreviewCapture.RunBatch`.
3. Add the art consistency tests and the `ConvertStrip` test. Nothing is `Grounded` or `Free` yet, so only the synthetic test exercises the consistency rules.
4. Run verify with `-Preview`, and put the contact-sheet paths in the report.
5. Commit: `feat(backdrop): sprite-strip conversion and unit contact sheets`.

### Phase D: Real frames

Work in groups, in order. After each group:
1. convert the art and run the art audit;
2. run verify with `-Preview`;
3. commit and report with the contact sheets and the battle strip;
4. **wait for the owner's approval** before starting the next group.

If the owner rejects a group, redo that group's strips; do not patch over them.

| Group | Contents | Commit |
|---|---|---|
| D1 | Spear Ready (`_Fight`) and Walk, both sides | `art(backdrop): spearmen ready and walk` |
| D2 | Spear Attack and Die, both sides | `art(backdrop): spearmen attack and die` |
| D3 | Archer Shoot, both sides | `art(backdrop): archers shoot` |
| D4 (only if K5) | Elephant Walk, ElephantFar Walk, Row March and Banner Wave, both sides | `art(backdrop): elephants, rows and banners` |

**How to generate a strip.** The earlier plan found that an image tool cannot keep one figure consistent across separate images. This pipeline works around that:
- **Reference:** attach the unit's identity still, `ArtSource/AngkorWar/src_unit_<side>_<unit>.png`, to every request.
- **One strip per state:** generate all the poses of a state in **one** image, never one pose per image. Use this prompt:

  > Horizontal sprite strip, exactly N frames, of THIS SAME character: identical headgear, outfit, colours, proportions and size. Pure side view facing <right | left>. One pose per equal-width cell, the figure the same height in every cell, feet on the same ground line. Flat #FF00FF background. No shadow, no ground, no text, no grid lines, no motion blur, no blood.

  Then add the §3 pose list for that state, and the Backdrop Plan's "no gunpowder, no plate armour" rule.
- **Khmer strips:** do the Siamese strip first. Once it passes, attach it as a **pose reference** next to the Khmer still, and ask for the same poses with the Khmer figure, facing left. The timing then matches across the two sides.
- **Saving:** save each strip as `ArtSource/AngkorWar/src_anim_<side>_<unit>_<state>.png`. For a sequence that already exists, replace its four single-image manifest entries with one strip entry. Set `frames`, `figureHeight` 44, and `alignFeet` (true except for Die).
- **Approval:** convert the strip, set the sequence's `FrameRule` (`Grounded` for Ready, Walk, Attack and Shoot; `Free` for Die), run the art audit, and inspect `Logs/preview/units/<Key>.png`.
- **Limit:** make at most 3 attempts per strip. If a strip still fails the consistency tests, or shows a different person:
  - restore the derived frames for that state with `BackdropPlaceholderGenerator.RegenerateDerivedInPlace(<Key>)`. Never delete a PNG to do this: Unity then deletes its `.meta` too, and every reference to it breaks;
  - set its `FrameRule` back to `None`;
  - list it in the report as owner art work.

  The battle never depends on the art succeeding.

### Phase E: Tune, performance, docs

1. **HUMAN STEP** (5 minutes): tune the `BattleLineDirector` values in the prefab Inspector. Suggest numbers in the report. Setup never overwrites the tuned values.
2. **HUMAN STEP** (5 minutes): check performance in `Sandbox_AngkorWar`. Put the numbers in the report.
   - In the Profiler, `Backdrop.Battle` must take under 0.1 ms, with 0 B GC Alloc per frame.
   - In the Frame Debugger, the backdrop must still draw in 25 batches or fewer. Every new frame is in the atlas.
3. Add a "Battle line" subsection to §7 of `Docs/ARCHITECTURE.md`. It covers:
   - the soldier states;
   - how to add a fighter (edit `BattleZones`, then run setup);
   - how to add a sprite strip to the manifest;
   - what the seed does.
4. Run verify with `-Preview`.
5. Commit: `docs(backdrop): battle line animation and combat`.
6. Tick §10.

---

## 9. Report format (end of every phase or art group)

```
Phase X: <name>: DONE | BLOCKED | AWAITING ART APPROVAL
Changed:         <files/folders added, changed, deleted>
Verify:          compile ✓/✗ · EditMode x/y · PlayMode x/y
Battle sim:      kills Siam / Khmer in 300 s · mean gap between kills (s)
Previews:        Logs/preview/battle_*.png, Logs/preview/units/*.png (or "n/a")
Fallback states: <sequences still on derived frames, or "none">
Human steps:     <pending steps for the owner, or "none">
Questions:       <decisions needed, or "none">
Commit:          <hash> <message>
```

---

## 10. Progress

- [x] Phase A: Spec, layout, derived frames
- [x] Phase B: Combat runtime
- [x] Phase C: Frame pipeline
- [ ] Phase D: Real frames (D1 partial: 3/4 done; D2 / D3 / D4 blocked on image-generator 503 capacity)
- [x] Phase E: Tune, performance, docs (docs & verify done; human Inspector tuning & Profiler check pending)
