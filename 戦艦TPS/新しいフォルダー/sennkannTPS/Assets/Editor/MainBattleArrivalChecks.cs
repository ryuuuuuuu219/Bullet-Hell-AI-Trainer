using System;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MainBattleArrivalChecks
{
    const string Pending="MainBattleArrivalChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly string[] Bases={"P1","P2","P4","P5L3","P5L4","P5L5","P6L2","P7","PX"};
    static double deadline;static int index,phase,frame;static bool hadSave;static string oldSave;
    static CampaignFleetRegistry registry;static MainBattleArrivalBridge bridge;static FleetManager fleet;static SystemController clock;static EncounterManager encounters;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Hidden).SetValue(o,value);
    static void Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Hidden).Invoke(o,args);
    public static void ConnectScene()
    {
        CampaignFleetChecks.ConnectScene();var map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>();
        if(map.GetComponent<SystemController>()==null)map.gameObject.AddComponent<SystemController>();
        var bridge=map.GetComponent<MainBattleArrivalBridge>();if(bridge==null)bridge=map.gameObject.AddComponent<MainBattleArrivalBridge>();
        bridge.stages=Bases.Select(id=>new MainStageBinding{baseId=id,stage=AssetDatabase.LoadAssetAtPath<StageData>("Assets/Data/Stages/"+id+".asset")}).ToArray();
        Check(bridge.stages.All(s=>s.stage!=null),"all nine stages registered");
        EditorUtility.SetDirty(bridge);EditorSceneManager.SaveScene(map.gameObject.scene);
    }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+600;EditorApplication.update+=Tick;}}
    static void Arrive(string id)
    {
        CampaignFleetRegistry.ParseBase(id,out int planet,out int point);
        Set(fleet,"stationedPlanetID",planet+1);Set(fleet,"stationedLagrangeID",point==0?-1:point);
        Set(fleet,"traveling",true);Set(fleet,"departureDay",clock.currentTime);Set(fleet,"arrivalDay",clock.currentTime+1);
        double arrival=clock.currentTime+1;clock.ScheduleStop(arrival);clock.currentTime=arrival;clock.timeScale=0;clock.Resume();Call(clock,"Update");
        Check(!fleet.IsTraveling && clock.isPaused && bridge.PendingBaseId==id,"scheduled arrival event");
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("MAIN_ARRIVAL_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5||Time.frameCount<frame)return;
        try
        {
            if(bridge==null)
            {
                bridge=UnityEngine.Object.FindFirstObjectByType<MainBattleArrivalBridge>();registry=bridge.GetComponent<CampaignFleetRegistry>();registry.Initialize();CampaignProgressTestScope.Install(registry);fleet=bridge.GetComponent<FleetManager>();clock=bridge.GetComponent<SystemController>();encounters=bridge.GetComponent<EncounterManager>();
                hadSave=PlayerPrefs.HasKey("ShipBuild.Committed.v2");oldSave=PlayerPrefs.GetString("ShipBuild.Committed.v2");Check(ShipBuildStore.TrySave(new ShipBuildData(),out var error),error);clock.StopAt(0);
            }
            if(phase==0)
            {
                string id=Bases[index];Arrive(id);
                var map=bridge.GetComponent<StellarSystemMap>();var position=CampaignFleetRegistry.BasePosition(map,id,clock.currentTime);
                var fixture=new GameObject("Arrival survivor fixture").AddComponent<EnemyFleet>();fixture.fleetName="IP000";fixture.encounterStage=registry.Fleets["IP000"].encounterStage;
                fixture.movementMode=EnemyMovementMode.Stationary;fixture.centerX=position.X;fixture.centerY=position.Y;
                var source=fixture.encounterStage;
                registry.AcceptRetreatResult(fixture,new MainBattleResult{outcome=BattleOutcome.Victory,retreatingShips=new[]{new RetreatShipResult{formationId=source.formation.formationId,instanceId=source.formation.ships[0].instanceId,coreHpRatio=.5f}}});
                Check(registry.RetreatGroups.Single().destinationBaseId==id,"arrival survivor belongs to destination");
                // A same-time encounter defers the queued main battle.
                if(index==0)
                {
                    Set(encounters,"encounterOpen",true);Call(bridge,"Update");Check(MainBattleTransition.Active==null,"wait for same-time encounter");
                    encounters.CloseEncounterWithoutResume();
                }
                Call(bridge,"Update");var battle=MainBattleTransition.Active;Check(battle!=null,bridge.Error??"automatic main battle");
                battle.AutoReturn=false;battle.enabled=false;foreach(var c in battle.GetComponentsInChildren<MonoBehaviour>())if(c is ShipMovement || c is ShipSteeringAI || c is ShipFiringAI)c.enabled=false;
                var expected=bridge.stages.Single(s=>s.baseId==id).stage;
                Check(battle.Formation.FormationId==expected.formation.formationId,"correct stage despite UI selection");
                Check(battle.Formation.Ships.Count==expected.formation.ships.Length+2,"existing fleet plus arrived survivor");
                var added=battle.Formation.Ships.Single(p=>p.Key.StartsWith("retreat_"));Check(Math.Abs(added.Value.CoreHealth/added.Value.CoreHealthLimit-.5)<1e-10,"merged health");
                Check(!bridge.gameObject.activeInHierarchy && clock.isPaused,"map suspended");
                if(index==1){battle.RetreatHeld=true;battle.Tick(10);Check(battle.Result.outcome==BattleOutcome.Retreat,"retreat result");}
                else if(index==2)
                {
                    var core=battle.Player.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
                    Call(battle.Player,"ReceiveSingleSectionHit",core,battle.Player.CoreHealthLimit*2);battle.Tick(0);Check(battle.Result.outcome==BattleOutcome.Defeat,"defeat result");
                }
                else{foreach(var target in battle.Formation.VictoryTargets)target.SetActive(false);battle.Tick(0);Check(battle.Result.outcome==BattleOutcome.Victory,"victory result");}
                battle.Tick(battle.FadeSeconds);battle.ReturnToMap();MainBattleTransition.Debrief.Back();phase=1;frame=Time.frameCount+5;
            }
            else
            {
                if(MainBattleTransition.IsBusy)return;
                Check(registry.RetreatGroups.Count==0 && bridge.PendingBaseId==null && clock.isPaused,"one completion and sortie reset");
                if(index==1||index==2)Check(fleet.DestinationPlanetID==4 && fleet.DestinationLagrangeID==2,"loss/retreat home");
                Check(registry.ProgressError==null && registry.IsBaseCleared(Bases[index])==(index!=1 && index!=2),"only real main victory persists conquest");
                Check(registry.ProgressStore.Load().clearedBases.Contains(Bases[index])==(index!=1 && index!=2),"main callback disk state");
                Debug.Log("MAIN_ARRIVAL_STAGE_PASS: "+Bases[index]);index++;phase=0;
                if(index<Bases.Length)return;
                // Missing stage does not invent a battle or consume state.
                Arrive("P3");Call(bridge,"Update");Check(MainBattleTransition.Active==null && !string.IsNullOrEmpty(bridge.Error) && clock.isPaused,"unregistered main stage blocked");
                // Starting already at the destination emits the same arrival event.
                var map=bridge.GetComponent<StellarSystemMap>();Set(fleet,"currentPosition",CampaignFleetRegistry.BasePosition(map,"P1",clock.currentTime));
                Call(fleet,"OnSortieRequested",1,-1);Check(bridge.PendingBaseId=="P1" && !fleet.IsTraveling,"already-in-radius arrival event");
                Debug.Log("MAIN_ARRIVAL_NINE_STAGES_PASS");Finish(0);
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
