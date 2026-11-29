using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEngine;

public static class InventoryChecks
{
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    public static void RunInPlayMode()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        SessionState.SetBool("InventoryChecks.Pending",true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool("InventoryChecks.Pending",false)) EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;
        EditorApplication.QueuePlayerLoopUpdate();
        if(!Application.isPlaying || Time.frameCount<3) return;
        EditorApplication.update-=Tick; SessionState.SetBool("InventoryChecks.Pending",false);
        try { Run(); Debug.Log("PHASE12_INVENTORY_PLAYMODE_PASS"); EditorApplication.Exit(0); }
        catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
    static void Run()
    {
        RewardRandomChecks.Run();
        string path=Path.Combine(Application.temporaryCachePath,"inventory-check-"+Guid.NewGuid().ToString("N")+".json");
        var store=new InventoryStore(path);
        try
        {
            var first=store.Load(); Check(first.items.Count==18,"initial 6 weapons + 12 equipment");
            Check(first.items.Where(i=>i.kind==OwnedItemKind.Weapon).Sum(i=>i.quantity)==38,"initial weapon quantities");
            var random=new RewardRandom(new System.Random(54));
            for(int family=0;family<12;family++) for(int j=0;j<100;j++) RewardCatalog.Validate(RewardCatalog.Equipment(family,random,j%2==0 ? 1:10000));
            var equipment=RewardCatalog.Equipment(6,random,10000);
            var tactic=RewardCatalog.Tactics(0,new RewardRandom(()=>.5));
            store.Commit("battle",new[]{RewardCatalog.Weapon(0),equipment,tactic});
            var loaded=new InventoryStore(path).Load();
            Check(loaded.items.Count==20 && loaded.committedBattles.Count==1,"reward save/reload");
            Check(loaded.items.First(i=>i.kind==OwnedItemKind.Weapon && i.family==0 && i.catalogId==0).quantity==7,"weapon aggregation");
            store.Commit("battle",new[]{RewardCatalog.Weapon(0)});
            Check(store.Load().items.First(i=>i.kind==OwnedItemKind.Weapon && i.family==0 && i.catalogId==0).quantity==7,"reload dedup");
            var sameEquipment=RewardCatalog.Equipment(6);
            var sameTactic=RewardCatalog.Tactics(0,new RewardRandom(()=>.5));
            store.Commit("duplicates",new[]{sameEquipment,sameTactic});
            loaded=store.Load();
            Check(loaded.items.Count(i=>i.kind==OwnedItemKind.Equipment && i.family==6)==3,"identical equipment retained");
            Check(loaded.items.Count(i=>i.kind==OwnedItemKind.Tactics)==1,"identical tactics discarded");
            var build=new ShipBuildData(); InventoryStore.ApplyEquipment(build,loaded);
            string previous=build.equipmentInstanceIds[6]; build.equipmentInstanceIds[6]=equipment.instanceId;
            InventoryStore.ApplyEquipment(build,loaded);
            Check(Math.Abs(build.baseSpeed-equipment.Value("speed"))<.001 && loaded.items.Any(i=>i.instanceId==previous),"equipment swap preserves previous");
            Check(build.TryCreateConstructionSnapshot(out var snapshot,out string error),error);
            Check(snapshot.equipmentInstanceIds[6]==equipment.instanceId && snapshot.baseSpeed==build.baseSpeed,"construction snapshot");
            bool hadBuild=PlayerPrefs.HasKey(ShipBuildStore.Key); string previousBuild=PlayerPrefs.GetString(ShipBuildStore.Key);
            try
            {
                Check(ShipBuildStore.TrySave(build,out error),error);
                Check(ShipBuildStore.TryLoad(out var reread,out error),error);
                Check(reread.equipmentInstanceIds[6]==equipment.instanceId && reread.baseSpeed==build.baseSpeed,"build save/load selected individual");
            }
            finally { if(hadBuild) PlayerPrefs.SetString(ShipBuildStore.Key,previousBuild); else PlayerPrefs.DeleteKey(ShipBuildStore.Key); PlayerPrefs.Save(); }
            InventoryStore.ValidateWeapons(build,loaded);
            build.weaponCounts[0]=8; build.referenceSections=16;
            bool rejected=false;
            try { InventoryStore.ValidateWeapons(build,loaded); } catch(ArgumentException) { rejected=true; }
            Check(rejected,"unowned weapon quantity blocked");
            string before=File.ReadAllText(path);
            var invalid=RewardCatalog.Equipment(0); invalid.performance[0].value="-1.0001";
            rejected=false; try { store.Commit("bad",new[]{invalid}); } catch(ArgumentException) { rejected=true; }
            Check(rejected && File.ReadAllText(path)==before,"invalid commit leaves file untouched");
            foreach(var weights in new[]{new float[7],new float[6],new[]{1f,-1,0,0,0,0,0},new[]{float.NaN,0,0,0,0,0,0}})
            { rejected=false; try { new BattleRewardRules{dropweight=weights}.Validate(); } catch(ArgumentException) { rejected=true; } Check(rejected,"invalid weight table"); }
            for(int i=0;i<1000;i++) { var item=new BattleRewardRules().RollTactics(random); Check(item.catalogId<=1,"P4 weighted candidates"); RewardCatalog.Validate(item); }
            for(int id=0;id<7;id++) for(int i=0;i<100;i++) RewardCatalog.Validate(RewardCatalog.Tactics(id,random));
            for(int formation=0;formation<4;formation++) foreach(int id in new[]{5,6})
                Check(RewardCatalog.Tactics(id,new RewardRandom(()=>(formation+.5)/4)).Value("陣形")==formation,"four uniform formations");
            File.WriteAllText(path,"{}"); rejected=false; try { store.Load(); } catch(Exception) { rejected=true; }
            Check(rejected,"corrupt save rejected without initial reset"); File.WriteAllText(path,before);
            RuntimeBattle(store);
            EquipmentRuntime(loaded);
            StatusEffectChecks.Run(); MvpWeaponCatalogChecks.Run(); BeamWeaponChecks.Run();
            PenetrationV2Checks.Run();
            var regressionScene=new GameObject("Regression tiling scene");
            try { regressionScene.AddComponent<TilingTestScene>(); ScriptRegressionChecks.Run(); ScriptRegressionChecks.RunEffectsChecks(); }
            finally { UnityEngine.Object.DestroyImmediate(regressionScene); }
            Debug.Log("PHASE12_COMBAT_REGRESSION_PASS");
            Debug.Log("INVENTORY_SAVE_PASS: initial stock, equipment sampling, atomic commit, reload dedup, duplicate policy, construction, malformed saves and weights");
        }
        finally { if(File.Exists(path)) File.Delete(path); }
    }
    static void EquipmentRuntime(InventoryData inventory)
    {
        var build=DuelSandbox.TestDesign(); InventoryStore.ApplyEquipment(build,inventory);
        build.spreadReduction=.5f; build.reloadReduction=1; build.barrierReduction=.25f; build.barrierRefraction=.75f;
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        var ship=ShipBuilder.Build(build,material,Vector2.zero,0,false,false,true);
        try
        {
            Check(ship.ConstructionSnapshot.equipmentInstanceIds.Length==12,"runtime retains selected IDs");
            Check(ship.barrierReduction==.25f && ship.barrierRefraction==.75f,"barrier individual applied");
            foreach(var turret in ship.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret))
            {
                object runtime=typeof(BattleshipSection).GetProperty("ConstructionWeapon",Hidden).GetValue(turret);
                var type=runtime.GetType();
                double interval=Convert.ToDouble(type.GetField("Interval").GetValue(runtime));
                Check(Math.Abs(interval-.1)<.0001,"loader floor");
                var definition=(MvpWeaponDefinition)type.GetField("Definition").GetValue(runtime);
                int count=build.weaponIDs.Select((id,i)=>id==definition.LocalId ? build.weaponCounts[i]:0).Sum();
                float spread=Convert.ToSingle(type.GetField("Spread").GetValue(runtime));
                Check(Math.Abs(spread-MvpWeaponCatalog.ComposeSpread(definition.BaseSpreadDegrees??0,count)*.5)<.001,"spread reduction after sum");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(ship.gameObject); UnityEngine.Object.DestroyImmediate(material); }
    }
    static void RuntimeBattle(InventoryStore store)
    {
        foreach(int scenario in new[]{0,1,2,3})
        {
            var go=new GameObject("Reward integration check"); var battle=go.AddComponent<IndependentBattle>();
            try
            {
                typeof(IndependentBattle).GetField("inventoryStore",Hidden).SetValue(battle,store);
                typeof(IndependentBattle).GetField("rewardRandom",Hidden).SetValue(battle,new RewardRandom(()=>0));
                var start=new BattleStartData { encounterId=Guid.NewGuid().ToString("N"), player=DuelSandbox.TestDesign(),enemy=DuelSandbox.TestDesign(),
                    rewards=new BattleRewardRules{stageClear=true} };
                typeof(IndependentBattle).GetMethod("Initialize",Hidden).Invoke(battle,new object[]{start});
                int count=store.Load().committedBattles.Count;
                var ship=scenario==1 ? battle.Duel.PlayerShip : battle.Duel.EnemyShip;
                if(scenario<2)
                {
                    var core=ship.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
                    typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,1000000d});
                }
                else if(scenario==2)
                {
                    foreach(var turret in ship.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret).ToArray())
                        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{turret,1000000d});
                }
                else
                {
                    typeof(IndependentBattle).GetField("retreatSeconds",Hidden).SetValue(battle,9.9f);
                    typeof(IndependentBattle).GetMethod("TickRetreat",Hidden).Invoke(battle,null);
                    Check((float)typeof(IndependentBattle).GetField("retreatSeconds",Hidden).GetValue(battle)==0,"release resets retreat");
                    typeof(IndependentBattle).GetField("retreatSeconds",Hidden).SetValue(battle,10f);
                    typeof(IndependentBattle).GetField("retreatHeld",Hidden).SetValue(battle,true);
                    typeof(IndependentBattle).GetMethod("TickRetreat",Hidden).Invoke(battle,null);
                }
                battle.CaptureResult(); battle.CaptureResult();
                Check(battle.Result.outcome==(scenario==1 ? BattleOutcome.Defeat : scenario==3 ? BattleOutcome.Retreat : BattleOutcome.Victory),"real battle outcome");
                Check(battle.RewardsSettled,"runtime settlement");
                Check(store.Load().committedBattles.Count==count+(scenario==1?0:1),"runtime save once / defeat discard");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        Debug.Log("REWARD_BATTLE_RUNTIME_PASS: actual core destruction -> result -> inventory, victory, defeat, neutral victory and retreat");
    }
}
