# AIM_LOCK: Technical Specification (for AI agents and developers)

> **Purpose:** This is the authoritative build spec for AIM_LOCK, a native Windows aim trainer for **CS2, Valorant and Deadlock**. It covers game-accurate sensitivity and FOV, peek bots, movement-accuracy models, recoil and spray systems, and map-angle scenarios.
> **Companion:** `AIM_LOCK_Plan_Human.md` (non-technical overview).
> **Conventions:** Values marked `[VERIFY]` are community-sourced or approximate. Store them in data files, never hard-code them, and validate them against the live game before you rely on them.

---

## 0. Decision record

| ID | Decision | Rationale |
|---|---|---|
| D1 | **Engine: Unity 6 LTS (6000.x), C#, URP** | Raw input via Input System (`WM_INPUT` on Windows), uncapped framerate, exclusive fullscreen, ProBuilder for greyboxing, mature tooling. Free under Unity Personal (< \$200k/yr revenue; the Runtime Fee was cancelled). |
| D2 | **Platform: Windows x64 standalone (IL2CPP)** | Lowest input latency, no browser pointer-lock or rAF constraints. A WebGL build is an optional later target. |
| D3 | **Data-driven: JSON in `StreamingAssets/`** (with optional ScriptableObject mirrors in the editor) | Game patches change recoil, speeds and FOV. These must be editable without recompiling. |
| D4 | **Maps: greybox recreations** (ProBuilder) built from radar/overview scale data | Legal (no redistribution of Valve or Riot assets) and performant. Riot's general policy forbids extracting assets or making "simulators". Valve map exports through Source 2 Viewer are **private reference only**. |
| D5 | **Units: Unity 1 u = 1 m** internally. Per-game unit conversions happen at the data boundary. | One consistent physics scale. |
| D6 | **Determinism: seeded `System.Random`** for all scenario randomness | Reproducible drills and fair score comparisons. |

Alternatives considered: Web (Three.js/Babylon.js + Pointer Lock `unadjustedMovement`) was rejected for the primary build because of rAF/refresh-rate coupling, compositor latency, browser-dependent raw input, the forced ESC unlock and the re-lock cooldown. Godot 4 is viable. Unreal 5 is viable but heavier.

---

## 1. Feasibility matrix

| Feature | Feasible | Complexity | Key dependency |
|---|---|---|---|
| 1:1 sensitivity per game | Yes | Low | Yaw constants, raw input, no `deltaTime` scaling |
| FOV parity | Yes | Low | hFOV→vFOV conversion per aspect ratio |
| Scoped/ADS sens parity | Yes | Medium | Per-game zoom formula `[VERIFY]` |
| Jiggle / wide / shoulder / crouch / jump peeks | Yes | Medium | Kinematic bot controller + peek strategies |
| Counter-strafe / movement accuracy | Yes | Medium | Source-style pmove (CS2), tuned accel model (Valorant) |
| Spray patterns + scoring | Yes | Medium | Recorded recoil tables per weapon |
| Map angle scenarios | Yes | High (content) | Greybox geometry + AngleNode authoring |
| Deadlock third-person + projectiles | Yes | Medium | Shoulder camera, projectile resolver |
| Stats/analytics | Yes | Low | Session recorder + local persistence |

---

## 2. Core math (normative)

### 2.1 Yaw constants (degrees per mouse count at sens = 1)

| Game | `yawDegPerCount` | `pitchDegPerCount` | Source / status |
|---|---|---|---|
| CS2 | 0.022 | 0.022 (`m_pitch`) | Well established |
| Valorant | 0.07 | 0.07 | Well established |
| Deadlock | 0.044 | 0.044 `[VERIFY]` | Community (2× CS2) |

### 2.2 Rotation per frame

```
degPerCount = gameSens * yawDegPerCount
yawDeg   += mouseDelta.x * degPerCount          // counts, NOT scaled by deltaTime
pitchDeg -= mouseDelta.y * gameSens * pitchDegPerCount
pitchDeg  = clamp(pitchDeg, -89, +89)
yawDeg    = yawDeg mod 360                       // keep float precision
```

