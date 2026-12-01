using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

public static class CampaignProgressTestScope
{
    static string path;
    public static void Install(CampaignFleetRegistry registry)
    {
        path=Path.Combine(Application.temporaryCachePath,"b24-progress-test-"+Guid.NewGuid().ToString("N")+".json");
        registry.ProgressStore=new CampaignProgressStore(path);registry.ReloadProgress();
    }
    public static void Cleanup(){if(path!=null && File.Exists(path))File.Delete(path);path=null;}
}
public static class CampaignProgressChecks
{
    const string Pending="CampaignProgressChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        MainBattleArrivalChecks.ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+240;EditorApplication.update+=Tick;}}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("PROGRESS_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5)return;
        try
        {
            var registry=UnityEngine.Object.FindFirstObjectByType<CampaignFleetRegistry>();registry.Initialize();CampaignProgressTestScope.Install(registry);
            var store=registry.ProgressStore;Check(!registry.IsBaseCleared("P1"),"fresh campaign");
            var defense=registry.mapFleets.fleets.First(e=>e.baseId=="P1" && e.movementMode=="CircularDefense");
            registry.Fleets[defense.fleetId].GetComponent<EngageCollider>().encounterEnabled=false;
            Check(!registry.IsBaseCleared("P1") && !File.Exists(store.PathName),"sortie defeat does not persist conquest");
            registry.CompleteBaseBattle("P1",new MainBattleResult{outcome=BattleOutcome.Retreat});
            Check(registry.Fleets[defense.fleetId].GetComponent<EngageCollider>().encounterEnabled && !registry.IsBaseCleared("P1"),"retreat restores temporary defeat only");
            registry.CompleteBaseBattle("P2",new MainBattleResult{outcome=BattleOutcome.Defeat});Check(!registry.IsBaseCleared("P2"),"defeat not conquest");
            registry.CompleteBaseBattle("P1",new MainBattleResult{outcome=BattleOutcome.Victory});
            Check(registry.ProgressError==null && registry.IsBaseCleared("P1") && new CampaignProgressStore(store.PathName).Load().clearedBases.SequenceEqual(new[]{"P1"}),"clear persisted and independently loaded");
            registry.ResetSortie();registry.ReloadProgress();
            foreach(var e in registry.mapFleets.fleets.Where(e=>e.baseId=="P1"))Check(!registry.Fleets[e.fleetId].GetComponent<EngageCollider>().encounterEnabled,"cleared attack/defense remain disabled after reset/reload");
            Check(registry.ipFleets.fleets.All(e=>registry.Fleets[e.code].GetComponent<EngageCollider>().encounterEnabled),"all IP remain available");
            var clock=registry.GetComponent<SystemController>();clock.StopAt(0);var map=registry.GetComponent<StellarSystemMap>();var player=registry.GetComponent<FleetManager>();var center=CampaignFleetRegistry.BasePosition(map,"P1",0);
            void Set(string name,object value)=>typeof(FleetManager).GetField(name,Hidden).SetValue(player,value);
            Set("traveling",true);Set("departurePosition",center+new Position2D(.5,0));Set("arrivalPosition",center-new Position2D(.5,0));Set("departureDay",0d);Set("arrivalDay",5d);
            registry.PlanAttacks();Check(registry.mapFleets.fleets.Where(e=>e.baseId=="P1").All(e=>!registry.Fleets[e.fleetId].GetComponent<EngageCollider>().encounterEnabled),"cleared attack cannot relaunch");Set("traveling",false);
            var fixture=new GameObject("Progress retreat fixture").AddComponent<EnemyFleet>();fixture.fleetName="IP000";fixture.encounterStage=registry.Fleets["IP000"].encounterStage;fixture.movementMode=EnemyMovementMode.Stationary;fixture.centerX=center.X;fixture.centerY=center.Y;
            var source=fixture.encounterStage;registry.AcceptRetreatResult(fixture,new MainBattleResult{outcome=BattleOutcome.Victory,retreatingShips=new[]{new RetreatShipResult{formationId=source.formation.formationId,instanceId=source.formation.ships[0].instanceId,coreHpRatio=.5f}}});
            Check(registry.RetreatGroups.Single().destinationBaseId!="P1","cleared base excluded from retreat destinations");
            registry.CompleteBaseBattle("P1",new MainBattleResult{outcome=BattleOutcome.Victory});Check(store.Load().clearedBases.Length==1,"duplicate completion idempotent");
            Check(map.GetComponentsInChildren<StageManager>().Single(s=>s.planetID==1 && s.lagrangeID==-1).progress==StageProgress.Cleared,"map progress display");
            string valid=File.ReadAllText(store.PathName);File.WriteAllText(store.PathName,"{\"version\":999,\"clearedBases\":[]}");
            registry.CompleteBaseBattle("P2",new MainBattleResult{outcome=BattleOutcome.Victory});
            Check(registry.ProgressError!=null && !registry.IsBaseCleared("P2") && File.ReadAllText(store.PathName).Contains("999"),"unsupported save not overwritten");
            File.WriteAllText(store.PathName,valid);registry.RetryProgressSave();
            Check(registry.ProgressError==null && store.Load().clearedBases.SequenceEqual(new[]{"P1","P2"}),"pending clear retries after storage recovery");
            foreach(string invalid in new[]{"{}","{\"version\":1,\"clearedBases\":[\"P3\"]}","{\"version\":1,\"clearedBases\":[\"P1\",\"P1\"]}"})
            {
                File.WriteAllText(store.PathName,invalid);bool rejected=false;try{store.Load();}catch(Exception){rejected=true;}Check(rejected,"invalid save rejected");
            }
            Debug.Log("CAMPAIGN_PERMANENT_PROGRESS_PASS");Finish(0);
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void Finish(int code){CampaignProgressTestScope.Cleanup();SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
