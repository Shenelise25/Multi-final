using System;
using System.Collections.Generic;
using UnityEngine;

namespace LighthouseDefense
{
    internal enum MatchPhase { Waiting, Break, Wave, Cleared, Failed, Won }
    internal enum HeroMotion { Idle, Run, Slap, Down, Dash, Jump, Melee, Taunt }
    internal enum DropKind { Gold, Ammo, Weapon, Health }

    [Serializable]
    internal struct HeroInput
    {
        public Vector2 move;
        public Vector2 aim;
        public bool fire;
        public bool revive;
        public bool dash;
        public bool jump;
        public bool melee;
        public bool reload;
        public bool taunt;
        public int select; // 0 = keep, -1 = fists, 1..WeaponCount = switch to that weapon
        public int shop;   // 0 = nothing, see LighthouseMatch.Shop
    }

    [Serializable]
    internal sealed class HeroState
    {
        public Vector2 position;
        public Vector2 facing = Vector2.up;
        public int character;
        public int health = 100;
        public bool present;
        public HeroMotion motion;
        public float actionTime;
        public int action;
        public float dashCooldown;
        public float invulnerable;
        public float airTime;
        public int combo;
        public int taunt;
        public int weapon = -1; // -1 = fists
        public int[] levels = new int[LighthouseMatch.WeaponCount]; // 0 = not owned
        public int[] magazine = new int[LighthouseMatch.WeaponCount];
        public int[] reserve = new int[LighthouseMatch.WeaponCount];
        public float reloadTime;
        public float shotCooldown;
        public int shots;
        public int coins;
        public int pickups;
        public string lastPickup = "";
    }

    [Serializable]
    internal sealed class MonsterState
    {
        public int id;
        public int kind;
        public Vector2 position;
        public int health;
        public int maxHealth;
        public float cooldown;
        public int slams;
    }

    [Serializable]
    internal sealed class DropState
    {
        public int id;
        public DropKind kind;
        public Vector2 position;
        public int value;
    }

    [Serializable]
    internal sealed class ProjectileState
    {
        public int id;
        public int owner;
        public int weapon;
        public Vector2 position;
        public Vector2 velocity;
        public float life;
        public int damage;
        public int pierce;
    }

    [Serializable]
    internal sealed class MatchFrame
    {
        public MatchPhase phase;
        public int level;
        public int wave;
        public int lighthouse;
        public float timer;
        public int incoming;
        public HeroState[] heroes = { new HeroState(), new HeroState() };
        public List<MonsterState> monsters = new List<MonsterState>();
        public List<DropState> drops = new List<DropState>();
        public List<ProjectileState> projectiles = new List<ProjectileState>();
    }

    internal sealed class LighthouseMatch
    {
        public const int WavesPerLevel = 10;
        public const int LighthouseHealth = 220;
        public const int BossKind = 3;
        public const float DashCooldown = .9f;
        public const float ShopRadius = 8f;
        public const int MaxLevel = 3;
        public static readonly string[] LevelNames =
        {
            "Şeker Kıyısı", "Sakız Resifi", "Buzlu Burun", "Mor Sis Limanı", "Günbatımı Feneri"
        };

        // Weapons. Heroes start with bare fists; every gun is dropped by monsters and its reserve is finite.
        // The shop only upgrades guns you already own, sells ammo and repairs the lighthouse.
        public const int WeaponCount = 5;
        public static readonly string[] WeaponNames = { "Tabanca", "Pompalı", "Makineli", "Zıpkın", "Balon topu" };
        public static readonly int[] BaseDamage = { 22, 11, 9, 70, 40 };
        public static readonly int[] Pellets = { 1, 6, 1, 1, 1 };
        public static readonly float[] Spread = { 1.5f, 9f, 4f, 0f, 0f };
        public static readonly float[] Cooldown = { .3f, .75f, .09f, .95f, .85f };
        public static readonly int[] Magazine = { 10, 6, 30, 4, 5 };
        public static readonly float[] ReloadTime = { 1f, 1.5f, 1.7f, 1.9f, 1.8f };
        public static readonly float[] ShotSpeed = { 32f, 26f, 34f, 40f, 17f };
        public static readonly float[] ShotLife = { 1f, .45f, .8f, 1.2f, 1.6f };
        public static readonly int[] Pierce = { 0, 0, 0, 3, 0 };
        public static readonly float[] Splash = { 0f, 0f, 0f, 0f, 2.6f };
        public static readonly int[] BuyCost = { 60, 150, 220, 300, 380 };
        public const int AmmoCost = 40;
        public const int RepairCost = 40;
        public const int RepairAmount = 50;
        public const int ShopAmmo = WeaponCount + 1;
        public const int ShopRepair = WeaponCount + 2;

