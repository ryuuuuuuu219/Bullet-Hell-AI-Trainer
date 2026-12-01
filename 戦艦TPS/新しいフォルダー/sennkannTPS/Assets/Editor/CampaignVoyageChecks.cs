using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

// Real registered fleets and route solver. Combat outcomes are controlled fixtures, not a balance test.
public static class CampaignVoyageChecks
{
    const string Pending="CampaignVoyageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline,arrival,contactDay;
    static int frame,encountersWon,routeIndex,totalEncounters,expectedDestroyed;
    static readonly string[] Destinations={"P1","P2","P4","P5L3","P5L4","P5L5","P6L2","P7","PX"};
    static readonly string[] StageIds={"P1","P2","P4","P5L3","P5L4","P5L5","P6L2","P7","PX"};
    static string Destination=>Destinations[routeIndex];
    static bool initialized,returning,mainWon,hadBuild,backedUp,suspended;
    static string oldBuild,damageJson,inventoryPath,suspendPath;static byte[] oldInventory;
    static StellarSystemMap map;static CampaignFleetRegistry registry;static SystemController clock;
    static FleetManager fleet;static EncounterBattleBridge bridge;
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static bool SameDamage(ShipDamageState actual)
    {
        var expected=JsonUtility.FromJson<ShipDamageState>(damageJson);
        return actual!=null&&actual.version==expected.version&&actual.constructionJson==expected.constructionJson&&
            Math.Abs(actual.coreHP-expected.coreHP)<1e-10&&actual.sectionIds.SequenceEqual(expected.sectionIds)&&actual.attached.SequenceEqual(expected.attached)&&
            actual.sectionHP.Length==expected.sectionHP.Length&&actual.sectionHP.Zip(expected.sectionHP,(a,b)=>Math.Abs(a-b)<1e-10).All(v=>v);
    }
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Hidden).Invoke(o,args);
    public static void RunInPlayMode()
    {
        Check(PlayerSettings.productName=="AYBSPhase16Validation","Use isolated QA product");
        MainBattleArrivalChecks.ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install()
    {EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+600;EditorApplication.update+=Tick;}}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("VOYAGE_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5||Time.frameCount<frame)return;
        try
        {
            if(!initialized)
            {
                map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>();registry=map.GetComponent<CampaignFleetRegistry>();
                clock=map.GetComponent<SystemController>();fleet=map.GetComponent<FleetManager>();bridge=map.GetComponent<EncounterBattleBridge>();
                registry.Initialize();CampaignProgressTestScope.Install(registry);
                Check(!registry.SuspendBlocked,"no preexisting suspension");
                suspendPath=Path.Combine(Application.temporaryCachePath,"voyage-suspend-"+Guid.NewGuid().ToString("N")+".json");registry.SuspendPathOverride=suspendPath;
                hadBuild=PlayerPrefs.HasKey("ShipBuild.Committed.v2");oldBuild=PlayerPrefs.GetString("ShipBuild.Committed.v2");
                inventoryPath=InventoryStore.Default.PathName;oldInventory=File.Exists(inventoryPath)?File.ReadAllBytes(inventoryPath):null;backedUp=true;
                Check(ShipBuildStore.TrySave(new ShipBuildData(),out string error),error);
                StartRoute();initialized=true;
            }
            if(returning)
            {
                if(MainBattleTransition.IsBusy)return;
                Call(bridge,"Update");returning=false;
                if(mainWon)
                {
                    Check(registry.IsBaseCleared(Destination)&&registry.ProgressStore.Load().clearedBases.Contains(Destination),"main conquest saved");
                    Check(bridge.PlayerDamage==null&&!fleet.IsTraveling,"main completion clears damage and finishes course");
                    Check(registry.mapFleets.fleets.Where(f=>f.defeatDisablesAtBase==Destination).All(f=>!registry.Fleets[f.fleetId].GetComponent<EngageCollider>().encounterEnabled),"related fleets remain disabled");
                    Check(registry.ipFleets.fleets.All(f=>registry.Fleets[f.code].GetComponent<EngageCollider>().encounterEnabled),"temporary IP defeat reset");
                    Check(!File.Exists(suspendPath),"mid-voyage save consumed");
                    var final=registry.LastDebrief;
                    Check(final.destinationStageId==Destination && final.battle.stageId==Destination,"final identity snapshot");
                    Check(final.cumulative.Destroyed==expectedDestroyed && final.cumulative.Retreated==0 && final.cumulative.Neutralized==0,"all battle core destructions retained after sortie reset");
                    Check(Math.Abs(final.cumulative.distanceAU-(fleet.CourseEnd-fleet.CourseStart).Length)<1e-8,"full course distance retained without arrival snapping");
                    Check(registry.DebriefState.distanceAU==0 && registry.DebriefState.enemies.Count==0,"new sortie ledger cleared independently of final snapshot");
                    Debug.Log("CAMPAIGN_NATURAL_ROUTE_PASS destination="+Destination+" encounters="+encountersWon+" arrival="+arrival);
                    totalEncounters+=encountersWon;routeIndex++;
                    if(routeIndex==Destinations.Length){Check(totalEncounters>0,"suite includes registered encounters");Debug.Log("CAMPAIGN_NINE_NATURAL_ROUTES_PASS encounters="+totalEncounters);Finish(0);return;}
                    CampaignProgressTestScope.Cleanup();CampaignProgressTestScope.Install(registry);StartRoute();return;
                }
                Check(clock.currentTime==contactDay&&fleet.IsTraveling&&Math.Abs(fleet.ArrivalDay-arrival)<1e-10,"encounter returns to unchanged course and day");
                Check(SameDamage(bridge.PlayerDamage),"damage retained on map");
                if(!suspended)
                {
                    Check(registry.SuspendSortie(),registry.SuspendError);Check(registry.ResumeSortie(),registry.SuspendError);
                    Check(SameDamage(bridge.PlayerDamage)&&Math.Abs(fleet.ArrivalDay-arrival)<1e-10,"resume on real course retains damage");suspended=true;
                }
            }
            var battle=MainBattleTransition.Active;
            if(battle!=null)
            {
                FreezeBattle(battle);
                Check(clock.isPaused,"map paused during battle");
                if(damageJson!=null)Check(SameDamage(battle.Player.CaptureDamage()),"damage restored into next real battle");
                bool encounter=fleet.IsTraveling;
                if(encounter&&encountersWon==0)
                {
                    var core=battle.Player.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
                    Call(battle.Player,"ReceiveSingleSectionHit",core,10d);
                    var turret=battle.Player.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Turret);
                    Call(battle.Player,"ReceiveSingleSectionHit",turret,turret.MaximumHealth);
                    Check(!battle.Player.IsNeutralized,"damaged fixture can continue");
                }
                damageJson=JsonUtility.ToJson(battle.Player.CaptureDamage());contactDay=clock.currentTime;
                foreach(var ship in battle.Formation.Ships.Where(p=>p.Key!="player"))
                {
                    var core=ship.Value.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
                    Call(ship.Value,"ReceiveSingleSectionHit",core,1e12d);expectedDestroyed++;
                }
                battle.Tick(0);Check(battle.Result?.outcome==BattleOutcome.Victory,"controlled victory result");
                if(encounter){encountersWon++;Check(!battle.Result.fullyRecovered,"encounter preserves damage");}
                else {Check(battle.Result.stageId==StageIds[routeIndex],"natural arrival starts destination stage");mainWon=true;Check(battle.Result.fullyRecovered,"main victory recovers");}
                string battleId=battle.Result.battleId;
                battle.Tick(battle.FadeSeconds);battle.ReturnToMap();
                Check(MainBattleTransition.Debrief!=null && MainBattleTransition.Debrief.Ready,"debrief prepared before return");
                MainBattleTransition.Debrief.Back();Check(battle.RewardsSettled&&InventoryStore.Default.Load().committedBattles.Contains(battleId),"reward transaction committed");
                Debug.Log("VOYAGE_BATTLE_PASS stage="+battle.Result.stageId+" day="+contactDay+" encounter="+encounter);
                returning=true;frame=Time.frameCount+5;return;
            }
            if(MainBattleTransition.IsBusy)return;
            Check(string.IsNullOrEmpty(bridge.Error),bridge.Error);
            Check(string.IsNullOrEmpty(map.GetComponent<MainBattleArrivalBridge>().Error),map.GetComponent<MainBattleArrivalBridge>().Error);
            // Advance the normal clock at high speed. Scheduled contact/arrival clamps the step.
            clock.SetTimeScale(10000);clock.Resume();Call(clock,"Update");clock.SetTimeScale(0);
            // The arrival bridge normally runs in Update; let it react without assigning positions/times.
            Call(map.GetComponent<MainBattleArrivalBridge>(),"Update");
            var started=MainBattleTransition.Active;
            if(started!=null)
            {
                if(damageJson!=null)Check(SameDamage(started.Player.CaptureDamage()),"damage restored immediately before simulation");
                FreezeBattle(started);
            }
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void FreezeBattle(MainBattle battle)
    {
        battle.AutoReturn=false;battle.enabled=false;
        foreach(var c in battle.GetComponentsInChildren<MonoBehaviour>())if(c is ShipMovement||c is ShipSteeringAI||c is ShipFiringAI)c.enabled=false;
        // Freeze before the first physics step: restored damage is the subject of this test.
        Time.timeScale=0;
    }
    static void StartRoute()
    {
        returning=false;mainWon=false;suspended=false;encountersWon=0;expectedDestroyed=0;damageJson=null;
        clock.StopAt(0);clock.SetTimeScale(0);fleet.ReturnToHomeBase();
        CampaignFleetRegistry.ParseBase(Destination,out int planet,out int point);
        var view=map.CaptureViewState();view.planetID=planet+1;view.lagrangeID=point==0?-1:point;map.RestoreViewState(view);
        Call(map,"RequestSortie");Check(fleet.IsTraveling,"normal P4L2 to "+Destination+" sortie starts");
        arrival=fleet.ArrivalDay;Check(arrival>0&&fleet.DestinationPlanetID==planet+1,"route solver creates future destination");
        Debug.Log("VOYAGE_DEPARTURE destination="+Destination+" arrival="+arrival);
    }
    static void Finish(int code)
    {
        if(backedUp)
        {
            if(hadBuild)PlayerPrefs.SetString("ShipBuild.Committed.v2",oldBuild);else PlayerPrefs.DeleteKey("ShipBuild.Committed.v2");PlayerPrefs.Save();
            if(oldInventory!=null)File.WriteAllBytes(inventoryPath,oldInventory);else if(File.Exists(inventoryPath))File.Delete(inventoryPath);
        }
        if(suspendPath!=null&&File.Exists(suspendPath))File.Delete(suspendPath);CampaignProgressTestScope.Cleanup();
        SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);
    }
}
