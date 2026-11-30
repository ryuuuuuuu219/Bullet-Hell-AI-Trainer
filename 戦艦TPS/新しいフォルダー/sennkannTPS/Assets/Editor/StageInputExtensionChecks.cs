using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StageInputExtensionChecks
{
    const string Pending="StageInputExtensionChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        StageDataSetup.CreateMissingAssets();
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
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("STAGE_INPUT_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("STAGE_INPUT_EXTENSIONS_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Run()
    {
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        var build=new ShipBuildData {coreHPSettingID=2};
        Check(build.TurretHP==400,"legacy default turret HP");
        var legacy=JsonUtility.FromJson<ShipBuildData>(JsonUtility.ToJson(build).Replace("\"turretHPOverride\":0.0,","").Replace("\"turretHPOverride\":0,",""));
        Check(legacy.TurretHP==400,"legacy missing HP override");
        foreach(var value in new[]{-1d,double.NaN,double.PositiveInfinity,double.NegativeInfinity})
        { build.turretHPOverride=value; Check(!build.Validate(out _),"invalid override rejected"); }
        foreach(var hp in new[]{1000d,5000d})
        {
            build.turretHPOverride=hp;
            Check(build.TryCreateConstructionSnapshot(out var saved,out _) && saved.TurretHP==hp,"construction snapshot HP roundtrip");
            var ship=ShipBuilder.Build(saved,material,Vector2.zero,0,false,false);
            try
            {
                Check(ship.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret).All(s=>s.CurrentHealth==hp),"runtime turret HP override");
                var target=new GameObject("fallback target"); target.transform.position=new Vector3(1000,0,0);
                try
                {
                    var ai=ship.GetComponent<ShipSteeringAI>() ?? ship.gameObject.AddComponent<ShipSteeringAI>();
                    ai.Configure(new ShipSteeringSettings {major=AIType.C1,fallback=AIType.BS,fallbackTarget=target.transform}); ai.Tick(.1f);
                    Check(ai.UsingFallback && ai.ActiveType==AIType.BS && !ai.MissingTarget,"lost primary switches to BS");
                    Check(ship.GetComponent<ShipMovement>().Command==ShipThrottle.AheadSlow,"BS throttle");
                    Check(ai.BroadsideTurning && ship.GetComponent<ShipMovement>().TurnInput!=0,"BS broadside turns");
                    target.SetActive(false); ai.Tick(.1f);
                    Check(ai.MissingTarget && ship.GetComponent<ShipMovement>().Command==ShipThrottle.Stop,"missing fallback stops");
                }
                finally { UnityEngine.Object.DestroyImmediate(target); }
            }
            finally { UnityEngine.Object.DestroyImmediate(ship.gameObject); }
        }
        UnityEngine.Object.DestroyImmediate(material);
        Debug.Log("STAGE_INPUT_HP_BS_PASS");
        var original=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset");
        Check(original.difficulty==1,"legacy asset difficulty remains one"); original.Validate();
        var stage=UnityEngine.Object.Instantiate(original);
        try
        {
            foreach(var bad in new[]{0,-1,10001})
            {
                stage.difficulty=bad; bool rejected=false;
                try { stage.Validate(); } catch(ArgumentException) { rejected=true; }
                Check(rejected,"invalid difficulty rejected");
            }
            foreach(var difficulty in new[]{1,3,4,5,6,10000})
            {
                stage.difficulty=difficulty; stage.Validate();
                var json=JsonUtility.ToJson(stage); var roundtrip=ScriptableObject.CreateInstance<StageData>();
                JsonUtility.FromJsonOverwrite(json,roundtrip); Check(roundtrip.difficulty==difficulty,"difficulty JSON roundtrip"); UnityEngine.Object.DestroyImmediate(roundtrip);
                VerifyReward(stage);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(stage); }
        Debug.Log("STAGE_INPUT_DIFFICULTY_REWARD_PASS");
    }
    static void VerifyReward(StageData stage)
    {
        // Drop succeeds, choose equipment family 6, then a nonzero normal sample; skip tactics.
        double[] values={0,.9,.51,.5,0,.99}; int cursor=0;
        var store=new InventoryStore(Path.Combine(Application.temporaryCachePath,"stage-input-"+Guid.NewGuid()+".json"));
        var b=new GameObject("difficulty reward check").AddComponent<MainBattle>(); b.AutoReturn=false; b.enabled=false;
        try
        {
            b.Initialize(stage,new ShipBuildData(),store,new RewardRandom(()=>values[cursor++]));
            var victim=b.Formation.Ships["miner-01"];
            var core=victim.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
            typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(victim,new object[]{core,1e9});
            b.Tick(0);
            Check(b.RewardsSettled,"reward settlement");
            var actual=store.Load().items.Where(i=>i.kind==OwnedItemKind.Equipment && i.family==6).Last();
            var expected=RewardRandom.Format(250+Math.Min(750,Math.Sqrt(2*Math.Log(2))*187.5*Math.Pow(1+.00021*stage.difficulty,.8)));
            Check(actual.performance.Single().value==expected,"stage difficulty reaches saved equipment reward: "+stage.difficulty);
            Check(cursor==6,"deterministic reward draws");
        }
        finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
    }
}