        public static int UpgradeCost(int weapon, int level) => level * 90 + BuyCost[weapon] / 2;
        public static int MagazineSize(int weapon, int level) => Mathf.RoundToInt(Magazine[weapon] * (1f + .25f * (level - 1)));
        public static int ShotDamage(int weapon, int level) => Mathf.RoundToInt(BaseDamage[weapon] * (1f + .3f * (level - 1)));
        public static int MaxReserve(int weapon, int level) => MagazineSize(weapon, level) * 4;

        // All shores share the island of LighthouseDefense.unity (SM_MainIsland, 44 m radius). Heroes stay
        // inside PlayRadius, monsters swim in from the sea beyond IslandEdge, and nobody walks into the tower.
        // Measured on the scene's island: dry sand ends 17.3-18.5 m from the lighthouse.
        public const float PlayRadius = 17f;
        public const float IslandEdge = 18f;
        private const float SpawnRadius = 46f;
        private const float TowerRadius = 3.4f;
        private const float HeroSpeed = 6.2f;
        private const float DashSpeed = 18f;
        private const float JumpTime = .62f;

        public MatchFrame Frame { get; } = new MatchFrame();
        private readonly System.Random random;
        private int nextId;
        private float spawnTimer;
        private bool bossPending;

        public LighthouseMatch(int hostCharacter, int seed)
        {
            random = new System.Random(seed);
            Frame.heroes[0].character = hostCharacter;
            Frame.heroes[1].character = 1 - hostCharacter;
        }

        public static bool IsBossWave(int wave) => wave > 0 && wave % 5 == 0;
        public static bool NearShop(Vector2 position) => position.sqrMagnitude <= ShopRadius * ShopRadius;
        public static bool Armed(HeroState hero) => hero.weapon >= 0 && hero.weapon < WeaponCount && hero.levels[hero.weapon] > 0;
        public static bool HasAmmo(HeroState hero) => Armed(hero) && hero.magazine[hero.weapon] + hero.reserve[hero.weapon] > 0;

        public void BeginLevel()
        {
            Frame.wave = 0;
            Frame.lighthouse = LighthouseHealth;
            Frame.incoming = 0;
            Frame.monsters.Clear();
            Frame.drops.Clear();
            Frame.projectiles.Clear();
            bossPending = false;
            for (int i = 0; i < Frame.heroes.Length; i++)
                ResetHero(Frame.heroes[i], i);

            StartBreak(15f);
        }

        // Health and position reset every shore; gold and guns stay with the player.
        private static void ResetHero(HeroState hero, int slot)
        {
            hero.health = 100;
            hero.position = new Vector2(slot == 0 ? -2.5f : 2.5f, -5f);
            hero.facing = Vector2.down;
            hero.motion = HeroMotion.Idle;
            hero.actionTime = hero.dashCooldown = hero.invulnerable = hero.airTime = 0f;
            hero.reloadTime = hero.shotCooldown = 0f;
            for (int weapon = 0; weapon < WeaponCount; weapon++)
                if (hero.levels[weapon] > 0)
                    hero.magazine[weapon] = MagazineSize(weapon, hero.levels[weapon]);
        }

        private static void Give(HeroState hero, int weapon)
        {
            hero.levels[weapon] = 1;
            hero.magazine[weapon] = MagazineSize(weapon, 1);
            hero.reserve[weapon] = MagazineSize(weapon, 1) * 2;
        }

