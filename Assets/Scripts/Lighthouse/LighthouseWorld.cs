using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LighthouseDefense
{
    // Client-side presentation only. Everything here is derived from the server's snapshots: hit flashes,
    // damage numbers, particles and screen shake come from comparing one snapshot with the previous one.
    internal sealed class LighthouseWorld : IDisposable
    {
        private sealed class HeroView
        {
            public Transform root;
            public Transform visual;
            public Transform hand;
            public Animator animator;
            public Transform weapon;
            public Renderer[] renderers = new Renderer[0];
            public Material[][] skins = new Material[0][];
            public int character = -1;
            public int weaponIndex = -1;
            public int weaponLevel = -1;
            public float reloadTilt;
            public bool reloading;
            public int pickups = -1;
            public HeroMotion motion = (HeroMotion)(-1);
            public int action = -1;
            public int health = -1;
            public float flash;
            public float recoil;
            public float lunge;
            public int shots = -1;
        }

        private sealed class ShotView
        {
            public Transform item;
            public Vector3 velocity;
        }

        private sealed class MonsterView
        {
            public Transform root;
            public Transform body;
            public Renderer[] renderers;
            public Material[][] skins;
            public Color color;
            public int kind;
            public int health;
            public int slams;
            public float flash;
            public float squash;
            public Vector3 previous;
            public Animation animation;
            public string move;
            public string attack;
            public string hit;
            public string death;
            public float cooldown;
            public float age;
            // Holder of an imported monster model and how many times it was fitted to its real rendered size.
            public Transform holder;
            public float height;
            public int fits;
            public bool flies;
        }

        // Quaternius "Animated Monsters" (CC0), one per monster kind: normal, fast, tank, boss.
        private static readonly string[] MonsterModels = { "Slime", "Bat", "Skeleton", "Dragon" };
        private static readonly float[] MonsterHeights = { 1.5f, 1.3f, 2.1f, 1.9f };
        private readonly bool[] loggedModels = new bool[4];

        private sealed class Particle
        {
            public Transform item;
            public Vector3 velocity;
            public float life;
            public float duration;
            public Vector3 size;
        }

        public struct Popup
        {
            public Vector3 position;
            public string text;
            public Color color;
            public float age;
            public float scale;
        }

        // The island, sea and lighthouse live in LighthouseDefense.unity (the original lighthouse scene).
        // Match coordinates are metres on the island top, measured from the main lighthouse.
        private static readonly Vector3 Origin = new Vector3(0f, .15f, 5.86f);
        private const float SeaLevel = -3.3f;
        // Over-the-shoulder camera: the mouse turns it left/right and up/down, right mouse zooms in to aim.
        private const float CameraDistance = 6f;
        private const float AimDistance = 3.4f;
        private const float ShoulderOffset = .85f;
        private const float MinPitch = -10f;
        private const float MaxPitch = 55f;
        public const float PopupLife = .9f;
        private static readonly float[] RunBlend = { 2.5f, 2.5f };
        private static readonly Color[] LevelColors =
        {
            new Color32(235, 205, 95, 255), new Color32(130, 225, 255, 255), new Color32(255, 112, 54, 255)
        };
        private static readonly Color Coin = new Color32(255, 205, 60, 255);

        private readonly Transform root;
        private readonly Camera camera;
        private readonly HeroView[] heroes = { new HeroView(), new HeroView() };
        private readonly GameObject[] models;
        private readonly RuntimeAnimatorController[] controllers;
        private readonly Material[] skins;
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private readonly Dictionary<int, MonsterView> monsters = new Dictionary<int, MonsterView>();
        private readonly Dictionary<int, Transform> drops = new Dictionary<int, Transform>();
        private readonly Dictionary<int, DropKind> dropKinds = new Dictionary<int, DropKind>();
        private readonly GameObject[] monsterModels;
        private readonly Dictionary<int, ShotView> shotViews = new Dictionary<int, ShotView>();
        private readonly Collider groundCollider;
        private static readonly HeroState[] LobbyHeroes =
        {
            new HeroState { character = 0, position = new Vector2(-1.6f, -5f), facing = Vector2.down, present = true },
            new HeroState { character = 1, position = new Vector2(1.6f, -5f), facing = Vector2.down, present = true }
        };
        private readonly HashSet<int> visible = new HashSet<int>();
        private readonly List<int> expired = new List<int>();
        private readonly List<Particle> particles = new List<Particle>();
        private readonly List<Popup> popups = new List<Popup>();
        private readonly Shader shader;
        private readonly Material flashMaterial;
        private bool playing;
        private float trauma;
        private int localSlot;
        private Vector3 cameraPosition;
        private Quaternion cameraRotation = Quaternion.identity;

        public float Yaw { get; private set; }
        // Player setting, 0..1: scales every camera shake (accessibility).
        public float ShakeStrength { get; set; } = 1f;
        // 1 right after the local view saw a monster take damage; the HUD draws a hit marker from it.
        public float HitMarker { get; private set; }
        private float hitStopUntil;
        private float fovKick;
        private static readonly string[] KillWords = { "POW!", "BAM!", "BONK!", "ZAP!", "KAPOW!" };
        public float Pitch { get; private set; } = 16f;
        public bool Aiming { get; set; }
        private float zoom;
        public float HurtFlash { get; private set; }
        public Camera View => camera;

        // Direction (match space, unit length) from the hero to the point under the screen-centre crosshair.
        public Vector2 Aim(Vector2 hero)
        {
            Vector3 forward = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            Vector2 fallback = new Vector2(forward.x, forward.z);
            // The crosshair ray meets the shot plane (chest height); looking up it never does, so aim far ahead.
            Ray ray = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            foreach (MonsterView view in monsters.Values)
                if (view.kind == LighthouseMatch.BossKind && view.root &&
                    TryBossAim(ray, view.root.position - Origin, hero, out Vector2 direction))
                    return direction;
            var plane = new Plane(Vector3.up, Ground(hero) + Vector3.up * 1.1f);
            Vector3 point = plane.Raycast(ray, out float distance) && distance < 80f ? ray.GetPoint(distance) : ray.GetPoint(80f);
            point -= Origin;
            Vector2 aim = new Vector2(point.x, point.z) - hero;
            return aim.sqrMagnitude < 4f ? fallback : aim.normalized;
        }
        // Project the visible torso onto the server's horizontal playfield.
        internal static bool TryBossAim(Ray ray, Vector3 feet, Vector2 hero, out Vector2 direction)
        {
            direction = new Vector2(feet.x, feet.z) - hero;
            var torso = new Bounds(feet + Origin + Vector3.up * 3f, new Vector3(4f, 6f, 4f));
            if (direction.sqrMagnitude < .001f || !torso.IntersectRay(ray) ||
                Vector2.Dot(direction, new Vector2(ray.direction.x, ray.direction.z)) <= 0f)
                return false;
            direction.Normalize();
            return true;
        }

        public IReadOnlyList<Popup> Popups => popups;

        public LighthouseWorld(Transform parent, GameObject finn, GameObject jake,
            RuntimeAnimatorController finnAnimation, RuntimeAnimatorController jakeAnimation,
            Material finnMaterial, Material jakeMaterial)
        {
            models = new[] { finn, jake };
            controllers = new[] { finnAnimation, jakeAnimation };
            skins = new[] { finnMaterial, jakeMaterial };

            root = Empty("Fener Nöbeti", parent);
            // Shader.Find only sees shaders a build includes, so fall back to the shader of the hero material,
            // which the scene always references.
            Shader fallback = finnMaterial ? finnMaterial.shader : jakeMaterial ? jakeMaterial.shader : null;
            shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                shader = fallback;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlit)
                unlit = Shader.Find("Unlit/Color");
            flashMaterial = new Material(unlit ? unlit : shader) { color = Color.white };

            camera = Empty("Oyuncu Kamerası", root).gameObject.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 55f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 600f;

            // Heroes stand on the island mesh of the scene, so their feet follow its real height.
            GameObject island = GameObject.Find("Ground");
            groundCollider = island ? island.GetComponentInChildren<Collider>() : null;
            BuildShop();
        }

        private void BuildShop()
        {
            Transform stall = Empty("Fener dükkânı", root);
            stall.position = Ground(new Vector2(5.2f, -3.2f));
            stall.rotation = Quaternion.LookRotation(-Flat(new Vector2(5.2f, -3.2f)));
            Color wood = new Color32(150, 98, 60, 255);
            Shape(PrimitiveType.Cube, "Tezgâh", stall, new Vector3(0, .5f, 0), new Vector3(2.4f, 1f, .9f), wood);
            for (int side = -1; side <= 1; side += 2)
                Shape(PrimitiveType.Cylinder, "Direk", stall, new Vector3(1.1f * side, 1.3f, -.35f), new Vector3(.1f, 1.3f, .1f), wood);
            for (int i = 0; i < 5; i++)
                Shape(PrimitiveType.Cube, "Tente", stall, new Vector3(-1f + i * .5f, 2.6f, -.1f), new Vector3(.5f, .08f, 1.3f),
                    i % 2 == 0 ? new Color32(235, 80, 90, 255) : new Color32(250, 240, 225, 255));
            for (int i = 0; i < 3; i++)
                Shape(PrimitiveType.Cube, "Silah sandığı", stall, new Vector3(-.7f + i * .7f, 1.15f, .1f), new Vector3(.5f, .3f, .35f),
                    i == 1 ? new Color32(255, 205, 60, 255) : new Color32(90, 120, 70, 255));
        }

        public void Orbit(float degrees) => Yaw = Mathf.Repeat(Yaw + degrees, 360f);
        public void Tilt(float degrees) => Pitch = Mathf.Clamp(Pitch + degrees, MinPitch, MaxPitch);

        public void Shake(float amount) => trauma = Mathf.Min(1f, trauma + amount * ShakeStrength);

        // Turns the camera toward a facing direction (used by the test bot, which has no mouse).
        public void FaceYaw(Vector2 facing, float dt)
        {
            if (facing.sqrMagnitude > .01f)
                Yaw = Mathf.LerpAngle(Yaw, Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, 1f - Mathf.Exp(-4f * dt));
        }

        // Hit-stop: animations (Animator and legacy clips run on scaled time) freeze for a beat. The match itself
        // runs on unscaled time, so gameplay never stalls; only the newest, longest stop decides when time resumes.
        private void HitStop(float seconds)
        {
            hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
            Time.timeScale = .05f;
        }

        public Vector3 HeadOf(int slot)
        {
            HeroView view = heroes[slot];
            return view.root ? view.root.position + Vector3.up * (view.character == 0 ? 2.35f : 2f) : Vector3.zero;
        }

        public void Render(MatchFrame frame, int slot, float dt)
        {
            localSlot = slot;
            bool inPlay = frame != null;
            bool snap = inPlay != playing;
            playing = inPlay;
            HurtFlash = Mathf.Max(0f, HurtFlash - dt * 2.5f);
            HitMarker = Mathf.Max(0f, HitMarker - dt * 5f);
            fovKick = Mathf.MoveTowards(fovKick, 0f, dt * 30f);
            if (hitStopUntil > 0f && Time.unscaledTime >= hitStopUntil)
            {
                hitStopUntil = 0f;
                Time.timeScale = 1f;
            }
            if (!inPlay)
            {
                foreach (HeroView hero in heroes)
                {
                    if (hero.root)
                        hero.root.gameObject.SetActive(true);
                    hero.health = -1;
                }
                DrawHero(0, LobbyHeroes[0], dt, snap);
                DrawHero(1, LobbyHeroes[1], dt, snap);
                // Slow orbit around the lighthouse behind the lobby menu.
                Orbit(6f * dt);
                zoom = 0f;
                camera.fieldOfView = 55f;
                AimCamera(Ground(new Vector2(0f, -3f)) + Vector3.up * 3f, 22f, 14f, dt, snap);
                SyncEnemies(null, dt);
                UpdateEffects(dt);
                return;
            }

            for (int i = 0; i < heroes.Length; i++)
            {
                HeroState state = frame.heroes[i];
                if (heroes[i].root)
                    heroes[i].root.gameObject.SetActive(state.present);
                if (!state.present)
                {
                    heroes[i].health = -1;
                    continue;
                }
                DrawHero(i, state, dt, snap);
            }

            HeroView local = heroes[slot];
            Vector3 focus = local.root ? local.root.position : Ground(frame.heroes[slot].position);
            zoom = Mathf.MoveTowards(zoom, Aiming ? 1f : 0f, dt * 6f);
            camera.fieldOfView = Mathf.Lerp(55f, 38f, zoom) + fovKick;
            Vector3 shoulder = Quaternion.Euler(0f, Yaw, 0f) * Vector3.right * ShoulderOffset * (.6f + .4f * zoom);
            AimCamera(focus + Vector3.up * 1.6f + shoulder, Mathf.Lerp(CameraDistance, AimDistance, zoom), Pitch, dt, snap);
            SyncEnemies(frame, dt);
            UpdateEffects(dt);
        }

        private void AimCamera(Vector3 focus, float distance, float pitch, float dt, bool snap)
        {
            Quaternion rotation = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 position = focus - rotation * Vector3.forward * distance;
            float alpha = snap ? 1f : 1f - Mathf.Exp(-12f * dt);
            // Smooth the un-shaken pose so shake never accumulates.
            cameraPosition = Vector3.Lerp(cameraPosition, position, alpha);
            cameraRotation = Quaternion.Slerp(cameraRotation, rotation, alpha);

            // Trauma-based shake: offset grows with trauma squared and fades out on its own.
            trauma = Mathf.Max(0f, trauma - dt * 1.7f);
            float shake = trauma * trauma;
            float t = Time.time * 28f;
            Vector3 right = cameraRotation * Vector3.right, up = cameraRotation * Vector3.up;
            camera.transform.position = cameraPosition +
                (right * (Mathf.PerlinNoise(t, 1f) - .5f) + up * (Mathf.PerlinNoise(2f, t) - .5f)) * shake * .9f;
            camera.transform.rotation = cameraRotation *
                Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, 3f) - .5f) * shake * 6f);
        }

        private void DrawHero(int slot, HeroState state, float dt, bool snap)
        {
            HeroView view = heroes[slot];
            int character = state.character;
            HeroMotion motion = state.motion;
            if (view.character != character)
            {
                BuildHero(view, character);
                snap = true;
            }

            Vector3 goal = Ground(state.position);
            bool teleport = snap || (view.root.position - goal).sqrMagnitude > 16f;
            view.root.position = teleport ? goal : Vector3.Lerp(view.root.position, goal, 1f - Mathf.Exp(-16f * dt));
            view.root.position = new Vector3(view.root.position.x, goal.y, view.root.position.z);
            if (state.facing.sqrMagnitude > .01f)
            {
                Quaternion turn = Quaternion.LookRotation(Flat(state.facing));
                view.root.rotation = teleport ? turn
                    : Quaternion.Slerp(view.root.rotation, turn, 1f - Mathf.Exp(-18f * dt));
            }
            // Jump arc on the visual only; the server keeps heroes on the island plane.
            float hop = Mathf.Clamp01(state.airTime / .62f);
            view.lunge = Mathf.Max(0f, view.lunge - dt / .25f);
            view.visual.localPosition = Vector3.Lerp(view.visual.localPosition,
                Vector3.up * (Mathf.Sin(hop * Mathf.PI) * 1.1f) + Vector3.forward * (Mathf.Sin(view.lunge * Mathf.PI) * .45f),
                1f - Mathf.Exp(-25f * dt));

            ReactToHealth(view, slot, state.health);

            // -1 is bare fists: no gun model in the hand.
            int gun = state.weapon >= 0 && state.weapon < LighthouseMatch.WeaponCount && state.levels != null &&
                state.levels.Length == LighthouseMatch.WeaponCount && state.levels[state.weapon] > 0 ? state.weapon : -1;
            int level = gun >= 0 ? Mathf.Clamp(state.levels[gun], 1, LevelColors.Length) : 0;
            if (gun != view.weaponIndex || level != view.weaponLevel)
            {
                if (view.weapon)
                    Retire(view.weapon);
                if (view.weaponLevel >= 0 && view.root)
                {
                    Color tint = gun >= 0 ? LevelColors[level - 1] : Color.white;
                    Burst(view.root.position + Vector3.up, tint, 12, 3f, .12f);
                    AddPopup(HeadOf(slot), gun < 0 ? "Yumruk" : LighthouseMatch.WeaponNames[gun] + (level > 1 ? $" Sv.{level}" : ""),
                        tint, 1.2f);
                }
                view.weapon = gun >= 0 ? CreateGun(view.root, gun, level) : null;
                view.weaponIndex = gun;
                view.weaponLevel = level;
            }

            // Shots and pickups are counters in the snapshot; a change means "this just happened".
            if (view.shots >= 0 && state.shots != view.shots && gun >= 0)
                OnShot(view, slot, gun);
            view.shots = state.shots;
            if (view.pickups >= 0 && state.pickups != view.pickups && !string.IsNullOrEmpty(state.lastPickup))
                AddPopup(HeadOf(slot) + Vector3.up * .3f, state.lastPickup, Coin, 1.25f);
            view.pickups = state.pickups;

            HeroMotion previous = view.motion;
            bool newAction = previous != motion || view.action != state.action;
            if (newAction)
            {
                if (motion == HeroMotion.Dash)
                    Burst(view.root.position + Vector3.up * .3f, new Color(.95f, .95f, 1f), 10, 3f, .12f);
                if (motion == HeroMotion.Jump)
                    Burst(view.root.position + Vector3.up * .1f, new Color(.95f, .85f, .65f), 8, 2f, .1f);
                if (motion == HeroMotion.Melee)
                {
                    view.lunge = 1f;
                    Burst(view.root.position + view.root.forward * .9f + Vector3.up, Color.white, 5, 3f, .09f);
                    if (slot == localSlot)
                        Shake(.08f);
                }
                view.motion = motion;
                view.action = state.action;
            }
            bool reloading = state.reloadTime > 0f;
            if (reloading && !view.reloading && slot == localSlot)
                AddPopup(HeadOf(slot), "Şarjör...", new Color(.8f, .9f, 1f), .9f);
            AnimateGun(view, reloading, dt);

            if (motion == HeroMotion.Dash)
                Spawn(view.root.position + Vector3.up * UnityEngine.Random.Range(.3f, 1.4f), Vector3.zero,
                    new Color(.92f, .96f, 1f), .14f, .3f);
            Flash(view.renderers, view.skins, ref view.flash, dt);

            bool crouch = reloading && motion == HeroMotion.Idle;
            bool crouchChanged = crouch != view.reloading;
            view.reloading = reloading;
            if (!view.animator || !view.animator.runtimeAnimatorController)
                return;
            view.animator.SetFloat("Speed", motion == HeroMotion.Run ? RunBlend[character] : 0f, .1f, dt);
            view.animator.SetBool("IsGrounded", true);
            view.animator.SetBool("IsDead", motion == HeroMotion.Down);
            if (!newAction && !crouchChanged)
                return;
            // Every clip of the controller has a use: punches and kick are the melee combo, dash/jump/taunts are
            // their own moves, Crouch is the reload pose, death is a downed hero and Punch2 is the revive slap.
            string animation = motion switch
            {
                HeroMotion.Slap => "Punch2",
                HeroMotion.Dash => "dash",
                HeroMotion.Down => "death",
                HeroMotion.Jump => newAction ? "jump" : null,
                HeroMotion.Taunt => "taunt_" + (Mathf.Clamp(state.taunt, 0, 3) + 1),
                HeroMotion.Melee => state.combo == 1 ? "Punch1" : state.combo == 2 ? "Punch2" : "Kick",
                _ => crouch ? "Crouch" : null
            };
            bool fromAction = previous != HeroMotion.Idle && previous != HeroMotion.Run || crouchChanged && !crouch;
            if (animation == null && fromAction)
                animation = "Locomotion";
            if (animation != null)
                view.animator.CrossFadeInFixedTime(animation, animation == "Locomotion" ? .18f : .08f, 0, 0f);
        }

        private void OnShot(HeroView view, int slot, int gun)
        {
            view.recoil = 1f;
            Vector3 muzzle = view.weapon ? view.weapon.TransformPoint(new Vector3(0f, .02f, .75f)) : view.root.position + Vector3.up;
            bool heavy = gun == 1 || gun == 3 || gun == 4;
            Burst(muzzle, new Color(1f, .85f, .45f), heavy ? 10 : 4, heavy ? 4f : 2.5f, .08f);
            if (slot == localSlot)
            {
                Shake(heavy ? .14f : gun == 2 ? .03f : .06f);
                fovKick = Mathf.Min(6f, fovKick + (heavy ? 3f : 1f));
            }
        }

        private void BuildHero(HeroView view, int character)
        {
            if (view.root)
                Retire(view.root);
            view.shots = view.pickups = -1;
            view.reloading = false;
            view.root = Empty(character == 0 ? "Finn" : "Jake", root);
            view.visual = Empty("Görsel", view.root);
            view.character = character;
            view.motion = (HeroMotion)(-1);
            view.action = -1;
            view.weaponIndex = -1;
            view.weaponLevel = -1;
            view.weapon = null;
            view.animator = null;
            view.hand = null;
            view.health = -1;
            view.renderers = new Renderer[0];
            view.skins = new Material[0][];
            if (!models[character])
                return;
            GameObject model = Object.Instantiate(models[character], view.visual);
            PrepareModel(model, skins[character], character == 0 ? 1.87f : 1.52f);
            view.animator = model.GetComponent<Animator>();
            if (!view.animator)
                view.animator = model.AddComponent<Animator>();
            view.animator.runtimeAnimatorController = controllers[character];
            view.animator.applyRootMotion = false;
            view.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
            {
                string name = bone.name.ToLowerInvariant();
                if (name == "def_hand.r" || name == "hand.r")
                {
                    view.hand = bone;
                    break;
                }
            }
            view.renderers = model.GetComponentsInChildren<Renderer>();
            view.skins = Array.ConvertAll(view.renderers, renderer => renderer.sharedMaterials);
        }

        private void ReactToHealth(HeroView view, int slot, int health)
        {
            if (view.health >= 0 && health != view.health)
            {
                Vector3 head = HeadOf(slot);
                if (health < view.health)
                {
                    int lost = view.health - health;
                    AddPopup(head, "-" + lost, new Color(1f, .35f, .3f), 1.1f);
                    view.flash = .12f;
                    Burst(view.root.position + Vector3.up, new Color(1f, .3f, .3f), 6, 2.5f, .1f);
                    if (slot == localSlot)
                    {
                        HurtFlash = 1f;
                        Shake(.3f + lost * .01f);
                    }
                }
                else
                {
                    AddPopup(head, "+" + (health - view.health), new Color(.45f, 1f, .55f), 1.1f);
                    Burst(view.root.position + Vector3.up, new Color(.5f, 1f, .6f), 14, 3f, .12f);
                }
            }
            view.health = health;
        }

        // The gun sits in the right hand, points where the hero aims and kicks back on every shot. It tips down
        // while reloading and is put away for melee, taunts and while downed.
        private void AnimateGun(HeroView view, bool reloading, float dt)
        {
            if (!view.weapon)
                return;
            view.recoil = Mathf.Max(0f, view.recoil - dt / .18f);
            bool busy = view.motion == HeroMotion.Down || view.motion == HeroMotion.Melee ||
                view.motion == HeroMotion.Taunt || view.motion == HeroMotion.Slap;
            view.weapon.gameObject.SetActive(!busy);
            Vector3 hand = view.hand ? view.hand.position : view.root.TransformPoint(new Vector3(.4f, 1f, .35f));
            float kick = view.recoil * view.recoil;
            view.reloadTilt = Mathf.MoveTowards(view.reloadTilt, reloading ? 1f : 0f, dt * 6f);
            view.weapon.position = hand - view.root.forward * kick * .25f;
            view.weapon.rotation = view.root.rotation * Quaternion.Euler(-kick * 25f + view.reloadTilt * 50f,
                view.reloadTilt * 25f, 0f);
        }

        private void SyncEnemies(MatchFrame frame, float dt)
        {
            visible.Clear();
            if (frame != null)
            {
                foreach (MonsterState monster in frame.monsters)
                    DrawMonster(monster, dt);
                SyncShots(frame, dt);
                foreach (DropState drop in frame.drops)
                {
                    visible.Add(drop.id);
                    if (!drops.TryGetValue(drop.id, out Transform item))
                    {
                        item = CreateDrop(drop);
                        item.position = Ground(drop.position) + Vector3.up * .8f;
                        drops.Add(drop.id, item);
                        dropKinds[drop.id] = drop.kind;
                        Burst(item.position, DropColor(drop.kind), drop.kind == DropKind.Weapon ? 24 : 12, 3f, .12f);
                    }
                    item.position = Ground(drop.position) +
                        Vector3.up * (.8f + Mathf.Sin(Time.time * 3f + drop.id) * .18f);
                    item.rotation = Quaternion.Euler(0, Time.time * 120f, 0f);
                }
            }

            expired.Clear();
            foreach (var item in monsters)
            {
                if (visible.Contains(item.Key))
                    continue;
                MonsterView view = item.Value;
                // A monster that vanished from the snapshot was defeated: pop it.
                bool boss = view.kind == LighthouseMatch.BossKind;
                if (frame != null)
                {
                    Burst(view.root.position + Vector3.up * (boss ? 2f : .6f), view.color, boss ? 46 : 14,
                        boss ? 9f : 5f, boss ? .4f : .18f);
                    Shake(boss ? .7f : .18f);
                    HitStop(boss ? .15f : .06f);
                    AddPopup(view.root.position + Vector3.up * (boss ? 3.5f : 1.8f), KillWords[UnityEngine.Random.Range(0, KillWords.Length)],
                        new Color32(255, 214, 74, 255), boss ? 2f : 1.4f);
                    if (boss)
                        AddPopup(view.root.position + Vector3.up * 4f, "BOSS YENİLDİ!", new Color(1f, .85f, .3f), 2f);
                }
                if (frame != null && view.animation && view.death != null)
                {
                    // Animated monsters play their death clip before vanishing.
                    view.animation.Stop();
                    view.animation.Play(view.death);
                    Object.Destroy(view.root.gameObject, view.animation[view.death].length);
                }
                else
                {
                    Retire(view.root);
                }
                expired.Add(item.Key);
            }
            foreach (int id in expired)
                monsters.Remove(id);

            expired.Clear();
            foreach (var item in drops)
            {
                if (visible.Contains(item.Key))
                    continue;
                if (frame != null)
                {
                    Burst(item.Value.position, DropColor(dropKinds[item.Key]), 16, 4f, .12f);
                }
                Retire(item.Value);
                expired.Add(item.Key);
            }
            foreach (int id in expired)
            {
                drops.Remove(id);
                dropKinds.Remove(id);
            }
        }

        private void DrawMonster(MonsterState monster, float dt)
        {
            visible.Add(monster.id);
            bool boss = monster.kind == LighthouseMatch.BossKind;
            bool inSea = monster.position.magnitude > LighthouseMatch.IslandEdge;
            Vector3 target = inSea
                ? Surface(monster.position) + Vector3.up * (-(boss ? .9f : .25f) + .14f * Mathf.Sin(Time.time * 7f + monster.id))
                : Ground(monster.position) + Vector3.up * .05f;
            if (!monsters.TryGetValue(monster.id, out MonsterView view))
            {
                view = CreateMonster(monster.kind);
                view.root.position = target;
                view.previous = target;
                view.health = monster.health;
                view.slams = monster.slams;
                monsters.Add(monster.id, view);
                Burst(target + Vector3.up * .3f, new Color(.7f, .9f, 1f), boss ? 30 : 8, boss ? 6f : 3f, .14f);
                if (boss)
                    Shake(.45f);
            }

            view.root.position = Vector3.Lerp(view.root.position, target, 1f - Mathf.Exp(-14f * dt));
            view.age += dt;
            if (view.holder && view.fits < 2 && view.age >= (view.fits == 0 ? .08f : .25f))
                Refit(view);
            Vector3 velocity = (view.root.position - view.previous) / Mathf.Max(dt, .001f);
            view.previous = view.root.position;
            velocity.y = 0f;
            Vector3 look = velocity.sqrMagnitude > .2f ? velocity : -Flat(monster.position);
            if (look.sqrMagnitude > .01f)
                view.root.rotation = Quaternion.Slerp(view.root.rotation, Quaternion.LookRotation(look),
                    1f - Mathf.Exp(-10f * dt));

            if (monster.health < view.health)
            {
                int lost = view.health - monster.health;
                bool big = lost >= 45;
                view.flash = .09f;
                view.squash = view.animation ? .4f : 1f;
                PlayOnce(view, view.hit);
                AddPopup(view.root.position + Vector3.up * (boss ? 4.2f : 1.6f), lost.ToString(),
                    big ? new Color(1f, .78f, .25f) : Color.white, big ? 1.35f : 1f);
                Burst(view.root.position + Vector3.up * (boss ? 1.8f : .6f), view.color, boss ? 8 : 5, 3.5f, .1f);
                Shake(boss ? .1f : .06f);
                HitMarker = 1f;
                if (big)
                    HitStop(.05f);
            }
            view.health = monster.health;
            // The replicated attack cooldown jumps up when a monster strikes.
            if (monster.cooldown > view.cooldown + .3f)
                PlayOnce(view, view.attack);
            view.cooldown = monster.cooldown;

            if (monster.slams != view.slams)
            {
                view.slams = monster.slams;
                Ring(view.root.position + Vector3.up * .1f, new Color(.55f, .35f, .85f), 3.4f);
                HeroView local = heroes[localSlot];
                bool near = local.root && (local.root.position - view.root.position).sqrMagnitude < 36f;
                Shake(near ? .55f : .2f);
            }

            // Waddle while walking plus a squash-and-stretch punch when hit.
            view.squash = Mathf.Max(0f, view.squash - dt / .22f);
            float walk = Mathf.Clamp01(velocity.magnitude / 3f);
            float waddle = view.animation ? 0f : Mathf.Sin(Time.time * 14f + monster.id) * .07f * walk;
            float punch = Mathf.Sin(view.squash * Mathf.PI) * .35f;
            view.body.localScale = new Vector3(1f + punch + waddle, 1f - punch * .8f - waddle, 1f + punch);
            if (!view.animation)
                view.body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 9f + monster.id) * 8f * walk);
            Flash(view.renderers, view.skins, ref view.flash, dt);
        }

        // Swaps every material to plain white while the flash timer runs, then restores the originals.
        private void Flash(Renderer[] renderers, Material[][] originals, ref float flash, float dt)
        {
            float before = flash;
            flash = Mathf.Max(0f, flash - dt);
            if (before <= 0f)
                return;
            bool white = flash > 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i])
                    continue;
                if (!white)
                {
                    renderers[i].sharedMaterials = originals[i];
                    continue;
                }
                Material[] slots = new Material[originals[i].Length];
                for (int j = 0; j < slots.Length; j++)
                    slots[j] = flashMaterial;
                renderers[i].sharedMaterials = slots;
            }
        }

        private MonsterView CreateMonster(int kind)
        {
            bool boss = kind == LighthouseMatch.BossKind;
            var view = new MonsterView { kind = kind, root = Empty(boss ? "Deniz devi" : "Deniz canavarı", root) };
            view.body = Empty("Gövde", view.root);
            Color skin = boss ? new Color32(92, 62, 150, 255) : kind == 2 ? new Color32(113, 95, 174, 255) :
                kind == 1 ? new Color32(218, 134, 148, 255) : new Color32(117, 206, 169, 255);
            view.color = skin;
            Color fin = Color.Lerp(skin, new Color32(36, 57, 83, 255), .42f);
            Color ink = new Color32(36, 51, 66, 255);
            float size = boss ? 3.3f : kind == 2 ? 1.48f : kind == 1 ? .77f : 1f;
            if (AddMonsterModel(view, kind))
            {
                view.root.localScale = Vector3.one * size;
                return view;
            }
            view.root.localScale = Vector3.one * size;
            Shape(PrimitiveType.Sphere, "Gövde", view.body, new Vector3(0, .52f, 0), new Vector3(1.05f, 1.08f, .79f), skin);
            for (int side = -1; side <= 1; side += 2)
            {
                Shape(PrimitiveType.Sphere, "Yüzgeç", view.body, new Vector3(.49f * side, .4f, -.06f),
                    new Vector3(.5f, .29f, .28f), fin).localRotation = Quaternion.Euler(0, 0, 24f * side);
                Shape(PrimitiveType.Sphere, "Göz", view.body, new Vector3(.19f * side, .65f, .34f),
                    new Vector3(.26f, .33f, .16f), new Color32(255, 245, 203, 255));
                Shape(PrimitiveType.Sphere, "Göz bebeği", view.body, new Vector3(.19f * side, .64f, .424f),
                    new Vector3(.09f, .15f, .065f), boss ? new Color32(255, 60, 60, 255) : ink);
            }
            Shape(PrimitiveType.Sphere, "Ağız", view.body, new Vector3(0, .43f, .36f), new Vector3(.25f, .075f, .085f), ink);
            if (boss)
            {
                Color gold = new Color32(255, 205, 70, 255);
                Shape(PrimitiveType.Cylinder, "Taç", view.body, new Vector3(0, 1.08f, 0), new Vector3(.42f, .08f, .42f), gold);
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * 2f / 5f;
                    Shape(PrimitiveType.Cube, "Taç dişi", view.body,
                        new Vector3(Mathf.Sin(angle) * .17f, 1.2f, Mathf.Cos(angle) * .17f),
                        new Vector3(.07f, .16f, .07f), gold);
                }
                for (int i = 0; i < 4; i++)
                    Shape(PrimitiveType.Sphere, "Diken", view.body, new Vector3(0, .95f - i * .14f, -.36f - i * .02f),
                        new Vector3(.12f, .18f, .2f), fin);
            }
            view.renderers = view.body.GetComponentsInChildren<Renderer>();
            view.skins = Array.ConvertAll(view.renderers, renderer => renderer.sharedMaterials);
            return view;
        }

        private bool AddMonsterModel(MonsterView view, int kind)
        {
            int index = Mathf.Clamp(kind, 0, MonsterModels.Length - 1);
            GameObject prefab = Resources.Load<GameObject>("Monsters/" + MonsterModels[index]);
            if (!prefab)
                return false;
            // The model sits in its own holder: legacy clips may animate the model's root transform, which would
            // undo any scale or offset set on it, so the fit to the wanted height goes on the holder instead.
            Transform holder = Empty("Model", view.body);
            GameObject model = Object.Instantiate(prefab, holder);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            view.renderers = model.GetComponentsInChildren<Renderer>();
            view.skins = Array.ConvertAll(view.renderers, renderer => renderer.sharedMaterials);
            view.color = view.renderers.Length > 0 && view.renderers[0].sharedMaterial
                ? view.renderers[0].sharedMaterial.color : Color.white;
            view.animation = model.GetComponentInChildren<Animation>();
            if (view.animation)
            {
                view.animation.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (AnimationState state in view.animation)
                {
                    string name = state.name.ToLowerInvariant();
                    bool loop = name.Contains("walk") || name.Contains("run") || name.Contains("fly") || name.Contains("idle");
                    if (name.Contains("walk") || name.Contains("run") || name.Contains("fly"))
                        view.move = state.name;
                    else if (name.Contains("idle") && view.move == null)
                        view.move = state.name;
                    else if (name.Contains("attack") && view.attack == null)
                        view.attack = state.name;
                    else if (name.Contains("hit"))
                        view.hit = state.name;
                    else if (name.Contains("death"))
                        view.death = state.name;
                    state.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
                }
                if (view.move != null)
                {
                    view.animation.Play(view.move);
                    view.animation.Sample();
                }
            }
            FitHeight(holder, model, MonsterHeights[index]);
            // The bake above can miss scale the clips put on the bones, so the size is checked again on the real
            // rendered bounds once the model has been skinned (see Refit); until then it is not drawn.
            view.holder = holder;
            view.height = MonsterHeights[index];
            foreach (Renderer renderer in view.renderers)
                renderer.forceRenderingOff = true;
            view.flies = index == 1;
            if (view.flies)
                holder.localPosition += Vector3.up * .7f;
            if (!loggedModels[index])
            {
                loggedModels[index] = true;
                Debug.Log($"Lighthouse monster model {MonsterModels[index]}: move {view.move}, " +
                    $"attack {view.attack}, hit {view.hit}, death {view.death}.");
            }
            return true;
        }

        // Scales and moves the holder so the posed model is `height` tall with its feet on the holder's origin.
        // Skinned meshes are baked, because their renderer bounds still describe the unanimated import pose.
        private static float FitHeight(Transform holder, GameObject model, float height)
        {
            foreach (Collider collider in model.GetComponentsInChildren<Collider>())
                Object.Destroy(collider);
            bool any = false;
            var bounds = new Bounds();
            void Add(Vector3 world)
            {
                Vector3 local = holder.InverseTransformPoint(world);
                if (!any)
                    bounds = new Bounds(local, Vector3.zero);
                else
                    bounds.Encapsulate(local);
                any = true;
            }
            var baked = new Mesh();
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    skinned.updateWhenOffscreen = true;
                    skinned.BakeMesh(baked, true);
                    Matrix4x4 place = Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
                    foreach (Vector3 vertex in baked.vertices)
                        Add(place.MultiplyPoint3x4(vertex));
                }
                else
                {
                    Add(renderer.bounds.min);
                    Add(renderer.bounds.max);
                }
            }
            Object.Destroy(baked);
            if (!any || bounds.size.y <= .0001f)
                return 0f;
            float scale = height / bounds.size.y;
            holder.localScale = Vector3.one * scale;
            holder.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            return bounds.size.y;
        }

        // Fits the holder to the monster's skinned, rendered bounds: `height` tall, feet on the body's origin.
        // Done twice: the second pass corrects what the first could not see yet and should change almost nothing.
        private void Refit(MonsterView view)
        {
            view.fits++;
            bool any = false;
            var bounds = new Bounds();
            foreach (Renderer renderer in view.renderers)
            {
                if (!renderer)
                    continue;
                Bounds world = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = new Vector3(corner % 2 == 0 ? world.min.x : world.max.x,
                        corner / 2 % 2 == 0 ? world.min.y : world.max.y, corner < 4 ? world.min.z : world.max.z);
                    Vector3 local = view.body.InverseTransformPoint(point);
                    if (!any)
                        bounds = new Bounds(local, Vector3.zero);
                    else
                        bounds.Encapsulate(local);
                    any = true;
                }
            }
            if (any && bounds.size.y > .0001f)
            {
                // Bounds are in body space at the current holder scale; convert them to unscaled model space.
                float scale = view.holder.localScale.y;
                Vector3 offset = view.holder.localPosition;
                Vector3 center = (bounds.center - offset) / scale;
                float bottom = (bounds.min.y - offset.y) / scale;
                float newScale = view.height / (bounds.size.y / scale);
                view.holder.localScale = Vector3.one * newScale;
                view.holder.localPosition = new Vector3(-center.x * newScale, -bottom * newScale + Lift(view), -center.z * newScale);
            }
            if (view.fits == 2)
                foreach (Renderer renderer in view.renderers)
                    if (renderer)
                        renderer.forceRenderingOff = false;
        }

        // Only bats hover. Keep the scaled dragon at ground level.
        private static float Lift(MonsterView view) => view.flies ? .7f : 0f;

        // One-shot clip (attack, hit) that falls back into the movement loop.
        private static void PlayOnce(MonsterView view, string clip)
        {
            if (!view.animation || clip == null)
                return;
            view.animation.CrossFade(clip, .08f);
            if (view.move != null)
                view.animation.CrossFadeQueued(view.move, .15f);
        }

        private static Color DropColor(DropKind kind) => kind == DropKind.Gold ? Coin :
            kind == DropKind.Ammo ? new Color32(120, 200, 120, 255) : kind == DropKind.Health ? new Color32(255, 110, 130, 255) :
            new Color32(130, 225, 255, 255);

        // One cartoon gun per weapon type; the accent colour shows the upgrade level.
        private Transform CreateGun(Transform parent, int gun, int level)
        {
            Transform model = Empty(LighthouseMatch.WeaponNames[gun], parent);
            Color metal = new Color32(70, 80, 95, 255);
            Color wood = new Color32(130, 84, 52, 255);
            Color accent = LevelColors[Mathf.Clamp(level - 1, 0, 2)];
            Shape(PrimitiveType.Cube, "Kabza", model, new Vector3(0, -.12f, -.05f), new Vector3(.08f, .2f, .1f), wood);
            switch (gun)
            {
                case 0: // pistol
                    Shape(PrimitiveType.Cube, "Gövde", model, new Vector3(0, 0, .1f), new Vector3(.1f, .12f, .32f), metal);
                    Shape(PrimitiveType.Cube, "Şerit", model, new Vector3(0, .065f, .1f), new Vector3(.06f, .02f, .3f), accent);
                    break;
                case 1: // shotgun
                    Shape(PrimitiveType.Cube, "Dipçik", model, new Vector3(0, -.03f, -.22f), new Vector3(.1f, .14f, .32f), wood);
                    for (int side = -1; side <= 1; side += 2)
                        Shape(PrimitiveType.Cylinder, "Namlu", model, new Vector3(.04f * side, .02f, .3f), new Vector3(.07f, .3f, .07f), metal)
                            .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Shape(PrimitiveType.Cube, "Pompa", model, new Vector3(0, -.05f, .28f), new Vector3(.12f, .07f, .2f), accent);
                    break;
                case 2: // SMG
                    Shape(PrimitiveType.Cube, "Gövde", model, new Vector3(0, 0, .12f), new Vector3(.11f, .14f, .42f), metal);
                    Shape(PrimitiveType.Cube, "Şarjör", model, new Vector3(0, -.16f, .16f), new Vector3(.06f, .2f, .07f), accent);
                    Shape(PrimitiveType.Cylinder, "Namlu", model, new Vector3(0, .02f, .42f), new Vector3(.05f, .1f, .05f), metal)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case 3: // harpoon rifle
                    Shape(PrimitiveType.Cube, "Gövde", model, new Vector3(0, 0, .2f), new Vector3(.1f, .1f, .6f), wood);
                    Shape(PrimitiveType.Cylinder, "Zıpkın", model, new Vector3(0, .08f, .35f), new Vector3(.03f, .4f, .03f), metal)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Shape(PrimitiveType.Cube, "Uç", model, new Vector3(0, .08f, .78f), new Vector3(.08f, .08f, .12f), accent)
                        .localRotation = Quaternion.Euler(0f, 45f, 0f);
                    break;
                default: // balloon launcher
                    Shape(PrimitiveType.Cylinder, "Tüp", model, new Vector3(0, .04f, .2f), new Vector3(.2f, .3f, .2f), new Color32(235, 120, 200, 255))
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Shape(PrimitiveType.Cylinder, "Ağız", model, new Vector3(0, .04f, .5f), new Vector3(.26f, .04f, .26f), accent)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
            }
            return model;
        }

        private Transform CreateDrop(DropState drop)
        {
            Transform item = Empty(drop.kind.ToString(), root);
            switch (drop.kind)
            {
                case DropKind.Gold:
                    int count = drop.value >= 60 ? 3 : drop.value >= 20 ? 2 : 1;
                    for (int i = 0; i < count; i++)
                        Shape(PrimitiveType.Cylinder, "Altın", item, new Vector3(0, i * .12f, 0), new Vector3(.45f, .03f, .45f), Coin)
                            .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case DropKind.Ammo:
                    Shape(PrimitiveType.Cube, "Mermi kutusu", item, Vector3.zero, new Vector3(.55f, .35f, .4f), new Color32(90, 120, 70, 255));
                    Shape(PrimitiveType.Cube, "Şerit", item, new Vector3(0, .18f, 0), new Vector3(.57f, .06f, .2f), Coin);
                    break;
                case DropKind.Health:
                    Shape(PrimitiveType.Cube, "Kalp", item, Vector3.zero, new Vector3(.5f, .16f, .16f), DropColor(DropKind.Health));
                    Shape(PrimitiveType.Cube, "Kalp", item, Vector3.zero, new Vector3(.16f, .5f, .16f), DropColor(DropKind.Health));
                    break;
                default:
                    Transform gun = CreateGun(item, Mathf.Clamp(drop.value, 0, LighthouseMatch.WeaponCount - 1), 1);
                    gun.localScale = Vector3.one * 1.8f;
                    Shape(PrimitiveType.Cylinder, "Işık", item, new Vector3(0, -.6f, 0), new Vector3(1f, .02f, 1f), DropColor(DropKind.Weapon));
                    break;
            }
            return item;
        }

        private void SyncShots(MatchFrame frame, float dt)
        {
            foreach (ProjectileState shot in frame.projectiles)
            {
                visible.Add(shot.id);
                Vector3 target = Ground(shot.position) + Vector3.up * 1.1f;
                Vector3 velocity = Flat(shot.velocity);
                if (!shotViews.TryGetValue(shot.id, out ShotView view))
                {
                    view = new ShotView { item = Empty("Mermi", root), velocity = velocity };
                    if (shot.weapon == 3)
                        Shape(PrimitiveType.Cube, "Zıpkın", view.item, Vector3.zero, new Vector3(.08f, .08f, .9f), new Color(.85f, .9f, 1f));
                    else if (shot.weapon == 4)
                        Shape(PrimitiveType.Sphere, "Balon", view.item, Vector3.zero, Vector3.one * .45f, new Color32(240, 120, 210, 255));
                    else
                        Shape(PrimitiveType.Cube, "Mermi", view.item, Vector3.zero, new Vector3(.08f, .08f, .35f), new Color(1f, .85f, .4f));
                    view.item.position = target;
                    shotViews.Add(shot.id, view);
                }
                // Extrapolate between 20 Hz snapshots, then pull gently toward the server position.
                view.velocity = velocity;
                Vector3 predicted = view.item.position + view.velocity * dt;
                view.item.position = Vector3.Lerp(predicted, new Vector3(predicted.x, target.y, predicted.z), .5f);
                view.item.position = Vector3.Lerp(view.item.position, target, .15f);
                if (velocity.sqrMagnitude > .01f)
                    view.item.rotation = Quaternion.LookRotation(velocity);
            }

            expired.Clear();
            foreach (var item in shotViews)
                if (!visible.Contains(item.Key))
                    expired.Add(item.Key);
            foreach (int id in expired)
            {
                bool balloon = shotViews[id].item.childCount > 0 && shotViews[id].item.GetChild(0).name == "Balon";
                Burst(shotViews[id].item.position, balloon ? new Color32(240, 120, 210, 255) : new Color(1f, .9f, .6f),
                    balloon ? 26 : 3, balloon ? 6f : 2f, balloon ? .16f : .07f);
                if (balloon)
                    Ring(shotViews[id].item.position - Vector3.up, new Color32(240, 120, 210, 255), 2.6f);
                Retire(shotViews[id].item);
                shotViews.Remove(id);
            }
        }

        private void Burst(Vector3 position, Color color, int count, float speed, float size)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = UnityEngine.Random.onUnitSphere;
                direction.y = Mathf.Abs(direction.y) + .3f;
                Spawn(position, direction * speed * UnityEngine.Random.Range(.4f, 1f), color, size,
                    UnityEngine.Random.Range(.35f, .7f));
            }
        }

        private void Ring(Vector3 position, Color color, float radius)
        {
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI * 2f / 24f;
                Vector3 outward = new Vector3(Mathf.Sin(angle), .15f, Mathf.Cos(angle));
                Spawn(position + outward * .4f, outward * radius * 2.2f, color, .18f, .45f);
            }
        }

        private void Spawn(Vector3 position, Vector3 velocity, Color color, float size, float life)
        {
            if (particles.Count > 260)
                return;
            Transform item = Shape(PrimitiveType.Cube, "Parçacık", root, position, Vector3.one * size, color);
            item.rotation = UnityEngine.Random.rotation;
            item.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particles.Add(new Particle
            {
                item = item, velocity = velocity, life = life, duration = life, size = Vector3.one * size
            });
        }

        private void AddPopup(Vector3 position, string text, Color color, float scale)
        {
            position += new Vector3(UnityEngine.Random.Range(-.3f, .3f), 0f, UnityEngine.Random.Range(-.3f, .3f));
            popups.Add(new Popup { position = position, text = text, color = color, scale = scale });
        }

        private void UpdateEffects(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                Particle particle = particles[i];
                particle.life -= dt;
                if (particle.life <= 0f)
                {
                    Retire(particle.item);
                    particles.RemoveAt(i);
                    continue;
                }
                particle.velocity += Vector3.down * 9f * dt;
                particle.velocity *= 1f - 2f * dt;
                particle.item.position += particle.velocity * dt;
                particle.item.localScale = particle.size * (particle.life / particle.duration);
            }

            for (int i = popups.Count - 1; i >= 0; i--)
            {
                Popup popup = popups[i];
                popup.age += dt;
                popup.position += Vector3.up * 1.6f * dt;
                if (popup.age >= PopupLife * popup.scale)
                    popups.RemoveAt(i);
                else
                    popups[i] = popup;
            }
        }

        private static void PrepareModel(GameObject model, Material skin, float height)
        {
            foreach (Collider collider in model.GetComponentsInChildren<Collider>())
                Object.Destroy(collider);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return;
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                if (skin)
                {
                    Material[] slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = skin;
                    renderer.sharedMaterials = slots;
                }
                if (renderer is SkinnedMeshRenderer animated)
                    animated.updateWhenOffscreen = true;
            }
            if (bounds.size.y <= .001f)
                return;

            float scale = height / Mathf.Max(.01f, bounds.size.y);
            Vector3 pivot = model.transform.position;
            Vector3 floorCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.localScale *= scale;
            model.transform.position = pivot - (floorCenter - pivot) * scale;
        }

        private Transform Shape(PrimitiveType type, string name, Transform parent, Vector3 position,
            Vector3 localScale, Color color)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = localScale;
            Object.Destroy(item.GetComponent<Collider>());

            if (!materials.TryGetValue(color, out Material material))
            {
                material = new Material(shader) { color = color };
                if (material.HasProperty("_Smoothness"))
                    material.SetFloat("_Smoothness", .13f);
                materials.Add(color, material);
            }
            item.GetComponent<Renderer>().sharedMaterial = material;
            return item.transform;
        }

        private Vector3 Ground(Vector2 point)
        {
            Vector3 position = Origin + Flat(point);
            if (groundCollider && groundCollider.Raycast(new Ray(position + Vector3.up * 30f, Vector3.down), out RaycastHit hit, 60f))
                position.y = hit.point.y;
            return position;
        }

        // Sea surface at a match point (bobbers, swimming monsters).
        private static Vector3 Surface(Vector2 point) => Origin + Flat(point) + Vector3.up * SeaLevel;
        private static Vector3 Flat(Vector2 point) => new Vector3(point.x, 0f, point.y);

        private static Transform Empty(string name, Transform parent)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            return item.transform;
        }

        private static void Retire(Transform item)
        {
            item.gameObject.SetActive(false);
            Object.Destroy(item.gameObject);
        }

        public void Dispose()
        {
            Time.timeScale = 1f;
            foreach (Material material in materials.Values)
                Object.Destroy(material);
            Object.Destroy(flashMaterial);
        }
    }
}
