# Listen

From the repository root run `powershell -File .\listen\build.ps1` with Unity closed. Alternatively, build via **Tools > Fener Nöbeti > Build Listen** in Unity. Copy the full `Builds/listen` folder to each of the two computers.

1. Both players open `FenerNobeti.exe`.
2. The host picks Finn or Jake, checks the port, and clicks **Oyna** (Start Host) or **Yeni oyun** if a save exists.
3. The guest enters the host computer's LAN IPv4 address and the same port, then clicks **Katıl**. The guest gets the other character.
4. The host uses the outcome button to continue or retry a level. Closing the host ends the session and returns the guest to the menu.

The host's game process contains the server and a local player. No separate server executable is required for this edition.
