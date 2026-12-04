# Meat Your Maker — audio design and integration

This document maps every sound in the brief to the shipped file, the gameplay
event that fires it and the measured level. The initial effects were synthesized; the latest hit/cooking revision uses CC0 recordings. See the source license ledger at Tools/Audio/source/foley/SOURCES.md. No dialogue is used. The lobby music is the official Kevin MacLeod track.

## Folders

| Path | Contents |
| --- | --- |
| `Assets/Audio/SFX/` | 58 mono one-shots and loops (48 kHz / 24-bit WAV) plus `manifest.json` |
| `Assets/Audio/Music/` | `lobby_bumbly_march.wav` (48 kHz / 24-bit stereo loop) and attribution |
| `Assets/KitchenRumble/Pvp/Resources/PvpAudioCatalog.asset` | runtime clip catalog, built from the folders |
| `Tools/Audio/sfxgen.py` | reproducible synthesis of every one-shot |
| `Tools/Audio/make_music.py` | decode/loop-edit of the official music source |

The music source is kept at `Tools/Audio/source/BumblyMarch.mp3` for reproducibility.
It is not loaded at runtime.

## Requirement → sound → trigger

| # | Brief | File(s) | Runtime trigger |
| --- | --- | --- | --- |
| 1 | Knife hits a character | `knife_hit_bun_1..3`, `knife_hit_patty_1..3`, `knife_hit_cheese_1..3`, `knife_hit_tomato_1..3` (0.22–0.28 s) | Player `hits` counter rises; the target player's `Ingredient` selects the group. Host gets an immediate cue from `KnifeTurn`; clients use replicated hits. Three variants each plus pitch jitter. |
| 2 | Ingredient knocked off | `food_drop_1..3` (0.43 s) | `hits` resets after the bar fills; the ingredient hit plays once, then `food_drop` follows after 0.06 s at 0.80 volume. No full-volume double stack. |
| 3 | Pick up ingredient | `pickup_1..3` (0.30 s) | Player `held` changes from -1 to a food id (ground pickup or taking cooked food). |
| 4 | Throw + landing (separate files) | `throw_1..2` (0.22–0.26 s), `land_1..3` (0.32–0.34 s) | Throw: holder → -1 with the food on the ground and the holder not stunned. Land: falling velocity reaches contact, with a per-food cooldown. |
| 5 | Patty on the pan | `pan_place` (0.62 s) | Food location changes to `Pan`. |
| 6 | Patty finishes and drops | `pan_done` (0.67 s) | Food leaves `Pan`, becomes cooked and hits the ground. |
| 7 | Oven door closes | `oven_close` (0.49 s) | `OvenDoor.Open` changes true → false (door swings up). |
| 8 | Oven door opens | `oven_open` (0.61 s) | `OvenDoor.Open` changes false → true (distinct downward slide and soft stop). |
| 9 | Bread pops out | `bun_pop` (0.72 s) | `FoodState.poppedAt` is stamped in `PopOut`, so the sound lands on the actual ejection, not when the timer ends. |
| 10 | Own plate placement | `plate_place` (0.38 s) | A plate layer false → true. Own plate at 0.9; other players' plates get a quiet 0.3 cue. |
| 11 | Burger icon lights | `layer_lit` (0.50 s) | Same transition; own HUD at 0.82, others at 0.3. It plays with the plate sound and is pitched above it. |
| 12 | Dash charge | `dash_charge` (1.00 s loop) | Local `IsCharging`; pitch follows `DashChargeProgress` (0.82 → 1.38), volume ramps 0.28 → 0.62, and it fades out in ~60 ms on release/dash. Duration comes from `dashChargeTime`, never hard-coded. |
| 13 | Dash launch | `dash_launch` (0.38 s) | `DashSerial` increases (replicated through `ActorFrame.dash`). |
| 14 | Dash knocks food loose | `dash_knock` (0.40 s) | A held food is released while that player is newly stunned → soft boom + pop, distinct from knife hits. |
| 15 | Win | `win` (1.66 s) | Winner appears; after the four settlement layers. |
| 16 | Lobby button click | `ui_click_1..2` (0.09 s) | Solo / host / join, add/remove AI, Credits, room buttons. |
| 17 | Ready confirmation | `ui_ready` (0.28 s) | Ready button. |
| 18 | Host starts the match | `ui_start` (0.55 s) | Session `running` transitions true (button start or all-ready auto start). |
| 19 | Settlement layers | `result_1_bun`, `result_2_patty`, `result_3_cheese`, `result_4_tomato` | Played 0.17 s apart by `KitchenAudio.PlayResultSequence`, then `win` ~0.92 s after the last layer. |
| 20 | Pan cooking loop | `pan_cook_loop` (2.00 s loop) | A patty is in station 1, `location == Pan`, and `now < readyAt`. One dedicated 3D source at the pan; fades in 0.18 s, out 0.22 s. |
| 21 | Oven cooking loop | `oven_cook_loop` (2.00 s loop) | A bun is in station 0, `location == Oven`, and `now < readyAt`. One dedicated 3D source at the oven; warm airflow and dry crackle, no frying hiss. |
| 22 | Jump | `jump_1..3` (0.20 s) | Only in the successful `!airborne && grounded` jump branch, stamped as `JumpSerial`; never on a rejected key press or knife spin. |
| 23 | Character landing | `player_land_bun_1..2`, `player_land_patty_1..2`, `player_land_cheese_1..2`, `player_land_tomato_1..2` | `LandSerial` after a real airborne→grounded transition; volume maps impact 2.5–10 to 0.55–1.0. Triggers only when airtime > 0.30 s and impact > 2.5; steps, jitter and continuous contact are filtered. |

