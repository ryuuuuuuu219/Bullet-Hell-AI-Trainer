using System;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEngine;

public static class MvpWeaponCatalogChecks
{
    public static void RunInPlayMode()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        SessionState.SetBool("Phase10.Pending", true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] private static void Install()
    {
        EditorApplication.update -= Tick;
        if (SessionState.GetBool("Phase10.Pending", false)) EditorApplication.update += Tick;
    }
    private static void Tick()
    {
        EditorApplication.isPaused = false; EditorApplication.QueuePlayerLoopUpdate();
        if (!Application.isPlaying || Time.frameCount < 3) return;
        EditorApplication.update -= Tick; SessionState.SetBool("Phase10.Pending", false);
        try { Run(); BeamWeaponChecks.Run(); PenetrationV2Checks.Run(); ScriptRegressionChecks.RunEffectsChecks();
            Debug.Log("PHASE10_PLAYMODE_PASS"); EditorApplication.Exit(0); }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool value, string label) { if (!value) throw new Exception(label); }
    private static void Near(double value, double expected, string label)
        => Check(Math.Abs(value - expected) < .0001, $"{label}: {value} != {expected}");
    private static object Field(object obj, string name) => obj.GetType().GetField(name).GetValue(obj);

    [MenuItem("戦艦TPS/検証/MVP兵装データ（工程05）")]
    public static void Run()
    {
        Check(MvpWeaponCatalog.Entries.Select(d => (d.Family, d.CatalogId)).Distinct().Count() == 6, "family and catalogue ID uniquely identify MVP weapons");
        Check(MvpWeaponCatalog.Get(0).Family == MvpWeaponCatalog.Get(1).Family &&
            MvpWeaponCatalog.Get(1).CatalogId == 8 && MvpWeaponCatalog.Entries.Where(d=>d.LocalId!=1).All(d=>d.CatalogId==0),
            "initial catalogue IDs and unified cannon family");
        double[,] expected = { {20,2,300,5000,2,5,0,1.1}, {50,5,450,8000,3.5,12,0,1.2},
            {200,3,300,10000,5,10,1,1.2}, {5,.1,500,2000,.4,.2,0,1} };
        for (int id = 0; id < 4; id++)
        {
            var d = MvpWeaponCatalog.Get(id);
            double[] actual = { d.Power, d.Penetration, d.Speed, d.Range, d.ReloadSeconds, d.Heat, d.Em, d.CoreMultiplier };
            for (int i = 0; i < actual.Length; i++) Near(actual[i], expected[id,i], $"catalog {id} field {i}");
            Check(d.ShotCount == 1 && d.BaseHitCoefficient == 1, "MVP single shot and H=1");
            Check(!d.BaseSpreadDegrees.HasValue && !d.TargetCategories.HasValue, "unspecified values remain unspecified");
        }
        Near(MvpWeaponCatalog.Get(2).ExplosionRadius, 300, "missile blast radius");
        Near(MvpWeaponCatalog.Get(2).DistanceLifetime.Value, 10000, "missile distance lifetime");
        Near(MvpWeaponCatalog.Get(2).MissileTurnSpeed, 35, "missile turn cap");
        Near(MvpWeaponCatalog.Get(2).NavigationConstant, 2.8, "missile navigation");
        Near(MvpWeaponCatalog.ComposeSpread(3, 4), 4.6, "add base full angle and same-weapon count");
        bool rejected = false;
        try { MvpWeaponCatalog.Get(6); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "unknown local ID rejected");
        var invalid = new ShipBuildData(); invalid.weaponIDs[0] = 6;
        Check(!invalid.Validate(out _), "construction uses catalogue ID validation");
        if (Application.isPlaying) { CheckConstructionAndProjectiles(); CheckCannonModes(); }
        Debug.Log("MVP_WEAPON_CATALOG_PASS: fixed definitions, unknown IDs, spread composition and unspecified fields.");
    }

