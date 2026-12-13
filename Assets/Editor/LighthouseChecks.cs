using System;
using System.Collections.Generic;
using LighthouseDefense;
using UnityEditor;
using UnityEngine;

// Headless gameplay checks for Fener Nöbeti. Run from the menu, or in batch mode with
// -executeMethod LighthouseChecks.RunAndExit (exit code 0 = all passed).
public static class LighthouseChecks
{
    private const float Step = .05f;
    private static readonly List<string> Failures = new List<string>();

    [MenuItem("Tools/Fener Nöbeti/Run Checks")]
    public static void Run()
    {
        Failures.Clear();
        StartsUnarmed();
        BossHit();
        FistsClearFirstWave();
        ShopOnlyUpgradesOwnedGuns();
        WavesGetHarder();
        EmptyGunPunches();
        PunchingHeroCanWalk();
        SaveRestoresBreak();
        foreach (string failure in Failures)
            Debug.LogError("Lighthouse check FAILED: " + failure);
        Debug.Log(Failures.Count == 0 ? "Lighthouse checks: all passed." : $"Lighthouse checks: {Failures.Count} failed.");
    }

    public static void RunAndExit()
    {
        Run();
        EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            Failures.Add(message);
    }

    private static LighthouseMatch NewSolo(int seed = 7)
    {
        var match = new LighthouseMatch(0, seed);
        match.SetPresent(0, true);
        match.BeginLevel();
        return match;
    }

    // Walks to a gun on the ground, else to the nearest monster, and holds fire (punches while unarmed).
    private static HeroInput Brawler(MatchFrame frame)
    {
        HeroState hero = frame.heroes[0];
        var input = new HeroInput { fire = true, aim = hero.facing };
        DropState gun = frame.drops.Find(drop => drop.kind == DropKind.Weapon);
        MonsterState target = null;
        foreach (MonsterState monster in frame.monsters)
            if (target == null || (monster.position - hero.position).sqrMagnitude < (target.position - hero.position).sqrMagnitude)
                target = monster;
        if (target != null)
            input.aim = (target.position - hero.position).normalized;
        if (gun != null)
            input.move = Vector2.ClampMagnitude(gun.position - hero.position, 1f);
        else if (target != null && (target.position - hero.position).sqrMagnitude > 1.5f * 1.5f)
            input.move = Vector2.ClampMagnitude(target.position - hero.position, 1f);
        if (input.aim.sqrMagnitude < .81f)
            input.aim = Vector2.up;
        return input;
    }

    private static void SkipBreak(LighthouseMatch match)
    {
        for (int i = 0; i < 1000 && match.Frame.phase == MatchPhase.Break; i++)
            match.Tick(Step, default, default);
    }

    private static void StartsUnarmed()
    {
        HeroState hero = NewSolo().Frame.heroes[0];
        Check(hero.weapon == -1, $"hero should start on fists, weapon is {hero.weapon}");
        Check(Array.TrueForAll(hero.levels, level => level == 0), "hero should own no gun at the start");
        Check(!LighthouseMatch.Armed(hero), "Armed() should be false at the start");
    }

    private static void FistsClearFirstWave()
    {
        LighthouseMatch match = NewSolo();
        SkipBreak(match);
        Check(match.Frame.wave == 1 && match.Frame.incoming == 3, $"wave 1 should send 3 monsters, sends {match.Frame.incoming}");
        bool sawGun = false;
        for (int i = 0; i < 2400 && match.Frame.phase == MatchPhase.Wave; i++)
        {
            match.Tick(Step, Brawler(match.Frame), default);
            // A gun dropped next to the hero is picked up in the same tick, so holding one counts too.
            sawGun |= match.Frame.drops.Exists(drop => drop.kind == DropKind.Weapon) || LighthouseMatch.Armed(match.Frame.heroes[0]);
        }
        Check(match.Frame.phase == MatchPhase.Break && match.Frame.wave == 1,
            $"fists should clear wave 1 within 2 minutes, phase {match.Frame.phase}, monsters {match.Frame.monsters.Count}");
        Check(match.Frame.lighthouse > 0, "lighthouse should survive wave 1");
        Check(sawGun, "a gun should drop during wave 1 while the hero is unarmed");
        // The guaranteed gun is lying around after the wave; walking over it arms the hero.
        for (int i = 0; i < 400 && !LighthouseMatch.Armed(match.Frame.heroes[0]); i++)
            match.Tick(Step, Brawler(match.Frame), default);
        Check(LighthouseMatch.Armed(match.Frame.heroes[0]), "hero should pick up the dropped gun");
    }