        // A slot that gains a player mid-level gets a fresh hero, so a guest can join a solo game at any time.
        public void SetPresent(int slot, bool present)
        {
            HeroState hero = Frame.heroes[slot];
            if (hero.present == present)
                return;
            hero.present = present;
            if (!present)
                return;
            hero.levels = new int[WeaponCount];
            hero.magazine = new int[WeaponCount];
            hero.reserve = new int[WeaponCount];
            hero.coins = 0;
            hero.weapon = -1;
            ResetHero(hero, slot);
        }

        // Loads a frame saved between waves. Monsters, drops and shots are dropped; the break timer restarts.
        public void Restore(string json)
        {
            JsonUtility.FromJsonOverwrite(json, Frame);
            Frame.monsters.Clear();
            Frame.drops.Clear();
            Frame.projectiles.Clear();
            Frame.level = Mathf.Clamp(Frame.level, 0, LevelNames.Length - 1);
            if (Frame.phase == MatchPhase.Wave)
                Frame.wave = Mathf.Max(0, Frame.wave - 1); // a wave saved mid-fight is played again from the start
            if (Frame.phase != MatchPhase.Cleared)
                StartBreak(15f);
            foreach (HeroState hero in Frame.heroes)
            {
                hero.health = Mathf.Max(hero.health, 1);
                hero.motion = HeroMotion.Idle;
                hero.reloadTime = hero.actionTime = 0f;
            }
            Frame.heroes[1].present = false;
        }

        public void Continue()
        {
            if (Frame.phase == MatchPhase.Cleared)
                Frame.level++;
            else if (Frame.phase == MatchPhase.Won)
                Frame.level = 0;
            else if (Frame.phase != MatchPhase.Failed)
                return;

            BeginLevel();
        }

        public void Tick(float dt, HeroInput host, HeroInput guest)
        {
            if (Frame.phase != MatchPhase.Break && Frame.phase != MatchPhase.Wave)
                return;

            UpdateHero(0, host, dt);
            UpdateHero(1, guest, dt);
            UpdateProjectiles(dt);

            if (Frame.phase == MatchPhase.Break)
            {
                Frame.timer = Mathf.Max(0f, Frame.timer - dt);
                if (Frame.timer == 0f)
                    StartWave();
                return;
            }

            if (bossPending)
            {
                bossPending = false;
                SpawnBoss();
            }

            spawnTimer -= dt;
            if (Frame.incoming > 0 && spawnTimer <= 0f)
            {
                Spawn();
                spawnTimer = Mathf.Max(.5f, 1.25f - .055f * Frame.wave - .065f * Frame.level);
            }

            foreach (MonsterState monster in Frame.monsters)
                UpdateMonster(monster, dt);

            if (Frame.lighthouse == 0 || Array.TrueForAll(Frame.heroes, hero => !hero.present || hero.health == 0))
            {
                Frame.phase = MatchPhase.Failed;
                return;
            }

            if (Frame.incoming != 0 || Frame.monsters.Count != 0)
                return;

            if (Frame.wave < WavesPerLevel)
                StartBreak(15f);
            else
                Frame.phase = Frame.level == LevelNames.Length - 1 ? MatchPhase.Won : MatchPhase.Cleared;
        }

        private void StartBreak(float seconds)
        {
            Frame.phase = MatchPhase.Break;
            Frame.timer = seconds;
        }

        private void StartWave()
        {
            Frame.wave++;
            bossPending = IsBossWave(Frame.wave);
            // The very first wave is three slow slimes, beatable with fists; every wave after adds more and tougher.
            Frame.incoming = bossPending ? 2 + Frame.level + Frame.wave / 2
                : Frame.level == 0 && Frame.wave == 1 ? 3 : 3 + Frame.wave + Frame.wave / 2 + 2 * Frame.level;
            spawnTimer = bossPending ? 2f : 0f;
            Frame.phase = MatchPhase.Wave;
        }

