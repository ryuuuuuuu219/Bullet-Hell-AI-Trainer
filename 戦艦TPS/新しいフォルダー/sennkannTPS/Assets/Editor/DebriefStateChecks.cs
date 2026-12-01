using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DebriefStateChecks
{
    const string Pending="DebriefStateChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;}
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;
        EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Finish(1);return;}
        if(!Application.isPlaying || Time.frameCount<4)return;
        try{Run();Debug.Log("DEBRIEF_STATE_PLAYMODE_PASS");Finish(0);}
        catch(Exception e){Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code){SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
    static EnemyDebriefRecord Row(string stage,EnemyDebriefState state)=>new EnemyDebriefRecord{stageId=stage,formationId="shared",instanceId="ship",state=state};
    static MainBattleResult Result(string id,params EnemyDebriefRecord[] rows)=>new MainBattleResult{battleId=id,outcome=BattleOutcome.Victory,enemyRecords=rows};
    static void Run()
    {
        var ledger=new SortieDebriefState();ledger.AddDistance(.125);ledger.AddDistance(1);
        Check(ledger.DistanceText=="1.13","cumulative distance formatted once");
        var first=Result("first",Row("P1",EnemyDebriefState.Retreated),Row("P2",EnemyDebriefState.Neutralized));
        Check(ledger.Apply(first) && !ledger.Apply(first) && ledger.Retreated==1 && ledger.Neutralized==1,"shared formation separated and battle deduplicated");
        ledger.Apply(Result("later",Row("P1",EnemyDebriefState.Destroyed)));
        Check(ledger.Retreated==0 && ledger.Destroyed==1 && ledger.Neutralized==1,"latest encounter replaces previous classification");
        var gear=RewardCatalog.Equipment(0);gear.performance[0]=new ItemPerformance("spreadCorrection",-.12349);
        var duplicate=JsonUtility.FromJson<OwnedItem>(JsonUtility.ToJson(gear));duplicate.instanceId=Guid.NewGuid().ToString();
        var different=JsonUtility.FromJson<OwnedItem>(JsonUtility.ToJson(gear));different.instanceId=Guid.NewGuid().ToString();different.performance[0]=new ItemPerformance("spreadCorrection",-.12359);
        var loot=Result("loot");loot.awardedItems=new[]{gear,RewardCatalog.Weapon(0),duplicate,different};
        ledger.Apply(loot);var display=ledger.DisplayDrops();
        Check(display.Length==3 && display[0].kind==OwnedItemKind.Weapon && display[1].performance[0].value==gear.performance[0].value && display[2].performance[0].value==different.performance[0].value,"stable grouping and exact saved performance deduplication");
        gear.performance[0].value="0";display[1].performance[0].value="0";
        Check(ledger.DisplayDrops()[1].performance[0].value!="0","deep copies on input and display");
        string before=JsonUtility.ToJson(ledger);
        var invalid=Result("invalid",Row("P3",EnemyDebriefState.Destroyed),Row("P3",EnemyDebriefState.Retreated));
        try{ledger.Apply(invalid);throw new Exception("Accepted duplicate enemy");}catch(ArgumentException){}
        Check(JsonUtility.ToJson(ledger)==before,"invalid result makes no partial mutation");
        var defeat=Result("defeat");defeat.outcome=BattleOutcome.Defeat;defeat.awardedItems=new[]{RewardCatalog.Weapon(0)};
        try{ledger.Apply(defeat);throw new Exception("Accepted discarded rewards");}catch(ArgumentException){}
        Check(JsonUtility.ToJson(ledger.Snapshot())==before,"ledger serialization roundtrip");
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset");
        string path=Path.Combine(Application.temporaryCachePath,"debrief-test-"+Guid.NewGuid()+".json");
        MainBattle battle=null;
        try
        {
            battle=new GameObject("Debrief fixture").AddComponent<MainBattle>();battle.AutoReturn=false;
            battle.Initialize(stage,new ShipBuildData(),new InventoryStore(path),new RewardRandom(()=>0));
            var enemies=battle.Formation.Ships.Where(p=>p.Key!="player").ToArray();
            typeof(MainBattle).GetMethod("Leave",Hidden).Invoke(battle,new object[]{enemies[1].Key});
            // Exercise actual damage APIs, not fake victory-target disappearance.
            var core=enemies[0].Value.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
            Damage(enemies[0].Value,core,1e9);
            foreach(var turret in enemies[2].Value.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret).ToArray())Damage(enemies[2].Value,turret,1e9);
            battle.Tick(0);var result=battle.Result;
            Check(result!=null && result.outcome==BattleOutcome.Victory && result.factionName=="宇宙海賊","P4 victory and name snapshot");
            Check(result.enemyRecords.Length==12 && result.enemyRecords.Count(r=>r.state==EnemyDebriefState.Destroyed)==1 && result.enemyRecords.Count(r=>r.state==EnemyDebriefState.Neutralized)==1 && result.enemyRecords.Count(r=>r.state==EnemyDebriefState.Retreated)==10,"core destruction, neutralization, boundary exit and leftovers");
            Check(result.retreatingShips.Length==10 && result.retreatingShips.Select(r=>r.formationId+"/"+r.instanceId).Distinct().Count()==10,"survivors registered without duplicates");
            Check(result.awardedItems.Length>0 && battle.RewardsSettled,"committed drops retained after pending list is cleared");
            var realLedger=new SortieDebriefState();realLedger.Apply(result);
            Check(realLedger.Destroyed==1 && realLedger.Retreated==10 && realLedger.Neutralized==1,"actual battle result accepted by ledger");
            Debug.Log("DEBRIEF_BATTLE_RECORDS_PASS: 12 enemies, 1 destroyed, 1 neutralized, 10 retreating");
        }
        finally{if(battle!=null)UnityEngine.Object.DestroyImmediate(battle.gameObject);if(File.Exists(path))File.Delete(path);}
    }
    static void Damage(BattleshipInstance ship,BattleshipSection section,double amount)
    {
        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{section,amount});
    }
}