- Store `yawDeg`/`pitchDeg` as **`double`**. Apply as `Quaternion.Euler((float)pitch, (float)yaw, 0)`.
- **Never multiply mouse delta by `Time.deltaTime`.** Delta is already an accumulated count over the frame.
- Unity Input System `Mouse.current.delta` on Windows carries raw counts (it bypasses OS pointer ballistics). Do **not** apply the legacy 0.05 scale factor.

### 2.3 Derived metrics

```
countsPer360 = 360 / degPerCount
cmPer360     = countsPer360 / DPI * 2.54
sensB        = sensA * yawA / yawB                 // cross-game conversion (360-distance match)
```

Test vector: Valorant 0.4 @ 800 DPI → degPerCount 0.028, countsPer360 12857.14, cmPer360 **40.82**, CS2 equivalent 1.2727, Deadlock equivalent 0.6364.

### 2.4 FOV

Unity `Camera.fieldOfView` is **vertical**.

```
vFOV = 2 * atan( tan(hFOV/2) / aspect )
hFOV = 2 * atan( tan(vFOV/2) * aspect )
```

| Game | Native definition | 16:9 hFOV | vFOV | Notes |
|---|---|---|---|---|
| Valorant | Fixed vFOV ≈ 70.53° | 103° | 70.53° | Not user-adjustable. Non-16:9 behavior `[VERIFY]`. |
| CS2 | 90° hFOV at 4:3 (Hor+) | 106.26° | 73.74° | Compute vFOV from 4:3 base: `vFOV = 2*atan(tan(45°)/(4/3))`. |
| Deadlock | User slider, third-person | user value | computed | Store as user field `[VERIFY range/default]`. |

Optional **monitor-distance match** modes (0%, 56.25%, 75%, 100%) for players who want feel parity across different FOVs:
```
sensB = sensA * (yawA/yawB) * ( atan(r*tan(hFovB/2)) / atan(r*tan(hFovA/2)) )   // r = match fraction
```
The default mode is **360-distance match** (true 1:1, same FOV as the source game).

### 2.5 Scoped / ADS sensitivity `[VERIFY]` (milestone M4+)

- CS2: `effectiveSens = sens * zoom_sensitivity_ratio * (zoomFov4x3 / 90)`. AWP zoom FOVs: 40 (1st), 10 (2nd), in 4:3-hFOV terms `[VERIFY]`.
- Valorant: `scopedSens = sens * scopedSensitivityMultiplier * f(zoom)`. Derive `f` empirically.
- Implementation: `IZoomSensModel` per game profile.

### 2.6 Unit conversions and axes

| Domain | Unit | Axes | → Unity (m, Y-up, LH) |
|---|---|---|---|
| Valve Source/Source 2 (CS2, Deadlock) | 1 HU ≈ 1 inch = 0.0254 m | X fwd/east, Y left/north, Z up (RH) | `U = (x, z, y) * 0.0254` |
| Unreal (Valorant) | 1 uu = 1 cm | X fwd, Y right, Z up (LH) | `U = (y, z, x) * 0.01` |
| glTF (Source 2 Viewer exports) | m, Y-up RH | — | handled by glTF importer (glTFast) |

### 2.7 Radar/minimap → world (greybox scaffolding)

- **CS2 overview** (`game/csgo/resource/overviews/<map>.txt`, keys `pos_x`, `pos_y`, `scale`, 1024² radar):
  `worldX = pos_x + px * scale`, `worldY = pos_y - py * scale`. Example de_mirage: `pos_x -3230, pos_y 1713, scale 5.0` `[VERIFY]`.
- **Valorant** (`GET https://valorant-api.com/v1/maps`: `xMultiplier`, `yMultiplier`, `xScalarToAdd`, `yScalarToAdd`, `callouts[].location`, 1024² minimap normalized 0..1):
  `u = gameY * xMultiplier + xScalarToAdd`, `v = gameX * yMultiplier + yScalarToAdd`. Community reports X/Y are swapped as shown; verify by plotting callouts `[VERIFY]`. Callout locations are excellent seeds for AngleNode placement.

---

## 3. Architecture

### 3.1 Runtime module graph

