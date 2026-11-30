using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P6StageChecks
{
    const string Pending="P6StageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        P6StageSetup.CreateMissingAssets();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("P6_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("P6_STAGE_PLAYMODE_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Run()
    {
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P6L2.asset"); MainBattle.ValidateStage(stage);
        Check(stage.formation.ships.Length==12 && stage.victoryTargetIds.Length==12 && stage.planets.Length==0 && stage.difficulty==4,"stage configuration");
        Check(stage.playerPosition==new Vector2(0,-25000) && stage.playerHeading==90,"player spawn");
        Check(stage.dropweight.SequenceEqual(new float[]{0,1,0,.5f,0,0,0}),"tactics weights");
        Check(stage.retreatHpRatio==.25f && stage.retreatFlagshipCount==8 && stage.retreatDirection==Vector2.up,"retreat definition");
        var design=stage.formation.presets.Single().Resolve();
        Check(design.weaponCounts.SequenceEqual(new[]{0,2,2,0,0,0,0}) && design.GetCannonMode(1)==CannonMode.Railgun && design.GetCannonMode(2)==CannonMode.Powder,"confirmed weapons");
        Check(design.seed==6 && design.referenceSections==12 && design.armor[0].count==8,"build settings");
        // Kill victory and both sides of the AND retreat condition.
        for(int scenario=0;scenario<3;scenario++)
        {
            var store=new InventoryStore(Path.Combine(Application.temporaryCachePath,"p6-"+Guid.NewGuid()+".json"));
            var b=new GameObject("P6 check").AddComponent<MainBattle>();b.AutoReturn=false;b.enabled=false;
            try
            {
                b.Initialize(stage,new ShipBuildData(),store,new RewardRandom(()=>.99));
                foreach(var c in b.GetComponentsInChildren<MonoBehaviour>()) if(c is ShipMovement || c is ShipFiringAI || c is ShipSteeringAI) c.enabled=false;
                Check(b.Formation.Ships.Count==13 && b.Formation.Flagships.Length==12 && b.Formation.ProtectionTargets.Length==0,"runtime counts");
                foreach(var data in stage.formation.ships)
                {
                    var ship=b.Formation.Ships[data.instanceId];
                    Check(Vector2.Distance(ship.transform.position,stage.formation.origin+data.position)<.01,"fixed position");
                    Check(Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,-90))<.01,"heading");
                    Check(ship.CoreHealth==2000,"core HP");
                    var mounts=ship.GetComponentsInChildren<BattleshipSection>().Where(p=>p.Role==BattleshipSectionRole.Turret).ToArray();
                    Check(mounts.Length==4 && mounts.All(p=>p.CurrentHealth==1000) && mounts.Count(p=>p.CannonMode==CannonMode.Railgun)==2,"runtime railgun mounts and HP");
                    var ai=ship.GetComponent<ShipSteeringAI>();ai.Tick(.1f);
                    Check(ai.ActiveType==AIType.AC && ship.GetComponent<ShipMovement>().Command==ShipThrottle.Stop,"AC stationary");
                }
                BattleshipInstance Ship(int i)=>b.Formation.Ships["P6L2_Ship_"+i.ToString("000")];
                if(scenario==0)
                {
                    for(int i=1;i<=11;i++) Damage(Ship(i),1e9);
                    b.Tick(0);Check(b.Result==null,"eleven kills not victory");
                    Damage(Ship(12),1e9);b.Tick(0);
                    Check(b.Result.outcome==BattleOutcome.Victory && b.RewardsSettled,"all twelve kill victory");
                }
                else
                {
                    if(scenario==1)
                    {
                        Damage(Ship(12),1500);b.Tick(.1f);Check(!Ship(12).GetComponent<ShipMovement>().exitAtBoundary,"HP alone insufficient");
                        for(int i=1;i<=3;i++) Damage(Ship(i),1e9);
                        b.Tick(.1f);Check(!Ship(12).GetComponent<ShipMovement>().exitAtBoundary,"nine flags insufficient");
                        Damage(Ship(4),1e9);
                    }
                    else
                    {
                        for(int i=1;i<=4;i++) Damage(Ship(i),1e9);
                        b.Tick(.1f);Check(!Ship(12).GetComponent<ShipMovement>().exitAtBoundary,"count alone insufficient");
                        Damage(Ship(12),1499);b.Tick(.1f);Check(!Ship(12).GetComponent<ShipMovement>().exitAtBoundary,"HP just above threshold");
                        Damage(Ship(12),1);
                    }
                    b.Tick(.1f);Check(Ship(12).GetComponent<ShipMovement>().exitAtBoundary,"eight flags AND 25 percent equality");
                    for(int i=5;i<=12;i++)
                    {
                        var ship=Ship(i);ship.transform.position=new Vector3(i*200,29999,0);ship.transform.rotation=Quaternion.identity;
                        ship.GetComponent<ShipMovement>().Tick(1);
                    }
                    b.Tick(0);Check(b.Result!=null && b.Result.outcome==BattleOutcome.Victory && b.Result.retreatingShips.Length==8,"eight retreats victory");
                    Check(Math.Abs(b.Result.retreatingShips.Single(x=>x.instanceId=="P6L2_Ship_012").coreHpRatio-.25f)<.0001,"retreat HP retained");
                }
                Debug.Log("P6_SCENARIO_PASS: "+scenario);
            }
            finally {UnityEngine.Object.DestroyImmediate(b.gameObject);}
        }
    }
    static void Damage(BattleshipInstance ship,double amount)
    {
        var core=ship.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,amount});
    }
}
