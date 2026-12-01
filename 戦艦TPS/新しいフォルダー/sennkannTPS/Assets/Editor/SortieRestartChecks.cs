using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

// Three separate Editor processes, using only the isolated QA product's persistent save.
public static class SortieRestartChecks
{
    const string ModeKey="SortieRestartChecks.Mode";
    const string BuildKey="ShipBuild.Committed.v2";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    [Serializable] sealed class Evidence
    {
        public bool hadBuild;public string oldBuild,expected,cleared;
        public int producerPid,consumerPid;
        public double contact,retreatX,retreatY,retreatFutureX,retreatFutureY;
    }
    static string EvidencePath=>Path.GetFullPath(Path.Combine(Application.dataPath,"../SortieRestartQA.json"));
    static string ProgressPath=>Path.GetFullPath(Path.Combine(Application.dataPath,"../SortieRestartProgressQA.json"));
    static string SavePath=>Path.Combine(Application.persistentDataPath,"b24-sortie-v1.json");
    static int Pid=>System.Diagnostics.Process.GetCurrentProcess().Id;
    static double deadline;static int waitFrame;
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    public static void Prepare()=>Begin("prepare");
    public static void Resume()=>Begin("resume");
    public static void VerifyConsumed()=>Begin("verify");
    static void Begin(string mode)
    {
        Check(PlayerSettings.productName=="AYBSPhase16Validation","Use isolated QA product");
        if(mode=="prepare")Check(!File.Exists(EvidencePath)&&!File.Exists(SavePath)&&!File.Exists(ProgressPath),"Existing restart evidence/save must not be overwritten");
        else Check(File.Exists(EvidencePath),"Missing restart evidence");
        MainBattleArrivalChecks.ConnectScene();SessionState.SetString(ModeKey,mode);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetString(ModeKey,"")!=""){deadline=EditorApplication.timeSinceStartup+300;EditorApplication.update+=Tick;}
    }
    static double Contact(EncounterManager encounters)=>(double)typeof(EncounterManager).GetField("pendingDay",Hidden).GetValue(encounters);
    static void Near(double a,double b,string label,double tolerance=1e-10)
    {Check((double.IsNaN(a)&&double.IsNaN(b))||Math.Abs(a-b)<tolerance,label);}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("RESTART_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying||Time.frameCount<5)return;
        try
        {
            var registry=UnityEngine.Object.FindFirstObjectByType<CampaignFleetRegistry>();
            var clock=registry.GetComponent<SystemController>();var player=registry.GetComponent<FleetManager>();
            var bridge=registry.GetComponent<EncounterBattleBridge>();var encounters=registry.GetComponent<EncounterManager>();
            string mode=SessionState.GetString(ModeKey,"");
            if(waitFrame>0)
            {
                if(Time.frameCount<waitFrame)return;
                Check(clock.isPaused&&Math.Abs(clock.currentTime-.1)<1e-12,"suspended startup must remain frozen across frames");
                waitFrame=0;Consume(registry,clock,player,bridge,encounters);return;
            }
            registry.ProgressStore=new CampaignProgressStore(ProgressPath);registry.ReloadProgress();
            if(mode=="prepare")
            {
                var evidence=new Evidence{hadBuild=PlayerPrefs.HasKey(BuildKey),oldBuild=PlayerPrefs.GetString(BuildKey),producerPid=Pid};
                File.WriteAllText(EvidencePath,JsonUtility.ToJson(evidence,true));
                Check(ShipBuildStore.TrySave(new ShipBuildData(),out string error),error);PlayerPrefs.Save();
                clock.StopAt(0);clock.SortieTime=0;
                var source=registry.Fleets["IP000"];
                registry.AcceptRetreatResult(source,new MainBattleResult{outcome=BattleOutcome.Victory,retreatingShips=new[]{new RetreatShipResult{
                    formationId=source.encounterStage.formation.formationId,instanceId=source.encounterStage.formation.ships[0].instanceId,coreHpRatio=.375f}}});
                var group=registry.RetreatGroups.Single();
                var current=group.fleet.PositionAt(.1);var future=group.fleet.PositionAt(1);
                evidence.retreatX=current.X;evidence.retreatY=current.Y;evidence.retreatFutureX=future.X;evidence.retreatFutureY=future.Y;
                evidence.cleared=group.destinationBaseId=="P2"?"P4":"P2";registry.ProgressStore.MarkCleared(evidence.cleared);
                var center=CampaignFleetRegistry.BasePosition(registry.GetComponent<StellarSystemMap>(),"P1",0);
                player.RestoreCourse(new PlayerCourseSnapshot{traveling=true,planetId=1,lagrangeId=-1,speed=.2f,departureDay=0,arrivalDay=5,
                    startX=center.X+.5,startY=center.Y,endX=center.X-.5,endY=center.Y,currentX=center.X+.5,currentY=center.Y});
                registry.BeginDebriefCourse();registry.PlanAttacks();clock.StopAt(.1);source.GetComponent<EngageCollider>().encounterEnabled=false;
                ShipBuildStore.TryLoad(out var build,out _);InventoryStore.ApplyEquipment(build,InventoryStore.Default.Load());
                var ship=ShipBuilder.Build(build,null,Vector2.zero,0,true,false);ship.gameObject.SetActive(false);
                var damage=ship.CaptureDamage();damage.coreHP*=.5;bridge.RestoreSavedDamage(damage);UnityEngine.Object.Destroy(ship.gameObject);
                encounters.RefreshAfterRestore();evidence.contact=Contact(encounters);
                registry.RecordDebrief(new MainBattleResult{battleId="restart-debrief",stageId="IP000",outcome=BattleOutcome.Victory,enemyRecords=new[]{new EnemyDebriefRecord{stageId="IP000",formationId="fixture",instanceId="one",state=EnemyDebriefState.Destroyed}},awardedItems=new[]{RewardCatalog.Weapon(0)}});
                Check(registry.SuspendSortie(),registry.SuspendError);evidence.expected=File.ReadAllText(SavePath);
                File.WriteAllText(EvidencePath,JsonUtility.ToJson(evidence,true));
                Check(registry.SuspendBlocked&&clock.isPaused,"saved and blocked");
                Debug.Log("SORTIE_RESTART_PREPARE_PASS pid="+Pid);Finish(0);
            }
            else if(mode=="resume")
            {
                var evidence=JsonUtility.FromJson<Evidence>(File.ReadAllText(EvidencePath));
                Check(evidence.producerPid!=Pid,"must use a new OS process");
                Check(registry.SuspendBlocked&&!player.IsTraveling&&bridge.PlayerDamage==null&&registry.RetreatGroups.Count==0,"cold scene sees saved lock before loading state");
                // Check both Resume and Update guards, independent of serialized isPaused.
                clock.StopAt(.1);clock.Resume();Check(clock.isPaused,"startup Resume lock");clock.isPaused=false;
                waitFrame=Time.frameCount+5;
            }
            else
            {
                var evidence=JsonUtility.FromJson<Evidence>(File.ReadAllText(EvidencePath));
                Check(Pid!=evidence.producerPid&&Pid!=evidence.consumerPid,"third process");
                Check(!File.Exists(SavePath)&&!registry.SuspendBlocked,"consumed save stays absent after second restart");
                Check(!player.IsTraveling&&bridge.PlayerDamage==null&&registry.RetreatGroups.Count==0,"old sortie not restored again");
                Check(registry.IsBaseCleared(evidence.cleared),"permanent conquest survives second restart");
                Check(!registry.ResumeSortie(),"consumed resume rejected");
                if(evidence.hadBuild)PlayerPrefs.SetString(BuildKey,evidence.oldBuild);else PlayerPrefs.DeleteKey(BuildKey);PlayerPrefs.Save();
                File.Delete(EvidencePath);File.Delete(ProgressPath);
                Debug.Log("SORTIE_RESTART_CONSUMED_PASS pid="+Pid);Finish(0);
            }
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void Consume(CampaignFleetRegistry registry,SystemController clock,FleetManager player,EncounterBattleBridge bridge,EncounterManager encounters)
    {
        var evidence=JsonUtility.FromJson<Evidence>(File.ReadAllText(EvidencePath));var expected=JsonUtility.FromJson<SortieSuspendData>(evidence.expected);
        using(var locked=new FileStream(SavePath,FileMode.Open,FileAccess.Read,FileShare.None))
        {Check(!registry.ResumeSortie()&&registry.SuspendBlocked&&!player.IsTraveling,"read failure retains save and cold state");}
        // Allow reading but deny deletion. Restored state must not run before consumption succeeds.
        using(var locked=new FileStream(SavePath,FileMode.Open,FileAccess.Read,FileShare.Read))
        {Check(!registry.ResumeSortie()&&registry.SuspendBlocked&&clock.isPaused,"delete failure remains blocked and retryable");clock.Resume();Check(clock.isPaused,"failed consume cannot progress");}
        Check(registry.ResumeSortie(),registry.SuspendError);
        Check(!registry.SuspendBlocked&&!File.Exists(SavePath)&&clock.isPaused,"successful restore consumes save and remains paused");
        Check(player.IsTraveling&&player.DestinationPlanetID==1&&player.DestinationLagrangeID==-1,"course destination restored");
        Near(player.ArrivalDay,expected.course.arrivalDay,"arrival");Near(clock.currentTime,expected.day,"day");Near(clock.SortieTime,expected.sortieDay,"sortie day");
        Check(JsonUtility.ToJson(bridge.PlayerDamage)==JsonUtility.ToJson(expected.damage),"whole player damage restored");
        var actual=registry.CaptureSortie();Check(actual.fleets.Length==215,"fleet count");
        Check(actual.version==2 && JsonUtility.ToJson(actual.debrief)==JsonUtility.ToJson(expected.debrief),"cumulative ledger restored across process boundary");
        Check(actual.debrief.Destroyed==1 && actual.debrief.drops.Count==1 && Math.Abs(actual.debrief.distanceAU-.02)<1e-10,"nonempty ledger fixture restored");
        foreach(var a in actual.fleets)
        {
            var b=expected.fleets.Single(f=>f.id==a.id);
            bool cleared=registry.mapFleets.fleets.Any(f=>f.fleetId==a.id&&f.defeatDisablesAtBase==evidence.cleared);
            Check(a.active==(b.active&&!cleared)&&a.attempted==b.attempted,"fleet flags "+a.id);
            double[] av={a.available,a.start,a.x,a.y,a.vx,a.vy,a.attempt},bv={b.available,b.start,b.x,b.y,b.vx,b.vy,b.attempt};
            for(int i=0;i<av.Length;i++)Near(av[i],bv[i],"fleet value "+a.id,1e-12);
        }
        var group=registry.RetreatGroups.Single();var p=group.fleet.PositionAt(.1);var future=group.fleet.PositionAt(1);
        Near(p.X,evidence.retreatX,"retreat X");Near(p.Y,evidence.retreatY,"retreat Y");Near(future.X,evidence.retreatFutureX,"future retreat X");Near(future.Y,evidence.retreatFutureY,"future retreat Y");
        Check(group.survivors.Single().coreHpRatio==.375f,"retreat health");Near(Contact(encounters),evidence.contact,"contact");
        Check(registry.IsBaseCleared(evidence.cleared),"conquest restored");
        evidence.consumerPid=Pid;File.WriteAllText(EvidencePath,JsonUtility.ToJson(evidence,true));
        Debug.Log("SORTIE_RESTART_RESUME_PASS pid="+Pid);Finish(0);
    }
    static void Finish(int code){SessionState.SetString(ModeKey,"");EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