Each ingredient hit has three variants; food drop, pickup and food landing have
three; player landing has two per ingredient; jump has three; throw and click
have two. Playback adds ±2–3 % pitch variation, and the engine avoids playing
the same variant twice in a row.

## Runtime architecture

- `KitchenAudio` owns one 18-voice pool, one lobby music source, one charge loop,
  and exactly one pan and one oven cooking loop source. It is created before the
  lobby camera in `PvpSession.Awake`.
- One `AudioListener` is created and follows the enabled camera with the highest depth, so the
  lobby camera and the match camera both work. Other listeners (the scene has two) are disabled.
- Gameplay one-shots are 3D (`spatialBlend 0.82`, logarithmic, 1.6–26 m); UI, music, charge and
  win are 2D.
- The pool is capped at 16 simultaneous voices. Per-group gaps and caps (hit 4,
  pickup/land/drop 3, most others 2) keep four-player scuffles readable.
- All event sounds except the charge and cooking loops are one-shots. The cooking
  loops are state-driven and stop on completion, interruption, winner, abort,
  `PvpGame` destruction or scene teardown.

## Levels (measured, LUFS-I, loudness before the per-event gain)

| Sound | LUFS | Peak dBFS | Runtime volume |
| --- | --- | --- | --- |
| ingredient hit — patty | -22.3 | -6.4 … -5.6 | 0.90 |
| ingredient hit — bun | -24.2 … -23.2 | -4.2 … -3.2 | 0.90 |
| ingredient hit — cheese | -23.5 | -7.9 … -5.8 | 0.90 |
| ingredient hit — tomato | -22.5 | -2.9 … -2.8 | 0.90 |
| food drop | -20.0 … -19.5 | -2.8 | 1.00 |
| pickup | -23.0 … -22.8 | -12.9 … -12.3 | 0.90 |
| throw | -23.2 | -11.5 | 0.95 |
| food land | -22.6 … -22.2 | -4.1 | 0.85 |
| player land — bun | -21.5 | -5.3 … -5.0 | 0.55–1.00 (impact) |
| player land — patty | -21.8 | -4.0 … -3.6 | 0.55–1.00 (impact) |
| player land — cheese | -22.2 … -21.8 | -5.6 … -3.2 | 0.55–1.00 (impact) |
| player land — tomato | -23.6 … -23.3 | -3.2 | 0.55–1.00 (impact) |
| jump | -24.5 | -14.2 … -11.5 | 0.75 |
| pan cooking loop | -26.0 (RMS) | -10.5 | 0.42, 3D |
| oven cooking loop | -27.0 (RMS) | -17.1 | 0.40, 3D |
| pan place | -22.2 | -6.2 | 0.90 |
| pan done | -19.4 | -5.7 | 0.95 |
| oven close/open | -19.9 / -20.8 | -4.8 / -6.5 | 0.85 |
| bun pop | -19.7 | -5.0 | 0.95 |
| plate place | -20.6 | -7.9 | 0.90 (0.30 remote) |
| layer lit | -21.0 | -7.3 | 0.82 (0.30 remote) |
| dash charge | -24.4 | -14.0 | 0.28 → 0.62, pitch 0.82 → 1.38 |
| dash launch | -19.9 | -7.8 | 0.95 |
| dash knock | -19.8 | -2.8 | 1.00 |
| win | -16.9 | -2.2 | 0.95 |
| ui click | -27.4 | -14.0 | 0.90 |
| ui ready | -22.5 | -11.0 | 0.78 |
| ui start | -18.7 | -3.0 | 0.80 |
| result layers | -22.8 … -22.5 | -8.5 | 0.84 → 0.91 |
| lobby music | -18.6 (source) | -1.0 | 0.20 |

