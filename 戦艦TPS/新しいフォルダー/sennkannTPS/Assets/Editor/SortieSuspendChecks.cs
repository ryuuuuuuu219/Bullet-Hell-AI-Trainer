using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

public static class SortieSuspendChecks
{
    const string Pending="SortieSuspendChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;static string path,oldSave;static bool hadSave,backedUp;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        MainBattleArrivalChecks.ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+300;EditorApplication.update+=Tick;}}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("SUSPEND_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5)return;
        try
        {
            var registry=UnityEngine.Object.FindFirstObjectByType<CampaignFleetRegistry>();registry.Initialize();CampaignProgressTestScope.Install(registry);
            path=Path.Combine(Application.temporaryCachePath,"sortie-test-"+Guid.NewGuid().ToString("N")+".json");registry.SuspendPathOverride=path;
            hadSave=PlayerPrefs.HasKey("ShipBuild.Committed.v2");oldSave=PlayerPrefs.GetString("ShipBuild.Committed.v2");backedUp=true;
            Check(ShipBuildStore.TrySave(new ShipBuildData(),out string error),error);
            var clock=registry.GetComponent<SystemController>();var player=registry.GetComponent<FleetManager>();var bridge=registry.GetComponent<EncounterBattleBridge>();var map=registry.GetComponent<StellarSystemMap>();
            clock.StopAt(0);clock.SortieTime=0;
            var source=registry.Fleets["IP000"];
            registry.AcceptRetreatResult(source,new MainBattleResult{outcome=BattleOutcome.Victory,retreatingShips=new[]{new RetreatShipResult{
                formationId=source.encounterStage.formation.formationId,instanceId=source.encounterStage.formation.ships[0].instanceId,coreHpRatio=.375f}}});
            var group=registry.RetreatGroups.Single();var expectedRetreat=group.fleet.PositionAt(.1);
            var center=CampaignFleetRegistry.BasePosition(map,"P1",0);
            player.RestoreCourse(new PlayerCourseSnapshot{traveling=true,planetId=1,lagrangeId=-1,speed=.2f,departureDay=0,arrivalDay=5,
                startX=center.X+.5,startY=center.Y,endX=center.X-.5,endY=center.Y,currentX=center.X+.5,currentY=center.Y});
            registry.BeginDebriefCourse();registry.PlanAttacks();clock.StopAt(.1);
            source.GetComponent<EngageCollider>().encounterEnabled=false;
            ShipBuildStore.TryLoad(out var build,out _);InventoryStore.ApplyEquipment(build,InventoryStore.Default.Load());
            var ship=ShipBuilder.Build(build,null,Vector2.zero,0,true,false);ship.gameObject.SetActive(false);var damage=ship.CaptureDamage();damage.coreHP*=.5;
            bridge.RestoreSavedDamage(damage);UnityEngine.Object.Destroy(ship.gameObject);
            var encounters=registry.GetComponent<EncounterManager>();encounters.RefreshAfterRestore();
            double contactBefore=(double)typeof(EncounterManager).GetField("pendingDay",Hidden).GetValue(encounters);
            var report=new MainBattleResult{battleId="map-ledger-fixture",stageId="IP000",factionName="第0遊弋部隊",isEncounter=true,outcome=BattleOutcome.Victory,
                enemyRecords=new[]{new EnemyDebriefRecord{stageId="IP000",formationId="fixture",instanceId="ship",state=EnemyDebriefState.Destroyed}},awardedItems=new[]{RewardCatalog.Weapon(0)}};
            registry.RecordDebrief(report);registry.RecordDebrief(report);
            Check(registry.DebriefState.Destroyed==1 && registry.DebriefState.drops.Count==1,"map result applied once");
            Check(Math.Abs(registry.DebriefState.distanceAU-.02)<1e-10,"actual traveled distance, not position displacement");
            Check(registry.LastDebrief.destinationStageId=="P1" && registry.LastDebrief.destinationFactionName=="停泊中水素輸送船団" && registry.LastDebrief.battle.stageId=="IP000","destination and opponent remain distinct");
            var before=registry.CaptureSortie();Check(before.version==2,"ledger save version");Check(before.fleets.Any(f=>f.attempted),"attack attempt fixture");
            Check(registry.SuspendSortie(),registry.SuspendError);Check(File.Exists(path)&&registry.SuspendBlocked,"save blocks map");
            clock.Resume();Check(clock.isPaused,"resume blocked until consumed");
            map.StartP4MainBattle();Check(!MainBattleTransition.IsBusy,"battle blocked while suspended");
            string original=File.ReadAllText(path);
            registry.ResetSortie();bridge.ClearDamage();player.ReturnToHomeBase();clock.StopAt(90);
            Check(registry.DebriefState.Destroyed==0 && registry.LastDebrief.cumulative.Destroyed==1 && Math.Abs(registry.LastDebrief.cumulative.distanceAU-.02)<1e-10,"final snapshot survives reset and home teleport");
            Check(registry.ResumeSortie(),registry.SuspendError);
            Check(!File.Exists(path)&&!registry.SuspendBlocked&&clock.isPaused,"consumed only after restore, starts paused");
            Check(clock.currentTime==.1&&player.IsTraveling&&player.ArrivalDay==5,"time and course restored");
            Check(!source.GetComponent<EngageCollider>().encounterEnabled,"temporary defeat restored");
            Check(bridge.PlayerDamage.coreHP==damage.coreHP,"player damage restored");
            Check((registry.RetreatGroups.Single().fleet.PositionAt(.1)-expectedRetreat).Length<1e-12,"moving retreat restored without second head start");
            Check(registry.RetreatGroups.Single().survivors.Single().coreHpRatio==.375f,"retreat survivor HP restored");
            var after=registry.CaptureSortie();
            Check(JsonUtility.ToJson(before.debrief)==JsonUtility.ToJson(after.debrief),"ledger roundtrip and no duplicate distance on resume");
            for(int i=0;i<before.fleets.Length;i++)
            {
                var a=before.fleets[i];var b=after.fleets[i];Check(a.id==b.id&&a.active==b.active&&a.attempted==b.attempted,"fleet flags roundtrip");
                double[] av={a.available,a.start,a.x,a.y,a.vx,a.vy,a.attempt},bv={b.available,b.start,b.x,b.y,b.vx,b.vy,b.attempt};
                for(int j=0;j<av.Length;j++)Check(Math.Abs(av[j]-bv[j])<1e-12,"fleet numeric roundtrip");
            }
            double contactAfter=(double)typeof(EncounterManager).GetField("pendingDay",Hidden).GetValue(encounters);
            Check((double.IsNaN(contactBefore)&&double.IsNaN(contactAfter))||Math.Abs(contactBefore-contactAfter)<1e-10,"next contact remains the same");
            Check(!registry.ResumeSortie(),"second resume rejected");
            var legacy=JsonUtility.FromJson<SortieSuspendData>(original);legacy.version=1;string legacyText=JsonUtility.ToJson(legacy);File.WriteAllText(path,legacyText);
            Check(!registry.ResumeSortie() && File.ReadAllText(path)==legacyText && registry.SuspendError.Contains("旧形式"),"v1 rejected without deleting save");
            var invalidLedger=JsonUtility.FromJson<SortieSuspendData>(original);invalidLedger.debrief.distanceAU=-1;File.WriteAllText(path,JsonUtility.ToJson(invalidLedger));
            Check(!registry.ResumeSortie() && File.Exists(path),"invalid ledger preserves save");
            var bad=JsonUtility.FromJson<SortieSuspendData>(original);bad.fleets[0].id="missing";File.WriteAllText(path,JsonUtility.ToJson(bad));
            double beforeTime=clock.currentTime;Check(!registry.ResumeSortie()&&clock.currentTime==beforeTime&&File.Exists(path),"invalid ID preserves save and state");
            bad=JsonUtility.FromJson<SortieSuspendData>(original);bad.damage.coreHP=-1;File.WriteAllText(path,JsonUtility.ToJson(bad));
            Check(!registry.ResumeSortie()&&clock.currentTime==beforeTime&&File.Exists(path),"invalid damage preserves save and state");
            File.WriteAllText(path,original);var changed=new ShipBuildData();changed.seed+=1;Check(ShipBuildStore.TrySave(changed,out error),error);
            Check(!registry.ResumeSortie()&&File.Exists(path),"changed design rejected");Check(ShipBuildStore.TrySave(new ShipBuildData(),out error),error);
            string clear=group.destinationBaseId=="P1"?"P2":"P1";registry.ProgressStore.MarkCleared(clear);
            Check(registry.ResumeSortie(),registry.SuspendError);
            Check(registry.mapFleets.fleets.Where(e=>e.defeatDisablesAtBase==clear).All(e=>!registry.Fleets[e.fleetId].GetComponent<EngageCollider>().encounterEnabled),"permanent progress overrides old sortie");
            bridge.ClearDamage();Check(registry.SuspendSortie(),registry.SuspendError);Check(registry.ResumeSortie()&&bridge.PlayerDamage==null,"null damage remains null");
            Debug.Log("DEBRIEF_MAP_SUSPEND_PASS: distance, result deduplication, destination/opponent, reset snapshot, v2 roundtrip, v1 preservation");
            Debug.Log("SORTIE_SUSPEND_RESUME_PASS");Finish(0);
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void Finish(int code)
    {
        if(path!=null&&File.Exists(path))File.Delete(path);CampaignProgressTestScope.Cleanup();
        if(backedUp){if(hadSave)PlayerPrefs.SetString("ShipBuild.Committed.v2",oldSave);else PlayerPrefs.DeleteKey("ShipBuild.Committed.v2");PlayerPrefs.Save();}
        SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);
    }
}