    private static void CheckCannonModes()
    {
        var data = DuelSandbox.TestDesign();
        data.weaponCounts = new[] { 1,1,1,1,0,0,0 };
        data.cannonModes = new[] { CannonMode.Railgun, CannonMode.Railgun, CannonMode.Powder, CannonMode.Railgun };
        var old = data.Snapshot(); old.cannonModes = null;
        Check(old.Validate(out _) && old.GetCannonMode(0) == CannonMode.Powder, "missing old-save modes default to powder");
        var invalid = data.Snapshot(); invalid.cannonModes[2] = CannonMode.Railgun;
        Check(!invalid.Validate(out _), "missile rail mode rejected");
        invalid.cannonModes = new CannonMode[1]; Check(!invalid.Validate(out _), "short mode array rejected");
        invalid.cannonModes = new CannonMode[4]; invalid.cannonModes[0] = (CannonMode)99;
        Check(!invalid.Validate(out _), "unknown mode rejected");
        bool hadSave = PlayerPrefs.HasKey(ShipBuildStore.Key);
        string previousSave = PlayerPrefs.GetString(ShipBuildStore.Key);
        var material = new Material(Shader.Find("Battleship/TilingTest"));
        BattleshipInstance ship = null;
        try
        {
            Check(ShipBuildStore.TrySave(data, out _), "mode save");
            Check(ShipBuildStore.TryLoad(out var loaded, out _), "mode load");
            Check(loaded.GetCannonMode(0) == CannonMode.Railgun && loaded.GetCannonMode(3) == CannonMode.Railgun, "saved modes retained");
            ship = ShipBuilder.Build(loaded, material, new Vector2(30000,30000), 0, false, false, true);
            data.cannonModes[0] = CannonMode.Powder;
            Check(ship.ConstructionSnapshot.GetCannonMode(0) == CannonMode.Railgun, "mode snapshot isolated");
            var mounts = ship.GetComponentsInChildren<BattleshipSection>().Where(s => s.Role == BattleshipSectionRole.Turret);
            foreach (var mount in mounts)
            {
                var weapon = typeof(BattleshipSection).GetProperty("ConstructionWeapon", Hidden).GetValue(mount);
                var definition = (MvpWeaponDefinition)Field(weapon, "Definition");
                bool rail = definition.LocalId != 2;
                Check(mount.CannonMode == (rail ? CannonMode.Railgun : CannonMode.Powder), "mode reaches mount");
                Near((float)Field(weapon,"Power"), definition.Power, "mode preserves power");
                Near((float)Field(weapon,"Interval"), definition.ReloadSeconds, "mode preserves reload");
                foreach (bool active in new[] { false,true })
                foreach (float em in new[] {0f,50f,100f,150f})
                foreach (string method in new[] { "TickManualWeapon", "TickAutomaticWeapon" })
                {
                    typeof(BattleshipInstance).GetField("empActive", Hidden).SetValue(ship, active);
                    typeof(BattleshipInstance).GetField("emAccumulation", Hidden).SetValue(ship, (double)em);
                    // Stationary targets are alive but have movement/automatic firing disabled.
                    weapon.GetType().GetField("Timer").SetValue(weapon, 0f);
                    object[] args = method == "TickManualWeapon" ? new object[] {.1f,null,null} : new object[] {.1f,ship.GetComponent<ShipFiringAI>()};
                    typeof(BattleshipSection).GetMethod(method, Hidden).Invoke(mount,args);
                    Near((float)Field(weapon,"Timer"), .1f * (rail && active ? 1-Mathf.Clamp(em,0,100)/100f : 1), "EMP reload " + method);
                }
            }
            Debug.Log("CANNON_MODE_PASS: save/load, legacy default, invalid inputs, snapshot, mount modes, unchanged performance, manual/automatic EMP boundaries");
        }
        finally
        {
            if (hadSave) PlayerPrefs.SetString(ShipBuildStore.Key, previousSave); else PlayerPrefs.DeleteKey(ShipBuildStore.Key);
            PlayerPrefs.Save();
            if (ship != null) UnityEngine.Object.DestroyImmediate(ship.gameObject);
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    private static void CheckConstructionAndProjectiles()
    {
        var material = new Material(Shader.Find("Battleship/TilingTest"));
        var projectileRoot = new GameObject("Catalogue projectiles");
        BattleshipInstance ship = null;
        try
        {
            var data = new ShipBuildData { referenceSections = 12,
                weaponIDs = new[] {0,1,2,3,0,-1,-1}, weaponCounts = new[] {1,2,2,2,1,0,0} };
            data.armor[0].count = 4;
            ship = ShipBuilder.Build(data, material, new Vector2(15000,15000), 0, false, false, true);
            var mounts = ship.GetComponentsInChildren<BattleshipSection>().Where(s => s.Role == BattleshipSectionRole.Turret).ToArray();
            var getWeapon = typeof(BattleshipSection).GetProperty("ConstructionWeapon", Hidden);
            var fire = typeof(BattleshipProjectile).GetMethod("Fire", BindingFlags.Static | BindingFlags.NonPublic);
            var runtime = mounts.Select(s => getWeapon.GetValue(s)).ToArray();
            Check(runtime.Length == 8, "fixture mounts exist");
            for (int i = 0; i < mounts.Length; i++)
            {
                var w = runtime[i];
                var d = (MvpWeaponDefinition)Field(w, "Definition");
                Check(ReferenceEquals(d, MvpWeaponCatalog.Get(d.LocalId)), "runtime shares immutable definition");
                Near((float)Field(w, "Interval"), d.ReloadSeconds, "reload from catalogue");
                Near((float)Field(w, "Timer"), d.ReloadSeconds, "initially loaded");
                Near((float)Field(w, "Spread"), .8, "same-weapon mounted count, including duplicate slots");
                Near((float)Field(w, "Power"), d.Power, "nonrandom power");
                var effect = (ProjectileEffectSettings)Field(w, "Effects");
                Near(effect.heat, d.Heat, "heat from catalogue"); Near(effect.em, d.Em, "EM from catalogue");
                fire.Invoke(null, new object[] { mounts[i], w, Vector2.right, (Vector2?)new Vector2(20000,15000), projectileRoot.transform });
            }
            var bullets = projectileRoot.GetComponentsInChildren<BattleshipProjectile>();
            Check(bullets.Length == 8, "each mount produced a projectile");
            foreach (var bullet in bullets)
            {
                var d = bullet.WeaponDefinition;
                Check(d != null, "projectile retains definition");
                Near(bullet.Penetration, d.Penetration, "projectile penetration from catalogue");
                Near((float)typeof(BattleshipProjectile).GetField("speed", Hidden).GetValue(bullet), d.Speed, "projectile speed");
                var effect = (ProjectileEffectSettings)typeof(BattleshipProjectile).GetField("effects", Hidden).GetValue(bullet);
                Near(effect.heat, d.Heat, "projectile heat"); Near(effect.em, d.Em, "projectile EM");
            }
            var firstEffects = (ProjectileEffectSettings)Field(runtime[0], "Effects"); firstEffects.heat = 999;
            Check(((ProjectileEffectSettings)Field(runtime[1], "Effects")).heat != 999, "mount effects isolated");
            Check(((ProjectileEffectSettings)typeof(BattleshipProjectile).GetField("effects", Hidden).GetValue(bullets[0])).heat != 999,
                "launched effects are a snapshot");
            Debug.Log("MVP_WEAPON_PIPELINE_PASS: build -> mount -> projectile, duplicate slots, penetration/heat/EM, independent state.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(projectileRoot);
            if (ship != null) UnityEngine.Object.DestroyImmediate(ship.gameObject);
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