```mermaid
flowchart TD
    Input["RawMouseInput / KeyInput"] --> Look["LookController"]
    Input --> Move["MovementController (IMovementModel)"]
    Input --> Fire["FireController"]
    Profile["GameProfile (sens, yaw, FOV, camera mode)"] --> Look
    Profile --> Cam["CameraRig (FP / Shoulder)"]
    Look --> Cam
    Move --> Acc["AccuracyModel (movement inaccuracy)"]
    Fire --> Recoil["RecoilController"]
    Acc --> Shot["ShotResolver (Hitscan / Projectile)"]
    Recoil --> Shot
    Cam --> Shot
    Shot --> Hit["Hitbox (Head/Body/Legs)"]
    Hit --> Stats["SessionRecorder"]
    Scenario["ScenarioRunner"] --> Spawner["BotSpawner"]
    Spawner --> Bot["BotController + IPeekBehavior"]
    Bot --> Hit
    Scenario --> Stats
    Stats --> Persist["Persistence (JSONL / SQLite)"]
```

### 3.2 Frame order (Script Execution Order)

1. `InputSampler` reads `Mouse.current.delta`, buttons and keys (Input System Update Mode = **Dynamic Update**).
2. `LookController` applies rotation (§2.2).
3. `MovementController` runs a fixed-step simulation (default 128 Hz, its own accumulator; the render camera interpolates).
4. `FireController` → `RecoilController` → `AccuracyModel` → `ShotResolver`.
5. `BotController`s advance (kinematic, scenario clock).
6. `SessionRecorder` logs events.

**Advanced (M6):** sub-frame shot alignment. Iterate `InputEventTrace`/`InputSystem.onEvent` in timestamp order. Accumulate mouse deltas only up to the button-press timestamp and resolve the shot with that orientation (comparable to CS2 sub-tick). This also batches events to mitigate Unity's known slowdown with 4–8 kHz polling mice.

### 3.3 Assemblies / folder layout

```
Assets/
  _Project/
    Scripts/
      Core/            (AimLock.Core.asmdef)       SensMath, FovMath, UnitConvert, SeededRng, GameClock
      Input/           (AimLock.Input.asmdef)      InputSampler, RawMouseReader, Keybinds
      Player/          (AimLock.Player.asmdef)     LookController, CameraRig, MovementController,
                                                    Models/SourcePmoveModel, Models/ValorantAccelModel, Models/DeadlockModel
      Weapons/         (AimLock.Weapons.asmdef)    WeaponDefinition, FireController, RecoilController,
                                                    SpreadModel, AccuracyModel, HitscanResolver, ProjectileResolver
      Bots/            (AimLock.Bots.asmdef)       BotController, Hitbox, TargetProfile, Peeks/*.cs
      Scenarios/       (AimLock.Scenarios.asmdef)  ScenarioDefinition, ScenarioRunner, BotSpawner, AngleNode, PlayerSpot
      Maps/            (AimLock.Maps.asmdef)       MapDefinition, MapLoader (additive scenes)
      Stats/           (AimLock.Stats.asmdef)      SessionRecorder, Metrics, Persistence
      UI/              (AimLock.UI.asmdef)         UI Toolkit screens, CrosshairRenderer, PatternOverlay
      Tools/           (AimLock.Tools.asmdef)      Calibration360, RecoilCaptureImporter, AngleNodeGizmos (Editor)
    Scenes/            Boot, MainMenu, Range, Maps/CS2_Mirage_A, Maps/VAL_Ascent_A, ...
    Prefabs/           Player, Bot_CS2, Bot_VAL, Bot_DL, Targets/*
    Materials/         Greybox (grid/trimsheet), Hitbox debug
  StreamingAssets/
    profiles/          cs2.json, valorant.json, deadlock.json
    weapons/           cs2_ak47.json, val_vandal.json, ...
    targets/           cs2_ct.json, val_agent.json, dl_hero_default.json
    scenarios/         *.json
    maps/              cs2_mirage_a.json (AngleNodes, PlayerSpots)
Tests/
  EditMode/            SensMathTests, FovMathTests, PmoveTests, RecoilIndexTests, RadarMappingTests
  PlayMode/            ScenarioRunnerTests, HitscanTests
```

### 3.4 Packages

