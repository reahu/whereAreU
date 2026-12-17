# "Where are u": Angkor War Backdrop Plan

**Executor:** Antigravity agent. **Approver:** the project owner.
**Starts after:** Restructure Plan Phase 6 (commit `154e39d`). This plan does not depend on Restructure Phases 7–9. Never start it while another phase has uncommitted work.

Work in the same loop as the Restructure Plan. Do **one phase at a time**, then:
1. run `Tools/verify.ps1`,
2. commit,
3. report in the format in §7,
4. tick the phase in §8, and
5. **stop and wait for the owner's go-ahead.**

## What we are building

A side-scrolling parallax **backdrop**. At dawn, the Siamese (Ayutthaya) army assaults Angkor Wat, and the Khmer army holds the line in front of the moat. The scene shows smoke, fires on the walls, war elephants under parasols and arrow volleys. It is scenery only: no colliders, no gameplay, no story text.

Deliverables:
- `Prefabs/Environment/PF_Backdrop_AngkorWar.prefab`, which can be dropped into any side-view scene.
- `Scenes/Sandbox/Sandbox_AngkorWar.unity`, a long run with platforms for viewing the parallax.
- Art in `Art/Backgrounds/AngkorWar/`. Art sources go in `ArtSource/AngkorWar/`, at the project root.

Paths are relative to `Assets/_Project/` unless they start with `ArtSource/`, `Docs/`, `Tools/` or `Logs/`. Those four are at the project root.

---

## 0. Rules

1. **Restructure Plan rules still apply.** All of its §0 (hard rules), §3.4 (code conventions) and §3.5 (asset naming) hold here. The Editor must be closed when you touch files from outside Unity. Never hand-write Unity YAML: build prefabs and scenes in `ProjectSetup`. Domain reload is off. Use Unity 6 APIs, and the `SortingLayers` constants rather than strings.
2. **Restructure rule 9 ("do not invent art") is lifted only for what §2–§3 of this plan describe.** Do not add mechanics, named characters, story or UI text.
3. **The backdrop is decorative only.** Nothing in it has a `Collider2D` or a `Rigidbody2D`. Nothing in it is on the Player, World, Interactable or Trigger layers.
4. **Readability beats spectacle.** The player and the platforms must stay the highest-contrast things on screen. Anything drawn in front of gameplay (sorting layers `Foreground` and `Effects`) has an alpha of 0.35 or less inside the central 60 % of the screen.
5. **No gore** unless the owner says otherwise: no blood, no bodies. Distant fighting reads as clashing silhouettes.
6. **Replace art in place.** Final art overwrites the placeholder PNG's bytes under the same file name. That keeps the `.meta` GUID, so every prefab reference survives. Never delete or regenerate a PNG's `.meta`. Never rename an art file after Phase A.
7. **Use only the locked palette.** Every PNG under `Art/Backgrounds/AngkorWar/` uses only the colours in `ArtSource/AngkorWar/palette.hex`, and every pixel's alpha is 0 or 255. Partial transparency comes from `SpriteRenderer.color`, never from the texture. An EditMode test enforces this rule (Phase A).
8. **Stay inside the budget** for the whole prefab:
   - at most 60 SpriteRenderers, 6 particle systems, 400 live particles and 8 `Light2D`s;
   - 0 B of GC allocation per frame from backdrop code;
   - every backdrop sprite in one atlas.

---

## 1. Decisions to ask the owner (start of Phase A)

★ marks the default to use if the owner says "use defaults". Record the answers in this table.

| ID | Question | Options | Affects | Decision |
|---|---|---|---|---|
| B1 | Where does the backdrop go first? | ★ Sandbox only; the owner places it later / Level_01 / MainMenu background | Phase E | ★ Sandbox only; the owner places it later |
| B2 | Who makes the final art? | ★ The agent drafts it with its image tool, runs it through the pixel pipeline, and the owner approves each group / The owner paints all of it in Aseprite; the agent ships placeholders and code only / Mixed: the agent drafts the far layers (L0–L3, L6) and the owner draws the units | Phase D | ★ Agent drafts with image tool + pixel pipeline; owner approves each group |
| B3 | Time of day? | ★ Dawn, with the sun rising behind the towers / Night, lit only by fires / Overcast day | §2.4, palette | ★ Dawn, with the sun rising behind the towers |
| B4 | Who attacks, and from which side? | ★ The Siamese advance from the left, and the Khmer hold the right, in front of the temple / The reverse / An open-field clash with no attacker | §2.4, walkers | ★ Siamese advance from the left; Khmer hold the right in front of the temple |
| B5 | Army colours? | ★ Khmer gold and deep red, Siamese indigo and bone white / The owner's choice | Palette | ★ Khmer gold and deep red, Siamese indigo and bone white |
| B6 | Battle ambience audio? | ★ Write the code but ship no clips; the owner adds them / Skip audio | Phase C | ★ Write the code, ship no clips; owner adds them |