    private static void ShopOnlyUpgradesOwnedGuns()
    {
        LighthouseMatch match = NewSolo();
        HeroState hero = match.Frame.heroes[0];
        hero.coins = 5000;
        hero.position = new Vector2(4f, -3f);
        match.Tick(Step, new HeroInput { shop = 3 }, default);
        Check(hero.levels[2] == 0, "shop must not sell a gun the hero does not own");
        Check(LighthouseMatch.ShopPrice(hero, 3) < 0, "unowned gun should have no shop price");
        hero.levels[0] = 1;
        hero.magazine[0] = LighthouseMatch.MagazineSize(0, 1);
        int coins = hero.coins;
        match.Tick(Step, new HeroInput { shop = 1 }, default);
        Check(hero.levels[0] == 2 && hero.coins < coins, "shop should upgrade an owned gun and take gold");
    }

    private static void WavesGetHarder()
    {
        LighthouseMatch match = NewSolo();
        var incoming = new List<int>();
        var health = new List<int>();
        for (int wave = 1; wave <= 4; wave++)
        {
            SkipBreak(match);
            incoming.Add(match.Frame.incoming);
            for (int i = 0; i < 40 && match.Frame.monsters.Count == 0; i++)
                match.Tick(Step, default, default);
            health.Add(match.Frame.monsters.Count > 0 ? match.Frame.monsters[0].maxHealth : 0);
            match.Frame.monsters.Clear();
            match.Frame.incoming = 0;
            match.Frame.lighthouse = LighthouseMatch.LighthouseHealth;
            match.Tick(Step, default, default);
        }
        for (int i = 1; i < incoming.Count; i++)
            Check(incoming[i] > incoming[i - 1], $"wave {i + 1} should send more monsters than wave {i}: {string.Join(",", incoming)}");
        Check(health[3] > health[0], $"monster health should grow with the waves: {string.Join(",", health)}");
    }

    private static void BossHit()
    {
        var match = NewSolo();
        SkipBreak(match);
        var hero = match.Frame.heroes[0];
        hero.position = new Vector2(0, -6);
        hero.levels[0] = 1;
        hero.weapon = 0;
        hero.magazine[0] = 5;
        var boss = new MonsterState { id = 999, kind = LighthouseMatch.BossKind,
            position = new Vector2(3, -12), health = 580, maxHealth = 580 };
        match.Frame.monsters.Clear();
        match.Frame.monsters.Add(boss);
        Vector3 feet = new Vector3(3, 0, -12);
        Vector3 camera = new Vector3(1, 2, 4);
        var ray = new Ray(camera, new Vector3(3, 5, -6) - camera);
        Check(LighthouseWorld.TryBossAim(ray, feet, hero.position, out var aim), "high crosshair should target boss");
        Check(!LighthouseWorld.TryBossAim(new Ray(camera, Vector3.right), feet, hero.position, out _),
            "off-target crosshair must not snap to boss");
        match.Tick(Step, new HeroInput { fire = true, aim = aim }, default);
        for (int i = 0; i < 10; i++)
            match.Tick(Step, default, default);
        Check(boss.health < 580, "a shot aimed high on the boss should cause damage");
    }

    private static void EmptyGunPunches()
    {
        LighthouseMatch match = NewSolo();
        SkipBreak(match);
        HeroState hero = match.Frame.heroes[0];
        hero.levels[0] = 1;
        hero.weapon = 0;
        hero.magazine[0] = 0;
        hero.reserve[0] = 0;
        int shots = hero.shots;
        match.Tick(Step, new HeroInput { fire = true, aim = Vector2.up }, default);
        Check(hero.shots == shots, "a gun with no bullets must not shoot");
        Check(hero.motion == HeroMotion.Melee, $"fire with no bullets should punch, motion is {hero.motion}");
    }

    private static void PunchingHeroCanWalk()
    {
        LighthouseMatch match = NewSolo();
        HeroState hero = match.Frame.heroes[0];
        Vector2 start = hero.position;
        // Real frame rate: holding fire with fists must not pin the hero in place.
        for (int i = 0; i < 60; i++)
            match.Tick(1f / 60f, new HeroInput { fire = true, move = Vector2.right, aim = Vector2.right }, default);
        Check((hero.position - start).magnitude > 1f, $"a hero punching while walking should move, moved {(hero.position - start).magnitude:0.00}");
    }

    private static void SaveRestoresBreak()
    {
        LighthouseMatch match = NewSolo();
        SkipBreak(match);
        match.Frame.heroes[0].coins = 123;
        match.Frame.heroes[0].levels[1] = 2;
        string json = JsonUtility.ToJson(match.Frame);
        int wave = match.Frame.wave;

        var loaded = new LighthouseMatch(0, 1);
        loaded.Restore(json);
        Check(loaded.Frame.phase == MatchPhase.Break, $"restored game should start in a break, is {loaded.Frame.phase}");
        Check(loaded.Frame.wave == wave - 1, "a wave saved mid-fight should be played again");
        Check(loaded.Frame.heroes[0].coins == 123 && loaded.Frame.heroes[0].levels[1] == 2, "gold and gun levels should survive a save");
        Check(loaded.Frame.monsters.Count == 0, "restored game should have no monsters");
    }
}
