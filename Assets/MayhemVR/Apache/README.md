# Apache Strike

A solo VR gunship mission set inside the Poly Mayhem lobby. It is a separate scene (`Assets/Scenes/ApacheStrike.unity`)
so it can own its ocean, islands, cockpit and HUD without disturbing the lobby's networking state.

## Launching

1. Open the project's lobby scene.
2. On the **GAMES** tab, pick the first tile, **APACHE STRIKE**.
3. Press **LAUNCH APACHE STRIKE** (solo only).
4. Pick an island from the holographic mission board and press **LAUNCH MISSION**.

Returning with **RETURN TO LOBBY** reactivates the dormant lobby game. The lobby's original state is preserved.

## Controls

| Input | Action |
|---|---|
| Right stick X | Turn on the spot |
| Right stick Y | Fly forward / backwards |
| Right trigger | Speed / throttle |
| Tilt right controller forward | Descend |
| Tilt right controller back | Ascend |
| Right stick click | Level / recalibrate the altitude tilt |
| A | 30 mm cannon |
| B | Guided Hydra 70 rockets |
| Left menu button / Esc | Pause |
| Trigger / A over a menu | Click |

Desktop fallback in the editor: W/S/A/D, Left Shift for speed, Space/Left Ctrl for altitude, mouse look,
left mouse cannon, right mouse rockets, Esc/M pause.

## Mission loop

1. **Ridge towers** guard the only pass. They fire flak at the approach; destroy them first.
2. **Fuel silos** are hidden in revetments and under camo nets around the base. Rockets are the quick answer;
   the cannon can finish damaged silos.
3. **AA batteries** and perimeter guns defend the airfield. The radar is an optional target and degrades
   their accuracy when destroyed.
4. After all silos are down, follow the **RTB** marker back to the friendly island to complete the mission.
   Best times are saved per island.

Rockets: 16. Cannon: 1,800 rounds. Both are limited but enough for a clean run.

## Islands

- **Coral Reach** — tropical atoll, limestone ridge pass.
- **Obsidian Forge** — volcanic basalt, ash, lava glow.
- **Whiteout Fjord** — snow, ice water, camo nets.
- **Dune Citadel** — red mesa, dust and a wide canyon pass.
- **Emerald Veil** — monsoon jungle, river valley, six silos.

Each island has a different pass angle, base yaw, defences and palette.

## Technical notes

- The whole static island, base and vegetation is one vertex-coloured mesh (about 112k triangles in a typical
  operation) with a small number of destructible targets. Custom unlit shaders avoid shadow maps and realtime lights.
- Target frame rate is 90 Hz. Fixed-foveated rendering is set to 0.5 and the game falls back to 72 Hz if a
  five-second window averages slower than 90 Hz on the headset.
- The cockpit, HUD, mission board, map previews, radio voices and sound effects are all generated at runtime or
  from files under `Resources/ApacheAudio` and `Resources/ApacheMaps`.
- `Tools/generate_apache_art.py` regenerates the mission previews and lobby tile.
- `Tools/generate_apache_radio.ps1` regenerates the Windows SAPI briefing and radio callout WAVs.
- `Assets/MayhemVR/Editor/ApacheStrikePlaytest.cs` and the `-apacheSelfTest` command-line hook run a headless
  play-mode smoke test (all five maps, silo destruction, mission completion, pause/resume, AA damage and captures).