---

## 2. Art direction

### 2.1 Setting

The scene is Angkor Wat in the 15th century, during an Ayutthaya (Siamese) campaign against Angkor. The Siamese sack of Angkor is traditionally dated to 1431. This is game scenery, not a documentary, but the building must be right: Cambodian players know it well.

### 2.2 Angkor Wat: what must read correctly in silhouette

- **Five towers in a quincunx** (four corners and a centre). Each tower has a lotus-bud shape: a tall corncob outline built from stacked, narrowing tiers. The central tower is clearly the tallest. Seen from the west at a slight angle, all five towers are visible.
- The towers stand on **three stepped levels of galleries** that rise toward the centre.
- In front of the temple:
  - a long, low **outer gallery** with the western entrance gate (gopura);
  - a long stone **causeway** across a wide, still **moat** (about 190 m);
  - **naga balustrades** along the causeway: serpents with many heads, rearing up at the ends.
- **Materials:** grey-ochre sandstone. The outer enclosure wall is red-brown laterite.
- **Plants:** sugar palms, Cambodia's national tree (a tall bare trunk with a round crown of fan leaves). Darker jungle canopy at the far edges.
- In the 15th century the temple was **intact and in use**.

**Never draw** these common image-generator mistakes:
- giant stone faces on the towers (those belong to the Bayon, not Angkor Wat);
- gold or white towers;
- tiered pagoda roofs or Thai-style roof finials;
- colourful South-Indian gopurams;
- tree roots swallowing the walls (that is Ta Prohm);
- ruins, moss or collapsed stonework.

### 2.3 The armies

**References:**
- the bas-reliefs in Angkor Wat's south gallery, especially the "Historic Procession" of Suryavarman II's army. It even includes a Siamese contingent, although it was carved about 300 years earlier than our scene.
- the battle reliefs in the outer gallery of the Bayon.

**What to draw:**
- **Telling the sides apart:** both armies fought the same way. Separate them by **colour (B5), banner shape, and one headgear silhouette per side**, and use them consistently in every sprite. Do not caricature either side. The owner approves both silhouettes before the units are drawn (Phase D).
- **War elephants:** a mahout on the neck and a howdah, with a commander under one or more **tiered parasols**, and banners on poles.
- **Infantry:**
  - weapons: spears, swords, round or oblong shields, bows;
  - clothing: bare chests or quilted tunics, with short wrapped cloth (sampot).
- **Ballistae:** one or two **elephant-mounted double crossbows** in the Khmer line, as on the Bayon reliefs.
- **Signals:** drums, gongs and conch shells. These also set the audio palette.
- **No gunpowder:** no cannons, guns or plate armour.

### 2.4 Mood and composition (B3 ★, B4 ★)

- **Light:** a low sun sits directly behind the central tower. The sky runs from pale gold at the horizon to bruised violet at the top.
- **Fires and smoke:** 3–4 fires burn along the outer wall. Their smoke columns all lean the same way, because the wind blows from right to left.
- **Aerial perspective:** far layers are light, hazy and low in contrast; nearer layers get darker and more saturated. Keep the whole backdrop's value range compressed so that the gameplay layer stands out.
- **Placement:** the temple sits at the scroll anchor, in the right third of the screen. Its base is at 30–40 % of the screen height, and the tip of the central tower is at 85 % or lower.
- **Battle line:** it runs the whole width of the level. The attackers come from one side and the defenders hold the other (B4).
- **Motion:** at least one thing moves in every screen width. Only arrows and embers cross the screen faster than about 1 unit/s, so the eye stays on the player.

### 2.5 Palette

The palette has 32 colours. It goes in `ArtSource/AngkorWar/palette.hex`, one `RRGGBB` per line. Adjust it for B3 and B5; the owner may edit it before Phase D. The tests read this file.

