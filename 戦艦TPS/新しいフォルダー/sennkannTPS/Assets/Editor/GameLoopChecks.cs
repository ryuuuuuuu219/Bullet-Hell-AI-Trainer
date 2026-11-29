using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run only in a validation copy with a separate product name / save directory.
public static class GameLoopChecks
{
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Pending="GameLoopChecks.Pending";
    static int phase,cycle,nextFrame,ledger;
    static double deadline;
    static bool backedUp,hadSave,hadInventory;
    static string oldSave,path,expectedTactic,extraEquipment,battleId,mapView;
    static byte[] oldInventory;
    static ShipBuildData expected;
    static InventoryStore store;
    static IndependentBattle battle;
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase13Validation") throw new InvalidOperationException("Use the isolated validation product name.");
        EditorSceneManager.OpenScene("Assets/Scenes/StellarSystem.unity");
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(!SessionState.GetBool(Pending,false)) return;
        deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick;
    }
    static T Find<T>() where T:UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();
    static void OpenConstruction()
    {
        Check(SceneTransitionManager.OpenConstruction(Find<StellarSystemMap>(),Find<SystemController>(),out var error),error);
    }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline) throw new TimeoutException("Game loop check timed out");
            EditorApplication.isPaused=false; Application.runInBackground=true; EditorApplication.QueuePlayerLoopUpdate();
            if(!Application.isPlaying || Time.frameCount<Math.Max(5,nextFrame)) return;
            if(phase==0)
            {
                store=InventoryStore.Default; path=store.PathName;
                Check(path.Contains("AYBSPhase13Validation"),"isolated inventory path");
                hadInventory=File.Exists(path); oldInventory=hadInventory ? File.ReadAllBytes(path) : null;
                hadSave=PlayerPrefs.HasKey(ShipBuildStore.Key); oldSave=PlayerPrefs.GetString(ShipBuildStore.Key); backedUp=true;
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path,JsonUtility.ToJson(InventoryData.Initial()));
                var equipment=RewardCatalog.Equipment(0,new RewardRandom(()=>.5),1); extraEquipment=equipment.instanceId;
                store.Commit("equipment-fixture",new[]{equipment}); ledger=store.Load().committedBattles.Count;
                Check(ShipBuildStore.TrySave(new ShipBuildData(),out var error),error);
                var clock=Find<SystemController>(); clock.StopAt(123); clock.SortieTime=45;
                mapView=JsonUtility.ToJson(Find<StellarSystemMap>().CaptureViewState());
                OpenConstruction(); phase=1;
            }
            else if(phase==1)
            {
                Check(SceneManager.GetActiveScene().name==SceneTransitionManager.ConstructionSceneName,"construction scene loaded");
                var view=Find<TilingTestScene>();
                Check(view.TryGetBuild(out var build,out var error),error);
                Check(build.tacticInstanceId==expectedTactic || string.IsNullOrEmpty(build.tacticInstanceId) && string.IsNullOrEmpty(expectedTactic),"reopened tactic retained");
                if(cycle==5)
                {
                    Check(build.weaponCounts.Sum()==expected.weaponCounts.Sum(),"final weapon allocation retained");
                    Debug.Log("PHASE13_GAME_LOOP_PASS: five real construction/map/battle/reward/reconstruction cycles; victory, duplicate reward, defeat, retreat, cancel; equipment, weapon allocation, tactic equip/clear and missing-reference gate");
                    Finish(0); return;
                }
                if(cycle==1)
                {
                    view.SelectTacticType(0);
                    expectedTactic=store.Load().items.Single(i=>i.kind==OwnedItemKind.Tactics).instanceId;
                    Check(view.TryGetBuild(out build,out error),error);
                    build.equipmentInstanceIds[0]=extraEquipment;
                    typeof(TilingTestScene).GetMethod("ApplySavedBuild",Hidden).Invoke(view,new object[]{build});
                }
                if(cycle==2)
                {
                    Check(build.equipmentInstanceIds[0]==extraEquipment,"selected equipment survives battle and reconstruction");
                    // Two victories increase the heavy cannon stock from four to six.
                    build.weaponCounts[0]=0; build.weaponCounts[1]=6; build.weaponCounts[3]=4;
                    typeof(TilingTestScene).GetMethod("ApplySavedBuild",Hidden).Invoke(view,new object[]{build});
                }
                if(cycle==4) { view.SelectTacticType(-1); expectedTactic=null; }
                Check(view.TryGetBuild(out expected,out error),error);
                Check(Find<ShipConstructionReturnUI>().TryCommitAndReturn(out error),error);
                phase=2;
            }
            else if(phase==2)
            {
                var map=Find<StellarSystemMap>(); var clock=Find<SystemController>();
                Check(clock.currentTime==123 && clock.SortieTime==45 && clock.isPaused,"map clock retained");
                Check(JsonUtility.ToJson(map.CaptureViewState())==mapView,"map view retained");
                Check(ShipBuildStore.TryLoad(out var saved,out var error),error);
                Check(JsonUtility.ToJson(saved)==JsonUtility.ToJson(expected),"committed build exact match\nexpected="+JsonUtility.ToJson(expected)+"\nsaved="+JsonUtility.ToJson(saved));
                if(cycle==0)
                {
                    var invalid=saved.Snapshot(); invalid.tacticInstanceId="missing";
                    Check(ShipBuildStore.TrySave(invalid,out error),error); map.StartRewardBattleTest();
                    Check(BattleTransition.Active==null && SceneManager.sceneCount==1,"missing tactic blocks sortie");
                    Check(ShipBuildStore.TrySave(saved,out error),error);
                }
                map.StartRewardBattleTest(); battle=BattleTransition.Active; Check(battle!=null,"map sortie starts battle");
                var start=(BattleStartData)typeof(IndependentBattle).GetField("start",Hidden).GetValue(battle);
                Check(JsonUtility.ToJson(start.player)==JsonUtility.ToJson(expected),"battle receives equipped construction snapshot");
                battleId=start.encounterId;
                typeof(IndependentBattle).GetField("rewardRandom",Hidden).SetValue(battle,new RewardRandom(()=>0));
                typeof(IndependentBattle).GetMethod("InitializeRewards",Hidden).Invoke(battle,null);
                if(cycle<3)
                {
                    var ship=cycle==2 ? battle.Duel.PlayerShip : battle.Duel.EnemyShip;
                    var core=ship.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
                    typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,1000000d});
                    battle.CaptureResult();
                    Check(battle.Result.outcome==(cycle==2 ? BattleOutcome.Defeat : BattleOutcome.Victory),"battle result");
                    battle.ReturnToCaller(); battle.ReturnToCaller();
                }
                else if(cycle==3)
                {
                    typeof(IndependentBattle).GetField("retreatHeld",Hidden).SetValue(battle,true);
                    typeof(IndependentBattle).GetField("retreatSeconds",Hidden).SetValue(battle,10f);
                    typeof(IndependentBattle).GetMethod("TickRetreat",Hidden).Invoke(battle,null);
                    Check(battle.Result.outcome==BattleOutcome.Retreat,"retreat timer completes");
                    battle.ReturnToCaller();
                }
                else battle.CancelTest();
                Check(battle.RewardsSettled,"rewards settled before return"); phase=3;
            }
            else
            {
                if(SceneManager.sceneCount!=1) return;
                Check(SceneManager.GetActiveScene().name==SceneTransitionManager.MapSceneName,"battle returned to real map");
                var inventory=store.Load(); if(cycle<2 || cycle==3) ledger++;
                Check(inventory.committedBattles.Count==ledger,"once-only rewards; defeat/cancel do not commit");
                Check(inventory.items.Count(i=>i.kind==OwnedItemKind.Tactics)==1,"earned tactic retained without duplicate");
                var weapon=RewardCatalog.Weapon(1);
                Check(inventory.items.Single(i=>i.kind==weapon.kind && i.family==weapon.family && i.catalogId==weapon.catalogId).quantity==4+Math.Min(cycle+1,2),"weapon rewards added once and retained");
                Check(inventory.items.Any(i=>i.instanceId==extraEquipment),"equipment retained");
                Check(inventory.committedBattles.Contains(battleId)==(cycle<2 || cycle==3),"battle ledger outcome");
                string message=(string)typeof(StellarSystemMap).GetField("sortieMessage",Hidden).GetValue(Find<StellarSystemMap>());
                Check(message.Contains(cycle<2 || cycle==3 ? "報酬確定済み" : "仮報酬を破棄"),"return message matches reward outcome");
                Debug.Log("PHASE13_CYCLE_PASS: "+cycle+" / "+(cycle<2 ? "Victory" : cycle==2 ? "Defeat" : cycle==3 ? "Retreat" : "Cancelled"));
                cycle++; OpenConstruction(); phase=1;
            }
            nextFrame=Time.frameCount+5;
        }
        catch(Exception ex) { Debug.LogException(ex); Finish(1); }
    }
    static void Finish(int code)
    {
        SessionState.SetBool(Pending,false); EditorApplication.update-=Tick;
        if(backedUp)
        {
            if(hadInventory) File.WriteAllBytes(path,oldInventory); else if(File.Exists(path)) File.Delete(path);
            if(hadSave) PlayerPrefs.SetString(ShipBuildStore.Key,oldSave); else PlayerPrefs.DeleteKey(ShipBuildStore.Key);
            PlayerPrefs.Save();
        }
        EditorApplication.Exit(code);
    }
}