`com.unity.inputsystem`, `com.unity.render-pipelines.universal`, `com.unity.probuilder`, `com.unity.cloud.gltfast` (glTF import of reference geometry), `com.unity.nuget.newtonsoft-json`, `com.unity.test-framework`, UI Toolkit (built-in). Optional: `com.unity.polybrush`.

Project settings: Active Input Handling = Input System Package. Scripting backend = IL2CPP. API compatibility = .NET Standard 2.1. Color space = Linear. Incremental GC = on.

---

## 4. Data schemas (JSON, `StreamingAssets/`)

### 4.1 GameProfile

```json
{
  "id": "cs2",
  "displayName": "Counter-Strike 2",
  "yawDegPerCount": 0.022,
  "pitchDegPerCount": 0.022,
  "fov": { "mode": "hor_plus_from_4x3", "baseHFovDeg": 90.0 },
  "cameraMode": "first_person",
  "eyeHeightUnits": 64, "crouchEyeHeightUnits": 46,
  "unitToMeters": 0.0254,
  "movementModel": "source_pmove",
  "movementParams": { "sv_accelerate": 5.5, "sv_friction": 5.2, "sv_stopspeed": 80, "walkMultiplier": 0.52, "duckMultiplier": 0.34 },
  "accuracy": { "inaccurateAboveFractionOfMaxSpeed": 0.34 },
  "recoilPresentation": { "viewPunchFraction": 0.5, "crosshairFollowsRecoil": false },
  "zoomSensModel": "cs2_linear_fov_ratio",
  "_verify": ["eyeHeightUnits", "movementParams", "recoilPresentation.viewPunchFraction"]
}
```

```json
{
  "id": "valorant",
  "yawDegPerCount": 0.07, "pitchDegPerCount": 0.07,
  "fov": { "mode": "fixed_vertical", "vFovDeg": 70.53 },
  "cameraMode": "first_person",
  "unitToMeters": 0.01,
  "movementModel": "accel_brake",
  "movementParams": { "runSpeed": 6.75, "walkMultiplier": 0.5, "accel": 60.0, "brakingDecel": 60.0, "counterStrafeBoost": 1.3 },
  "accuracy": { "inaccurateAboveFractionOfMaxSpeed": 0.275 },
  "recoilPresentation": { "viewPunchFraction": 0.0, "crosshairFollowsRecoil": false },
  "_verify": ["movementParams.*", "accuracy.*"]
}
```

```json
{
  "id": "deadlock",
  "yawDegPerCount": 0.044, "pitchDegPerCount": 0.044,
  "fov": { "mode": "user_horizontal", "hFovDeg": 90.0 },
  "cameraMode": "shoulder",
  "shoulderOffsetMeters": { "x": 0.6, "y": 0.3, "z": -2.2 },
  "unitToMeters": 0.0254,
  "movementModel": "deadlock_kinematic",
  "_verify": ["yaw", "fov default/range", "shoulderOffsetMeters", "movement"]
}
```

### 4.2 WeaponDefinition

```json
{
  "id": "cs2_ak47",
  "game": "cs2",
  "fireMode": "auto",
  "rpm": 600,
  "magSize": 30,
  "maxPlayerSpeedUnits": 215,
  "resolver": "hitscan",
  "damage": { "head": 143, "chest": 35.7, "stomach": 44.6, "legs": 26.8 },
  "firstShotSpreadDeg": 0.0,
  "standingSpreadDeg": 0.15,
  "movingSpreadDegPerUnitSpeed": 0.02,
  "recoil": {
    "patternDeg": [ [0.0, 0.0], [0.0, 0.5], [0.1, 1.1] ],
    "patternUnits": "pitch_yaw_deg_cumulative",
    "resetTimeMs": 400,
    "randomJitterDeg": 0.05
  },
  "_verify": ["damage", "spread*", "recoil.*"]
}
```

- `patternDeg[i]` is the cumulative `[yaw, pitch]` offset of bullet *i* relative to the aim direction at trigger-down, in degrees. Positive pitch = up.
- Projectile weapons (Deadlock): `"resolver": "projectile", "projectileSpeedMps": 220, "gravity": 0, "falloff": {...}`.

### 4.3 TargetProfile (hitboxes)