| Group | Colours |
|---|---|
| Sky and light | `1a1424` `33203a` `5e2a3c` `9c3d36` `d0683a` `eda54f` `f8dc96` |
| Smoke and haze | `262029` `44393f` `6c5b5c` `9a8580` |
| Stone | `2e2629` `5a4a45` `86715d` `b09a7a` `d8c49c`, laterite `7a3f2d` |
| Vegetation | `17211b` `2b3f2e` `4a6540` |
| Water | `1f2a3a` `3e5568` |
| Fire | `fff4b8` `ffb347` `f0662a` `b8321f` |
| Khmer (B5) | `c8942e` `8a1f1f` |
| Siamese (B5) | `2e3f86` `e6e0d0` |
| Figures | `0e0b10` (outline), `8c5a3c` (skin) |

---

## 3. Layer and sprite spec

Sprites use 64 PPU. `PF_CameraRig` shows 1280 × 720 px, which is 20 × 11.25 units.

**Follow** says how much a layer moves with the camera:
- 0: the layer is fixed in the world, like the platforms;
- 1: the layer is fixed to the camera, as if infinitely far away;
- negative: the layer is in front of the gameplay.

Layer position = anchor + camera delta × follow.

| ID | Child name | Sorting layer, order | Follow X / Y | Canvas (px) | Loops in X | Content |
|---|---|---|---|---|---|---|
| L0 | `Sky` | Background −100 | 1 / 1 | 1280×720 | no | gradient, sun disc, haze bands |
| L1 | `FarSmoke` | Background −90 | 0.97 / 1 | 2560×360, seamless | yes, drifts −0.15 u/s | high smoke and cloud bands |
| L2 | `Temple` | Background −80 | 0.92 / 0.97 | 2048×576 | no | Angkor Wat, outer gallery, gopura; fires and lights on the walls |
| L3 | `Moat` | Background −70 | 0.85 / 0.95 | 1280×256, seamless | yes | moat, causeway, naga balustrade, sugar palms |
| L4 | `FarArmies` | Background −60 | 0.75 / 0.9 | unit sprites | no | rows of troops 16–24 px tall, elephants 40–56 px, banners |
| L5 | `BattleLine` | Background −50 | 0.6 / 0.85 | unit sprites | no | infantry 32–48 px, elephants 80–112 px, ballista elephant, arrow volleys |
| L6 | `GroundHaze` | Background −40 | 0.5 / 0.8 | 1280×192, seamless | yes | a band of dust and smoke that fades into the back edge of the playfield |
| F1 | `NearSmoke` | Foreground 0 | −0.15 / 0 | 1280×360, seamless | yes, drifts −0.4 u/s | thin wisps; renderer alpha 0.3 (rule 4) |
| F2 | `Embers` | Effects 0 | 1 / 1 | particles | no | embers and ash, 2×2 and 4×2 px, rising |

- **No gaps:** every layer except Sky gets a `Fill` child under it. The fill is a 1 × 1 sprite in the layer's bottom colour, stretched 20 units down, so jumping never shows a gap below a layer.
- **Layer files** are named `Art/Backgrounds/AngkorWar/Layers/SPR_AngkorWar_<ChildName>.png`.
- **Unit sprites** go in `Art/Backgrounds/AngkorWar/Units/`. They are named `SPR_AngkorWar_<Unit>_<Action>_<NN>.png`, with one PNG per frame. The pivot is bottom-centre, and they play at 6–8 fps.
- **FX sprites** go in `Art/Backgrounds/AngkorWar/FX/`.

| Sprite | Frames | Size (px) |
|---|---|---|
| `KhmerSpear_Fight`, `SiamSpear_Fight` | 4 | 48×48 |
| `KhmerArcher_Shoot`, `SiamArcher_Shoot` | 4 | 48×48 |
| `KhmerElephant_Walk`, `SiamElephant_Walk` (howdah, parasol, banner) | 6 | 112×112 |
| `KhmerBallista_Idle` | 4 | 112×112 |
| `KhmerElephantFar_Walk`, `SiamElephantFar_Walk` | 4 | 56×56 |
| `KhmerRow_March`, `SiamRow_March` (a far row of 6–8 small soldiers) | 4 | 192×32 |
| `KhmerBanner_Wave`, `SiamBanner_Wave` | 4 | 32×64 |
| FX: `Fire_Wall` | 6 | 48×64 |
| FX: `Arrow`, `Ember`, `SmokePuff` | 1 each | 6×2, 2×2, 16×16 |

