# Astra Bricks — Test Scene

`TestProject` is the playable prototype: playfield, paddle, ball, brick grid, score HUD and a
parallax background. Everything is driven by one config asset. It runs in
`Assets/Scenes/TestScene.unity`.

- Unity **6000.5.5f1**, URP, Input System (new), portrait only (1080 x 2400 reference).
- Design: `..\Docs\Design\GDD_AstraBricks.md`; tech requirements: `..\Docs\Tech\TR_AstraBricks.md`.
- Code style: namespace `AstraBricks`, all code, comments and tooltips in English.

## Scene composition

```
Main Camera        PlayfieldCamera (fits the field), GameConfig link
Background         BG_Far_Nebula    — far layer, sorting order -20
                   BG_Near_Planets  — near layer, sorting order -10
Game               FieldBounds (wall placement) + ScoreTracker, children:
  ├─ Paddle        PaddleController + BoxCollider2D, child Sprite (sprite order 10)
  ├─ Ball          BallController + SpriteRenderer (sprite order 11)
  ├─ Wall_Left     BoxCollider2D, no renderer
  ├─ Wall_Right    BoxCollider2D, no renderer
  ├─ Wall_Top      BoxCollider2D, no renderer
  ├─ Bricks        BrickField — builds the grid at runtime / in the editor
  └─ HUD           ScoreHud + TMP label (Screen Space Overlay)
```

## World and camera

`1 unit = 1% of the field width`, field **100 x 170**, centered on the origin.
`PlayfieldCamera` sets the orthographic size to `max(170/2, (100/2) / aspect)`: the field always fits
the tighter screen side, the leftover space goes to the background, and the scale stays uniform.

| Screen | Visible frame in units | What you see |
|---|---|---|
| 9:16 | 100 x 177.8 | field fits the width, thin background strips above and below |
| 9:19.5 | 100 x 216.7 | field fits the width, more background vertically |
| 4:3 | 226.7 x 170 | field fits the height, wide background bands on the sides |

## GameConfig

`Assets/Config/GameConfig.asset` is the only place where tuning numbers live. Values are read every
frame, so they can be changed live in Play mode.

