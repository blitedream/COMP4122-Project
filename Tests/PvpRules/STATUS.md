# PVP development status

Checkout: D:/Unity/COMP4122-PVP. Branch: codex/pvp-multiplayer.
Unity 6000.3.10f1 / URP 17.3 / Input System 1.18 / NGO 2.13.2. Render Graph enabled.

Implemented:
- Four-client LAN room, readiness, fixed ingredient slots and disconnect-abort.
- Real kitchen scene (1.unity), local third-person camera and predicted movement; host runs the same motor for authoritative player positions, charged dash and collisions.
- Knife contact collection per completed rotation, one outstanding food per source, single-item hands, E pickup, oven/pan processing and cooked-food theft, own plates and immediate win freeze.
- Dash disarm, fall respawn and food loss, networked ground-food physics.
- Four-face world scoreboard, plate food models and appliance labels.
- Lobby overview camera. Main camera detached from legacy first-person actor before that actor is deactivated.
- Existing map is not regenerated. Referenced KayKit assets used for actors and dropped food.

Validation:
- 24 standalone authoritative rule checks pass (Tests/PvpRules/Run.ps1).
- Unity 6 Windows build succeeds.
- Four independent localhost processes complete a full match without exceptions (Tests/PvpRules/RunMatch.ps1).
- Each process receives the same winner. The host verifies movement and charged dash for all four players; real blade contact creates all four food sources, then client slot 1 performs pickup, both cooking cycles and all four plate deposits through network input.
- Match test uses explicit actor-placement fixtures between phases; it validates gameplay bindings and networking, not navigation around every obstacle or realistic cross-machine latency.

Remaining limitations: LAN only, no relay/matchmaking, no bot fill, no host migration, no in-session rematch. Four physical computers and adverse-network conditions have not been tested. Restart the application to create a new match.

Output: Builds/KitchenPvp/KitchenPvp.exe (copy the entire folder to another PC).
