using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConvoyStageChecks
{
    const string Pending="ConvoyStageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        ConvoyStageSetup.CreateMissingAssets();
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
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("CONVOY_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("CONVOY_STAGES_PLAYMODE_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Run()
    {
        var p1=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P1.asset");
        var p2=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P2.asset");
        Check(p1.formation==p2.formation && p1.stageId!=p2.stageId,"shared definition and distinct stage IDs");
        foreach(var stage in new[]{p1,p2})
        {
            MainBattle.ValidateStage(stage);
            Check(stage.formation.ships.Length==21 && stage.victoryTargetIds.Length==8,"21 ships and 8 objectives");
            Check(stage.planets.Single().center.x==(stage.stageId=="P1" ? 1650300 : 1644380) && stage.planets[0].radius==(stage.stageId=="P1" ? 160830 : 160238),"scaled radius preserves center");
            Check(stage.planets[0].gravitySpeed==.3f && stage.difficulty==1,"gravity and difficulty");
            Check(stage.playerPosition==new Vector2(-22500,22500) && stage.playerHeading==0,"player spawn");
            Check(stage.formation.origin==new Vector2(20500,-20500),"formation origin");
            Check(stage.dropweight.SequenceEqual(new float[]{0,0,0,0,1,0,0}),"tactics weights");
            var store=new InventoryStore(Path.Combine(Application.temporaryCachePath,"convoy-"+Guid.NewGuid()+".json"));
            var b=new GameObject("convoy check").AddComponent<MainBattle>(); b.AutoReturn=false; b.enabled=false;
            try
            {
                b.Initialize(stage,new ShipBuildData(),store,new RewardRandom(()=>.99));
                foreach(var c in b.GetComponentsInChildren<MonoBehaviour>()) if(c is ShipMovement || c is ShipFiringAI || c is ShipSteeringAI) c.enabled=false;
                Check(b.Formation.Ships.Count==22 && b.Formation.Flagships.Length==8 && b.Formation.ProtectionTargets.Length==0,"spawn counts");
                foreach(var data in stage.formation.ships)
                {
                    var ship=b.Formation.Ships[data.instanceId];
                    Check(Vector2.Distance(ship.transform.position,stage.formation.origin+data.position)<.01f,"fixed position");
                    Check(Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,180))<.01f,"heading");
                    Check(ship.GetComponent<ShipMovement>().Velocity==Vector2.zero,"initial speed zero");
                    var ai=ship.GetComponent<ShipSteeringAI>();
                    var settings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",Hidden).GetValue(ai);
                    Check(settings.attackTarget==b.Player.transform && settings.fallback==AIType.AC,"live player anchor and fallback");
                    if(data.major==AIType.DF) Check(settings.escortTarget==b.Formation.Ships[data.escortTargetId].transform && settings.orbitRadius==1000,"DF live escort");
                }
                Check(stage.formation.ships.Where(s=>s.major==AIType.DF).Select(s=>s.escortTargetId).OrderBy(x=>x).SequenceEqual(stage.victoryTargetIds.OrderBy(x=>x)),"escort bijection");
                Sink(b.Formation.Ships[ConvoyStageSetup.ShipId(17)]); b.Tick(0); Check(b.Result==null,"escort loss does not win");
                for(int i=1;i<8;i++) Sink(b.Formation.Ships[ConvoyStageSetup.ShipId(i)]);
                b.Tick(0); Check(b.Result==null,"seven transports do not win");
                Sink(b.Formation.Ships[ConvoyStageSetup.ShipId(8)]); b.Tick(0);
                Check(b.Result!=null && b.Result.outcome==BattleOutcome.Victory && b.RewardsSettled,"all transports victory");
                Check(stage.formation.ships.All(s=>s.instanceId!=null) && stage.victoryTargetIds.Length==8,"source definition retained");
                Debug.Log("CONVOY_STAGE_PASS: "+stage.stageId);
            }
            finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
        }
        string path=AssetDatabase.GetAssetPath(p1); string before=File.ReadAllText(path);
        ConvoyStageSetup.CreateMissingAssets(); Check(File.ReadAllText(path)==before,"idempotent asset setup");
    }
    static void Sink(BattleshipInstance ship)
    {
        var core=ship.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,1e9});
    }
}