        private void UpdateHero(int index, HeroInput input, float dt)
        {
            HeroState hero = Frame.heroes[index];
            HeroState partner = Frame.heroes[1 - index];
            if (!hero.present)
            {
                hero.motion = HeroMotion.Idle;
                return;
            }
            if (hero.health == 0)
            {
                hero.motion = HeroMotion.Down;
                hero.reloadTime = 0f;
                return;
            }

            hero.actionTime = Mathf.Max(0f, hero.actionTime - dt);
            hero.dashCooldown = Mathf.Max(0f, hero.dashCooldown - dt);
            hero.shotCooldown = Mathf.Max(0f, hero.shotCooldown - dt);
            hero.invulnerable = Mathf.Max(0f, hero.invulnerable - dt);
            hero.airTime = Mathf.Max(0f, hero.airTime - dt);
            UpdateReload(hero, dt);
            if (input.shop > 0)
                Shop(hero, input.shop);
            bool canSelect = input.select == -1 ||
                input.select > 0 && input.select <= WeaponCount && hero.levels[input.select - 1] > 0;
            if (canSelect && hero.weapon != input.select - 1 && !(input.select == -1 && hero.weapon == -1))
            {
                hero.weapon = input.select == -1 ? -1 : input.select - 1;
                hero.reloadTime = 0f;
                hero.shotCooldown = Mathf.Max(hero.shotCooldown, .2f);
            }

            Vector2 direction = SanitizeMove(input.move);
            bool moving = direction.sqrMagnitude > .01f;
            if (hero.motion == HeroMotion.Dash && hero.actionTime > 0f)
            {
                hero.position = KeepHeroOnIsland(hero.position + hero.facing * DashSpeed * dt, hero.position);
                PickUp(hero);
                return;
            }

            // Taunts and revive slaps root the hero; a punch only slows them, so holding fire with fists still lets
            // them walk into the fight.
            bool rooted = hero.actionTime > 0f && (hero.motion == HeroMotion.Taunt || hero.motion == HeroMotion.Slap);
            bool punching = hero.actionTime > 0f && hero.motion == HeroMotion.Melee;
            if (moving && hero.motion == HeroMotion.Taunt)
            {
                rooted = false;
                hero.actionTime = 0f;
            }
            // With a gun the hero strafes and always faces the crosshair; with fists they face where they run.
            bool strafing = Armed(hero) && ValidAim(input.aim);
            if (!rooted && strafing)
                hero.facing = input.aim.normalized;
            if (!rooted && moving)
            {
                hero.position = KeepHeroOnIsland(hero.position + direction * HeroSpeed * (punching ? .5f : 1f) * dt, hero.position);
                if (!strafing && !input.fire && !punching)
                    hero.facing = direction.normalized;
            }
            if (!rooted && !punching)
                hero.motion = hero.airTime > 0f ? HeroMotion.Jump : moving ? HeroMotion.Run : HeroMotion.Idle;

            if (input.dash && hero.dashCooldown <= 0f && !rooted)
            {
                if (moving)
                    hero.facing = direction.normalized;
                hero.motion = HeroMotion.Dash;
                hero.action++;
                hero.actionTime = .2f;
                hero.dashCooldown = DashCooldown;
                hero.invulnerable = .3f;
            }
            else if (input.revive && !rooted && partner.present && partner.health == 0 &&
                (partner.position - hero.position).sqrMagnitude <= 2.25f)
            {
                Vector2 towardPartner = (partner.position - hero.position).normalized;
                if (towardPartner.sqrMagnitude > .01f)
                    hero.facing = towardPartner;
                hero.motion = HeroMotion.Slap;
                hero.action++;
                hero.actionTime = .48f;
                partner.health = 45;
                partner.actionTime = 0f;
                partner.invulnerable = 1.5f;
                partner.motion = HeroMotion.Idle;
            }
            else if (input.melee && !rooted && !punching)
            {
                Melee(hero, index);
            }
            else if (input.jump && hero.airTime <= 0f && !rooted && !punching)
            {
                hero.airTime = JumpTime;
                hero.motion = HeroMotion.Jump;
                hero.action++;
            }
            else if (input.taunt && !rooted && !punching && !moving && hero.airTime <= 0f)
            {
                hero.taunt = (hero.taunt + 1) % 4;
                hero.motion = HeroMotion.Taunt;
                hero.action++;
                hero.actionTime = 1.6f;
            }

            if (input.reload)
                StartReload(hero);
            if (input.fire && !rooted && !punching && hero.motion != HeroMotion.Dash)
            {
                // No gun, or a gun with no bullets left at all: the fire button throws punches.
                if (HasAmmo(hero))
                    Fire(hero, index, input.aim);
                else if (hero.actionTime <= 0f)
                {
                    if (ValidAim(input.aim))
                        hero.facing = input.aim.normalized;
                    Melee(hero, index);
                }
            }
            PickUp(hero);
        }

