# Kitchen Rumble V2 — The Cutting Room

Unity **6000.3.10f1** / Universal Render Pipeline.

This branch contains the standalone first-person kitchen competition prototype. It is based on the original Unity 6 project; the newer `main` branch contains a separate kitchen project and has not been replaced.

## Open and play

1. Clone this branch and open the repository folder in Unity Hub using Unity 6000.3.10f1.
2. Allow Unity to restore packages and import assets.
3. Select **Kitchen Rumble > Open Demo**, then press **Play**.
4. To create a Windows executable, select **Kitchen Rumble > Build Windows Demo**. Output: `Builds/KitchenRumbleV2/KitchenRumble.exe`.

## Controls and rules

- WASD move, mouse look, Shift sprint, Space jump, Esc pause.
- Left click attacks; F chops yourself. Three hits release an ingredient.
- Look at nearby dropped food and press **E** to pick it up. There is no automatic pickup.
- At your orange station's cutting board: **E** places raw food; **three left clicks** prepare it.
- Prepare tomato, bun, beef and lettuce, then **hold E at the stove** to cook a burger.
- Cooking is interrupted by releasing E, leaving the stove or getting hit.
- One human player competes against three bots. Network multiplayer is not implemented in this prototype.

The pause menu includes a camera-motion slider. Characters have procedural food models and running animation; hit effects use ballistic droplets and surface splatter.

See [the detailed Chinese guide](Assets/KitchenRumble/README.md).

## Validation

The Windows build and automated integration checks passed locally: manual pickup, range and unique ownership, raw-food cooking rejection, three timed cuts, prepared recipe consumption, running/camera motion, and bot preparation and cooking. Run the built executable with `-kitchenSmoke` to execute these checks and generate preview screenshots.

Generated builds, Unity caches and logs are excluded from Git. This branch uploads source and Unity assets; build the executable using the menu above.
