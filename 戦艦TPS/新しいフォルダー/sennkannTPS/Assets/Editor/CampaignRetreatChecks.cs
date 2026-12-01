using System;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

public static class CampaignRetreatChecks
{
    const string Pending="CampaignRetreatChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;static int phase,frame;static string oldSave;static bool hadSave;
    static CampaignFleetRegistry registry;static EncounterBattleBridge bridge;static SystemController clock;static EncounterManager manager;
    static CampaignFleetRegistry.RetreatGroup group;static Position2D previousPosition;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Set(object o,string f,object v)=>o.GetType().GetField(f,Hidden).SetValue(o,v);
    static object Call(object o,string m,params object[] args)=>o.GetType().GetMethod(m,Hidden).Invoke(o,args);
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        CampaignFleetChecks.ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+300;EditorApplication.update+=Tick;}}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("RETREAT_MAP_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5||Time.frameCount<frame)return;
        try
        {
            if(phase==0)
            {
                var immediate=new CampaignRetreatRoute(new Position2D(0,0),10,t=>new Position2D(.3,0));
                Check(immediate.ArrivalDay==10 && immediate.PositionAt(10).X==.3,"inclusive immediate arrival");
                var route=new CampaignRetreatRoute(new Position2D(0,0),0,t=>new Position2D(1,.01*t));
                Check(Math.Abs(route.PositionAt(0).X-.3)<1e-12,"head start");
                var p=route.PositionAt(2);Check(p.Y>0,"pursues moving target");
                Check((route.PositionAt(2.01)-p).Length<=.001000001,"speed bound");
                var backwards=route.PositionAt(.5);var independent=new CampaignRetreatRoute(new Position2D(0,0),0,t=>new Position2D(1,.01*t));
                Check((backwards-independent.PositionAt(.5)).Length<1e-12,"query order independent");
                route.EnsureThrough(20);Check(route.ArrivalDay<20,"arrival detected");
                registry=UnityEngine.Object.FindFirstObjectByType<CampaignFleetRegistry>();registry.Initialize();CampaignProgressTestScope.Install(registry);
                bridge=registry.GetComponent<EncounterBattleBridge>();manager=registry.GetComponent<EncounterManager>();clock=registry.GetComponent<SystemController>();clock.StopAt(0);
                hadSave=PlayerPrefs.HasKey("ShipBuild.Committed.v2");oldSave=PlayerPrefs.GetString("ShipBuild.Committed.v2");
                Check(ShipBuildStore.TrySave(new ShipBuildData(),out string error),error);
                var source=registry.Fleets["IP000"].encounterStage;
                var fixture=new GameObject("Retreat source fixture").AddComponent<EnemyFleet>();fixture.fleetName="IP000";fixture.encounterStage=source;
                fixture.movementMode=EnemyMovementMode.Stationary;fixture.centerX=20;fixture.centerY=20;
                var survivor=new RetreatShipResult{formationId=source.formation.formationId,instanceId=source.formation.ships[0].instanceId,coreHpRatio=.375f};
                registry.AcceptRetreatResult(fixture,new MainBattleResult{outcome=BattleOutcome.Victory,retreatingShips=new[]{survivor}});
                group=registry.RetreatGroups.Single();
                Check(clock.currentTime==0 && Math.Abs((group.fleet.PositionAt(0)-fixture.PositionAt(0)).Length-.3)<1e-10,"head start without clock advance");
                var map=registry.GetComponent<StellarSystemMap>();
                double chosen=(CampaignFleetRegistry.BasePosition(map,group.destinationBaseId,0)-fixture.PositionAt(0)).Length;
                Check(registry.mapFleets.fleets.All(e=>(CampaignFleetRegistry.BasePosition(map,e.baseId,0)-fixture.PositionAt(0)).Length>=chosen-1e-10),"nearest enemy base");
                var player=registry.GetComponent<FleetManager>();var contact=group.fleet.PositionAt(.5);
                Set(player,"traveling",true);Set(player,"departurePosition",contact-new Position2D(.1,0));Set(player,"arrivalPosition",contact+new Position2D(.1,0));Set(player,"departureDay",0d);Set(player,"arrivalDay",1d);
                var args=new object[]{group.fleet,0d,1d,0d};Check((bool)Call(manager,"TryFindContact",args),"retreat contact solver");
                Set(player,"traveling",false);
                Set(manager,"encounteredEnemy",group.fleet);Set(manager,"encounterOpen",true);
                Check(bridge.TryBegin(),bridge.Error);
                var battle=MainBattleTransition.Active;battle.AutoReturn=false;battle.enabled=false;
                foreach(var c in battle.GetComponentsInChildren<MonoBehaviour>())if(c is ShipMovement || c is ShipSteeringAI || c is ShipFiringAI)c.enabled=false;
                Check(battle.Formation.Ships.Count==2,"only survivor plus player");
                var ship=battle.Formation.Ships[survivor.instanceId];Check(Math.Abs(ship.CoreHealth/ship.CoreHealthLimit-.375)<1e-10,"transition restores HP");
                Call(battle,"Leave",survivor.instanceId);battle.Tick(0);
                Check(battle.Result.outcome==BattleOutcome.Victory && battle.Result.retreatingShips.Length==1,"repeat retreat result");
                previousPosition=group.fleet.PositionAt(0);battle.Tick(battle.FadeSeconds);battle.ReturnToMap();MainBattleTransition.Debrief.Back();phase=1;frame=Time.frameCount+5;
            }
            else
            {
                if(MainBattleTransition.IsBusy)return;Call(bridge,"Update");
                Check(bridge.Error==null && !manager.IsEncounterOpen,"bridge handles retreat result");
                Check(clock.currentTime==0 && registry.RetreatGroups.Count==1,"repeated retreat replaces old group without time advance");
                var next=registry.RetreatGroups.Single();Check(next!=group && next.survivors[0].coreHpRatio==.375f,"identity and damage retained");
                Check(Math.Abs((next.fleet.PositionAt(0)-previousPosition).Length-.3)<1e-10,"second head start");
                registry.ResetSortie();Check(registry.RetreatGroups.Count==0,"sortie clears retreats");
                Debug.Log("RETREAT_MAP_PURSUIT_REENCOUNTER_PASS");Finish(0);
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