        private static void StartReload(HeroState hero)
        {
            if (!Armed(hero))
                return;
            int weapon = hero.weapon;
            int size = MagazineSize(weapon, hero.levels[weapon]);
            if (hero.reloadTime > 0f || hero.magazine[weapon] >= size || hero.reserve[weapon] == 0)
                return;
            hero.reloadTime = ReloadTime[weapon];
        }

        private static void UpdateReload(HeroState hero, float dt)
        {
            if (hero.reloadTime <= 0f)
                return;
            hero.reloadTime = Mathf.Max(0f, hero.reloadTime - dt);
            if (hero.reloadTime > 0f || !Armed(hero))
                return;
            int weapon = hero.weapon;
            int missing = Mathf.Min(MagazineSize(weapon, hero.levels[weapon]) - hero.magazine[weapon], hero.reserve[weapon]);
            hero.reserve[weapon] -= missing;
            hero.magazine[weapon] += missing;
        }

        // Shop next to the lighthouse: 1..WeaponCount upgrade a gun you own, then ammo, then repair. Guns are never
        // sold here; they only drop from monsters.
        public static int ShopPrice(HeroState hero, int item)
        {
            if (item >= 1 && item <= WeaponCount)
            {
                int weapon = item - 1;
                int level = hero.levels[weapon];
                return level > 0 && level < MaxLevel ? UpgradeCost(weapon, level) : -1;
            }
            return item == ShopAmmo ? AmmoCost : item == ShopRepair ? RepairCost : -1;
        }

        private void Shop(HeroState hero, int item)
        {
            int price = ShopPrice(hero, item);
            if (!NearShop(hero.position) || price < 0 || hero.coins < price)
                return;
            if (item == ShopRepair && Frame.lighthouse >= LighthouseHealth)
                return;
            hero.coins -= price;
            if (item == ShopAmmo)
            {
                RefillAmmo(hero, 1f);
            }
            else if (item == ShopRepair)
            {
                Frame.lighthouse = Mathf.Min(LighthouseHealth, Frame.lighthouse + RepairAmount);
            }
            else
            {
                int weapon = item - 1;
                hero.levels[weapon]++;
                hero.magazine[weapon] = MagazineSize(weapon, hero.levels[weapon]);
            }
        }

        private static void RefillAmmo(HeroState hero, float share)
        {
            for (int weapon = 0; weapon < WeaponCount; weapon++)
            {
                int level = hero.levels[weapon];
                if (level == 0)
                    continue;
                int max = MaxReserve(weapon, level);
                hero.reserve[weapon] = Mathf.Min(max, hero.reserve[weapon] + Mathf.CeilToInt(max * share));
            }
        }

        private void Fire(HeroState hero, int owner, Vector2 aim)
        {
            int weapon = hero.weapon;
            if (hero.shotCooldown > 0f || hero.reloadTime > 0f)
                return;
            if (hero.magazine[weapon] == 0)
            {
                StartReload(hero);
                return;
            }
            if (!ValidAim(aim))
                aim = hero.facing;
            aim.Normalize();
            hero.facing = aim;
            hero.magazine[weapon]--;
            hero.shotCooldown = Cooldown[weapon];
            hero.shots++;
            Vector2 muzzle = hero.position + aim * .8f;
            int damage = ShotDamage(weapon, hero.levels[weapon]);
            for (int i = 0; i < Pellets[weapon]; i++)
            {
                float angle = Pellets[weapon] > 1
                    ? (i - (Pellets[weapon] - 1) * .5f) * Spread[weapon] / 2f + (float)(random.NextDouble() * 4 - 2)
                    : (float)(random.NextDouble() * 2 - 1) * Spread[weapon];
                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * aim;
                Frame.projectiles.Add(new ProjectileState
                {
                    id = ++nextId, owner = owner, weapon = weapon, position = muzzle,
                    velocity = direction * ShotSpeed[weapon], life = ShotLife[weapon], damage = damage,
                    pierce = Pierce[weapon]
                });
            }
            if (hero.magazine[weapon] == 0)
                StartReload(hero);
        }

