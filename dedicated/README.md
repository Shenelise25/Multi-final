# Dedicated

From the repository root run `powershell -File .\dedicated\build.ps1` with Unity closed. Alternatively, build via **Tools > Fener Nöbeti > Build Dedicated** in Unity. Keep the `Builds/dedicated/server` and `Builds/dedicated/client` folders intact.

1. On the server computer, open PowerShell in the server folder and run:

   ```powershell
   .\FenerNobetiServer.exe -batchmode -nographics -lighthousePort 47741 -logFile server.log
   ```

2. On two computers, open `Builds/dedicated/client/FenerNobeti.exe`.
3. Each player enters the server computer's LAN IPv4 address and UDP port **47741**, then clicks **Katıl**.
4. The first connection gets Finn, the second Jake. The match starts with the first player, so one client is enough for a solo test. The second player can join mid-wave. If a player leaves, the match continues for the other and the slot stays open.
5. Check `server.log` for connection, match start, and rejected-command messages. The server does not have a local player.

The server is compiled as a separate Windows executable with graphics and the local player disabled at startup. The launch arguments start it in headless mode.

The server may run on one of the two recording computers as its own process. Each screen recording must come from a different physical computer.
