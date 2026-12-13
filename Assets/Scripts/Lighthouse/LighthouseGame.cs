using System;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LighthouseDefense
{
    public sealed class LighthouseGame : MonoBehaviour
    {
        private const float NetworkInterval = .05f;
        private const float Timeout = 12f;
        private const string SaveKey = "lighthouse.save";
        private const string VolumeKey = "lighthouse.volume";
        private const string SensitivityKey = "lighthouse.sensitivity";

        [SerializeField] private GameObject finn;
        [SerializeField] private GameObject jake;
        [SerializeField] private RuntimeAnimatorController finnAnimations;
        [SerializeField] private RuntimeAnimatorController jakeAnimations;
        [SerializeField] private Material finnMaterial;
        [SerializeField] private Material jakeMaterial;

        private LighthouseWorld world;
        private LighthouseLink link;
        private LighthouseMatch match;
        private MatchFrame remoteFrame;
        private bool host;
        private bool dedicated;
        private bool clientOnly;
        private bool remoteDedicated;
        private int remoteSlot;
        private int remotePlayers;
        private int remoteRejections;
        private float nextLevelAt;
        private float rejectedUntil;
        private int character;
        private bool dashLatched;
        private bool jumpLatched;
        private bool meleeLatched;
        private bool reloadLatched;
        private bool tauntLatched;
        private int selectLatched;
        private int shopLatched;
        private bool shopOpen;
        private bool showHelp;
        private bool paused;
        private bool settingsOpen;
        private float volume = 1f;
        private float sensitivity = 1f;
        private string lastSaveMark;
        private string saveSummary;
        private bool saveChecked;
        private bool bot;
        private float botStarted = -1f;
        private bool botCheated;
        private bool botLatency;
        private float botQuitAt;
        private float botReportAt;
        private string shotFolder;
        private float nextShotAt = 1.5f;
        private int shotCount;
        private bool tour;
        private bool tourShop;
        private float shakeStrength = 1f;
        private const string ShakeKey = "lighthouse.shake";
        private float shownTower = -1f;
        private float shownHealth = -1f;
        private int bannerWave;
        private float bannerAt = -10f;
        private float guiScale = 1f;
        private Vector2 guiOffset;
        private float networkTimer;
        private float lastPacketTime;
        private string address = "127.0.0.1";
        private string portText = LighthouseLink.DefaultPort.ToString();
        private string status;

        private MatchFrame Frame => host || dedicated ? match?.Frame : remoteFrame;
        private bool InMatch => Frame != null && Frame.phase != MatchPhase.Waiting;
        private int LocalSlot => host ? 0 : remoteSlot;
        private int PlayerCount => host || dedicated ? link?.Players ?? 0 : remotePlayers;

        private void Awake()
        {
            Application.runInBackground = true;
            volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
            sensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
            shakeStrength = PlayerPrefs.GetFloat(ShakeKey, 1f);
            AudioListener.volume = volume;
            string[] args = Environment.GetCommandLineArgs();
            #if LIGHTHOUSE_DEDICATED_SERVER || (UNITY_SERVER && !UNITY_EDITOR)
            dedicated = true;
            #else
            dedicated = Array.IndexOf(args, "-lighthouseDedicated") >= 0;
            #endif
            #if LIGHTHOUSE_DEDICATED_CLIENT
            clientOnly = true;
            #endif
            // -lighthouseBot plays by itself and logs what it sees; -lighthouseQuit N exits after N seconds.
            // Both exist for the automated multiplayer test in README.md.
            bot = Array.IndexOf(args, "-lighthouseBot") >= 0;
            int quitOption = Array.IndexOf(args, "-lighthouseQuit");
            if (quitOption >= 0 && quitOption + 1 < args.Length && float.TryParse(args[quitOption + 1], out float quit))
                botQuitAt = quit;
            // -lighthouseShots DIR saves a screenshot every 2 s; -lighthouseTour opens the pause menu, the key help and
            // the shop for a moment each. Both exist for the automated visual check in README.md.
            int shotOption = Array.IndexOf(args, "-lighthouseShots");
            if (shotOption >= 0 && shotOption + 1 < args.Length)
                shotFolder = args[shotOption + 1];
            tour = Array.IndexOf(args, "-lighthouseTour") >= 0;
            int portOption = Array.IndexOf(args, "-lighthousePort");
            if (portOption >= 0 && portOption + 1 < args.Length)
                portText = args[portOption + 1];
            if (dedicated)
            {
                StartSession(LighthouseRole.Dedicated);
                if (link == null)
                {
                    Debug.LogError(status);
                    Application.Quit(1);
                }
                return;
            }
            world = new LighthouseWorld(transform, finn, jake, finnAnimations, jakeAnimations,
                finnMaterial, jakeMaterial) { ShakeStrength = shakeStrength };
            int joinOption = Array.IndexOf(args, "-lighthouseJoin");
            if (joinOption >= 0 && joinOption + 1 < args.Length)
            {
                address = args[joinOption + 1];
                StartSession(LighthouseRole.Client);
            }
            else if (!clientOnly && Array.IndexOf(args, "-lighthouseHost") >= 0)
            {
                StartSession(LighthouseRole.Listen);
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            if (botQuitAt > 0f && Time.realtimeSinceStartup >= botQuitAt)
            {
                Debug.Log($"Lighthouse test: quitting after {botQuitAt} s.");
                Application.Quit(0);
            }
            LatchPresses();
            if (bot)
                ReportBot();
            if (tour && InMatch)
                RunTour();
            if (shotFolder != null && Time.realtimeSinceStartup >= nextShotAt)
            {
                nextShotAt = Time.realtimeSinceStartup + 2f;
                System.IO.Directory.CreateDirectory(shotFolder);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, $"shot_{shotCount++:00}.png"));
            }
            if (link != null)
                UpdateSession(dt);

            UpdateCamera();
            world?.Render(InMatch ? Frame : null, LocalSlot, dt);
        }

        // Taps (dash, jump, melee, reload, taunt, weapon and shop choices) are remembered until the next input
        // packet so a quick press is not lost between two 50 ms network sends.
        private void LatchPresses()
        {
            if (!InMatch)
            {
                dashLatched = jumpLatched = meleeLatched = reloadLatched = tauntLatched = shopOpen = paused = false;
                selectLatched = shopLatched = 0;
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            HeroState local = Frame.heroes[LocalSlot];
            if (shopOpen && !LighthouseMatch.NearShop(local.position))
                shopOpen = false;
            if (paused)
                return;
            if (keyboard != null)
            {
                dashLatched |= keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame;
                jumpLatched |= keyboard.spaceKey.wasPressedThisFrame;
                meleeLatched |= keyboard.fKey.wasPressedThisFrame || keyboard.vKey.wasPressedThisFrame;
                reloadLatched |= keyboard.rKey.wasPressedThisFrame;
                tauntLatched |= keyboard.tKey.wasPressedThisFrame;
                for (int weapon = 0; weapon < LighthouseMatch.WeaponCount; weapon++)
                    if (keyboard[Key.Digit1 + weapon].wasPressedThisFrame)
                        selectLatched = weapon + 1;
                if (keyboard.xKey.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame)
                    selectLatched = -1;
                if (keyboard.f1Key.wasPressedThisFrame)
                    showHelp = !showHelp;
                if (keyboard.bKey.wasPressedThisFrame && LighthouseMatch.NearShop(local.position))
                    shopOpen = !shopOpen;
            }
            float wheel = mouse?.scroll.ReadValue().y ?? 0f;
            if (Mathf.Abs(wheel) > .1f && !shopOpen)
                selectLatched = Select(NextOwned(local, wheel < 0f ? 1 : -1));
            if (pad != null)
            {
                dashLatched |= pad.buttonEast.wasPressedThisFrame;
                jumpLatched |= pad.buttonSouth.wasPressedThisFrame;
                meleeLatched |= pad.rightShoulder.wasPressedThisFrame;
                reloadLatched |= pad.buttonNorth.wasPressedThisFrame;
                if (pad.leftShoulder.wasPressedThisFrame)
                    selectLatched = Select(NextOwned(local, 1));
            }
        }

        // Cycles fists (-1) and every owned gun.
        // Test tour: pause menu at 24-27 s, key help at 27-30 s, the shop window at 30-33 s.
        private void RunTour()
        {
            float t = Time.realtimeSinceStartup;
            paused = t >= 24f && t < 27f;
            showHelp = t >= 27f && t < 30f;
            tourShop = t >= 30f && t < 33f;
        }

        private static int NextOwned(HeroState hero, int step)
        {
            int count = LighthouseMatch.WeaponCount + 1;
            int slot = hero.weapon + 1;
            for (int i = 0; i < count; i++)
            {
                slot = (slot + step + count) % count;
                if (slot == 0 || hero.levels[slot - 1] > 0)
                    return slot - 1;
            }
            return hero.weapon;
        }

        private static int Select(int weapon) => weapon < 0 ? -1 : weapon + 1;

        // Test bot: logs connection, replication, RTT and the authority check once a second.
        private void ReportBot()
        {
            if (link == null || !InMatch || Time.unscaledTime < botReportAt)
                return;
            botReportAt = Time.unscaledTime + 1f;
            if (botStarted < 0f)
                botStarted = Time.unscaledTime;
            HeroState local = Frame.heroes[LocalSlot];
            Debug.Log($"Lighthouse test: slot {LocalSlot + 1}, players {PlayerCount}, phase {Frame.phase}, wave {Frame.wave}, " +
                $"tower {Frame.lighthouse}, monsters {Frame.monsters.Count}, shots {local.shots}, coins {local.coins}, " +
                $"pos {local.position}, rtt {link.RoundTripTime} ms, rejections {remoteRejections}");
        }

        // Mouse turns the third-person camera while a wave or break is running; menus get the cursor back.
        private void UpdateCamera()
        {
            if (world == null)
                return;
            bool steering = InMatch && Application.isFocused && !shopOpen && !paused &&
                (Frame.phase == MatchPhase.Break || Frame.phase == MatchPhase.Wave);
            Cursor.lockState = steering ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !steering;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            world.Aiming = steering && (mouse?.rightButton.isPressed == true || pad?.leftTrigger.isPressed == true);
            if (bot && InMatch)
                world.FaceYaw(Frame.heroes[LocalSlot].facing, Time.unscaledDeltaTime);
            if (!steering)
                return;
            float turn = sensitivity * (world.Aiming ? .5f : 1f);
            Vector2 look = (mouse?.delta.ReadValue() ?? Vector2.zero) * .12f;
            if (pad != null)
                look += pad.rightStick.ReadValue() * 180f * Time.unscaledDeltaTime;
            world.Orbit(look.x * turn);
            world.Tilt(-look.y * turn);
        }

        private void UpdateSession(float dt)
        {
            Keyboard keyboard = Keyboard.current;
            if (shopOpen && keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                shopOpen = false;
                return;
            }
            bool pausePressed = keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.pKey.wasPressedThisFrame == true ||
                Gamepad.current?.startButton.wasPressedThisFrame == true;
            if (!dedicated && pausePressed)
            {
                if (!InMatch)
                {
                    ReturnToMenu(null);
                    return;
                }
                paused = !paused;
                settingsOpen = false;
            }

            if (link.Error != null)
            {
                if (dedicated)
                {
                    Debug.LogError(link.Error);
                    Application.Quit(1);
                }
                ReturnToMenu(link.Error);
                return;
            }

            if (!host && !dedicated && Time.unscaledTime - lastPacketTime > Timeout)
            {
                ReturnToMenu("Bağlantı zaman aşımına uğradı. IP adresini ve portu kontrol et.");
                return;
            }

            if (!host && !dedicated && remoteFrame != null)
            {
                if (bot && !botLatency && botStarted >= 0f && Time.unscaledTime - botStarted > 9f)
                {
                    botLatency = true;
                    if (!link.LatencyEnabled)
                        link.ToggleLatency();
                    Debug.Log("Lighthouse test: enabled 150 ms latency (F8).");
                }
                if (keyboard?.f8Key.wasPressedThisFrame == true)
                    link.ToggleLatency();
                bool botCheat = bot && !botCheated && botStarted >= 0f && Time.unscaledTime - botStarted > 6f;
                botCheated |= botCheat;
                if (botCheat)
                    Debug.Log("Lighthouse test: sending an invalid speed request (F9).");
                if (keyboard?.f9Key.wasPressedThisFrame == true || botCheat)
                    link.SendInput(new HeroInput { move = new Vector2(8f, 0f) });
            }

            if (host || dedicated)
            {
                link.RemoveInactivePeers();
                AdvanceMatch(dt);
            }

            networkTimer -= dt;
            if (networkTimer > 0f)
                return;
            networkTimer = NetworkInterval;
            if (host || dedicated)
                link.SendFrame(Frame);
            else
                link.SendInput(InMatch ? ReadInput() : default);
        }

        private void AdvanceMatch(float dt)
        {
            if (link.Rejections > remoteRejections)
            {
                remoteRejections = link.Rejections;
                rejectedUntil = Time.unscaledTime + 5f;
            }

            // The match runs with one or two players; it only freezes while nobody is connected.
            if (PlayerCount == 0)
            {
                nextLevelAt = 0f;
                return;
            }
            for (int slot = 0; slot < 2; slot++)
                match.SetPresent(slot, link.HasPlayer(slot));
            if (Frame.phase == MatchPhase.Waiting)
            {
                match.BeginLevel();
                Debug.Log($"Lighthouse match started with {PlayerCount} player(s).");
            }

            // Pause freezes the world only when nobody else is playing.
            if (!(paused && host && PlayerCount < 2))
                match.Tick(dt, host ? ReadInput() : link.ReadInput(0), link.ReadInput(1));
            AutoSave();
            if (!dedicated || (Frame.phase != MatchPhase.Cleared && Frame.phase != MatchPhase.Failed &&
                               Frame.phase != MatchPhase.Won))
            {
                nextLevelAt = 0f;
                return;
            }
            if (nextLevelAt == 0f)
                nextLevelAt = Time.unscaledTime + 5f;
            else if (Time.unscaledTime >= nextLevelAt)
            {
                nextLevelAt = 0f;
                match.Continue();
            }
        }

        // The host saves at every break and every cleared shore; a finished game deletes the save.
        private void AutoSave()
        {
            if (bot || !host || match == null)
                return;
            if (Frame.phase == MatchPhase.Won)
            {
                PlayerPrefs.DeleteKey(SaveKey);
                saveChecked = false;
                return;
            }
            if (Frame.phase != MatchPhase.Break && Frame.phase != MatchPhase.Cleared)
                return;
            string mark = $"{Frame.level}/{Frame.wave}/{Frame.phase}";
            if (mark != lastSaveMark)
                SaveGame();
            lastSaveMark = mark;
        }

        private void SaveGame()
        {
            if (!host || match == null)
                return;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Frame));
            PlayerPrefs.Save();
            saveChecked = false;
        }

        // Lobby text for the save slot, or null when there is none.
        private string SaveSummary()
        {
            if (saveChecked)
                return saveSummary;
            saveChecked = true;
            saveSummary = null;
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (json.Length == 0)
                return null;
            try
            {
                MatchFrame saved = JsonUtility.FromJson<MatchFrame>(json);
                if (saved?.heroes == null || saved.heroes.Length != 2 || saved.level < 0 ||
                    saved.level >= LighthouseMatch.LevelNames.Length)
                    return null;
                HeroState hero = saved.heroes[0];
                saveSummary = $"{LighthouseMatch.LevelNames[saved.level]}  •  Dalga {Mathf.Max(1, saved.wave)}  •  " +
                    $"{(hero.character == 0 ? "Finn" : "Jake")}  •  {hero.coins} altın";
            }
            catch (ArgumentException)
            {
                saveSummary = null;
            }
            return saveSummary;
        }

        private void Receive(LighthouseSnapshot snapshot)
        {
            MatchFrame frame = JsonUtility.FromJson<MatchFrame>(snapshot.frame);
            if (frame == null || frame.heroes == null || frame.heroes.Length != 2 ||
                frame.level < 0 || frame.level >= LighthouseMatch.LevelNames.Length ||
                frame.monsters == null || frame.drops == null || snapshot.slot < 0 || snapshot.slot > 1 ||
                Array.Exists(frame.heroes, hero => hero == null || hero.character < 0 || hero.character > 1 ||
                    hero.weapon < -1 || hero.weapon >= LighthouseMatch.WeaponCount ||
                    hero.levels == null || hero.levels.Length != LighthouseMatch.WeaponCount ||
                    hero.magazine == null || hero.magazine.Length != LighthouseMatch.WeaponCount ||
                    hero.reserve == null || hero.reserve.Length != LighthouseMatch.WeaponCount) ||
                frame.projectiles != null && frame.projectiles.Exists(shot => shot.weapon < 0 || shot.weapon >= LighthouseMatch.WeaponCount) ||
                frame.projectiles == null || frame.projectiles.Exists(shot => shot.owner < 0 || shot.owner > 1))
                return;
            if (remoteFrame == null || frame.phase != remoteFrame.phase || frame.wave != remoteFrame.wave)
                Debug.Log($"Lighthouse replica: level {frame.level + 1}, wave {frame.wave}, {frame.phase} (slot {snapshot.slot + 1}).");
            remoteFrame = frame;
            remoteSlot = snapshot.slot;
            remotePlayers = snapshot.players;
            remoteDedicated = snapshot.dedicated;
            if (snapshot.rejections > remoteRejections)
                rejectedUntil = Time.unscaledTime + 5f;
            remoteRejections = snapshot.rejections;
            lastPacketTime = Time.unscaledTime;
        }

        private HeroInput ReadInput()
        {
            var result = new HeroInput();
            if (bot)
                return BotInput();
            if (!Application.isFocused || paused)
                return result;

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            if (keyboard != null)
            {
                result.move.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) -
                    (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
                result.move.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) -
                    (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                result.revive = keyboard.eKey.isPressed;
            }
            result.fire = !shopOpen && mouse?.leftButton.isPressed == true;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                if (stick.sqrMagnitude > .04f)
                    result.move = stick;
                result.fire |= pad.rightTrigger.isPressed;
                result.revive |= pad.buttonWest.isPressed;
            }
            result.dash = dashLatched;
            result.jump = jumpLatched;
            result.melee = meleeLatched;
            result.reload = reloadLatched;
            result.taunt = tauntLatched;
            result.select = selectLatched;
            result.shop = shopLatched;
            dashLatched = jumpLatched = meleeLatched = reloadLatched = tauntLatched = false;
            selectLatched = shopLatched = 0;
            return ToWorld(result);
        }

        // Input is camera-relative; the server receives a world-space direction of the same length and an aim
        // direction toward the crosshair.
        private HeroInput ToWorld(HeroInput result)
        {
            result.move = Vector2.ClampMagnitude(result.move, 1f);
            float yaw = (world?.Yaw ?? 0f) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
            result.move = new Vector2(result.move.x * cos + result.move.y * sin,
                -result.move.x * sin + result.move.y * cos);
            if (world != null && InMatch)
                result.aim = world.Aim(Frame.heroes[LocalSlot].position);
            return result;
        }

        // The test bot circles the lighthouse, fires at the nearest monster and dashes, jumps and reloads now and then.
        private HeroInput BotInput()
        {
            var result = new HeroInput();
            if (!InMatch)
                return result;
            float t = Time.unscaledTime;
            HeroState local = Frame.heroes[LocalSlot];
            Vector2 tangent = new Vector2(-local.position.y, local.position.x).normalized;
            Vector2 inward = (new Vector2(0f, -8f) - local.position) * .1f;
            result.move = Vector2.ClampMagnitude(tangent * .7f + inward, 1f);
            MonsterState target = null;
            foreach (MonsterState monster in Frame.monsters)
                if (target == null || (monster.position - local.position).sqrMagnitude < (target.position - local.position).sqrMagnitude)
                    target = monster;
            DropState gun = Frame.drops.Find(drop => drop.kind == DropKind.Weapon);
            if (gun != null)
                result.move = Vector2.ClampMagnitude(gun.position - local.position, 1f);
            else if (target != null && !LighthouseMatch.HasAmmo(local) && (target.position - local.position).sqrMagnitude > 2.5f)
                result.move = Vector2.ClampMagnitude(target.position - local.position, 1f);
            result.aim = target != null ? (target.position - local.position).normalized : local.facing;
            result.fire = target != null || Mathf.Repeat(t, 3f) < .5f;
            result.dash = Mathf.Repeat(t, 4f) < Time.unscaledDeltaTime;
            result.jump = Mathf.Repeat(t + 2f, 5f) < Time.unscaledDeltaTime;
            result.melee = Mathf.Repeat(t + 1f, 7f) < Time.unscaledDeltaTime;
            return result;
        }

        private void StartSession(LighthouseRole role, bool load = false)
        {
            if (!ushort.TryParse(portText, out ushort port) || port < 1024)
            {
                status = "1024 ile 65535 arasında bir port gir.";
                return;
            }

            if (role == LighthouseRole.Client && string.IsNullOrWhiteSpace(address))
            {
                status = "Sunucunun yerel IP adresini gir.";
                return;
            }

            ReturnToMenu(null);
            shownTower = shownHealth = -1f;
            bannerWave = 0;
            host = role == LighthouseRole.Listen;
            lastPacketTime = Time.unscaledTime;
            try
            {
                if (role != LighthouseRole.Client)
                    match = new LighthouseMatch(character, Environment.TickCount);
                if (load && match != null)
                    match.Restore(PlayerPrefs.GetString(SaveKey, ""));
                lastSaveMark = load && match != null ? $"{Frame.level}/{Frame.wave}/{Frame.phase}" : null;
                link = new LighthouseLink { SnapshotReceived = Receive };
                link.Open(role, address.Trim(), port);
                if (link.Error == null && dedicated)
                    Debug.Log($"Lighthouse dedicated server listening on UDP {port}.");
            }
            catch (Exception error) when (error is SocketException || error is ArgumentException)
            {
                ReturnToMenu(error.Message);
            }
        }

        private void ReturnToMenu(string message)
        {
            if (!string.IsNullOrEmpty(message))
                Debug.Log("Lighthouse session ended: " + message);
            link?.Dispose();
            link = null;
            match = null;
            remoteFrame = null;
            remotePlayers = 0;
            remoteRejections = 0;
            rejectedUntil = 0f;
            nextLevelAt = 0f;
            networkTimer = 0f;
            paused = settingsOpen = false;
            saveChecked = false;
            status = message;
        }

        private void OnDestroy()
        {
            link?.Dispose();
            world?.Dispose();
        }

        // ---------------------------------------------------------------------------------------------------
        // Look: chunky cartoon cards with thick navy outlines, candy colours and a bold rounded system font.
        // The HUD keeps only what matters during a fight; everything else is a context hint or behind F1.
        private static readonly Color Navy = new Color32(30, 35, 64, 255);
        private static readonly Color Paper = new Color32(255, 246, 220, 255);
        private static readonly Color FinnBlue = new Color32(79, 179, 255, 255);
        private static readonly Color JakeOrange = new Color32(255, 178, 56, 255);
        private static readonly Color Candy = new Color32(255, 111, 174, 255);
        private static readonly Color Mint = new Color32(95, 224, 176, 255);
        private static readonly Color Sun = new Color32(255, 214, 74, 255);
        private static readonly Color Tomato = new Color32(255, 90, 90, 255);
        private static readonly Color Grape = new Color32(155, 107, 255, 255);
        private static readonly Color Muted = new Color32(205, 196, 176, 255);

        private Font boldFont;
        private Font bodyFont;
        private bool fontsLoaded;
        private GUIStyle textStyle;
        private GUIStyle fieldStyle;
        private GUIStyle sliderStyle;
        private GUIStyle thumbStyle;

        private void OnGUI()
        {
            if (dedicated)
                return;
            InitializeStyles();
            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Vector2 offset = new Vector2((Screen.width - 1280 * scale) / 2f,
                (Screen.height - 720 * scale) / 2f);
            guiScale = scale;
            guiOffset = offset;
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (InMatch)
                DrawMatch(Frame);
            else
                DrawLobby();
            GUI.matrix = oldMatrix;
        }

        private void InitializeStyles()
        {
            // A font reimported while playing is destroyed under us; build the styles again when that happens.
            if (textStyle != null && !(fontsLoaded && boldFont == null))
                return;
            textStyle = null;
            // OS fonts do not load in Unity 6 IMGUI, so fonts come from Resources/Fonts when present; otherwise the
            // built-in font is used in bold.
            boldFont = Resources.Load<Font>("Fonts/UIBold");
            bodyFont = Resources.Load<Font>("Fonts/UIBody");
            if (bodyFont == null)
                bodyFont = boldFont;
            fontsLoaded = boldFont != null;
            textStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = false,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            fieldStyle = new GUIStyle
            {
                font = bodyFont,
                fontSize = 19,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(14, 14, 0, 0)
            };
            foreach (GUIStyleState state in new[] { fieldStyle.normal, fieldStyle.hover, fieldStyle.focused, fieldStyle.active,
                         fieldStyle.onNormal, fieldStyle.onHover, fieldStyle.onFocused, fieldStyle.onActive })
            {
                state.background = null;
                state.textColor = Navy;
            }
            GUI.skin.settings.cursorColor = Navy;
            sliderStyle = new GUIStyle();
            thumbStyle = new GUIStyle { fixedWidth = 26, fixedHeight = 26 };
        }

        // ---- drawing helpers -------------------------------------------------------------------------------

        private Vector2 TextSize(string text, int size, bool bold)
        {
            SetFont(bold, size);
            return textStyle.CalcSize(new GUIContent(text));
        }

        private void SetFont(bool bold, int size)
        {
            textStyle.font = bold ? boldFont : bodyFont;
            textStyle.fontStyle = bold && boldFont == null ? FontStyle.Bold : FontStyle.Normal;
            textStyle.fontSize = size;
        }

        private void Text(Rect box, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            SetFont(bold, size);
            textStyle.alignment = anchor;
            textStyle.normal.textColor = color;
            GUI.Label(box, text, textStyle);
        }

        // Bold text with a navy outline, readable over the bright island and sea.
        private void Outlined(Rect box, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter,
            float thickness = 2.5f)
        {
            Color edge = new Color(Navy.r, Navy.g, Navy.b, color.a);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Text(new Rect(box.x + Mathf.Cos(angle) * thickness, box.y + Mathf.Sin(angle) * thickness, box.width, box.height),
                    text, size, edge, anchor, true);
            }
            Text(box, text, size, color, anchor, true);
        }

        private static void Round(Rect box, Color color, float radius, float border = 0f)
        {
            if (box.width <= .5f || box.height <= .5f)
                return;
            radius = Mathf.Min(radius, box.width / 2f, box.height / 2f);
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, border, radius);
        }

        private static void Card(Rect box, Color fill, float radius = 24f)
        {
            Round(new Rect(box.x, box.y + 7f, box.width, box.height), new Color(0f, 0f, 0f, .28f), radius);
            Round(box, fill, radius);
            Round(box, Navy, radius, 4f);
        }

        private static void Pill(Rect box, Color fill)
        {
            Round(new Rect(box.x, box.y + 4f, box.width, box.height), new Color(0f, 0f, 0f, .25f), box.height / 2f);
            Round(box, fill, box.height / 2f);
            Round(box, Navy, box.height / 2f, 3f);
        }

        // A chunky button with a darker base that it presses into.
        private bool Button(Rect box, string text, Color fill, bool enabled = true, int size = 21)
        {
            bool hover = enabled && box.Contains(Event.current.mousePosition);
            bool pressed = hover && Mouse.current?.leftButton.isPressed == true;
            Color face = !enabled ? Muted : hover ? Color.Lerp(fill, Color.white, .2f) : fill;
            Rect bottom = new Rect(box.x, box.y + 5f, box.width, box.height);
            Rect top = new Rect(box.x, box.y + (pressed ? 4f : hover ? -2f : 0f), box.width, box.height);
            Round(bottom, Color.Lerp(face, Navy, .55f), 18f);
            Round(bottom, Navy, 18f, 3f);
            Round(top, face, 18f);
            Round(new Rect(top.x + 10f, top.y + 5f, top.width - 20f, top.height * .28f), new Color(1f, 1f, 1f, .25f), 8f);
            Round(top, Navy, 18f, 3f);
            Text(top, text, size, enabled ? Navy : new Color(Navy.r, Navy.g, Navy.b, .45f), TextAnchor.MiddleCenter, true);
            return enabled && GUI.Button(box, GUIContent.none, GUIStyle.none);
        }

        // Bar with a pale "trail" that drains after the real value, so every hit reads at a glance.
        private static void Bar(Rect box, float value, float trail, float maximum, Color color)
        {
            Round(box, Navy, box.height / 2f);
            Rect inner = new Rect(box.x + 3f, box.y + 3f, box.width - 6f, box.height - 6f);
            float radius = inner.height / 2f;
            Round(inner, new Color32(64, 70, 108, 255), radius);
            float shown = Mathf.Clamp01(value / maximum), trailing = Mathf.Clamp01(trail / maximum);
            if (trailing > shown)
                Round(new Rect(inner.x, inner.y, Mathf.Max(inner.height, inner.width * trailing), inner.height), Paper, radius);
            if (shown <= 0f)
                return;
            float width = Mathf.Max(inner.height, inner.width * shown);
            Round(new Rect(inner.x, inner.y, width, inner.height), color, radius);
            Round(new Rect(inner.x + 4f, inner.y + 2f, width - 8f, inner.height * .32f), new Color(1f, 1f, 1f, .35f), 3f);
        }

        private float Slider(Rect box, float value, float minimum, float maximum, Color color)
        {
            Bar(new Rect(box.x, box.center.y - 10f, box.width, 20f), value - minimum, value - minimum, maximum - minimum, color);
            float result = GUI.HorizontalSlider(box, value, minimum, maximum, sliderStyle, thumbStyle);
            float x = box.x + (box.width - 26f) * Mathf.InverseLerp(minimum, maximum, result);
            Rect knob = new Rect(x, box.center.y - 13f, 26f, 26f);
            Round(knob, Paper, 13f);
            Round(knob, Navy, 13f, 3f);
            return result;
        }

        private string Field(Rect box, string value, int length)
        {
            Round(box, Color.white, 14f);
            Round(box, Navy, 14f, 3f);
            return GUI.TextField(box, value, length, fieldStyle);
        }

        private static Color HeroColor(int character) => character == 0 ? FinnBlue : JakeOrange;
        private static string HeroName(int character) => character == 0 ? "Finn" : "Jake";

        // ---- lobby -----------------------------------------------------------------------------------------

        private void DrawLobby()
        {
            Outlined(new Rect(62, 28, 700, 90), "Fener Nöbeti", 66, Sun, TextAnchor.MiddleLeft, 4f);
            Outlined(new Rect(66, 100, 700, 34), "Finn ve Jake feneri deniz canavarlarından koruyor!", 20, Paper,
                TextAnchor.MiddleLeft, 2f);

            const float x = 86f, width = 392f;
            if (link != null)
            {
                Card(new Rect(60, 150, 444, 220), Paper);
                Text(new Rect(x, 172, width, 40), PlayerCount == 1 ? "Arkadaşın bekleniyor..." :
                    host ? "Oyun kuruluyor..." : "Bağlanılıyor...", 26, Navy, TextAnchor.MiddleLeft, true);
                Text(new Rect(x, 214, width, 52), host ? $"Arkadaşın senin IP adresini ve {portText} portunu girsin." : address,
                    17, Navy);
                if (Button(new Rect(x, 290, width, 50), "Vazgeç", Tomato))
                    ReturnToMenu(null);
                return;
            }
            if (settingsOpen)
            {
                Card(new Rect(60, 150, 444, 390), Paper);
                DrawSettings(new Rect(x, 172, width, 290));
                return;
            }

            string saved = clientOnly ? null : SaveSummary();
            float height = clientOnly ? 330f : 420f + (saved != null ? 86f : 0f);
            if (!string.IsNullOrEmpty(status))
                height += 34f;
            Card(new Rect(60, 150, 444, height), Paper);

            float y = 174f;
            if (clientOnly)
            {
                Text(new Rect(x, y, width, 34), "Sunucuya katıl", 26, Navy, TextAnchor.MiddleLeft, true);
                y += 44f;
            }
            else
            {
                if (saved != null)
                {
                    if (Button(new Rect(x, y, width, 52), "Devam et", Mint, true, 23))
                        StartSession(LighthouseRole.Listen, true);
                    Text(new Rect(x, y + 56, width, 24), saved, 15, Navy, TextAnchor.MiddleCenter);
                    y += 86f;
                }
                Text(new Rect(x, y, width, 24), "Karakterini seç", 17, Navy, TextAnchor.MiddleLeft, true);
                ChooseCharacter(new Rect(x, y + 28, 190, 78), 0);
                ChooseCharacter(new Rect(x + 202, y + 28, 190, 78), 1);
                y += 122f;
                if (Button(new Rect(x, y, width, 52), saved != null ? "Yeni oyun" : "Oyna", Candy, true, 23))
                    StartSession(LighthouseRole.Listen);
                y += 70f;
            }

            Text(new Rect(x, y, width, 24), "Arkadaşına katıl", 17, Navy, TextAnchor.MiddleLeft, true);
            address = Field(new Rect(x, y + 28, 280, 44), address, 128);
            portText = Field(new Rect(x + 290, y + 28, 102, 44), portText, 5);
            if (Button(new Rect(x, y + 82, width, 46), "Katıl", FinnBlue))
                StartSession(LighthouseRole.Client);
            y += 146f;
            if (Button(new Rect(x, y, 190, 44), "Ayarlar", Paper, true, 19))
                settingsOpen = true;
            if (Button(new Rect(x + 202, y, 190, 44), "Çıkış", Tomato, true, 19))
                Application.Quit();
            if (!string.IsNullOrEmpty(status))
                Text(new Rect(x, y + 54, width, 28), status, 15, Navy, TextAnchor.MiddleCenter);
        }

        private void ChooseCharacter(Rect box, int index)
        {
            bool selected = character == index;
            bool hover = box.Contains(Event.current.mousePosition);
            Color color = HeroColor(index);
            Round(new Rect(box.x, box.y + 5f, box.width, box.height), new Color(0f, 0f, 0f, .22f), 20f);
            Round(box, selected ? color : Color.Lerp(color, Paper, hover ? .45f : .65f), 20f);
            Round(box, Navy, 20f, selected ? 5f : 3f);
            Text(new Rect(box.x, box.y + 8, box.width, 40), HeroName(index), 28, Navy, TextAnchor.MiddleCenter, true);
            Text(new Rect(box.x, box.y + 46, box.width, 22), selected ? "seçildi" : index == 0 ? "Kahraman" : "Sihirli köpek",
                14, Navy, TextAnchor.MiddleCenter);
            if (GUI.Button(box, GUIContent.none, GUIStyle.none))
                character = index;
        }

        // Volume and mouse sensitivity, kept between sessions.
        private void DrawSettings(Rect box)
        {
            Text(new Rect(box.x, box.y, box.width, 40), "Ayarlar", 30, Navy, TextAnchor.MiddleLeft, true);
            Text(new Rect(box.x, box.y + 50, box.width, 24), $"Ses  {Mathf.RoundToInt(volume * 100)}%", 17, Navy, TextAnchor.MiddleLeft, true);
            float newVolume = Slider(new Rect(box.x, box.y + 76, box.width, 30), volume, 0f, 1f, Mint);
            Text(new Rect(box.x, box.y + 116, box.width, 24), $"Fare hassasiyeti  {sensitivity:0.0}", 17, Navy, TextAnchor.MiddleLeft, true);
            float newSensitivity = Slider(new Rect(box.x, box.y + 142, box.width, 30), sensitivity, .2f, 3f, FinnBlue);
            Text(new Rect(box.x, box.y + 182, box.width, 24), $"Ekran sarsıntısı  {Mathf.RoundToInt(shakeStrength * 100)}%", 17, Navy,
                TextAnchor.MiddleLeft, true);
            float newShake = Slider(new Rect(box.x, box.y + 208, box.width, 30), shakeStrength, 0f, 1f, Candy);
            if (!Mathf.Approximately(newVolume, volume) || !Mathf.Approximately(newSensitivity, sensitivity) ||
                !Mathf.Approximately(newShake, shakeStrength))
            {
                volume = newVolume;
                sensitivity = newSensitivity;
                shakeStrength = newShake;
                if (world != null)
                    world.ShakeStrength = shakeStrength;
                PlayerPrefs.SetFloat(ShakeKey, shakeStrength);
                AudioListener.volume = volume;
                PlayerPrefs.SetFloat(VolumeKey, volume);
                PlayerPrefs.SetFloat(SensitivityKey, sensitivity);
            }
            if (Button(new Rect(box.x, box.y + 252, box.width, 44), Screen.fullScreen ? "Tam ekran: Açık" : "Tam ekran: Kapalı",
                    Sun, true, 19))
                Screen.fullScreen = !Screen.fullScreen;
            if (Button(new Rect(box.x, box.y + 306, box.width, 44), "Geri", Paper, true, 19))
            {
                settingsOpen = false;
                PlayerPrefs.Save();
            }
        }

        // ---- match HUD -------------------------------------------------------------------------------------

        private void DrawMatch(MatchFrame frame)
        {
            HeroState local = frame.heroes[LocalSlot];
            HeroState partner = frame.heroes[1 - LocalSlot];

            if (world != null && world.HurtFlash > 0f)
                Round(new Rect(-200, -200, 1680, 1120), new Color(1f, .15f, .2f, world.HurtFlash * .16f), 0f);
            DrawPopups();
            if (partner.present)
                DrawOverhead(partner, 1 - LocalSlot);

            DrawHero(local);
            DrawTower(frame);
            DrawWaveBanner(frame, LighthouseMatch.IsBossWave(frame.phase == MatchPhase.Break ? frame.wave + 1 : frame.wave));
            DrawCrosshair(local);
            DrawWeapon(local);
            DrawHint(local, partner);
            DrawNetwork();
            Outlined(new Rect(24, 684, 400, 24), "Esc  Menü     F1  Tuşlar", 14, Paper, TextAnchor.MiddleLeft, 1.5f);

            if (paused)
            {
                DrawPause();
                return;
            }
            if (showHelp)
                DrawHelp();
            if (shopOpen || tourShop)
                DrawShop(local);
            if (frame.phase == MatchPhase.Cleared)
                DrawOutcome("Fener güvende!", "Sonraki kıyı", "Host sonraki kıyıyı açacak.");
            else if (frame.phase == MatchPhase.Failed)
                DrawOutcome(frame.lighthouse == 0 ? "Fener söndü..." : "Kahramanlar yere düştü...",
                    "Tekrar dene", "Host bölümü yeniden başlatabilir.");
            else if (frame.phase == MatchPhase.Won)
                DrawOutcome("Beş kıyı da güvende!", "Baştan oyna", "Elli dalga tamamlandı.");
        }

        // Top left: portrait, health, gold and the dash charge. No panel, just outlined pieces over the world.
        private void DrawHero(HeroState local)
        {
            float dt = Time.unscaledDeltaTime;
            shownHealth = shownHealth < 0f ? local.health : Mathf.MoveTowards(shownHealth, local.health, 80f * dt);
            Color color = HeroColor(local.character);
            Rect face = new Rect(24, 20, 74, 74);
            Round(new Rect(face.x, face.y + 5f, face.width, face.height), new Color(0f, 0f, 0f, .28f), 37f);
            Round(face, color, 37f);
            Round(face, Navy, 37f, 4f);
            Outlined(face, HeroName(local.character).Substring(0, 1), 40, Paper, TextAnchor.MiddleCenter, 2.5f);

            bool low = local.health > 0 && local.health <= 30;
            Color health = low ? Color.Lerp(Tomato, Paper, .5f + .5f * Mathf.Sin(Time.time * 10f)) : Mint;
            Bar(new Rect(106, 28, 250, 28), local.health, shownHealth, 100, health);
            Outlined(new Rect(106, 28, 250, 28), local.health.ToString(), 16, Paper, TextAnchor.MiddleCenter, 1.5f);

            Rect coin = new Rect(108, 64, 22, 22);
            Round(coin, Sun, 11f);
            Round(coin, Navy, 11f, 3f);
            Outlined(new Rect(136, 62, 100, 26), local.coins.ToString(), 20, Paper, TextAnchor.MiddleLeft, 2f);

            float ready = 1f - Mathf.Clamp01(local.dashCooldown / LighthouseMatch.DashCooldown);
            Outlined(new Rect(226, 64, 50, 22), "Atıl", 13, Paper, TextAnchor.MiddleRight, 1.5f);
            Bar(new Rect(282, 66, 74, 16), ready, ready, 1f, ready >= 1f ? Sun : Muted);
        }

        // Top centre: wave pill, lighthouse health, then the break timer or the monsters left.
        private void DrawTower(MatchFrame frame)
        {
            float dt = Time.unscaledDeltaTime;
            bool breakTime = frame.phase == MatchPhase.Break;
            bool bossWave = LighthouseMatch.IsBossWave(breakTime ? frame.wave + 1 : frame.wave);
            int wave = Mathf.Clamp(breakTime ? frame.wave + 1 : frame.wave, 1, LighthouseMatch.WavesPerLevel);

            Rect pill = new Rect(565, 14, 150, 34);
            Pill(pill, bossWave ? Tomato : Sun);
            Text(pill, bossWave ? $"BOSS  {wave}/10" : $"Dalga {wave}/10", 18, Navy, TextAnchor.MiddleCenter, true);

            shownTower = shownTower < 0f ? frame.lighthouse : Mathf.MoveTowards(shownTower, frame.lighthouse, 60f * dt);
            bool danger = frame.lighthouse < LighthouseMatch.LighthouseHealth * .3f;
            Color tower = danger ? Color.Lerp(Candy, Tomato, .5f + .5f * Mathf.Sin(Time.time * 10f)) : Candy;
            Rect bar = new Rect(490, 56, 300, 22);
            Bar(bar, frame.lighthouse, shownTower, LighthouseMatch.LighthouseHealth, tower);
            Outlined(bar, "Fener", 14, Paper, TextAnchor.MiddleCenter, 1.5f);

            string info = breakTime ? (bossWave ? $"Boss geliyor  {Mathf.CeilToInt(frame.timer)}" : $"Mola  {Mathf.CeilToInt(frame.timer)}")
                : $"{frame.monsters.Count + frame.incoming} canavar";
            Outlined(new Rect(390, 82, 500, 26), info, 17, breakTime ? Paper : Sun, TextAnchor.MiddleCenter, 2f);

            MonsterState boss = frame.monsters.Find(monster => monster.kind == LighthouseMatch.BossKind);
            if (boss == null)
                return;
            Outlined(new Rect(390, 112, 500, 26), "DENİZ DEVİ", 20, Grape, TextAnchor.MiddleCenter, 2.5f);
            Bar(new Rect(415, 140, 450, 24), boss.health, boss.health, boss.maxHealth, Grape);
        }

        // Bottom right: the gun in hand and its ammo, with the owned slots above it.
        private void DrawWeapon(HeroState local)
        {
            Rect card = new Rect(1044, 598, 212, 96);
            Card(card, Paper, 22f);
            int slot = 0;
            for (int weapon = LighthouseMatch.WeaponCount - 1; weapon >= -1; weapon--)
            {
                if (weapon >= 0 && local.levels[weapon] == 0)
                    continue;
                bool current = weapon == local.weapon || weapon < 0 && !LighthouseMatch.Armed(local);
                Rect chip = new Rect(card.xMax - 34 - slot * 36, card.y - 40, 30, 30);
                Round(chip, current ? Sun : Paper, 15f);
                Round(chip, Navy, 15f, 3f);
                Text(chip, weapon < 0 ? "X" : (weapon + 1).ToString(), 15, Navy, TextAnchor.MiddleCenter, true);
                slot++;
            }

            float left = card.x + 18, width = card.width - 36;
            if (!LighthouseMatch.Armed(local))
            {
                Text(new Rect(left, card.y + 14, width, 40), "YUMRUK", 30, Navy, TextAnchor.MiddleLeft, true);
                Text(new Rect(left, card.y + 54, width, 24), "Sol tık vur  •  F tekme", 15, Navy);
                return;
            }
            int gun = local.weapon;
            int level = Mathf.Max(1, local.levels[gun]);
            int size = LighthouseMatch.MagazineSize(gun, level);
            Text(new Rect(left, card.y + 10, width, 24), LighthouseMatch.WeaponNames[gun] + (level > 1 ? $"  Sv.{level}" : ""),
                16, Navy, TextAnchor.MiddleLeft, true);
            if (!LighthouseMatch.HasAmmo(local))
            {
                Text(new Rect(left, card.y + 38, width, 40), "MERMİ YOK", 26, Tomato, TextAnchor.MiddleLeft, true);
                return;
            }
            string magazine = local.magazine[gun].ToString();
            float magazineWidth = TextSize(magazine, 40, true).x;
            Text(new Rect(left, card.y + 32, width, 50), magazine, 40, local.magazine[gun] == 0 ? Tomato : Navy,
                TextAnchor.MiddleLeft, true);
            Text(new Rect(left + magazineWidth + 6, card.y + 44, width, 30), "/ " + size, 18, new Color(Navy.r, Navy.g, Navy.b, .6f));
            Text(new Rect(left, card.y + 44, width, 30), local.reserve[gun] + " yedek", 15, Navy, TextAnchor.MiddleRight);
            if (local.reloadTime > 0f)
                Bar(new Rect(left, card.yMax - 18, width, 12), 1f - local.reloadTime / LighthouseMatch.ReloadTime[gun], 0f, 1f, FinnBlue);
        }

        // One short hint at the bottom centre, only when there is something to do.
        private void DrawHint(HeroState local, HeroState partner)
        {
            string hint = local.health == 0 ? "Arkadaşın seni kaldırsın" :
                partner.present && partner.health == 0 ? "Arkadaşına koş  •  E ile kaldır" :
                shopOpen ? null :
                LighthouseMatch.NearShop(local.position) ? "B  Dükkân" :
                Array.TrueForAll(local.levels, level => level == 0) ? "Yumrukla savaş!  Canavarlar silah düşürür" :
                LighthouseMatch.Armed(local) && local.magazine[local.weapon] == 0 && local.reserve[local.weapon] > 0 &&
                    local.reloadTime <= 0f ? "R  Şarjör değiştir" : null;
            if (hint == null || paused)
                return;
            float width = TextSize(hint, 18, true).x + 44f;
            Rect pill = new Rect(640 - width / 2f, 646, width, 38);
            Pill(pill, Paper);
            Text(pill, hint, 18, Navy, TextAnchor.MiddleCenter, true);
        }

        private void DrawNetwork()
        {
            bool online = !host || PlayerCount > 1;
            if (online && link != null)
            {
                string mode = (remoteDedicated ? "Sunucu" : "Arkadaş") + $"  •  {link.RoundTripTime} ms" +
                    (link.LatencyEnabled ? "  (+150)" : "");
                Outlined(new Rect(980, 14, 276, 24), mode, 14, Paper, TextAnchor.MiddleRight, 1.5f);
            }
            if (Time.unscaledTime < rejectedUntil)
                Outlined(new Rect(880, 38, 376, 24), $"Sunucu hız hilesini reddetti ({remoteRejections})", 14, Tomato,
                    TextAnchor.MiddleRight, 1.5f);
        }

        private void DrawCrosshair(HeroState local)
        {
            if (local.health == 0 || shopOpen || paused)
                return;
            bool ready = local.shotCooldown <= 0f && local.reloadTime <= 0f;
            float gap = 6f + 10f * Mathf.Clamp01(local.shotCooldown * 3f);
            Color color = ready ? Color.white : new Color(1f, 1f, 1f, .5f);
            void Tick(Rect box)
            {
                Round(new Rect(box.x - 1.5f, box.y - 1.5f, box.width + 3f, box.height + 3f), new Color(Navy.r, Navy.g, Navy.b, .8f), 2f);
                Round(box, color, 1.5f);
            }
            Tick(new Rect(638, 358, 4, 4));
            Tick(new Rect(640 - gap - 10, 359, 10, 3));
            Tick(new Rect(640 + gap, 359, 10, 3));
            Tick(new Rect(639, 360 - gap - 10, 3, 10));
            Tick(new Rect(639, 360 + gap, 3, 10));
            // Hit marker: four corner dots that flash when a monster takes damage.
            float marker = world != null ? world.HitMarker : 0f;
            if (marker > 0f)
            {
                Color hit = new Color(1f, .35f, .35f, marker);
                for (int corner = 0; corner < 4; corner++)
                {
                    float dx = corner % 2 == 0 ? -1f : 1f, dy = corner < 2 ? -1f : 1f;
                    float reach = 12f + 6f * (1f - marker);
                    Round(new Rect(640 + dx * reach - 3f, 360 + dy * reach - 3f, 6f, 6f), hit, 3f);
                }
            }
        }

        private void DrawPause()
        {
            Round(new Rect(-200, -200, 1680, 1120), new Color(.08f, .06f, .2f, .55f), 0f);
            if (settingsOpen)
            {
                Rect box = new Rect(430, 160, 420, 390);
                Card(box, Paper);
                DrawSettings(new Rect(box.x + 24, box.y + 20, box.width - 48, 290));
                return;
            }
            float rows = host ? 5 : 3;
            Rect card = new Rect(450, 360 - (110 + rows * 60) / 2f, 380, 110 + rows * 60);
            Card(card, Paper);
            float x = card.x + 26, width = card.width - 52, y = card.y + 20;
            Text(new Rect(x, y, width, 40), "Mola", 34, Navy, TextAnchor.MiddleCenter, true);
            Text(new Rect(x, y + 38, width, 22), host && PlayerCount < 2 ? "Oyun durdu" : "Oyun arka planda sürüyor", 15, Navy,
                TextAnchor.MiddleCenter);
            y += 76;
            if (Button(new Rect(x, y, width, 48), "Devam et", Mint))
                paused = false;
            y += 60;
            if (host)
            {
                if (Button(new Rect(x, y, width, 48), status == "Oyun kaydedildi." ? "Kaydedildi!" : "Kaydet", Sun))
                {
                    SaveGame();
                    status = "Oyun kaydedildi.";
                }
                y += 60;
            }
            if (Button(new Rect(x, y, width, 48), "Ayarlar", Paper))
                settingsOpen = true;
            y += 60;
            if (host)
            {
                if (Button(new Rect(x, y, width, 48), "Kaydet ve ana menü", FinnBlue))
                {
                    SaveGame();
                    ReturnToMenu("Oyun kaydedildi.");
                    return;
                }
                y += 60;
            }
            if (Button(new Rect(x, y, width, 48), host ? "Kaydetmeden çık" : "Oyundan ayrıl", Tomato))
                ReturnToMenu(null);
        }

        private void DrawHelp()
        {
            string[,] keys =
            {
                { "WASD", "Yürü" }, { "Fare", "Bak" }, { "Sol tık", "Ateş / yumruk" }, { "Sağ tık", "Nişan al" },
                { "F", "Tekme" }, { "R", "Şarjör" }, { "1-5  X", "Silah / yumruk" }, { "Teker", "Silah değiştir" },
                { "Shift", "Atıl" }, { "Space", "Zıpla" }, { "B", "Dükkân" }, { "E", "Arkadaşı kaldır" },
                { "T", "Dans" }, { "Esc", "Mola" }
            };
            int count = keys.GetLength(0);
            Rect card = new Rect(390, 130, 500, 90 + (count + 1) / 2 * 40);
            Card(card, Paper);
            Text(new Rect(card.x, card.y + 14, card.width, 36), "Tuşlar", 28, Navy, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < count; i++)
            {
                float x = card.x + 24 + i % 2 * 236, y = card.y + 62 + i / 2 * 40;
                float keyWidth = TextSize(keys[i, 0], 14, true).x + 20f;
                Rect key = new Rect(x, y, keyWidth, 28);
                Round(key, Sun, 8f);
                Round(key, Navy, 8f, 2.5f);
                Text(key, keys[i, 0], 14, Navy, TextAnchor.MiddleCenter, true);
                Text(new Rect(x + keyWidth + 8, y, 220 - keyWidth, 28), keys[i, 1], 15, Navy);
            }
        }

        // The shop opens with B next to the lighthouse stall. The server checks gold and distance again.
        private void DrawShop(HeroState local)
        {
            Rect card = new Rect(340, 110, 600, 470);
            Card(card, Paper);
            Text(new Rect(card.x + 28, card.y + 18, 400, 40), "Fener Dükkânı", 30, Navy, TextAnchor.MiddleLeft, true);
            Rect coin = new Rect(card.xMax - 130, card.y + 28, 22, 22);
            Round(coin, Sun, 11f);
            Round(coin, Navy, 11f, 3f);
            Text(new Rect(coin.xMax + 8, card.y + 20, 100, 38), local.coins.ToString(), 22, Navy, TextAnchor.MiddleLeft, true);
            for (int item = 1; item <= LighthouseMatch.ShopRepair; item++)
            {
                Rect row = new Rect(card.x + 22, card.y + 70 + (item - 1) * 52, card.width - 44, 46);
                Round(row, Color.Lerp(Paper, Muted, .35f), 14f);
                string name;
                bool owned = true;
                int level = 0;
                if (item <= LighthouseMatch.WeaponCount)
                {
                    level = local.levels[item - 1];
                    owned = level > 0;
                    name = LighthouseMatch.WeaponNames[item - 1];
                }
                else
                {
                    name = item == LighthouseMatch.ShopAmmo ? "Tüm silahlara mermi" : $"Feneri onar  +{LighthouseMatch.RepairAmount}";
                }
                Color ink = owned ? Navy : new Color(Navy.r, Navy.g, Navy.b, .45f);
                Text(new Rect(row.x + 16, row.y, 260, row.height), name, 18, ink, TextAnchor.MiddleLeft, true);
                if (item <= LighthouseMatch.WeaponCount)
                {
                    if (!owned)
                        Text(new Rect(row.x + 220, row.y, 180, row.height), "düşmandan bul", 14, ink);
                    else
                        for (int pip = 0; pip < LighthouseMatch.MaxLevel; pip++)
                        {
                            Rect dot = new Rect(row.x + 230 + pip * 22, row.center.y - 8, 16, 16);
                            Round(dot, pip < level ? Sun : Paper, 8f);
                            Round(dot, Navy, 8f, 2.5f);
                        }
                }
                int price = LighthouseMatch.ShopPrice(local, item);
                string label = price >= 0 ? price.ToString() : owned && item <= LighthouseMatch.WeaponCount ? "MAX" : "—";
                if (Button(new Rect(row.xMax - 140, row.y + 5, 130, 36), label, Sun, price >= 0 && local.coins >= price, 17))
                    shopLatched = item;
            }
            Text(new Rect(card.x, card.yMax - 40, card.width, 26), "Silahları canavarlar düşürür, burada geliştir  •  B / Esc kapat",
                14, Navy, TextAnchor.MiddleCenter);
        }

        private void DrawWaveBanner(MatchFrame frame, bool bossWave)
        {
            if (frame.phase == MatchPhase.Wave && frame.wave != bannerWave)
            {
                bannerWave = frame.wave;
                bannerAt = Time.unscaledTime;
            }
            if (frame.phase != MatchPhase.Wave && frame.phase != MatchPhase.Break)
                bannerWave = 0;
            float age = Time.unscaledTime - bannerAt;
            if (age > 2.2f)
                return;
            float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / .25f), 3f);
            float alpha = Mathf.Clamp01((2.2f - age) / .4f);
            Color color = bossWave ? Tomato : Sun;
            Outlined(new Rect(0, 200, 1280, 100), bossWave ? "BOSS GELİYOR!" : $"DALGA {frame.wave}",
                Mathf.RoundToInt(76 * (.6f + .4f * grow)), new Color(color.r, color.g, color.b, alpha), TextAnchor.MiddleCenter, 4f);
            if (frame.wave == 1)
                Outlined(new Rect(0, 280, 1280, 40), LighthouseMatch.LevelNames[frame.level], 26,
                    new Color(Paper.r, Paper.g, Paper.b, alpha), TextAnchor.MiddleCenter, 2.5f);
        }

        private bool ToGui(Vector3 world3, out Vector2 point)
        {
            point = default;
            if (world == null || !world.View)
                return false;
            Vector3 screen = world.View.WorldToScreenPoint(world3);
            if (screen.z <= 0f)
                return false;
            point = new Vector2((screen.x - guiOffset.x) / guiScale, (Screen.height - screen.y - guiOffset.y) / guiScale);
            return true;
        }

        // The partner's name and health float above their head.
        private void DrawOverhead(HeroState hero, int slot)
        {
            if (!ToGui(world.HeadOf(slot), out Vector2 point))
                return;
            bool down = hero.health == 0;
            Outlined(new Rect(point.x - 100, point.y - 44, 200, 22), down ? HeroName(hero.character) + " YERDE!  E" : HeroName(hero.character),
                15, down ? Tomato : HeroColor(hero.character), TextAnchor.MiddleCenter, 2f);
            Bar(new Rect(point.x - 50, point.y - 18, 100, 14), hero.health, hero.health, 100, down ? Tomato : Mint);
        }

        private void DrawPopups()
        {
            if (world == null)
                return;
            foreach (LighthouseWorld.Popup popup in world.Popups)
            {
                if (!ToGui(popup.position, out Vector2 point))
                    continue;
                float life = LighthouseWorld.PopupLife * popup.scale;
                float pop = 1f + .6f * Mathf.Clamp01(1f - popup.age / .12f);
                float alpha = Mathf.Clamp01((life - popup.age) / .3f);
                Outlined(new Rect(point.x - 150, point.y - 25, 300, 50), popup.text, Mathf.RoundToInt(22 * popup.scale * pop),
                    new Color(popup.color.r, popup.color.g, popup.color.b, alpha), TextAnchor.MiddleCenter, 2f);
            }
        }

        private void DrawOutcome(string message, string action, string guestMessage)
        {
            Rect card = new Rect(420, 230, 440, 200);
            Card(card, Paper);
            Text(new Rect(card.x, card.y + 24, card.width, 50), message, 32, Navy, TextAnchor.MiddleCenter, true);
            if (host && action != null)
            {
                if (Button(new Rect(card.x + 40, card.y + 110, card.width - 80, 54), action, Mint, true, 23))
                    match.Continue();
            }
            else
            {
                Text(new Rect(card.x + 20, card.y + 104, card.width - 40, 50), remoteDedicated && action != null
                    ? "Sunucu 5 saniye içinde devam edecek." : guestMessage, 17, Navy, TextAnchor.MiddleCenter);
            }
        }
    }
}