        // Punch, punch, kick: a short cone in front of the hero that shoves monsters back.
        private void Melee(HeroState hero, int owner)
        {
            hero.combo = (hero.combo + 1) % 3;
            hero.motion = HeroMotion.Melee;
            hero.action++;
            hero.actionTime = hero.combo == 2 ? .5f : .34f;
            int damage = hero.combo == 2 ? 30 : 16;
            for (int m = Frame.monsters.Count - 1; m >= 0; m--)
            {
                Vector2 offset = Frame.monsters[m].position - hero.position;
                float reach = Frame.monsters[m].kind == BossKind ? 3.6f : 2.3f;
                if (offset.sqrMagnitude > reach * reach || Vector2.Dot(offset.normalized, hero.facing) < .2f)
                    continue;
                Damage(m, damage, offset.normalized * (hero.combo == 2 ? 3.5f : 1.5f), Frame.heroes[owner]);
            }
        }

        public static bool ValidAim(Vector2 aim) =>
            !float.IsNaN(aim.x) && !float.IsNaN(aim.y) && !float.IsInfinity(aim.x) && !float.IsInfinity(aim.y) &&
            aim.sqrMagnitude > .81f && aim.sqrMagnitude < 1.21f;

        private void UpdateProjectiles(float dt)
        {
            for (int i = Frame.projectiles.Count - 1; i >= 0; i--)
            {
                ProjectileState shot = Frame.projectiles[i];
                shot.life -= dt;
                Vector2 start = shot.position;
                shot.position += shot.velocity * dt;
                bool spent = shot.life <= 0f;
                for (int m = Frame.monsters.Count - 1; m >= 0 && !spent; m--)
                {
                    MonsterState monster = Frame.monsters[m];
                    float radius = monster.kind == BossKind ? 2f : monster.kind == 2 ? .95f : .7f;
                    if (DistanceToSegment(monster.position, start, shot.position) > radius)
                        continue;
                    HeroState shooter = Frame.heroes[shot.owner];
                    if (Splash[shot.weapon] > 0f)
                    {
                        Explode(monster.position, Splash[shot.weapon], shot.damage, shooter);
                        spent = true;
                        break;
                    }
                    Damage(m, shot.damage, shot.velocity.normalized * .35f, shooter);
                    spent = shot.pierce-- <= 0;
                }
                if (spent)
                    Frame.projectiles.RemoveAt(i);
            }
        }

        private void Explode(Vector2 centre, float radius, int damage, HeroState shooter)
        {
            for (int m = Frame.monsters.Count - 1; m >= 0; m--)
            {
                Vector2 offset = Frame.monsters[m].position - centre;
                if (offset.sqrMagnitude <= radius * radius)
                    Damage(m, damage, offset.normalized * .8f, shooter);
            }
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(point, a + ab * t);
        }

