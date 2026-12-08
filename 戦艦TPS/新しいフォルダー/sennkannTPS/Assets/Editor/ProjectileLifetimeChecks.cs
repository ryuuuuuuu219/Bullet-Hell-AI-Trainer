using System;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ProjectileLifetimeChecks
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const string Pending = "ProjectileLifetimeChecks.Pending";
    static BattleshipInstance source, enemy, ally;
    static BattleshipProjectile shell, missile, blast;
    static int phase, startFrame;
    static double deadline;
    static object Call(object obj, string name, params object[] args)
        => obj.GetType().GetMethod(name, Hidden).Invoke(obj, args);
    static void Set(object obj, string name, object value)
        => obj.GetType().GetField(name, Hidden).SetValue(obj, value);
    static void Check(bool value, string label) { if (!value) throw new Exception(label); }
    static BattleshipInstance Ship(bool friend, Vector2 position)
        => (BattleshipInstance)typeof(PenetrationV2Checks).GetMethod("Ship", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { friend, position });
    public static void RunInPlayMode()
    {
        if (PlayerSettings.productName != "AYBSPhase16Validation") throw new Exception("Use isolated validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending, true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update -= Tick;
        if (!SessionState.GetBool(Pending, false)) return;
        deadline = EditorApplication.timeSinceStartup + 120;
        EditorApplication.update += Tick;
    }
    static BattleshipProjectile Shot(BattleshipInstance owner, Vector2 position, string kind)
    {
        var shot = new GameObject("Lifetime regression projectile").AddComponent<BattleshipProjectile>();
        shot.gameObject.AddComponent<LineRenderer>();
        shot.transform.position = position;
        Set(shot, "owner", owner); Set(shot, "kind", Enum.Parse(typeof(BattleshipProjectile).GetField("kind", Hidden).FieldType, kind));
        Set(shot, "direction", Vector2.right); Set(shot, "speed", 1f);
        Set(shot, "radius", 1f); Set(shot, "power", 100d); Set(shot, "penetration", 100d);
        Set(shot, "explosionRadius", 0d); Set(shot, "fixedAimPoint", (Vector2?)new Vector2(100, 0));
        Set(shot, "effects", new ProjectileEffectSettings { hitSample = () => 0 });
        Call(shot, "EnsureFlight");
        return shot;
    }
    static object Flight(BattleshipProjectile shot) => typeof(BattleshipProjectile).GetField("flight", Hidden).GetValue(shot);
    static void Tick()
    {
        EditorApplication.isPaused = false; EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Lifetime check timeout");
            if (!Application.isPlaying || Time.frameCount < 4) return;
            if (phase == 0)
            {
                source = Ship(false, new Vector2(-100, 0));
                enemy = Ship(true, new Vector2(100, 0));
                ally = Ship(false, new Vector2(50, 0));
                shell = Shot(source, Vector2.zero, "SmallGun");
                missile = Shot(source, new Vector2(0, -100), "AntiShipMissile");
                blast = Shot(source, new Vector2(0, -200), "SmallGun");
                blast.enabled = false;
                Call(source, "Die");
                Check(!source.IsAlive, "source defeated");
                // Protection-test ships retain their object; remove it as a normal combat death does.
                UnityEngine.Object.Destroy(source.gameObject);
                phase = 1; startFrame = Time.frameCount; return;
            }
            if (Time.frameCount < startFrame + 3) return;
            Check(source == null, "source object destroyed");
            Check(shell != null && shell.transform.position.x > 0, "shell continues through Update after owner destruction");
            Check(missile != null && missile.transform.position.x > 0, "missile continues without owner reference");
            var enemyPart = enemy.GetComponentsInChildren<BattleshipSection>()[1];
            var allyPart = ally.GetComponentsInChildren<BattleshipSection>()[1];
            double enemyHP = enemyPart.CurrentHealth, allyHP = allyPart.CurrentHealth;
            Call(shell, "Advance", 110f);
            Check(enemyPart.CurrentHealth < enemyHP, $"posthumous AP damages enemy: HP={enemyPart.CurrentHealth}/{enemyHP}, pos={shell.transform.position}, alive={enemy.IsAlive}, attached={enemyPart.IsAttached}, faction={Flight(shell).GetType().GetProperty("SourceFriend", Hidden).GetValue(Flight(shell))}");
            Check(allyPart.CurrentHealth == allyHP, "posthumous AP preserves friendly immunity");
            var enemyShot = Shot(enemy, new Vector2(0, 300), "SmallGun");
            var allyShot = Shot(ally, new Vector2(0, 400), "SmallGun");
            var contact = blast.GetComponent<ProjectileContact>();
            Check((bool)Call(contact, "CanContact", Flight(enemyShot)), "posthumous projectile can intercept opposing shot");
            Check(!(bool)Call(contact, "CanContact", Flight(allyShot)), "same faction shots do not intercept");
            var blastEnemy = Ship(true, new Vector2(0, 500));
            var blastAlly = Ship(false, new Vector2(0, 500));
            var hitPart = blastEnemy.GetComponentsInChildren<BattleshipSection>()[1];
            var safePart = blastAlly.GetComponentsInChildren<BattleshipSection>()[1];
            enemyHP = hitPart.CurrentHealth; allyHP = safePart.CurrentHealth;
            var flight = Flight(blast);
            Set(flight, "Position", new Vector2(-5, 500)); Set(flight, "BlastRadius", 20f);
            Set(flight, "Affect", BattleshipProjectile.Affect.HE);
            Call(flight, "Finish", 100d);
            Check(hitPart.CurrentHealth < enemyHP, "posthumous HE damages enemy");
            Check(safePart.CurrentHealth == allyHP, "posthumous HE preserves friendly immunity");
            Debug.Log("PROJECTILE_LIFETIME_PLAYMODE_PASS: survival, movement, AP, HE, allegiance, interception, missile.");
            Finish(0);
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    {
        SessionState.SetBool(Pending, false); EditorApplication.update -= Tick; EditorApplication.Exit(code);
    }
}
