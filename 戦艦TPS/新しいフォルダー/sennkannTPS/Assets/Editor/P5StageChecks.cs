using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P5StageChecks
{
    const string Pending="P5StageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        P5StageSetup.CreateMissingAssets();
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
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("P5_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("P5_STAGES_PLAYMODE_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Run()
    {
        int[][] weapons={new[]{4,0,8,8,0,0,0},new[]{2,0,5,4,0,0,0},new[]{6,0,4,3,0,0,0}};
        int[] armor={12,10,14};
        for(int n=3;n<=5;n++)
        {
            string id="P5L"+n;
            var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/"+id+".asset"); MainBattle.ValidateStage(stage);
            Check(stage.formation.ships.Length==37 && stage.difficulty==3 && stage.planets.Length==0,"stage counts difficulty planets");
            Check(stage.playerPosition==new Vector2(-30000,-30000) && stage.playerHeading==0,"player spawn");
            Check(stage.retreatHpRatio==.25f && stage.retreatFlagshipCount==1 && stage.retreatDirection==Vector2.one && stage.retreatDirectionSpecified,"retreat definition");
            var design=stage.formation.presets.Single(p=>p.shipType==ShipType.MissileDestroyer).Resolve();
            Check(design.weaponCounts.SequenceEqual(weapons[n-3]) && design.armor[0].count==armor[n-3],"distinct flagship build");
            Check(design.TurretHP==1000 && design.coreHPSettingID==2 && design.seed==5,"HP and seed");
            foreach(bool retreat in new[]{false,true})
            {
                var store=new InventoryStore(Path.Combine(Application.temporaryCachePath,"p5-"+Guid.NewGuid()+".json"));
                var b=new GameObject("P5 check").AddComponent<MainBattle>(); b.AutoReturn=false; b.enabled=false;
                try
                {
                    b.Initialize(stage,new ShipBuildData(),store,new RewardRandom(()=>.99));
                    foreach(var c in b.GetComponentsInChildren<MonoBehaviour>()) if(c is ShipMovement || c is ShipFiringAI || c is ShipSteeringAI) c.enabled=false;
                    Check(b.Formation.Ships.Count==38 && b.Formation.Flagships.Length==1 && b.Formation.ProtectionTargets.Length==0,"runtime counts");
                    foreach(var data in stage.formation.ships)
                    {
                        var ship=b.Formation.Ships[data.instanceId];
                        Check(Vector2.Distance(ship.transform.position,stage.formation.origin+data.position)<.01,"position");
                        Check(Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,180))<.01,"heading");
                        var ai=ship.GetComponent<ShipSteeringAI>();
                        var settings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",Hidden).GetValue(ai);
                        Check(settings.attackTarget==b.Player.transform,"live player target");
                        if(data.fallback==AIType.BS) Check(settings.fallbackTarget==b.Player.transform,"BS fallback anchor");
                        if(data.major==AIType.TOr) Check(settings.orbitRadius==3000,"orbit radius");
                    }
                    var flagship=b.Formation.Ships[id+"_Ship_001"];
                    Check(flagship.CoreHealth==2000,"flagship core HP");
                    Check(flagship.GetComponentsInChildren<BattleshipSection>().Where(p=>p.Role==BattleshipSectionRole.Turret).All(p=>p.CurrentHealth==1000),"flagship turret HP");
                    if(retreat)
                    {
                        Damage(flagship,1499); b.Tick(.1f);
                        Check(!flagship.GetComponent<ShipMovement>().exitAtBoundary,"above threshold stays");
                        Damage(flagship,1); b.Tick(.1f);
                        Check(flagship.GetComponent<ShipMovement>().exitAtBoundary,"equality starts retreat");
                        flagship.transform.position=new Vector3(29999,29999,0); flagship.transform.rotation=Quaternion.Euler(0,0,-45);
                        flagship.GetComponent<ShipMovement>().Tick(1); b.Tick(0);
                        Check(b.Result!=null && b.Result.outcome==BattleOutcome.Victory && b.Result.retreatingShips.Length==1,"flagship exit victory");
                        Check(Math.Abs(b.Result.retreatingShips[0].coreHpRatio-.25f)<.0001,"retreat damage preserved");
                    }
                    else
                    {
                        Damage(b.Formation.Ships[id+"_Ship_002"],1e9); b.Tick(0); Check(b.Result==null,"escort death not victory");
                        Damage(flagship,1e9); b.Tick(0); Check(b.Result.outcome==BattleOutcome.Victory && b.RewardsSettled,"flagship kill victory");
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
            }
            Debug.Log("P5_STAGE_PASS: "+id);
        }
    }
    static void Damage(BattleshipInstance ship,double amount)
    {
        var core=ship.GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core);
        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{core,amount});
    }
}