```json
{
  "id": "cs2_ct",
  "heightMeters": 1.83,
  "capsules": [
    { "zone": "head",  "center": [0, 1.66, 0.02], "radius": 0.11, "height": 0.0 },
    { "zone": "chest", "center": [0, 1.30, 0],    "radius": 0.20, "height": 0.45 },
    { "zone": "legs",  "center": [0, 0.45, 0],    "radius": 0.14, "height": 0.90 }
  ],
  "_verify": ["all dimensions: derive from private reference measurement"]
}
```

### 4.4 Map data: AngleNode and PlayerSpot

```json
{
  "mapId": "cs2_mirage_a",
  "scene": "Maps/CS2_Mirage_A",
  "sourceUnits": "valve_hu",
  "playerSpots": [
    { "id": "ramp_entry", "pos": [0,0,0], "yawDeg": 90, "stance": "stand" }
  ],
  "angleNodes": [
    {
      "id": "jungle",
      "hiddenPos": [12.1, 0, 4.3],
      "exposedPos": [12.6, 0, 4.3],
      "facingTarget": "player",
      "allowedPeeks": ["jiggle", "wide", "hold"],
      "visibleFrom": ["ramp_entry", "palace_exit"],
      "weight": 1.0
    }
  ]
}
```

### 4.5 ScenarioDefinition

```json
{
  "id": "mirage_a_entry_ramp",
  "game": "cs2",
  "map": "cs2_mirage_a",
  "playerSpot": "ramp_entry",
  "weapon": "cs2_ak47",
  "allowMovement": true,
  "durationSec": 60,
  "seed": null,
  "waves": [
    { "nodes": ["jungle", "stairs", "ticket"], "order": "shuffled", "concurrent": 1,
      "peek": { "type": "wide", "speedMps": 4.5, "holdMs": [300, 900], "reactDelayMs": [180, 260] },
      "botFires": { "enabled": true, "afterExposedMs": 350 } }
  ],
  "scoring": { "headMult": 1.5, "timeBonus": true, "penalizeMovingShots": true }
}
```

---

## 5. Subsystem specifications

### 5.1 InputSampler / RawMouseReader
- Read `Mouse.current.delta.ReadValue()` once per frame (`Vector2`, counts). Accumulate into `double`.
- Lock the cursor with `Cursor.lockState = Locked; Cursor.visible = false`, and re-lock on focus.
- Use `Application.runInBackground = true`, and pause the scenario on focus loss.
- Show a warning in the UI if mouse polling exceeds 1 kHz and the frame time spikes. Offer the event-batched path (§3.2 advanced).

### 5.2 LookController and CameraRig
- Implements §2.2. The rig has `FirstPerson` (camera at eye height) and `Shoulder` (Deadlock: offset camera with collision pull-in via SphereCast).
- **Aim ray always originates from the camera through screen center.** For Shoulder mode, bullets still use the camera ray (crosshair-true). Optionally simulate muzzle-origin occlusion.
- FOV is applied from `GameProfile.fov` and the current aspect (§2.4), and recomputed on resolution change.

### 5.3 Movement models (`IMovementModel`)

**SourcePmoveModel (CS2), fixed step `dt = 1/128`:**
```
// Friction (on ground)
speed = |v_xz|
if speed > 0:
  control = max(speed, sv_stopspeed)
  newSpeed = max(0, speed - control * sv_friction * dt)
  v_xz *= newSpeed / speed
// Accelerate
wishSpeed = min(|wishDir|*maxSpeed, maxSpeed)   // maxSpeed = weapon max speed * (walk|duck multipliers)
cur = dot(v_xz, wishDir)
add = wishSpeed - cur
if add > 0:
  accel = min(sv_accelerate * dt * wishSpeed, add)
  v_xz += accel * wishDir
```
Units are HU/s internally. Convert to m/s for the transform (× 0.0254).

**ValorantAccelModel:** linear acceleration to `runSpeed`, and constant braking deceleration when there's no input. When the input opposes the velocity, apply `brakingDecel * counterStrafeBoost`. Tune parameters so the measured stop-to-accuracy times match the live game (calibrate by video at a known framerate) `[VERIFY]`.

**DeadlockModel:** kinematic. Supports dash, slide and jump. Parameters are per hero `[VERIFY]`.

Expose for stats: `currentSpeed`, `maxSpeed`, `speedFraction`, `lastDirectionReversalTime`.

