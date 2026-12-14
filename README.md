# Fener Nöbeti · Part A — Dedicated server

Run the separate server process and connect two clients to its LAN address.

Install Unity 6000.3.25f1 with Windows Build Support (Mono) and Git. With Unity closed, run `powershell -File .\build.ps1` from this branch’s root to build the dedicated edition. See the [step-by-step launch guide](dedicated/README.md).

Both editions share the scene and match rules. The root build script selects this branch’s edition.

## Gameplay

One or two players defend a lighthouse island across five shores with ten waves each; waves 5 and 10 bring a boss. Both heroes start with bare fists; the first wave is three slow slimes. Guns only drop from monsters (better guns appear in later waves and from bosses). Every gun has a magazine, finite spare ammo and must be reloaded; with no ammo left the fire button punches. Waves grow in size, health and damage, fast bats join from wave 3 and tanky skeletons from wave 5. The shop next to the lighthouse only upgrades guns you own (three levels: more damage, bigger magazine), sells ammo and repairs the tower. The camera is over-the-shoulder: the mouse turns and tilts it, right click zooms in to aim, and an armed hero always faces the crosshair. The host's game is saved at every break and cleared shore (Continue in the main menu); the pause menu can also save. The listen and dedicated editions share the same scene, characters and match rules. The server owns the wave timer, enemies, projectiles, hits, ammo, reloads, health, revives, drops, gold, shop purchases, and victory or defeat.

- Unity **6000.3.25f1**
- FishNet **4.7.5**, pinned in Unity Package Manager
- Transport **Tugboat (UDP)**, port **47741** by default
- Scene **Assets/Scenes/LighthouseDefense.unity**

## Editions

| Folder | Windows build command from repository root | Output |
| --- | --- | --- |
| [dedicated](dedicated/README.md) | `powershell -File .\dedicated\build.ps1` | Separate server and client in `Builds/dedicated` |
| [listen](listen/README.md) | `powershell -File .\listen\build.ps1` | Host and guest use the same executable in `Builds/listen` |

Close Unity before using the scripts. For a custom editor location append `-Unity "D:\Unity\Editor\Unity.exe"`. Each script writes build.log in its folder. The Unity menu below provides the same builds.

Both folders use [the same scene](Assets/Scenes/LighthouseDefense.unity) and [match rules](Assets/Scripts/Lighthouse/LighthouseMatch.cs). [LighthouseBuilds](Assets/Editor/LighthouseBuilds.cs) selects the edition. The dedicated server starts without a local player, the dedicated client only joins, and listen players can host or join. [LighthouseLink](Assets/Scripts/Lighthouse/LighthouseLink.cs) handles connections, input validation and snapshots.

## Build on Windows

1. Install Unity 6000.3.25f1 with Windows Build Support (Mono) in Unity Hub. Install Git so Unity can resolve the FishNet dependency.
2. Clone this repository and open its root folder in Unity Hub. Wait for Package Manager and asset import to finish.
3. Choose **Tools > Fener Nöbeti > Build Listen** or **Tools > Fener Nöbeti > Build Dedicated**. Dedicated generates a separate server and a client.
4. Keep each executable with the rest of its build folder when copying it to another computer.

## Play

- [Listen setup](listen/README.md)
- [Dedicated setup](dedicated/README.md)

On the same LAN use the server computer's IPv4 address from `ipconfig`. If Windows Firewall prompts you, allow the executable on the private network. Everyone must use the same UDP port.

| Action | Controls |
| --- | --- |
| Move (camera-relative) | WASD or arrow keys |
| Dash (short invulnerability) | Shift |
| Jump (dodges the boss slam) | Space |
| Shoot toward the crosshair (punch when unarmed) | Left click (hold) |
| Aim (zoom) | Right click (hold) |
| Reload | R (also automatic on an empty magazine) |
| Melee combo (punch, punch, kick) | F or V |
| Switch gun | 1-5 or mouse wheel; X for fists |
| Taunt | T |
| Shop (next to the lighthouse) | B, then click an item; Esc or B closes it |
| Turn and tilt the camera | Mouse |
| Collect drops | Walk over them |
| Revive | Stand next to the downed player and press E |
| Toggle simulated latency | F8 on a remote client |
| Demo an invalid speed request | F9 on a remote client |
| Pause menu (continue, save, settings, leave) | Escape or P; solo games freeze |
| Controls overlay | F1 |