        private void Damage(int index, int damage, Vector2 push, HeroState shooter)
        {
            MonsterState monster = Frame.monsters[index];
            monster.health -= damage;
            if (monster.health > 0)
            {
                monster.position += push * (monster.kind == BossKind ? .1f : 1f);
                monster.cooldown = Mathf.Max(monster.cooldown, .2f);
                return;
            }

            Frame.monsters.RemoveAt(index);
            bool boss = monster.kind == BossKind;
            shooter.coins += boss ? 60 : monster.kind == 2 ? 8 : 3;
            Vector2 place = Vector2.ClampMagnitude(monster.position, PlayRadius - .5f);
            if (boss)
            {
                Drop(DropKind.Weapon, place + Vector2.right, RandomWeapon(true));
                Drop(DropKind.Gold, place - Vector2.right, 80);
                Drop(DropKind.Ammo, place + Vector2.up, 1);
                return;
            }
            // While someone still fights with bare fists guns drop often, and the last monster of a wave always
            // leaves one behind if none is lying around.
            bool unarmed = Array.Exists(Frame.heroes, hero => hero.present && Array.TrueForAll(hero.levels, level => level == 0));
            bool waveOver = Frame.incoming == 0 && Frame.monsters.Count == 0;
            if (unarmed && waveOver && !Frame.drops.Exists(drop => drop.kind == DropKind.Weapon))
            {
                Drop(DropKind.Weapon, place, 0);
                return;
            }
            double roll = random.NextDouble();
            float tank = monster.kind == 2 ? 2f : 1f;
            if (roll < (unarmed ? .25 : .04 * tank))
                Drop(DropKind.Weapon, place, unarmed ? 0 : RandomWeapon(false));
            else if (roll < .10 * tank)
                Drop(DropKind.Health, place, 30);
            else if (roll < .24 * tank)
                Drop(DropKind.Ammo, place, 1);
            else if (roll < .55 * tank)
                Drop(DropKind.Gold, place, monster.kind == 2 ? 20 : 8);
        }

        // Better guns unlock as the game goes on: early waves drop pistols and shotguns, bosses drop the best one so far.
        private int RandomWeapon(bool boss)
        {
            int tier = Mathf.Min(WeaponCount, 2 + (Frame.level * WavesPerLevel + Frame.wave) / 6);
            return boss ? Mathf.Max(1, tier - 1 - random.Next(2)) : random.Next(tier);
        }

        private void Drop(DropKind kind, Vector2 position, int value)
        {
            if (Frame.drops.Count >= 16)
                return;
            Frame.drops.Add(new DropState { id = ++nextId, kind = kind, position = position, value = value });
        }

        private void PickUp(HeroState hero)
        {
            for (int i = Frame.drops.Count - 1; i >= 0; i--)
            {
                DropState drop = Frame.drops[i];
                if ((drop.position - hero.position).sqrMagnitude > 1.6f)
                    continue;
                switch (drop.kind)
                {
                    case DropKind.Gold:
                        hero.coins += drop.value;
                        hero.lastPickup = $"+{drop.value} altın";
                        break;
                    case DropKind.Ammo:
                        RefillAmmo(hero, .5f);
                        hero.lastPickup = "+Mermi";
                        break;
                    case DropKind.Health:
                        if (hero.health >= 100)
                            continue;
                        hero.health = Mathf.Min(100, hero.health + drop.value);
                        hero.lastPickup = $"+{drop.value} can";
                        break;
                    case DropKind.Weapon:
                        int weapon = Mathf.Clamp(drop.value, 0, WeaponCount - 1);
                        if (hero.levels[weapon] == 0)
                        {
                            Give(hero, weapon);
                            hero.weapon = weapon;
                            hero.reloadTime = 0f;
                            hero.lastPickup = WeaponNames[weapon] + "!";
                        }
                        else
                        {
                            hero.reserve[weapon] = Mathf.Min(MaxReserve(weapon, hero.levels[weapon]),
                                hero.reserve[weapon] + MagazineSize(weapon, hero.levels[weapon]) * 2);
                            hero.lastPickup = WeaponNames[weapon] + " mermisi";
                        }
                        break;
                }
                hero.pickups++;
                Frame.drops.RemoveAt(i);
            }
        }

        private static Vector2 SanitizeMove(Vector2 input)
        {
            if (float.IsNaN(input.x) || float.IsNaN(input.y) ||
                float.IsInfinity(input.x) || float.IsInfinity(input.y))
                return Vector2.zero;

            return Vector2.ClampMagnitude(new Vector2(Mathf.Clamp(input.x, -1f, 1f),
                Mathf.Clamp(input.y, -1f, 1f)), 1f);
        }