### 5.4 AccuracyModel
```
movingPenalty = speedFraction > threshold ? movingSpreadDegPerUnitSpeed * speed : 0
spreadDeg = (isFirstShot ? firstShotSpreadDeg : standingSpreadDeg) + movingPenalty + airbornePenalty
dir = SampleCone(aimDir, spreadDeg, rng)   // uniform-disk sampling in angle space
```
Log every shot: `speedAtShot`, `speedFraction`, `counterStrafeMs` (time from opposing-key press to shot), and `wasAccurate`.

### 5.5 RecoilController
- State: `shotIndex`, `lastShotTime`. Reset `shotIndex` (or decay it linearly) after `resetTimeMs` without firing.
- Per shot: `offset = patternDeg[min(shotIndex, n-1)] + jitter(rng)`.
- **Bullet direction** = aim orientation + `offset`.
- **View presentation:** rotate the camera by `offset * viewPunchFraction` (additive, recovering over time) without modifying the stored `yaw/pitch`, so the player's input remains 1:1.
- **Pattern overlay (training UI):** project the cumulative offsets to screen space using the current FOV: `screenX = W/2 + (tan(yaw)/tan(hFOV/2))*(W/2)`, `screenY = H/2 - (tan(pitch)/tan(vFOV/2))*(H/2)`.
- **Spray score:** per-bullet angular error between the actual bullet direction and the target center (or an ideal compensated line). Report RMS error and % within the head radius.

### 5.6 Recoil data acquisition (offline tooling, `Tools/RecoilCaptureImporter`)
1. **CS2 offline server:** `sv_cheats 1; sv_infinite_ammo 1; weapon_accuracy_nospread 1; sv_showimpacts 1; bot_kick` `[VERIFY cvar names]`. Stand at a known perpendicular distance `d` from a flat wall and spray a full magazine without compensating. Take a screenshot.
2. **Valorant Range:** same procedure (spread cannot be disabled, so average 5–10 sprays).
3. Convert the impact pixel coordinates to angles:
   `yaw = atan( (px - W/2)/(W/2) * tan(hFOV/2) )`, `pitch = atan( (H/2 - py)/(H/2) * tan(vFOV/2) )`
   or use world-space offsets on the wall: `yaw = atan(dx/d)`, `pitch = atan(dy/d)`.
4. Editor tool: import a PNG, click the impacts in order, and export `patternDeg[]` to weapon JSON.

### 5.7 ShotResolver
- **Hitscan:** `Physics.Raycast` against layer `Hitbox` (with world occlusion on layer `World`) and max distance 200 m. On a hit, determine the zone from `Hitbox.zone` and apply the damage table.
- **Projectile:** pooled projectiles stepped in `FixedUpdate` with a sweep `SphereCast` per step (avoids tunneling) and configurable speed, gravity and falloff.
- Use `QueryTriggerInteraction.Ignore`. Bot hitbox colliders are non-trigger colliders on kinematic Rigidbodies (or no Rigidbody), moved by the BotController.

### 5.8 Bots: BotController + `IPeekBehavior`
Bots are kinematic (no NavMesh needed for angle drills). Movement is driven by the scenario clock, and all timing comes from seeded ranges.

| Peek | Behavior |
|---|---|
| `hold` | Spawn at `exposedPos`, static. Optional pre-aim offset. |
| `wide` | `hidden → exposed + overshoot` at `speedMps`, stop (simulate counter-strafe), hold `holdMs`, optionally fire. |
| `jiggle` | Loop *n* times: `hidden → hidden + exposure (0.2–0.6 m)` at high speed, dwell 80–250 ms, return. Only the shoulder/edge capsule is visible. |
| `shoulder` | Expose only the shoulder capsule, then retreat. Shooting it is a "baited" metric. |
| `crouch` | Crouch-peek variant using the target profile crouch pose. |
| `jump` | Parabolic peek across the angle, airborne for about 0.6 s. |
| `double` | Two nodes with offset timings (Δ 0–300 ms). |
| `strafe_duel` | A/D strafing with random reversal intervals and counter-strafe stops (tracking/duel). |

