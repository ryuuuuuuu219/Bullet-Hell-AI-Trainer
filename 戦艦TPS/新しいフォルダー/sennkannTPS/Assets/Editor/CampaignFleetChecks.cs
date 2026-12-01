using System;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CampaignFleetChecks
{
    const string Pending="CampaignFleetChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Hidden).SetValue(o,value);
    public static void ConnectScene()
    {
        EncounterBattleChecks.ConnectScene();
        var map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>();
        var registry=map.GetComponent<CampaignFleetRegistry>();if(registry==null)registry=map.gameObject.AddComponent<CampaignFleetRegistry>();
        registry.mapFleets=AssetDatabase.LoadAssetAtPath<B24MapFleetCatalog>(B24MapFleetImporter.Output);
        registry.ipFleets=AssetDatabase.LoadAssetAtPath<IPFleetCatalog>(IPFormationImporter.CatalogPath);
        registry.stages=map.GetComponent<EncounterBattleBridge>().stages;
        EditorUtility.SetDirty(registry);EditorSceneManager.SaveScene(map.gameObject.scene);
    }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;}}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("CAMPAIGN_FLEETS_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5)return;
        try{Run();Debug.Log("CAMPAIGN_FLEETS_PLAYMODE_PASS");Finish(0);}catch(Exception e){Debug.LogException(e);Finish(1);}
    }
    static void Run()
    {
        var registry=UnityEngine.Object.FindFirstObjectByType<CampaignFleetRegistry>();registry.Initialize();registry.Initialize();CampaignProgressTestScope.Install(registry);
        var map=registry.GetComponent<StellarSystemMap>();var clock=registry.GetComponent<SystemController>();var player=registry.GetComponent<FleetManager>();
        Check(registry.Fleets.Count==215 && registry.GetComponentsInChildren<EnemyFleet>().Length==215,"215 registered once");
        Check(registry.Fleets.Values.Count(f=>f.GetComponent<EngageCollider>().encounterEnabled)==194,"174 IP + 20 defense, attacks dormant");
        foreach(var e in registry.mapFleets.fleets)
        {
            var fleet=registry.Fleets[e.fleetId];Check(fleet.encounterStage==e.stage,"direct stage link");
            if(e.movementMode!="CircularDefense")continue;
            foreach(double day in new[]{0d,123d,5000d})
            {
                var relative=fleet.PositionAt(day)-CampaignFleetRegistry.BasePosition(map,e.baseId,day);
                Check(Math.Abs(relative.Length-e.orbitRadiusAU)<1e-10,"moving-center defense radius");
                double observed=(fleet.PositionAt(day+.0001)-fleet.PositionAt(day)).Length/.0001;
                Check(observed<=fleet.MaxSpeedAUPerDay+1e-7,"conservative center plus orbit speed bound");
            }
            if(e.baseId.StartsWith("P6"))Check(fleet.orbitRadiusAU==.75 && fleet.periodDays==37.5,"P6 adopted values");
        }
        foreach(var e in registry.ipFleets.fleets)
        {
            var fleet=registry.Fleets[e.code];Check(fleet.encounterStage.formation==e.formation && fleet.periodDays==e.periodDays,"IP orbit and stage");
        }
        Check(CampaignFleetRegistry.TryIntercept(new Position2D(0,0),0,new Position2D(1,0),new Position2D(.2,0),.3,20,out double day1,out var point),"intercept solvable");
        Check(Math.Abs(day1-10)<1e-10 && Math.Abs(point.X-3)<1e-10,"analytic intercept");
        Check(!CampaignFleetRegistry.TryIntercept(new Position2D(0,0),0,new Position2D(1,0),new Position2D(.3,0),.3,20,out _,out _),"equal speed receding no intercept");
        Check(CampaignFleetRegistry.TryIntercept(new Position2D(0,0),0,new Position2D(1,0),new Position2D(-.3,0),.3,20,out double equalDay,out _) && Math.Abs(equalDay-1/.6)<1e-10,"linear degenerate approaching solution");
        Check(!CampaignFleetRegistry.TryIntercept(new Position2D(0,0),0,new Position2D(1,0),new Position2D(.2,0),.3,5,out _,out _),"intercept beyond arrival rejected");
        clock.StopAt(0);
        var center=CampaignFleetRegistry.BasePosition(map,"P1",0);
        Set(player,"traveling",true);Set(player,"departurePosition",center+new Position2D(.5,0));Set(player,"arrivalPosition",center-new Position2D(.5,0));
        Set(player,"departureDay",0d);Set(player,"arrivalDay",5d);
        registry.PlanAttacks();
        var attack=registry.Fleets["P1_AttackFleet_01"];
        Check(attack.GetComponent<EngageCollider>().encounterEnabled && attack.availableFromDay>0 && attack.availableFromDay<5,"future attack planned");
        double launch=attack.availableFromDay;var launchBase=CampaignFleetRegistry.BasePosition(map,"P1",launch);
        Check((attack.PositionAt(launch)-launchBase).Length<1e-10,"spawn at base at launch");
        Check(Math.Abs((player.PositionAt(launch)-launchBase).Length-.25)<1e-9,"outside to inside threshold");
        Check(Math.Abs(attack.MaxSpeedAUPerDay-.3)<1e-10,"attack speed");
        var manager=registry.GetComponent<EncounterManager>();var args=new object[]{attack,0d,5d,0d};
        bool contact=(bool)typeof(EncounterManager).GetMethod("TryFindContact",Hidden).Invoke(manager,args);
        Check(contact && (double)args[3]>=launch,"no contact before launch");
        clock.StopAt(launch+.01);registry.PlanAttacks();Check(attack.availableFromDay==launch,"no repeated launch in same sortie");
        registry.ResetSortie();
        Check(registry.Fleets.Values.Count(f=>f.GetComponent<EngageCollider>().encounterEnabled)==194,"sortie reset restores roaming/defense and dormant attacks");
        clock.StopAt(0);registry.PlanAttacks();Check(attack.GetComponent<EngageCollider>().encounterEnabled,"attack can launch on next sortie");
        RetreatFormationChecks.Run();
        Debug.Log("CAMPAIGN_215_REGISTRATION_DEFENSE_IP_ATTACK_PASS");
    }
    static void Finish(int code){CampaignProgressTestScope.Cleanup();SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
