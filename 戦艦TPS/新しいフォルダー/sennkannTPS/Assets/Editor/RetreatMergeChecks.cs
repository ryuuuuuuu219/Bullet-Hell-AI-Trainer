using System;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

public static class RetreatMergeChecks
{
    const string Pending="RetreatMergeChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;static int phase,frame;static string oldSave;static bool hadSave;
    static StellarSystemMap map;static CampaignFleetRegistry registry;static RetreatShipResult survivor;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Hidden).Invoke(o,args);
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        CampaignFleetChecks.ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+300;EditorApplication.update+=Tick;}}
    static StageData Fixture(StageData source,int count,string id)
    {
        var stage=UnityEngine.Object.Instantiate(source);stage.formation=UnityEngine.Object.Instantiate(source.formation);
        stage.planets=Array.Empty<PlanetStageSettings>();stage.halfExtent=30000;stage.formation.formationId=id;stage.formation.origin=Vector2.zero;
        var first=source.formation.ships[0];var type=source.formation.shipTypes[0];
        stage.formation.ships=Enumerable.Range(0,count).Select(i=>new EnemyShipData{instanceId="s"+i,position=new Vector2(1000+50*i,0),steeringSpecified=true,major=AIType.C1,fallback=AIType.C1,attackTargetId="player",fallbackTargetId="player",isFlagship=true}).ToArray();
        stage.formation.shipTypes=Enumerable.Repeat(type,count).ToArray();stage.victoryTargetIds=stage.formation.ships.Select(s=>s.instanceId).ToArray();stage.protectionTargetIds=Array.Empty<string>();stage.Validate();return stage;
    }
    static void UnitChecks(StageData source)
    {
        var incoming=Fixture(source,1,"incoming");
        var row=new RetreatShipResult{formationId="incoming",instanceId="s0",coreHpRatio=.375f};
        var batches=new[]{new RetreatMergeInput{source=incoming,survivors=new[]{row}}};
        try
        {
            foreach(int count in new[]{1,5,6})
            {
                var target=Fixture(source,count,"destination");string before=JsonUtility.ToJson(target.formation);StageData merged=null;
                try
                {
                    bool rejected=false;try{merged=RetreatMergeRuntime.Create(target,batches);}catch(ArgumentException){rejected=true;}
                    if(count==6){Check(rejected,"six overlaps rejected");continue;}
                    Check(!rejected && merged.formation.ships.Length==count+1,"existing ships retained");
                    var extra=merged.formation.ships.Last();Check(extra.position.x==1000+50*count,"+50 correction maximum five");
                    Check(RetreatFormationRuntime.OriginalKey(merged.formation,extra)=="incoming/s0","original identity retained");
                    var health=RetreatFormationRuntime.MapHealth(merged,new[]{row});Check(health[0].instanceId==extra.instanceId,"health mapped to unique battle ID");
                    var subset=RetreatFormationRuntime.CreateEncounter(merged,new[]{row});Check(subset.formation.ships.Length==1,"merged ship can retreat alone");RetreatFormationRuntime.Release(subset);
                    Check(JsonUtility.ToJson(target.formation)==before,"destination unchanged");
                }
                finally{RetreatFormationRuntime.Release(merged);RetreatFormationRuntime.Release(target);}
            }
            foreach(bool planet in new[]{false,true})
            {
                var target=Fixture(source,1,"destination");if(planet)target.planets=new[]{new PlanetStageSettings{center=new Vector2(1050,0),radius=10,gravitySpeed=0}};else target.halfExtent=1025;
                try{bool rejected=false;try{var invalid=RetreatMergeRuntime.Create(target,batches);RetreatFormationRuntime.Release(invalid);}catch(ArgumentException){rejected=true;}Check(rejected,"post-correction planet/bounds rejected");}
                finally{RetreatFormationRuntime.Release(target);}
            }
            Debug.Log("RETREAT_MERGE_PLACEMENT_IDENTITY_PASS");
        }
        finally{RetreatFormationRuntime.Release(incoming);}
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("RETREAT_MERGE_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5||Time.frameCount<frame)return;
        try
        {
            if(phase==0)
            {
                registry=UnityEngine.Object.FindFirstObjectByType<CampaignFleetRegistry>();registry.Initialize();CampaignProgressTestScope.Install(registry);map=registry.GetComponent<StellarSystemMap>();
                var source=registry.Fleets["IP000"].encounterStage;UnitChecks(source);
                hadSave=PlayerPrefs.HasKey("ShipBuild.Committed.v2");oldSave=PlayerPrefs.GetString("ShipBuild.Committed.v2");Check(ShipBuildStore.TrySave(new ShipBuildData(),out var error),error);
                var clock=registry.GetComponent<SystemController>();clock.StopAt(0);
                var origin=CampaignFleetRegistry.BasePosition(map,"P4",0);
                var fixture=new GameObject("P4 arrival fixture").AddComponent<EnemyFleet>();fixture.encounterStage=source;fixture.fleetName="IP000";fixture.movementMode=EnemyMovementMode.Stationary;fixture.centerX=origin.X;fixture.centerY=origin.Y;
                survivor=new RetreatShipResult{formationId=source.formation.formationId,instanceId=source.formation.ships[0].instanceId,coreHpRatio=.375f};
                registry.AcceptRetreatResult(fixture,new MainBattleResult{outcome=BattleOutcome.Victory,retreatingShips=new[]{survivor}});
                Check(registry.RetreatGroups.Single().destinationBaseId=="P4" && registry.RetreatGroups.Single().HasArrived(0),"P4 main-only base accepted and immediate arrival");
                int original=map.p4MainStage.formation.ships.Length;map.StartP4MainBattle();var battle=MainBattleTransition.Active;Check(battle!=null,"P4 transition started");
                battle.AutoReturn=false;battle.enabled=false;foreach(var c in battle.GetComponentsInChildren<MonoBehaviour>())if(c is ShipMovement || c is ShipSteeringAI || c is ShipFiringAI)c.enabled=false;
                Check(battle.Formation.Ships.Count==original+2,"P4 original ships plus merged survivor and player");
                var added=battle.Formation.Ships.Single(p=>p.Key.StartsWith("retreat_"));Check(Math.Abs(added.Value.CoreHealth/added.Value.CoreHealthLimit-.375)<1e-10,"merged health through real main transition");
                foreach(var section in added.Value.GetComponentsInChildren<BattleshipSection>())Check(Math.Abs(section.CurrentHealth/section.MaximumHealth-.375)<1e-10,"merged section HP");
                Call(battle,"Leave",added.Key);Call(battle,"Leave",added.Key);
                foreach(var enemy in battle.Formation.Ships.Where(p=>p.Key!="player"))enemy.Value.gameObject.SetActive(false);
                battle.Tick(0);Check(battle.Result.retreatingShips.Length==1,"no duplicate Leave result");
                var result=battle.Result.retreatingShips[0];Check(result.formationId==survivor.formationId && result.instanceId==survivor.instanceId && result.coreHpRatio==.375f,"original identity returned after merge");
                battle.Tick(battle.FadeSeconds);battle.ReturnToMap();MainBattleTransition.Debrief.Back();phase=1;frame=Time.frameCount+5;
            }
            else
            {
                if(MainBattleTransition.IsBusy)return;
                Check(registry.RetreatGroups.Count==0,"main clear resets merged sortie state");
                Debug.Log("RETREAT_MERGE_MAIN_BATTLE_PASS");Finish(0);
            }
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void Finish(int code)
    {
        if(oldSave!=null){if(hadSave)PlayerPrefs.SetString("ShipBuild.Committed.v2",oldSave);else PlayerPrefs.DeleteKey("ShipBuild.Committed.v2");PlayerPrefs.Save();}
        CampaignProgressTestScope.Cleanup();SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);
    }
}