- Bot "fires back": when exposed longer than `afterExposedMs` and the line of sight to the player's head is clear, the player "dies" and the run is scored as a loss for that encounter.
- Interface:
```csharp
public interface IPeekBehavior {
    void Begin(BotContext ctx, PeekParams p, SeededRng rng);
    PeekState Tick(float dt);            // returns Hidden/Peeking/Exposed/Retreating/Done
    bool IsExposedTo(Vector3 eye);       // LOS check vs capsules
}
```

### 5.9 ScenarioRunner
- State machine: `Countdown → Running → (Wave n) → Results`.
- Picks AngleNodes filtered by `visibleFrom ∋ playerSpot`, with ordering `shuffled|sequential|weighted`.
- Owns the `GameClock` (pausable) and seeds the RNG (record the seed in the results for replay).

### 5.10 Stats / Metrics

| Metric | Definition |
|---|---|
| Reaction time | `firstShotTime - targetFirstVisibleTime` (visibility from LOS check, not spawn) |
| TTK | `killTime - targetFirstVisibleTime` |
| Accuracy | hits / shots |
| HS% | head hits / hits |
| First-bullet accuracy | first shot per engagement hits head/body |
| Moving-shot % | shots with `speedFraction > threshold` |
| Counter-strafe ms | mean/median `counterStrafeMs` |
| Spray RMS | §5.5 |
| Tracking on-target % | frames the crosshair ray intersects the target / total frames visible |
| Overflick / underflick | signed angular error at the first shot relative to the head center |

Persistence: append-only JSONL per session in `Application.persistentDataPath/sessions/` plus an aggregate index. (SQLite via `sqlite-net` is optional.)

### 5.11 UI
UI Toolkit screens: MainMenu, Game/Profile Select, Sens Setup (game, sens, DPI, FOV, live cm/360 + cross-game equivalents), Scenario Browser, Results (graphs), Settings (graphics, keybinds, crosshair).

`CrosshairRenderer` supports CS2 crosshair parameters (gap, thickness, length, dot, outline, color) and Valorant inner/outer lines. Importing share codes is optional `[VERIFY formats]`.

### 5.12 Calibration360 tool
- Rotates the camera by exactly N counts programmatically to verify math, and shows a live counts counter.
- "Swipe test": the user marks a world landmark, swipes a fixed physical distance in the real game and in AIM_LOCK, and compares the final heading. The acceptance tolerance is ≤ 0.5° error per 360°.

---

## 6. Map greybox pipeline

1. **Reference acquisition** (private only): CS2/Deadlock: radar + overview txt; optionally a Source 2 Viewer → glTF export of the map for **local** reference (never committed or redistributed). Valorant: valorant-api minimap + callouts, plus screenshots/videos from Custom Games.
2. **Scale setup:** place the radar as a ground-plane texture scaled with §2.7. For Valorant, calibrate scale using known distances (time a run between two points at the known run speed).
3. **Blockout** with ProBuilder: floors, walls, boxes and doorways. Use a grid material with a 1 m texel and match heights (crate ≈ 1.1 m, wall heights from screenshots and eye-height comparison).
4. **Mark angles:** place `AngleNode`/`PlayerSpot` gizmos (Editor tool) and export to `maps/<id>.json`.
5. **Validate sightlines:** an editor script raycasts from each PlayerSpot eye to each AngleNode and auto-fills `visibleFrom`.
6. **Optimize:** static batching, baked GI or unlit greybox, occlusion culling bake.
7. Naming: use neutral IDs in any shared build (e.g., `desert_a` instead of `de_mirage`) to avoid IP issues.

Priority order: CS2 Mirage A → CS2 Dust2 A Long → Valorant Ascent A → Valorant Haven C → CS2 Inferno B → Deadlock lane-tracking arena.

---

## 7. Performance and latency requirements

- `QualitySettings.vSyncCount = 0`. `Application.targetFrameRate = userCap (default -1)`. Default to `FullScreenMode.ExclusiveFullScreen`.
- Target ≥ 2× display refresh rate (≥ 480 FPS on a 240 Hz display for greybox scenes). CPU frame budget ≤ 1.5 ms for gameplay scripts.
- URP Forward+, no heavy post-processing, shadows off or baked, MSAA optional, render scale 1.0.
- Zero GC allocations per frame in hot paths (no LINQ or boxing; pooled projectiles, decals and audio).
- Optional: NVIDIA Reflex via a vendor plugin `[VERIFY Unity 6 support]`.
- Built-in overlay: FPS, frame-time graph, input→photon estimate (frame-time based).