The music sits around -32.6 LUFS in the lobby; the click transient is about
4 dB louder and the ready/start cues are clearly above it. The cooking beds sit
roughly 10 dB below the key prompts at their 3D source volumes. Peaks never
exceed -2.2 dBFS in the SFX set, so simultaneous voices still have headroom.

## Format and import

- All one-shots: 48 kHz, 24-bit PCM, mono, trimmed to the first/last audible
  sample with 2 ms/12 ms edge fades. No leading or trailing silence, no clipping.
- `KitchenAudioImport` (AssetPostprocessor) forces 48 kHz, PCM, mono, `DecompressOnLoad`
  and preload for `Assets/Audio/SFX`; music is stereo, streaming PCM, no preload.
- `KitchenAudioCatalogBuilder` scans the folder, sorts by name, and writes the
  `Resources/PvpAudioCatalog.asset`. Run **Meat Your Maker → Rebuild Audio Catalog** after changing files.

## Lobby music and credits

Source: the official Kevin MacLeod MP3 at
<https://incompetech.com/music/royalty-free/mp3-royaltyfree/Bumbly%20March.mp3>
(CC BY 4.0). It is decoded to 48 kHz/24-bit, trimmed, and a 0.9 s equal-power
tail-to-head crossfade is applied; the loop is 55.86 s and its seam step is
0.0039 (typical musical step 0.075), with no silent frames. It fades out over
1.1 s when the match starts and does not play during the match.

Attribution is visible in the lobby CREDITS panel (button bottom-right), the
lobby footer, the match HUD, `CREDITS.md`, and `Assets/Audio/Music/ATTRIBUTION.txt`.

## Rebuilding

```powershell
python Tools/Audio/sfxgen.py
python Tools/Audio/make_music.py
# then in Unity: Meat Your Maker -> Rebuild Audio Catalog
```

## Validation (this pass)

The standalone player build could not be produced on this machine: the installed
Unity 6000.3.10f1 Windows Standalone Support assemblies are malformed
(`Mono.Cecil BadImageFormatException` while reading
`Variations/mono/Managed/*.dll`). Validation therefore ran in a **batch Unity
Editor** on a clean copy of the project, with the same assets, scripts and import
settings. It does not depend on a build.

| Check | Result |
| --- | --- |
| Catalog / import | 58 clips, 48 kHz PCM; one-shots mono, lobby loop stereo streaming |
| AudioListener | exactly 1 enabled, following the active camera |
| Lobby music | playing, fade-in target 0.200, one listener |
| Lobby clip start | 58/58 clips started a voice |
| Lobby fade | music reaches 0.000 and stops |
| Ingredient hit fixture | bun/patty/cheese/tomato = 7/11/5/7 plays; all four groups |
| Throw / food land / dash-knock | throw 1, food land 7, dash-knock 1 |
| Jump | 1 new jump event from the real jump branch |
| Character landing | 1 new landing event from a controlled 2.2 m fall; impact 9.9, airTime 0.99 |
| Full AI match (130.7 s) | missing = (none); all four hit groups present |
| Cooking loops | cookPan=True, cookOven=True, cookClean=True |
| Match counts | patty 200 / bun 150 / cheese 164 / tomato 264 hits; 33 food lands; 15 character lands; 1 dash launch; 69 jumps |
| Result timing | layers at 130.20 / 130.37 / 130.54 / 130.71 s; win at 131.12 s |
| Match music | stopped before the match (level 0.000) |
| Rules regression | 28 standalone authoritative checks pass |
| Script compilation | 0 errors in the batch Editor (ExitCode 0) |
| Level audit | no peaks above -2.2 dBFS; no clipping; LUFS table above |
| Loop seams | pan/oven 2.000 s, seam steps 0.0048 / 0.0027; no silent frames |

