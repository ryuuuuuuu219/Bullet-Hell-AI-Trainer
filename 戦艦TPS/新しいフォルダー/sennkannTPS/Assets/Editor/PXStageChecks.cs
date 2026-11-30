using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PXStageChecks
{
    const string Pending="PXStageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        PXStageSetup.CreateMissingAssets();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("PX_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("PX_STAGE_PLAYMODE_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Run()
    {
        Check((int)ShipType.PXFastGunboat==20 && (int)ShipType.LongRangeGunboat==21 && (int)ShipType.MissileDestroyer==22,"unique permanent IDs");
        foreach(var asset in AssetDatabase.FindAssets("t:StageData",new[]{StageDataSetup.Folder}))
            AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(asset)).Validate();
        // Recheck all P5 runtime paths after migrating the mistaken ID assignment.
        typeof(P5StageChecks).GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/PX.asset");MainBattle.ValidateStage(stage);
        var design=stage.formation.presets.Single().Resolve();
        Check(design.seed==233 && design.triangleStart && design.startAngle==270 && design.referenceSections==36,"triangle generation settings");
        Check(design.weaponCounts.SequenceEqual(new[]{0,4,0,6,0,0,0}) && design.armor.Select(a=>a.count).SequenceEqual(new[]{16,5,5}),"weapons and armor");
        Check(design.baseSpeed==600 && design.baseTurnSpeed==50 && design.TurretHP==400,"equipment and HP");
        Check(stage.planets.Length==0 && stage.difficulty==6 && stage.dropweight.SequenceEqual(new float[]{1,1,0,0,0,0,0}),"stage planet and reward settings");
        Check(stage.playerPosition==new Vector2(0,-25000) && stage.playerHeading==90,"player spawn");
        var store=new InventoryStore(Path.Combine(Application.temporaryCachePath,"px-"+Guid.NewGuid()+".json"));
        var b=new GameObject("PX check").AddComponent<MainBattle>();b.AutoReturn=false;b.enabled=false;
        try
        {
            b.Initialize(stage,new ShipBuildData(),store,new RewardRandom(()=>.99));
            foreach(var c in b.GetComponentsInChildren<MonoBehaviour>()) if(c is ShipMovement || c is ShipFiringAI || c is ShipSteeringAI) c.enabled=false;
            Check(b.Formation.Ships.Count==2 && b.Formation.Flagships.Length==1 && b.Formation.VictoryTargets.Length==1,"single flagship");
            var ship=b.Formation.Ships["PX_Ship_001"];
            Check((Vector2)ship.transform.position==Vector2.zero && Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,270))<.01,"ship spawn");
            Check(ship.CoreHealth==2000 && ship.LivingTurretCount==10,"generated triangle core and turrets");
            var parts=ship.GetComponentsInChildren<BattleshipSection>();
            Check(parts.Where(p=>p.Role==BattleshipSectionRole.Turret).All(p=>p.CurrentHealth==400),"turret HP");
            Check(parts.Where(p=>p.Role==BattleshipSectionRole.Armor).All(p=>p.CurrentHealth==100),"armor HP");
            var ai=ship.GetComponent<ShipSteeringAI>();
            var settings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",Hidden).GetValue(ai);
            Check(settings.major==AIType.TOr && settings.fallback==AIType.C1 && settings.orbitRadius==3000 && settings.attackTarget==b.Player.transform && settings.fallbackTarget==b.Player.transform,"live AI targets");
            ai.Tick(.1f);Check(ship.GetComponent<ShipMovement>().Command==ShipThrottle.AheadFull,"TOr full ahead");
            var core=parts.Single(p=>p.Role==BattleshipSectionRole.Core);
            typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,1999d});b.Tick(.1f);
            Check(b.Result==null && !ship.GetComponent<ShipMovement>().exitAtBoundary,"low HP does not retreat");
            typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,1d});b.Tick(0);
            Check(b.Result.outcome==BattleOutcome.Victory && b.RewardsSettled,"flagship kill victory");
        }
        finally {UnityEngine.Object.DestroyImmediate(b.gameObject);}
    }
}