        private static Vector2 KeepHeroOnIsland(Vector2 point, Vector2 previous)
        {
            point = Vector2.ClampMagnitude(point, PlayRadius);
            if (point.sqrMagnitude >= TowerRadius * TowerRadius)
                return point;

            Vector2 outward = point.sqrMagnitude > .001f ? point.normalized : previous.normalized;
            return outward * TowerRadius;
        }

        private MonsterState NewMonster(int kind, int health)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            return new MonsterState
            {
                id = ++nextId,
                kind = kind,
                position = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * SpawnRadius,
                health = health,
                maxHealth = health
            };
        }

        private void Spawn()
        {
            // Fast bats join from wave 3 and tanky skeletons from wave 5 (from the start on later shores).
            bool late = Frame.level > 0;
            int kind = (late || Frame.wave >= 5) && random.NextDouble() < .1 + .02 * Frame.wave + .04 * Frame.level ? 2 :
                (late || Frame.wave >= 3) && random.NextDouble() < .35 ? 1 : 0;
            float scale = 1f + .08f * (Frame.wave - 1) + .45f * Frame.level;
            Frame.monsters.Add(NewMonster(kind, Mathf.RoundToInt((kind == 2 ? 70 : kind == 1 ? 24 : 34) * scale)));
            Frame.incoming--;
        }

        private void SpawnBoss()
        {
            Frame.monsters.Add(NewMonster(BossKind,
                420 + 160 * Frame.level + (Frame.wave == WavesPerLevel ? 220 : 0)));
        }

        private void UpdateMonster(MonsterState monster, float dt)
        {
            bool boss = monster.kind == BossKind;
            HeroState target = null;
            float bestDistance = boss ? 7f * 7f : monster.kind == 2 ? 2.4f * 2.4f : 4.2f * 4.2f;
            foreach (HeroState hero in Frame.heroes)
            {
                float distance = (hero.position - monster.position).sqrMagnitude;
                if (!hero.present || hero.health == 0 || distance >= bestDistance)
                    continue;
                bestDistance = distance;
                target = hero;
            }

            Vector2 goal = target == null ? Vector2.zero : target.position;
            float reach = target == null ? TowerRadius + (boss ? 1.6f : .3f) : boss ? 2.4f : 1.04f;
            monster.cooldown -= dt;
            if ((goal - monster.position).sqrMagnitude > reach * reach)
            {
                // Monsters cross a 44 m island, so they move faster than on the old small arena.
                float speed = (boss ? 1.9f : monster.kind == 1 ? 4.8f : monster.kind == 2 ? 2.4f : 3.4f) +
                    .1f * Frame.level + .035f * Frame.wave;
                monster.position = Vector2.MoveTowards(monster.position, goal, speed * dt);
                return;
            }

            if (monster.cooldown > 0f)
                return;

            if (boss)
            {
                // Ground slam: hurts every grounded hero close to the boss; a well-timed jump dodges it.
                monster.cooldown = 2.2f;
                monster.slams++;
                int slam = 18 + 2 * Frame.level;
                foreach (HeroState hero in Frame.heroes)
                    if ((hero.position - monster.position).sqrMagnitude <= 3.4f * 3.4f && hero.airTime <= 0f)
                        Hurt(hero, slam);
                if (target == null)
                    Frame.lighthouse = Mathf.Max(0, Frame.lighthouse - slam);
                return;
            }

            monster.cooldown = monster.kind == 1 ? .8f : 1.2f;
            int damage = (monster.kind == 2 ? 12 : 6) + Frame.level + Frame.wave / 3;
            if (target == null)
                Frame.lighthouse = Mathf.Max(0, Frame.lighthouse - damage);
            else
                Hurt(target, damage);
        }

        private static void Hurt(HeroState hero, int damage)
        {
            if (!hero.present || hero.health == 0 || hero.invulnerable > 0f)
                return;
            hero.health = Mathf.Max(0, hero.health - damage);
            if (hero.health == 0)
            {
                hero.motion = HeroMotion.Down;
                hero.action++;
            }
        }
    }
}
