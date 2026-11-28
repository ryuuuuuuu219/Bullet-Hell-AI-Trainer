using System;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEngine;

public static class StatusEffectChecks
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
    static void Near(double actual, double expected, string label)
    { if (Math.Abs(actual - expected) > .001) throw new Exception($"{label}: {actual} != {expected}"); }
    static void Check(bool value, string label) { if (!value) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/ShipConstruction.unity");
        SessionState.SetBool("StatusChecks.Pending", true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update -= Tick;
        if (SessionState.GetBool("StatusChecks.Pending", false)) EditorApplication.update += Tick;
    }
    static void Tick()
    {
        EditorApplication.isPaused = false; EditorApplication.QueuePlayerLoopUpdate();
        if (!Application.isPlaying || Time.frameCount < 3) return;
        EditorApplication.update -= Tick; SessionState.SetBool("StatusChecks.Pending", false);
        try
        {
            Run(); MvpWeaponCatalogChecks.Run(); BeamWeaponChecks.Run();
            PenetrationV2Checks.Run(); ScriptRegressionChecks.Run(); ScriptRegressionChecks.RunEffectsChecks();
            Debug.Log("PHASE11_STATUS_REGRESSION_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void Run()
    {
        var material = new Material(Shader.Find("Battleship/TilingTest"));
        var data = DuelSandbox.TestDesign();
        data.weaponCounts = new[] {1,1,1,1,1,1,0};
        data.referenceSections = 8;
        data.cannonModes = new[] {CannonMode.Powder,CannonMode.Railgun,CannonMode.Powder,CannonMode.Powder};
        var ship = ShipBuilder.Build(data, material, Vector2.zero, 0, false, false, true);
        var other = ShipBuilder.Build(data, material, Vector2.zero, 0, false, false, true);
        try
        {
            int rolls = 0;
            typeof(BattleshipInstance).GetField("IgnitionRoll", Hidden).SetValue(ship, (Func<float>)(() => { rolls++; return 1; }));
            double max = ship.CoreHealthLimit;
            Call(ship, "AccumulateImpact", 100d, 100d);
            Check(!ship.FireActive && !ship.EmpActive, "100 is below activation threshold");
            Call(ship, "AccumulateImpact", 100d, 100d);
            Near(ship.HeatAccumulation,150,"heat cap"); Check(ship.FireActive && ship.EmpActive,"activation");
            Call(ship,"TickStatus",1d); Near(ship.CoreHealth,max,"no early tick");
            Call(ship,"AccumulateImpact",5d,0d);
            Call(ship,"TickStatus",1d); Near(ship.CoreHealth,max-max*.029,"reheat does not reset tick timer");
            Near(rolls,3,"two powder mounts plus magazine; exclude rail, missile and beams");
            Call(ship,"TickStatus",10d); Check(ship.FireActive,"fire persists below 100");
            Call(ship,"TickStatus",40d);
            Near(ship.HeatAccumulation,0,"heat recovery"); Near(ship.EmAccumulation,0,"EM recovery");
            Check(!ship.FireActive && !ship.EmpActive,"status recovery");
            var core = ship.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
            var parts = ship.GetComponentsInChildren<BattleshipSection>().Where(s=>s.IsAttached).ToArray();
            var hp = parts.Select(s=>s.CurrentHealth).ToArray();
            var distances = parts.Select(s=>Vector2.Distance(core.WorldCenter,s.WorldCenter)).ToArray();
            double otherHp = other.CoreHealth;
            Call(ship,"ApplyIgnition",core.WorldCenter,1d);
            for(int i=0;i<parts.Length;i++) Near(parts[i].CurrentHealth,hp[i]-(distances[i]<=3?1/Math.Max(1,distances[i]):0),"ignition distance and radius");
            Near(other.CoreHealth,otherHp,"overlapping other ship unaffected");
            Near(ship.HeatAccumulation,0,"ignition adds no heat"); Near(ship.EmAccumulation,0,"ignition adds no EM");
            var armor = parts.First(s=>s.Role==BattleshipSectionRole.Armor);
            armor.ArmorThickness = 10;
            foreach(var mode in new[]{ArmorMode.Basic,ArmorMode.AntiEM})
            foreach(var affect in new[]{BattleshipProjectile.Affect.AP,BattleshipProjectile.Affect.Photon,
                BattleshipProjectile.Affect.Plasma,BattleshipProjectile.Affect.Electron,BattleshipProjectile.Affect.Neutron})
            {
                armor.Mode=mode;
                object[] args={1d,100d,armor.WorldCenter,Vector2.right,Vector2.left,null,affect,true,null};
                typeof(BattleshipSection).GetMethod("HitEffect",Hidden).Invoke(armor,args);
                double expected=mode==ArmorMode.AntiEM && affect!=BattleshipProjectile.Affect.AP?15:10;
                Near(armor.LastEffectiveArmor,expected,"AEM energy armor multiplier");
                if(affect!=BattleshipProjectile.Affect.Electron) Near((double)args[1],100-expected,"remaining penetration");
            }
            double beforeIgnition=ship.CoreHealth;
            typeof(BattleshipInstance).GetField("IgnitionRoll",Hidden).SetValue(ship,(Func<float>)(()=>0));
            Call(ship,"AccumulateImpact",150d,0d);
            Call(ship,"TickStatus",2d);
            Check(ship.CoreHealth < beforeIgnition-max*.028,"successful rolls apply ignition damage");
            Near(other.CoreHealth,otherHp,"actual ignition rolls cannot damage other ship");
            Debug.Log("STATUS_EFFECTS_PASS: activation, timer, decay, recovery, eligible ignition rolls, self-only center-distance blast.");
        }
        finally { UnityEngine.Object.DestroyImmediate(ship.gameObject); UnityEngine.Object.DestroyImmediate(other.gameObject); UnityEngine.Object.DestroyImmediate(material); }
    }
}
