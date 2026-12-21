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
| Left stick back / forward | Climb / descend (pull back to climb) |
| Left stick left / right | Strafe sideways |
| Right stick up / down | Fly forward / back |
| Right stick left / right | Turn (yaw) |
| Right stick left / right (mission board) | Snap turn the view by 30° |
| B (or Y) | Switch weapon: 30 mm cannon / Hydra 70 rockets |
| Trigger or A | Fire the selected weapon |
| Left menu button / Esc | Pause |
| Trigger / A over a menu | Click |

Every flight axis accelerates and coasts, and the airframe keeps its momentum when the sticks are released,
so the gunship floats like a heavy helicopter rather than snapping to input. The cannon and rockets are
fixed to the aircraft's nose, and the crosshair sits still in the cockpit instead of following your head:
you aim by flying. With rockets selected, any enemy close to the middle of the sight is picked up
automatically, the seeker brackets lock on in about a third of a second, and rockets fired then home on it.

The view recentres on the mission board whenever it opens, so the board is always in front of you even
if you were physically facing another way when the mission started. If you turn away from it, the right
stick snap turn brings you back. Pressing the headset's system recentre button also re-faces the cockpit
forward instead of leaving you looking over your shoulder. The virtual eye is held at the cockpit's
design height, so sitting down after launch no longer drops you into the seat.

Desktop fallback in the editor: W/S forward/back, A/D turn, Space/Left Ctrl altitude, Q/E strafe, mouse look,
left mouse fires, right mouse switches weapon, Esc/M pause.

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
- `Tools/generate_apache_radio.ps1` (backed by `Tools/ApacheRadioGen`) regenerates the briefing and
  radio callout WAVs with a male Windows OneCore voice (Microsoft George when installed). Overlord
  calls the pilot "Firestorm One"; the launch call is "Hello, Firestorm One. You have a green light.
  Go, go, go!"
- `Assets/MayhemVR/Editor/ApacheStrikePlaytest.cs` and the `-apacheSelfTest` command-line hook run a headless
  play-mode smoke test (all five maps, silo destruction, mission completion, pause/resume, AA damage and captures).