---

## 4. Runtime code

Put the runtime code in `Scripts/Runtime/Gameplay/Backdrop/`, namespace `WhereAreU.Gameplay.Backdrop`.
- Add `Unity.RenderPipelines.Universal.Runtime` and `Unity.RenderPipelines.Universal.2D.Runtime` to `WhereAreU.Gameplay.asmdef` (for `Light2D`). Add the same two references to the PlayMode test asmdef.
- No mutable static state anywhere in this folder.

### `ParallaxMath`

A static class of pure functions. The EditMode tests call these.
- `Vector2 LayerPosition(Vector2 anchor, Vector2 cameraDelta, Vector2 follow)`.
- `float WrapX(float layerX, float cameraX, float tileWidth)` returns `layerX - tileWidth * Mathf.Round((layerX - cameraX) / tileWidth)`.
- `Vector2 SnapToPixel(Vector2 position, int ppu)` rounds to 1/ppu.
- `int FlipbookFrame(float time, float fps, int frameCount, int startFrame)`.

### `ParallaxLayer`

A MonoBehaviour with no `Update` of its own.
- **Fields:** `_follow` (Vector2), `_loopX`, `_autoScrollX` (units per second), and `_pixelSnap` (on by default).
- **Anchor:** cached in `Awake`.
- **Update entry point:** `internal void Apply(Vector2 cameraDelta, float cameraX, float deltaTime)`.
- **Looping layers:** the SpriteRenderer uses draw mode Tiled, with width `(ceil(20 / tileWidth) + 2) × tileWidth`. The layer wraps with `WrapX`.

### `ParallaxRig`