The player builds use Unity's Development Build option so FishNet's latency simulator is active. F8 adds 150 ms to the remote client's outgoing traffic. The HUD shows measured FishNet RTT separately. The client smooths the displayed movement between snapshots. A remote player's actions still wait for the server. The listen host applies its own controls locally as server authority.

F9 sends a movement vector above the normal allowed magnitude in this game. The server rejects it, holds the affected player's position against that request, and increments the rejection notice on both screens. The only normal commands accepted from a remote player are movement intent, aim direction, fire, dash, jump, melee, reload, taunt, revive, a gun slot and a shop item. A fire request without a unit-length aim direction is dropped. The client never reports a hit, ammo count or price: the server moves every projectile, counts every bullet, rolls the drops, and checks the player's gold and distance to the shop before a purchase. The server maps those commands to the sending connection's slot.

Every snapshot contains the full match state. The match starts as soon as one player is connected, so a single player can test it alone. A second player can join at any time and gets a fresh hero in the free slot. If a player leaves, the other keeps playing and the slot stays open; the match only freezes while nobody is connected. The next snapshot gives the returning player the current wave, player state, enemy positions, projectiles, gold drops, and each player's gold, guns and ammo. The listen host can continue after a completed or failed level. A dedicated server advances after five seconds.

## Recording checklist

Record the listen and dedicated tests separately on **two physical computers**. Each technical video should run **3–5 minutes** and show side-by-side recordings with these steps in order.

1. Connect by LAN address and port.
2. Show the matching game state on both screens, then disconnect and rejoin during a wave to demonstrate the current state.
3. Stand still, press F9 on a remote client, and show the server rejection on both screens.
4. Toggle F8, let the HUD RTT settle, move or attack and show who feels the delay.
5. Explain the architecture's weak point. On listen, show a host-only level continuation and then close the host to demonstrate the guest disconnecting. On dedicated, show that either player can leave without dismantling the server, and explain the cost of running a separate process.

Make a separate one-minute gameplay trailer without technical explanation.

## Automated multiplayer test

After building both editions, run `powershell -File .\Test-Network.ps1` from the repository root. This local test starts both editions on different ports, joins late, checks rejected commands and host shutdown, and saves logs to `Logs/NetworkChecks`. It does not replace the two-computer demonstration.

The player builds accept two test switches: `-lighthouseBot` makes the player move, shoot, dash, jump and punch on its own and log its state once a second; `-lighthouseQuit N` exits after N seconds. A remote bot also sends the invalid speed request (F9) once after six seconds and enables the latency simulator after nine seconds. Bot hosts skip automatic saves. Run each command in a separate terminal. For dedicated, run the client command again with client2.log. Finish one test before starting the other. Run with `-batchmode -nographics -logFile <file>` and read the `Lighthouse test:` lines.

```powershell
Builds\dedicated\server\FenerNobetiServer.exe -batchmode -nographics -lighthouseQuit 40 -logFile server.log
Builds\dedicated\client\FenerNobeti.exe -batchmode -nographics -lighthouseJoin 127.0.0.1 -lighthouseBot -lighthouseQuit 35 -logFile client1.log
Builds\listen\FenerNobeti.exe -batchmode -nographics -lighthouseHost -lighthouseBot -lighthouseQuit 40 -logFile host.log
Builds\listen\FenerNobeti.exe -batchmode -nographics -lighthouseJoin 127.0.0.1 -lighthouseBot -lighthouseQuit 35 -logFile guest.log
```

## Gameplay checks and visual test

`Tools > Fener Nöbeti > Run Checks` (or `Unity.exe -batchmode -projectPath . -executeMethod LighthouseChecks.RunAndExit`) simulates the match without graphics: heroes start unarmed, fists clear wave 1 and a gun drops, the shop only upgrades owned guns, waves get bigger and tougher, an empty gun punches, and a save restores into a break.

For a visual check, run a windowed build with `-lighthouseShots <folder>` (a screenshot every 2 s) and `-lighthouseTour` (opens the pause menu, the key help and the shop for a few seconds each):

```powershell
Builds\listen\FenerNobeti.exe -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -lighthouseHost -lighthouseBot -lighthouseTour -lighthouseShots shots -lighthouseQuit 60
```

## Credits

Monster models: "Animated Monsters" by Quaternius (https://opengameart.org/content/lowpoly-animated-monsters), CC0 1.0. Files are in `Assets/Resources/Monsters` with the original `License.txt`; `Assets/Editor/MonsterImport.cs` imports them with legacy animation.
