> 当前四人联机版本请阅读工程根目录 README.md。场景为 `1.unity`，运行文件为 `Builds/KitchenPvp/KitchenPvp.exe`。以下为历史 V3 说明。

# Meat Your Maker V3 — Cel Kitchen

Unity 6000.3.10f1 / Universal Render Pipeline. Windows output: `Builds/KitchenRumbleV3/KitchenRumble.exe`.

## Open and build

In Unity, use **Meat Your Maker > Open Demo**, then Play. Use **Meat Your Maker > Build Windows Demo** to create a Windows build. Earlier V1/V2 builds are retained separately.

## Controls

- WASD move, mouse look, Shift run, Space jump, Esc pause. Camera motion strength is adjustable in the pause menu.
- Left click swings the knife. F chops yourself. Three knife hits drop one shared ingredient.
- Look at nearby food and press **E** to pick it up; no automatic pickup.
- At your cutting board: **E** places raw food, then **three left clicks** prepare it.
- Prepare tomato, bun, beef and lettuce, then **hold E at your stove** to cook a burger.
- **Right mouse button or Q kicks**. A kick pushes a nearby opponent back, briefly staggers them and interrupts cooking or resets the current item's cutting progress. Ingredients already finished remain safe.
- Kick cooldown: **1.35 seconds**. Kicks do not generate ingredients. Walls and worktables block kicks and knockback.

## Kitchen layout and appearance

The reference-inspired commercial kitchen includes steel prep tables with tubular legs and lower shelves, cooking ranges with control knobs, extractor baffles, pots, bottles, sinks, taps, a combi oven and pantry racks.

A custom URP cel shader uses three lighting bands, restrained highlights and dark silhouette outlines. Kitchen proportions and collision remain three-dimensional.

Two 7.4-metre prep islands create a long central service lane. Pantry racks narrow the side routes to approximately 1.2 metres. Cross-aisles at both ends and outside routes allow flanking and escape. Bots use a static clearance grid and pathfinding to navigate the new obstacles.

## Scope and verification

One human player plus three bots; no online multiplayer in this prototype. Five-minute rounds scored by burgers served. Food characters have running animation; the first-person camera has adjustable bob, sprint FOV and landing feedback. Hit effects use gravity-driven liquid droplets and surface splatter.

Run the executable with `-kitchenSmoke` for integration checks covering pickup, cutting, cooking, locomotion, kick range/facing/cooldown/obstruction/physical collision and route connectivity. It also generates preview images.