The full match log included 150–264 plays of each ingredient hit without an audio
exception; the per-group caps and cooldowns keep that readable. The AI match also
produced 15 normal character landings (patty 11, tomato 3, cheese 1), so the
landing path is not fixture-only; the solo fixture adds a deterministic bun
landing and one jump. The 2.2 m fall is used because the solo jump's own landing
did not pass the air-time/impact filter in that particular spawn position.

Notes:

- The legacy `-pvpMatchSmoke` four-client fixture is not valid in a one-process
  solo/AI editor session: it expects four human inputs and reports
  `DASH INPUT FAIL slot=1` for an AI slot, then times out its own fixture. That is
  a harness limitation, not an audio failure; the audio checks ran through the
  real AI match that followed.
- Hit, jump and landing use one replicated counter/serial per player
  (`hits`, `JumpSerial`, `LandSerial`); each peer runs the detector once and
  compares it, so a single event cannot double-play on that peer. The four-client
  replication regression requires the Windows build module and has not been run
  on this machine.
- Subjective listening (speaker/headphone balance and taste) is still worth a
  human pass; these checks establish format, levels, trigger coverage, cooking
  state and switching behaviour.
- Reproduce in the Editor (while it is open) by writing `match`, `solo` or
  `lobby` to `Temp/kitchen_audio_playtest_request`; `KitchenAudioPlayTest` runs
  play mode and writes `Temp/kitchen_audio_playtest_result.txt`. A built player
  uses `-pvpAudioSmoke` (optionally with `-pvpMatchSmoke` or `-pvpSolo`).
## Material audio revision

Hits now use granular material foley: tomato pulp and liquid droplets, dense patty fibres, bread air/crumbs and sticky cheese. Player impacts use rounded pressure attacks without the old pitched kick transient, a -8 dBFS peak ceiling and lower event gain (0.42–0.78). Patty has the strongest low-frequency body.

Detached food has no throw whoosh or delayed pop-off cue. A descending-to-contact transition plus a downward surface ray triggers food_land_bun/patty/cheese/tomato (three variants each). These light landing sounds are separate from full character landings. Dash impact and cooking feedback remain.

Synthesis is reproducible via sfxgen.py and material_sfx.py. This revision replaces 12 hit and 8 player landing clips, adds 12 food landing clips, and updates the catalog automatically. The old level table above describes the previous revision.

Validation: 32 material WAVs passed 48 kHz/24-bit mono and peak checks. Unity rebuilt the 70-clip catalog. SOLO FIXTURE passed: all four hit groups, throw=0, food_land_cheese=2, food_land_tomato=1, jump=1, player_land_bun=1. Other cooking/result events were outside this fixture. Character drop wait extended to five seconds to allow a completed landing. Subjective mix and cross-machine networking still require listening/playtesting.

## Dry foley and shared landing revision
Real CC0 bread cutting, meat cutting, tomato cutting/squish and kneaded dough now replace synthetic hit tones. Cheese uses dough as a texture substitute. No added reverb. All characters select player_land_bun, a shared 2-variant soft rubber duang. Pan uses an edited recording of frying butter with a crossfaded loop at -23 dBFS RMS and source gain .52. See Tools/Audio/source/foley/SOURCES.md for exact sources.

## V4 bounce / oven revision
Both food and player landings use a shortened, softened recording of a jaw-harp cartoon boing (food lighter, player fuller), replacing prior synthesized duang. Cheese blends kneaded dough and a rubber stress ball; tomato blends wet pulp and tomato/water/rubber texture. Oven fan is now a real recording, started only while baking; oven_done is a real oven bell, guarded once per food. Removed the pan_done event (it contained a baked-in collision), and suppress cooked patty contact cues within 0.65 m horizontally of the pan and -0.1 to 0.65 m vertically. Ground contacts away from the pan still sound.

V4 verification: 71 audio clips passed PCM/peak checks. Clean Editor SOLO FIXTURE PASS: oven_done=1 across repeated completed-state observations; cooked patty pan contact produced no pan_done or food_land_patty; throw=0; cheese/tomato ground contacts, all four hit groups and player landing triggered. The initial hot-reload run had a stale UDP transport; closing the saved Editor normally and reopening cleared it.