| Section | Parameter | Value | Meaning |
|---|---|---|---|
| `field` | `width` / `height` | 100 / 170 | playfield size in units |
| | `wallThickness` | 2 | wall collider thickness |
| `bricks` | `columns` / `rows` | 10 / 15 | grid size; brick width = field width / columns |
| | `height` | 5 | brick height in units |
| | `topOffset` | 10 | gap between the grid and the field top |
| | `bricks.database` | `Config/BrickDatabase.asset` | brick catalogue: 10 types, 5 glass (1 hit, 10 pts) + 5 steel (2 hits, 15 pts); wobble before removal is a per-type value |
| | `hitShake` / `hitShakeDuration` | 0.7 / 0.2 | sideways wobble on a non-breaking hit |
| | `hitShakeFrequency` | 22 | wobble frequency, Hz |
| | `hitTiltAngleMin` / `hitTiltAngleMax` | 2 / 4 | tilt of a brick that survived a hit, degrees, direction is random |
| | `steelBottomShare` | 0.5 | share of rows at the bottom of the grid that use steel bricks |
| | `glassBottomRows` | 2 | rows at the very bottom that are glass (one-hit) again, below the steel band |
| `paddle` | `width` / `height` | 25 / 5 | paddle size (1/4 of the field width) |
| | `heightAboveBottom` | 12 | paddle center height above the field bottom |
| | `controlMode` | Absolute | center under the pointer; Relative = swipe delta |
| | `swipeSensitivity` | 30 | swipe multiplier (Relative mode only) |
| | `keyboardSpeed` | 120 | arrow keys / A-D speed, units per second |
| | `followTime` | 0.05 | catch-up smoothing, seconds (0 = rigid) |
| | `maxCatchUpSpeed` | 300 | catch-up speed cap in Absolute mode |
| | `boundDirection` | 65 | max bounce angle off the paddle, degrees |
| | `hitDipMin` / `hitDipMax` | 0.2 / 0.4 | the paddle sags this many units on a hit (random per hit) and springs back in `hitReturnTime` |
| | `buffBarSprite` / `debuffBarSprite` | `bar_buff` / `bar_debuff` | sprites of the two timer bars on the paddle |
| | `barHeight` / `barSpacing` | 1 / -2.43 | thickness of a timer bar and its gap from the paddle edge (negative sinks it into the body) |
| | `buffBarWidthShare` / `debuffBarWidthShare` | 1 / 1 | share of the paddle width each bar spans |
| | `buffBarInset` / `debuffBarInset` | 0 / 0 | fixed inset in units from the paddle ends, applied after the share |
| `ball` | `speed` / `radius` | 80 / 2.5 | ball speed (units/s) and radius |
| | `maxDeviation` | 0.9 | guard against near-horizontal flight |
| | `randomDeviation` | 0.1 | random steering after a bounce |
| | `autoStartDelay` | 3 | auto launch delay, seconds |
| | `startAngleSpread` | 5 | launch angle spread, degrees |
| | `sideRayCooldownFrames` | 5 | pause between side rays, frames |
| `background` | `farSpeed` | 0.1 / -0.3 | nebula drift, units per second |
| | `nearSpeed` | 0.3 / 0.1 | planets drift, units per second |
| `score` | `roll.*` | 220 pts/s, 0.18–1.1 s | digit roll speed and duration limits |
| | `style.*` | Toxigenesis 50 px, cyan + blue outline | score text look |
| `pickups` | `database` | `Config/PickupDatabase.asset` | buff and debuff catalogue |
| | `dropChance` | 0.5 | chance that a broken brick drops a token (raised for testing) |
| | `launchSpeedMin` / `launchSpeedMax` | 22 / 30 | pop-out speed, units per second |
| | `launchAngle` | 14 | max deviation from straight up, degrees, direction is random |
| | `gravity` | 70 | pull on a token, units per second squared |
| | `wallBounce` | 0.7 | speed kept after a wall bounce |
| | `size` | 6 | token size in units |
| `camera` | `debuffShakeAmount` / `debuffShakeDuration` | 1.5 / 0.3 | camera jolt when a debuff is caught |
| | `debuffShakeFrequency` | 35 | jolt frequency, Hz |

## Paddle

`PaddleController` reads the pointer (touch or mouse) and the keyboard. `BoxCollider2D` and the
sprite are fitted to `paddle.width / height` every frame, and the paddle is kept at
`heightAboveBottom`.

- Bounce direction comes from the hit point: `-boundDirection .. +boundDirection`.
- On every bounce the paddle sags by `hitDipMin .. hitDipMax` units at once and springs back over
  `hitReturnTime`, so the hit has weight. Units are the same scale as everything else in the config:
  1 unit = 1% of the field width.
- 9-slice sprites are supported: with `Sliced` / `Tiled` draw mode the sprite `size` is set instead
  of `localScale`, so the end caps keep their pixel size.

## Ball

`BallController` moves the ball manually, no physics: one step per frame, one forward ray plus two
side rays (with a cooldown), reflection off the hit normal, and a fixed angle off the paddle.

- The ball waits on the paddle and launches on click / tap / Space or after `autoStartDelay`.
- The sprite is scaled so that the visual radius matches `ball.radius`.
- Falling below the field bottom returns the ball to the paddle.

## Bricks

`BrickField` builds a `columns x rows` grid; rows cycle through the `types` list (row 1 = type 1).
Each brick fills its whole cell and carries a per-type sprite, hit count and point value.

`Brick` wobbles sideways when hit; the breaking hit wobbles briefly and only then removes the brick,
so the last hit still reads as a hit. Points go through `ScoreTracker.Add()`.

## Score

`ScoreTracker` holds `levelScore` and `totalScore`. `ScoreHud` shows the level score with rolling
digits (`score.roll`) and applies the text look from `score.style`. It is `[ExecuteAlways]`, so
style tweaks are visible in the editor without entering Play mode.

## Background

`BackgroundLayer` scrolls texture UVs instead of moving the object: the quad covers the camera view,
the material tiles the texture with wrap `Repeat`, so the pattern slides across the whole screen and
never jumps at a tile seam.

