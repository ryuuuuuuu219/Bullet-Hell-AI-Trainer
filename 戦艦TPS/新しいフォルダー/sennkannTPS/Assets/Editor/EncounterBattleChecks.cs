using System;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EncounterBattleChecks
{
    const string Pending="EncounterBattleChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline,contact;
    static int phase,frame;
    static bool hadSave;
    static string oldSave,damageJson;
    static EncounterBattleBridge bridge;
    static EncounterManager manager;
    static FleetManager fleet;
    static SystemController clock;
    static EnemyFleet enemy;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Hidden).SetValue(o,value);
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Hidden).Invoke(o,args);
    public static void ConnectScene()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/StellarSystem.unity");
        var map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>();
        var b=map.GetComponent<EncounterBattleBridge>();if(b==null)b=map.gameObject.AddComponent<EncounterBattleBridge>();
        b.stages=AssetDatabase.FindAssets("t:StageData",new[]{EncounterStageImporter.Folder}).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<StageData>).ToArray();
        b.mapFleets=AssetDatabase.LoadAssetAtPath<B24MapFleetCatalog>(B24MapFleetImporter.Output);
        EditorUtility.SetDirty(b);EditorSceneManager.SaveScene(map.gameObject.scene);
    }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        ConnectScene();SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install()
    {EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+300;EditorApplication.update+=Tick;}}
    static void FreezeBattle()
    {
        var battle=MainBattleTransition.Active;Check(battle!=null,bridge.Error??"encounter opened");battle.AutoReturn=false;battle.enabled=false;
        foreach(var c in battle.GetComponentsInChildren<MonoBehaviour>())if(c is ShipMovement || c is ShipSteeringAI || c is ShipFiringAI)c.enabled=false;
    }
    static void Contact(string code,double x,bool attack)
    {
        enemy=new GameObject("Contact fixture").AddComponent<EnemyFleet>();enemy.fleetName=code;
        enemy.movementMode=attack ? EnemyMovementMode.LinearAttack : EnemyMovementMode.Stationary;
        enemy.centerX=x;enemy.velocityX=attack ? -.02 : 0;
        Call(manager,"Recalculate",clock.currentTime);
        contact=(double)typeof(EncounterManager).GetField("pendingDay",Hidden).GetValue(manager);
        if(double.IsNaN(contact))
        {
            var args=new object[]{enemy,clock.currentTime,fleet.ArrivalDay,0d};
            bool found=(bool)typeof(EncounterManager).GetMethod("TryFindContact",Hidden).Invoke(manager,args);
            throw new Exception($"contact missing: traveling={fleet.IsTraveling}, day={clock.currentTime}, arrival={fleet.ArrivalDay}, start={fleet.PositionAt(0).X}/{fleet.PositionAt(0).Y}, end={fleet.PositionAt(100).X}/{fleet.PositionAt(100).Y}, enemy={enemy.PositionAt(0).X}/{enemy.PositionAt(0).Y}, playerCollider={fleet.GetComponent<EngageCollider>().encounterEnabled}, enemyCollider={enemy.GetComponent<EngageCollider>().encounterEnabled}, found={found}");
        }
        clock.currentTime=contact;clock.timeScale=0;clock.Resume();Call(clock,"Update");FreezeBattle();
        Check(clock.isPaused && !manager.gameObject.activeInHierarchy,"map suspended");
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("PHASE15_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying || Time.frameCount<4 || Time.frameCount<frame)return;
        try
        {
            if(phase==0)
            {
                hadSave=PlayerPrefs.HasKey("ShipBuild.Committed.v2");oldSave=PlayerPrefs.GetString("ShipBuild.Committed.v2");
                Check(ShipBuildStore.TrySave(new ShipBuildData(),out var error),error);
                bridge=UnityEngine.Object.FindFirstObjectByType<EncounterBattleBridge>();manager=bridge.GetComponent<EncounterManager>();fleet=bridge.GetComponent<FleetManager>();clock=bridge.GetComponent<SystemController>();
                foreach(var existing in UnityEngine.Object.FindObjectsByType<EnemyFleet>(FindObjectsSortMode.None))existing.GetComponent<EngageCollider>().encounterEnabled=false;
                clock.StopAt(0);Set(fleet,"traveling",true);Set(fleet,"departurePosition",new Position2D(0,0));Set(fleet,"arrivalPosition",new Position2D(20,0));Set(fleet,"departureDay",0d);Set(fleet,"arrivalDay",100d);
                Contact("IP000",2,false);
                var b=MainBattleTransition.Active;
                Check(b.Player.CorePosition==Vector2.zero && b.Player.GetComponent<ShipMovement>().halfExtent==30000,"encounter placement");
                var core=b.Player.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
                Call(b.Player,"ReceiveSingleSectionHit",core,10d);
                var turret=b.Player.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Turret);
                Call(b.Player,"ReceiveSingleSectionHit",turret,turret.MaximumHealth);
                Check(!b.Player.IsNeutralized,"fixture remains combat capable");
                damageJson=JsonUtility.ToJson(b.Player.CaptureDamage());
                foreach(var ship in b.Formation.Ships.Where(p=>p.Key!="player"))ship.Value.gameObject.SetActive(false);
                b.Tick(0);Check(b.Result.outcome==BattleOutcome.Victory && !b.Result.fullyRecovered,"encounter victory keeps damage");
                b.Tick(b.FadeSeconds);b.ReturnToMap();b.ReturnToMap();MainBattleTransition.Debrief.Back();phase=1;frame=Time.frameCount+5;
            }
            else if(phase==1)
            {
                if(MainBattleTransition.IsBusy)return;
                Call(bridge,"Update");
                Check(!manager.IsEncounterOpen && fleet.IsTraveling && !clock.isPaused,"route resumed");
                Check(clock.currentTime==contact && Math.Abs(fleet.PositionAt(contact).X-.2*contact)<1e-8,"same contact day and position");
                Check(!enemy.GetComponent<EngageCollider>().encounterEnabled,"finished encounter not immediately repeated");
                Check(JsonUtility.ToJson(bridge.PlayerDamage)==damageJson,"logical damage retained");
                Contact("P1A1",4,true);
                var b=MainBattleTransition.Active;
                Check(JsonUtility.ToJson(b.Player.CaptureDamage())==damageJson,"second battle restores exact HP and detached sections");
                Check(b.Player.GetComponent<ShipMovement>().Velocity==Vector2.zero,"no map velocity transfer");
                b.RetreatHeld=true;b.Tick(9);Check(b.Result==null,"retreat needs ten seconds");
                b.RetreatHeld=false;b.Tick(0);Check(b.RetreatSeconds==0,"release resets retreat");
                b.RetreatHeld=true;b.Tick(10);Check(b.Result.outcome==BattleOutcome.Retreat && b.Result.fullyRecovered && b.Result.playerDamage==null,"retreat recovers");
                b.Tick(b.FadeSeconds);b.ReturnToMap();MainBattleTransition.Debrief.Back();phase=2;frame=Time.frameCount+5;
            }
            else
            {
                if(MainBattleTransition.IsBusy)return;Call(bridge,"Update");
                Check(!manager.IsEncounterOpen && !fleet.IsTraveling && clock.isPaused && bridge.PlayerDamage==null,"home and recovered");
                var map=bridge.GetComponent<StellarSystemMap>();var view=map.CaptureViewState();
                Check(view.planetID==4 && view.lagrangeID==2,"P4L2 home");
                Debug.Log("PHASE15_ENCOUNTER_TRANSITION_PASS: contact solver, frozen map, victory same-position resume, exact damage reentry, attack contact, retreat/home");
                Finish(0);
            }
        }
        catch(Exception e){Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        if(oldSave!=null){if(hadSave)PlayerPrefs.SetString("ShipBuild.Committed.v2",oldSave);else PlayerPrefs.DeleteKey("ShipBuild.Committed.v2");PlayerPrefs.Save();}
        SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);
    }
}