---

## 8. Testing

**EditMode (required, CI-runnable):**
- `SensMathTests`: the §2.3 test vector, and round-trip conversions across all three games within 1e-9.
- `FovMathTests`: Valorant vFOV 70.53 ↔ hFOV 103 at 16:9 (±0.01°), CS2 106.26 at 16:9.
- `PmoveTests`: from 215 HU/s with no input, frames to drop below 34% are about 25 frames at 128 Hz (≈ 200 ms) `[VERIFY]`. With counter-strafe, about 10 frames (≈ 80 ms) `[VERIFY]`.
- `RecoilIndexTests`: reset timing and clamping at the end of the pattern.
- `RadarMappingTests`: known landmark pixel ↔ world.

**PlayMode:** a scenario completes deterministically with a fixed seed. Hitscan zone detection on a static target.

**Manual:** Calibration360 per game profile on the developer's hardware. Compare against the live game.

---

## 9. Milestones and acceptance criteria

| M | Scope | Done when |
|---|---|---|
| M0 | Project setup: Unity 6 LTS, URP, Input System, ProBuilder, Git + LFS, asmdefs, test runner | Empty scene builds IL2CPP x64. EditMode tests run. |
| M1 | Look/Sens/FOV, hitscan, static sphere targets, basic stats | Calibration360 ≤ 0.5° error. SensMath/FOV tests pass. FPS uncapped. |
| M2 | Movement models + AccuracyModel + counter-strafe stats | PmoveTests pass. Moving shots visibly inaccurate per profile. |
| M3 | Bots, TargetProfiles, peek behaviors, ScenarioRunner (range scene) | All peek types functional and seeded/replayable. Reaction/TTK recorded. |
| M4 | Weapons JSON, RecoilController, pattern overlay, spray scoring, capture importer | AK/M4A4/M4A1-S/Vandal/Phantom patterns imported. Spray RMS reported. |
| M5 | First map greybox (Mirage A) + AngleNode tooling + map scenario | 1 full entry and 1 retake scenario playable from ≥ 3 PlayerSpots. |
| M6 | Deadlock profile (shoulder camera, projectiles, tracking), sub-frame shot alignment, polling mitigation | Deadlock tracking scenario playable. High-Hz mouse has no frame spikes. |
| M7 | UI polish, history graphs, crosshair import, settings persistence | End-to-end usable without the editor. |
| M8 (opt.) | WebGL build or scenario editor/sharing | — |

---

## 10. Constraints and legal guardrails (agents MUST follow)

- Do **not** extract, decrypt or ship Riot (Valorant) assets. Do not interact with Vanguard-protected processes. Riot policy prohibits "simulators"/recreations of their games. Keep the project private, or use neutral naming and original art if shared.
- Valve map exports (Source 2 Viewer) are **local reference only**. Never commit them (add to `.gitignore`: `/Reference/**`).
- No reading of live game memory or processes, and no overlays on running games. AIM_LOCK is fully standalone.
- All game-derived constants live in `StreamingAssets` JSON with a `_verify` list and source notes.

---

## 11. Glossary

| Term | Meaning |
|---|---|
| Yaw (deg/count) | Degrees of horizontal rotation per raw mouse count at sens 1 |
| cm/360 | Physical mouse travel for one full rotation |
| Hor+ | FOV scaling where vertical FOV is fixed and horizontal grows with aspect |
| Hitscan | Instant ray-based bullet resolution |
| Pmove | Quake/Source player movement integration (accelerate/friction) |
| Counter-strafe | Pressing the opposite movement key to cancel velocity quickly |
| Jiggle peek | Rapid partial exposure to gather info or bait shots |
| Greybox | Untextured blockout geometry matching real layout dimensions |
| AngleNode | Authored enemy position with hidden/exposed points and allowed peek types |
| PlayerSpot | Authored player start position/orientation for a scenario |
| HU | Hammer Unit (Valve), ≈ 1 inch |