Requires `AstraBricks/Sprite Tiled Scroll` (`Assets/Art/Backgrounds/SpriteTiledScroll.shader`) and
`Background_Scroll.mat`. `Simple` draw mode is mandatory — Unity's `Tiled` draw mode builds separate
quads per tile and cannot be scrolled this way.

## Controls

- **Mouse drag / finger swipe** — paddle.
- **Arrow keys, A / D** — paddle from the keyboard.
- **Click / tap / Space** — launch the ball.

## Scripts

`Assets/Scripts` — everything that ships with the game:

| File | Purpose |
|---|---|
| `Camera/PlayfieldCamera.cs` | fits the 100 x 170 field into the screen by the tighter side |
| `Config/GameConfig.cs` | tuning asset; `Resolve()` falls back to defaults when no asset is assigned |
| `Gameplay/PaddleController.cs` | paddle: pointer, keyboard, smoothing, size, bounce angle |
| `Gameplay/BallController.cs` | ball: launch, rays, bounces, return to paddle |
| `Gameplay/FieldBounds.cs` | walls from the config |
| `Gameplay/BrickField.cs` | brick grid built from the config |
| `Gameplay/Brick.cs` | brick type, hits, wobble, removal |
| `Gameplay/ScoreTracker.cs` | level and total score |
| `Gameplay/ScoreHud.cs` | score text with rolling digits and style from the config |
| `Background/BackgroundLayer.cs` | seamless UV-scrolled background layer |

## Art

```
Assets/Art/
  Atlases/     GameAtlas.png — 10 brick sprites + paddle_01_tech + ball_01 (PPU 10.8)
  Backgrounds/ back_01.png (nebula), back_02.png (Earth + Moon), SpriteTiledScroll.shader,
               Background_Scroll.mat
  Text/        EuropeExt Bold SDF, Toxigenesis SDF, source .otf/.ttf, Score_Outline.mat
```

Gameplay sprites live in the atlas only — no separate PNGs.

## Audio

Source material lives outside the project in `../ArtSource/07_Audio` (`SFX`, `Music`). `Assets/Sounds`
holds only the clips the game actually uses, split per purpose:

```
Assets/Sounds/
  bat_hit.wav              — paddle hit, from ArtSource
  tick.wav                 — a debuff pops out of a brick, trimmed from ArtSource (2.66 s -> 0.86 s)
  Bricks/glass_block_hit_01..07.wav — glass brick hit, cut from glass_wood_tap_01.wav
```

Playing is handled by `SoundPlayer` on the `Game` object: one `AudioSource`, no spatial blend.
Every sound is a `Sound` entry in `GameConfig.sounds`:

| Field | Meaning |
|---|---|
| `clips` | one or more clips; with several, one is picked at random on every play |
| `volume` | playback volume |
| `pitchRandom` | random pitch spread, so repeats never sound identical |

Adding a sound = one field in `SoundSettings` plus one `Play` call in the code.

Wired up so far:

- `paddleHit` → `bat_hit` — the ball bounces off the paddle.- `brickGlassHit` → 7 variants — the ball hits a glass brick (types 1–5).
- `debuffDrop` → `tick` — a debuff token pops out of a broken brick.
- `debuffPickup` → empty — a debuff is caught; the slot is kept but silent for now.

All clips are imported as mono, 2D, PCM, decompress-on-load, without import normalisation —
correct for short SFX. The rest of the `ArtSource` set is not imported yet.

## Build

- Build profile: `Assets/Settings/Build Profiles/Android™.asset`.
- Identifier `com.astra.bricks.test`, product "Astra Bricks", version 0.6 (6), IL2CPP, arm64-v8a,
  minSdk 26; builds go to `D:\Unity\Astra Bricks\Builds`.

## Known gaps

Deviations from `..\Docs\Tech\TR_AstraBricks.md` — this is the work front, not breakage:

- **No game loop**: bricks break and points add up, but there is no win/lose, no level restart and
  no lives. `ScoreTracker.ResetLevel()` is never called.
- **No sound** despite the full set of clips.
- **Safe area** is not taken into account: the camera fits the field into the whole screen (TR 1.3).
- The `Background` sorting layer from TR 2.4 does not exist — sprites live on `Default` and the
  order is set through Sorting Order.
- `EuropeExt Bold SDF` is imported but not referenced yet — reserved for level / lives text.