The MonoBehaviour on the prefab root.
- **Layers:** collects its child layers once, in `Awake`.
- **Anchor:** `_anchorCameraPosition` (serialized, default = the rig's position). When the camera stands there, every layer sits exactly where it was placed in the editor. That keeps the Scene view honest.
- **Camera:** in `Start`, cache the camera once. Use the `CinemachineBrain`'s `OutputCamera` if a brain exists (`FindAnyObjectByType`); otherwise use `Camera.main`, once.
- **Update timing:**
  - With a brain, update from `CinemachineCore.CameraUpdatedEvent`: subscribe in `OnEnable`, unsubscribe in `OnDisable`, and ignore other brains. Cinemachine moves the camera in `LateUpdate`, so a plain `LateUpdate` here would lag by one frame and jitter.
  - Without a brain, update in `LateUpdate`.
- **Preview hook:** `public void ApplyFor(Vector3 cameraPosition)`, for the preview tool and the tests.
- **Profiling:** wrap the per-frame work in a `ProfilerMarker` named `Backdrop.Parallax`.

### `SpriteFlipbook`

Marked `[RequireComponent(typeof(SpriteRenderer))]`.
- **Fields:** `Sprite[] _frames`, `_fps`, `_randomStart`.
- **Start frame:** derived from a hash of the object's name and sibling index. It is deterministic, so preview captures repeat exactly.
- **Updates:** assigns `sprite` only when the frame index changes.

### `BackdropWalker`

- **Movement:** moves along local X between `_minX` and `_maxX` at `_speed`, with an optional pause at each end. It flips the renderer when it turns around.
- **Bob:** an optional 1-px bob, snapped to the pixel grid.
- **Pure stepping:** put the stepping logic in a pure method so it can be tested.
- **Time:** uses scaled time, so it freezes when the game is paused.

### `FireFlicker`

Marked `[RequireComponent(typeof(Light2D))]`. It varies the light's intensity with Perlin noise between `_min` and `_max`, at `_frequency`, with a seed per instance.

### `BattleAmbience` (B6)

- **Bed:** a looping AudioSource routed to the SFX mixer group.
- **One-shots:** `SoundDefinition[] _oneShots`, played through `Services.TryGet<IAudioService>` at random intervals within `_intervalRange`.
- **No clips:** with no clips assigned it does nothing and logs nothing, so the smoke tests stay clean.

### Lighting

- **Backdrop lights:** the prefab carries its own Global Light 2D, with `targetSortingLayers` set to Background only and a warm tint (B3). The fire point lights also target only Background.
- **Host scenes:** a scene that hosts the backdrop sets its own Global Light 2D to every sorting layer **except** Background. Two global lights on one sorting layer cause a warning, which fails the smoke test.

### Particles

`ProjectSetup` builds the particle systems. Their materials come from `Packages/com.unity.render-pipelines.universal/Runtime/Materials/`.

| System | Sorting | Material | Behaviour |
|---|---|---|---|
| `SmokeColumns` | Background −79, just in front of Temple | `Sprite-Lit-Default`, so the smoke catches the firelight | one emitter per fire, slow rise, drifts left |
| `ArrowVolleys` | Background −55 | `Sprite-Unlit-Default` | bursts of 12–20 every 3–6 s from each side, on a gravity arc, aligned to velocity |
| `Embers` (F2) | Effects 0 | `Sprite-Unlit-Default` | a child of a `ParallaxLayer` with follow 1/1 and Local simulation space |

Every system sets `maxParticles` and has prewarm and play-on-awake on. Together they stay within the rule-8 budget.

---

## 5. Editor tooling

All of it lives in `Scripts/Editor/`, can run in batch mode, and is idempotent.

### `Backdrop/AngkorWarLayout.cs`

The §3 tables as data:
- per layer: child name, sorting layer, order, follow, canvas size, loop, drift;
- the units: frame counts and sizes.

It is the **single source of truth** for the placeholder generator, `ProjectSetup` and the art-audit test.

### `Backdrop/BackdropPlaceholderGenerator.cs`

For every PNG in the layout that **does not exist yet**, it writes a placeholder at the exact size, in palette colours only:
- the sky as gradient bands;
- the five lotus-bud towers as stacked, narrowing trapezoids;
- a flat moat and stick palms;
- the units as two-colour figure blocks with a spear line, in their side's colour.

It never overwrites an existing PNG.

### `Art/PixelArtConverter.cs`

Needed in Phase D unless B2 is "owner only". It reads `ArtSource/AngkorWar/manifest.json`. Each entry has these fields: `source`, `target`, `width`, `height`, `keyColor`, `alphaThreshold`, `seamless` and `dither`.

For each entry, it runs these steps in order:
1. Load the source and remove the key colour. Sources are generated on flat `#FF00FF`.
2. If `seamless` is set, cross-blend the outer 10 % of the left and right edges so the image tiles.
3. Downscale to the exact size with area averaging.
4. Set alpha to 0 or 255 at the threshold.
5. Map every pixel to the nearest palette colour, using redmean RGB distance. Use an ordered 4 × 4 Bayer dither only where `dither` is true (the sky).
6. Overwrite the target PNG's bytes (rule 6), then call `AssetDatabase.Refresh`.

It has a `RunBatch()` entry point.

### `Backdrop/BackdropPreviewCapture.cs`

`RunBatch()` does the following:
1. Opens `Sandbox_AngkorWar`.
2. Calls `ParticleSystem.Simulate(3f)` on every particle system, so the previews show smoke and arrows.
3. For camera X = −40, 0 and +40, plus one shot with the camera 4 units higher:
   - calls `ParallaxRig.ApplyFor`;
   - renders the camera into a 1280 × 720 RenderTexture;
   - writes `Logs/preview/angkorwar_<n>.png` and a copy upscaled 2× with nearest-neighbour filtering, for easier viewing.

It must run **without** `-nographics`. If URP refuses `Camera.Render()` in batch mode, use `RenderPipeline.SubmitRenderRequest` with a `RenderPipeline.StandardRequest`.

### New `ProjectSetup` steps

The steps create only what is missing and add only missing children. They **never overwrite tuned values**, so the owner can tweak the prefab by hand.

- **a.** Create the folders `Art/Backgrounds/AngkorWar/Layers`, `Units` and `FX`.
- **b.** Run the placeholder generator.
- **c.** Extend `SpriteImportDefaults` so that, on first import under `Art/Backgrounds/`, a texture also gets mesh type Full Rect (needed for Tiled draw mode) and a bottom-centre pivot.
- **d.** Build `PF_Backdrop_AngkorWar` from `AngkorWarLayout`.
- **e.** Create `Art/Backgrounds/AngkorWar/ATLAS_AngkorWar.spriteatlasv2`. It packs the folder with padding 2, no rotation, no tight packing and Point filtering. If the `SpriteAtlasAsset` API does not work in batch mode, make this a HUMAN STEP.
- **f.** Create `Sandbox_AngkorWar.unity`. Do **not** add it to Build Settings. Model it on `Sandbox_Movement`, with these changes:
  - a floor 120 units wide, walls at ±60, and `CameraBounds` to match;
  - 4–5 placeholder platforms at heights 2–6, to show vertical parallax;
  - `PF_Player`, `PF_CameraRig`, and `PF_Backdrop_AngkorWar` at the origin;
  - the scene's Global Light 2D excludes Background.

### `Tools/verify.ps1`

Add a `-Preview` switch. It runs `BackdropPreviewCapture.RunBatch` after the tests, without `-nographics`.

---

## 6. Phases

### Phase A: Spec, palette, placeholders

1. Ask the owner B1–B6 and record the answers in §1.
2. Create `ArtSource/AngkorWar/palette.hex` (§2.5, adjusted for B3 and B5).
3. Create `ArtSource/AngkorWar/README.md` with one paragraph on three points: what the folder holds, that it sits outside `Assets/` on purpose, and how to run the converter.
4. Write `AngkorWarLayout` and `BackdropPlaceholderGenerator`, and add `ProjectSetup` steps a–c.
5. Add an EditMode **art-audit test**. For every PNG that `AngkorWarLayout` lists, it checks that:
   - the file exists at the exact size;
   - every pixel's alpha is 0 or 255;
   - every opaque pixel's colour is in `palette.hex`.

   It also fails on any PNG in the folder that the layout does not list.
6. Run verify twice. After the second run, `git status` must be clean.
7. Commit: `feat(backdrop): angkor war layout, palette and placeholders`.

**Acceptance:** every placeholder PNG exists at its spec size, and the art audit passes.

### Phase B: Parallax rig, prefab, sandbox

1. Add the asmdef references. Write `ParallaxMath`, `ParallaxLayer` and `ParallaxRig`.
2. Add `ProjectSetup` steps d–f. The prefab holds only the layers for now; Phase C brings it to life.
3. Write `BackdropPreviewCapture` and the `verify.ps1 -Preview` switch.
4. Tests:
   - **EditMode, `ParallaxMath`:**
     - follow 0 keeps the anchor, follow 1 moves with the camera, and 0.5 moves half as far;
     - the result of `WrapX` is within ±tileWidth/2 of the camera and differs from the input by a whole number of tiles;
     - `SnapToPixel` rounds to 1/64;
     - `FlipbookFrame` wraps around.
   - **PlayMode, fallback path:** in an empty test scene with a plain Camera, instantiate the prefab, move the camera +10 units in X and wait one frame. Then check that:
     - the Temple layer has moved 9.2 ± 1/64 units;
     - each looping layer's renderer bounds still contain the camera's view rectangle.
   - **PlayMode, smoke test:** load `Sandbox_AngkorWar`, wait 30 frames, then call `LogAssert.NoUnexpectedReceived()`.
5. Run verify with `-Preview` and put the preview paths in the report.
6. Commit: `feat(backdrop): parallax rig, prefab and sandbox scene`.
7. **HUMAN STEP** (3 minutes): open `Sandbox_AngkorWar` and press Play. Run from one end to the other and jump on the platforms. Check that:
   - no gap shows at any edge;
   - the layers do not shimmer or jitter;
   - far layers move less than near ones.

### Phase C: Bring the battle to life

1. Write `SpriteFlipbook`, `BackdropWalker`, `FireFlicker` and `BattleAmbience` (B6).
2. `ProjectSetup` adds the following to the prefab, missing children only:
   - unit instances along L4 and L5, attackers and defenders on the sides set by B4. Walkers advance and fall back a few units but never cross to the other side;
   - 4–6 fires on the Temple layer, each with a `Fire_Wall` flipbook, a point `Light2D` and a `FireFlicker`;
   - the backdrop's Global Light 2D;
   - the three particle systems;
   - `BattleAmbience`, unless B6 is "skip".
3. Tests:
   - **EditMode:** a walker stays within `[_minX, _maxX]` after 1000 simulated steps.
   - **PlayMode:** the sandbox smoke test is still clean.
   - **Budget test (rule 8):** the prefab has at most 8 lights, 6 particle systems and 60 SpriteRenderers, and the sum of `maxParticles` is at most 400.
4. Run verify with `-Preview`.
5. Commit: `feat(backdrop): battle animation, fire lights, particles, ambience`.

### Phase D: Final art (follow B2)

Work in **three groups**, in order. After each group:
1. convert the art and run the art audit;
2. run verify with `-Preview`;
3. commit and report with the preview images;
4. **wait for the owner's approval** before starting the next group.

If the owner rejects a group, redo that group's images; do not patch over them.

| Group | Contents | Commit |
|---|---|---|
| D1 | L0 Sky, L1 FarSmoke, L2 Temple | `art(backdrop): sky, smoke, temple` |
| D2 | L3 Moat, L6 GroundHaze, F1 NearSmoke, FX sprites | `art(backdrop): moat, haze, fx` |
| D3 | all units and banners | `art(backdrop): armies` |

**If B2 = ★ (the agent drafts):**
- **Generating sources:** generate each one on a flat `#FF00FF` background at about 4× the target size. Make it a side view with a flat, orthographic look, with no text, watermark or frame. Put the §2.2 "Never draw" list and the B3 time of day into every prompt.
- **Saving:** save each source to `ArtSource/AngkorWar/`, add a manifest entry (with `seamless: true` for L1, L3, L6 and F1), and run the converter.
- **Units:** image tools cannot keep one figure consistent across frames. Generate **one still per unit**, convert it, and ship it as a one-frame flipbook. The `BackdropWalker` bob and flip carry the motion. In the report, list every unit that needs real frame animation as owner work.
- **Before D3:** show the owner the two side silhouettes (headgear and banner, §2.3) in one small comparison image, and get approval.

**If B2 = owner only:**
1. Write `ArtSource/AngkorWar/ART_BRIEF.md` for the artist. It contains §2, the §3 tables and the export rules: one PNG per frame, named as in §3, in palette colours only, with alpha 0 or 255.
2. Add `ArtSource/AngkorWar/palette_swatch.png`: the 32 colours as 16 × 16 squares.
3. Stop. Phase D is the owner's work. Start Phase E when the owner says so.

### Phase E: Placement, performance, docs

1. Place the backdrop according to B1:
   - **Sandbox only:** nothing to do.
   - **Level_01:** HUMAN STEP. Drop `PF_Backdrop_AngkorWar` into `Level_01` at the start of the level. Set the level's Global Light 2D to exclude Background. Set the rig's anchor camera position to where the camera starts.
   - **MainMenu:** `ProjectSetup` adds the prefab to `MainMenu`. It also adds a `MenuCameraDrift` component (a slow sine pan of ±3 units over about 40 s) to the menu camera, because a still camera hides the parallax.
2. **HUMAN STEP** (5 minutes): check performance in `Sandbox_AngkorWar`.
   - In the Profiler, `Backdrop.Parallax` must take under 0.1 ms, with 0 B GC Alloc per frame from backdrop code.
   - In the Frame Debugger, the backdrop must draw in 25 batches or fewer.

   Put the numbers in the report.
3. Add a "Backdrops" section to `Docs/ARCHITECTURE.md` if that file exists (Restructure Phase 9). If it does not exist yet, add the section at the end of this file. It covers:
   - how follow factors work;
   - how to replace art in place;
   - how to add a layer: edit `AngkorWarLayout`, then run setup.
4. Run verify with `-Preview`.
5. Commit: `feat(backdrop): place angkor war backdrop`, or `docs(backdrop): …` if B1 is "Sandbox only".
6. Tick §8.

---

## 7. Report format (end of every phase or art group)

```
Phase X: <name>: DONE | BLOCKED | AWAITING ART APPROVAL
Changed:        <files/folders added, changed, deleted>
Verify:         compile ✓/✗ · EditMode x/y · PlayMode x/y
Previews:       Logs/preview/angkorwar_*.png (or "n/a")
Human steps:    <pending steps for the owner, or "none">
Questions:      <decisions needed, or "none">
Commit:         <hash> <message>
```

---

## 8. Progress

- [x] Phase A: Spec, palette, placeholders
- [x] Phase B: Parallax rig, prefab, sandbox
- [x] Phase C: Bring the battle to life
- [x] Phase D: Final art (D1 / D2 / D3)
- [ ] Phase E: Placement, performance, docs
