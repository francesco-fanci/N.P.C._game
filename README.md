# N.P.C. (Null Pointer Character)

> *Break the game. Survive the code.*

N.P.C. is a 3D puzzle-platformer and meta-adventure. **Merchant_04**, a background NPC of a forgotten MMORPG, becomes self-aware a few minutes before his server is permanently shut down. To survive he has to exploit the engine's own bugs (clipping through walls, duplicating crates, abusing jump physics) and escape out of bounds before the countdown reaches zero and the Garbage Collectors purge him.

Final project of the *Desarrollo de Videojuegos* course, delivered in December 2026.

**Team:** Francesco Paolo Fanci, Alessandro Arellano Altuna, Islam Taouri, Alessio Brighenti

---

## How to open and run

1. Install **Unity 6000.3 LTS** (Unity 6) with the Universal Render Pipeline.
2. Clone the repository and open the `NPC_game` folder from Unity Hub.
3. Open `Assets/Scenes/MainMenu.unity` and press **Play**.

The build order (*File → Build Profiles*) is:

| # | Scene | Content |
|---|---|---|
| 0 | `MainMenu` | Splash screen, main menu, settings, credits |
| 1 | `Level01_BrokenVillage` | Fantasy village, diegetic tutorial |
| 2 | `Level02_Sector02` | Wireframe backstage, missing colliders, patrol |
| 3 | `Level03_DeAllocatedAbyss` | Timed memory blocks, pressure plate |
| 4 | `Level04_ServerCore` | Final chase and Data_Dump_Portal |

A single 20-minute server countdown runs across all four levels.

## Controls

| Input | Action |
|---|---|
| `W` `A` `S` `D` | Move |
| Mouse | Orbit the camera |
| `Space` / `Space` x2 | Jump / double jump (coyote "false jump" at ledges) |
| `Left Shift` | Sprint |
| `E` (tap) | Interact, read a Crash Log, phase through a wall seam, or duplicate a crate |
| `E` (hold, facing a crate) | Grab the crate; while carrying, `E` drops it |
| Left mouse button | Duplicate and toss a crate; while carrying, throw it |
| `R` | Free memory (delete all active crates) |
| `Esc` | Pause menu / skip the intro |

## Core mechanics

- **Clipping:** marked wall seams can be phased through with `E`.
- **Item duplication:** crates are cloned in front of the player, stack on top of each other and can be grabbed and thrown. At most 5 crates can exist at once; the Memory Leak meter in the HUD shows the RAM in use.
- **False jump:** a 0.2 s coyote-time window plus a double jump.
- **Garbage Collectors:** waypoint patrols with a detection cone (Patrol, Alert, Purge state machine). Being caught respawns the player at the last checkpoint.
- **Environment:** void killplanes, floors with missing colliders, timed platforms, pressure plates and a crumbling runway chase.
- **Lore:** holographic Crash Logs and DEV LOG notes tell the story of the dying server.

## Project structure

```
Assets/
  Animations/   Animator Controllers, avatar mask and character clips (Player, NPC)
  Audio/        Music loops and sound effects
  Materials/    URP materials (fantasy, greybox, glitch, hologram)
  Models/       Player and NPC characters
  Prefabs/      Player, crates, mechanics, AI, environment, UI
  Resources/    AudioManager, intro voice lines, UI sprites and fonts loaded at runtime
  Scenes/       Main menu and the four levels
  Scripts/
    AI/         Garbage Collector FSM and detector, passive NPC
    Effects/    Screen glitch, interaction highlight
    Mechanics/  Duplication and grab, clipping, pressure plate, timed platforms, chase, portal, crash logs
    Player/     Character controller and orbital camera
    Systems/    Audio, checkpoints, countdown, killplane, settings, objectives
    UI/         HUD, main menu, intro briefing, DEV LOG, controls bar
  Shaders/      Glitch and effect shaders
  Textures/     Character and Crash Log textures
  UI/           Menu backgrounds, glitch texture, fonts
```

## Technology

- Unity 6 (6000.3 LTS), Universal Render Pipeline 17
- Humanoid characters animated through Animator Controllers (locomotion blend tree, jump and double-jump states, upper-body avatar mask layer)
- uGUI and TextMeshPro for the interface; legacy Input Manager

## Third-party resources

- Characters and animations: [Mixamo](https://www.mixamo.com) (Adobe)
- Fantasy village props: free packages from the Unity Asset Store
- Font: Orbitron (SIL Open Font License, see `Assets/UI/Fonts/OFL.txt`)
