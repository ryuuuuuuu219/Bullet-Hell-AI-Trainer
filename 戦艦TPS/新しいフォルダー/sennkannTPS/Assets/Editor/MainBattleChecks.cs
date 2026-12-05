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

public static class MainBattleChecks
{
    const string Pending="MainBattleChecks.Pending";
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
    static double deadline;
    static int phase,frame,callbacks;
    static MainBattle battle;
    static SystemController clock;
    static string oldSave;
    static bool hadSave;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    [MenuItem("AYBS/Stage Data/Connect P4 main battle")]
    public static void ConnectScene()
    {
        StageDataSetup.CreateMissingAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/StellarSystem.unity");
        var map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>();
        map.p4MainStage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset");
        EditorUtility.SetDirty(map); EditorSceneManager.SaveScene(map.gameObject.scene);
    }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated validation product name.");
        ConnectScene(); SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Damage(BattleshipInstance ship,BattleshipSection section,double amount)
        =>typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(ship,new object[]{section,amount});
    static void Sink(BattleshipInstance ship)=>Damage(ship,ship.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core),1e9);
    static void Disarm(BattleshipInstance ship)
    { foreach(var s in ship.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret)) Damage(ship,s,1e9); }
    static MainBattle Create(StageData stage,Func<double> draws=null,ShipBuildData build=null)
    {
        var b=new GameObject("Main battle check").AddComponent<MainBattle>(); b.AutoReturn=false; b.enabled=false;
        b.Initialize(stage,build ?? new ShipBuildData(),new InventoryStore(Path.Combine(Application.temporaryCachePath,"main-battle-"+Guid.NewGuid()+".json")),new RewardRandom(draws ?? (()=>.99)));
        foreach(var c in b.GetComponentsInChildren<MonoBehaviour>()) if(c is ShipMovement || c is ShipFiringAI || c is ShipSteeringAI) c.enabled=false;
        return b;
    }
    static void RunRules(StageData stage)
    {
        var b=Create(stage,()=>0);
        try
        {
            Check(b.Formation.Ships.Count==13,"P4 twelve enemies plus player");
            foreach(var ship in b.Formation.Ships.Values) Check(ship.GetComponent<ShipMovement>().Velocity==Vector2.zero,"spawn zero velocity");
            var m=b.Player.GetComponent<ShipMovement>();
            var oldCenter=new Vector2(Mathf.Cos(315*Mathf.Deg2Rad),Mathf.Sin(315*Mathf.Deg2Rad))*(30000+30000*1.3f);
            Check(Mathf.Abs(stage.planets[0].center.magnitude-stage.planets[0].radius-(oldCenter.magnitude-30000))<.1f,"P4 radius migration preserves origin surface distance");
            Check(Vector2.Distance(stage.planets[0].center.normalized,oldCenter.normalized)<.000001f,"P4 radius migration preserves direction");
            var pair=new[]{new PlanetStageSettings {center=new Vector2(100,0),radius=1,gravitySpeed=3},new PlanetStageSettings {center=new Vector2(0,100),radius=1,gravitySpeed=4}};
            Check(PlanetStageSettings.GravityAt(pair,Vector2.zero)==new Vector2(.03f,.04f),"two planets sum vectors");
            m.planets=pair; m.transform.position=Vector3.zero; m.Tick(1);
            Check(Vector2.Distance(m.transform.position,new Vector2(.03f,.04f))<.001f,"ship applies summed gravity");
            pair[1].center=new Vector2(-100,0); pair[1].gravitySpeed=3;
            Check(PlanetStageSettings.GravityAt(pair,Vector2.zero)==Vector2.zero,"opposite gravity cancels");
            m.planets=stage.planets; m.transform.position=stage.playerPosition;
 var pos=(Vector2)m.transform.position; m.Tick(1);
            Check(Vector2.Distance(m.transform.position,pos+(stage.planets[0].center-pos).normalized*(5*stage.planets[0].radius/Vector2.Distance(stage.planets[0].center,pos)))<.01,"ship surface gravity 5 U/s with distance attenuation");
            m.planets=Array.Empty<PlanetStageSettings>(); m.transform.position=new Vector3(29999,0); m.SetThrottle(ShipThrottle.AheadFull); m.Tick(1);
            Check(m.transform.position.x==30000 && m.Velocity.x>0,"boundary clamps without velocity reset");
            m.transform.position=new Vector3(29000,-29000); m.planets=new[]{new PlanetStageSettings {center=new Vector2(31000,-29000),radius=1500}}; m.Tick(10);
            Check(Vector2.Distance(m.transform.position,m.planets[0].center)>=1499.9f,"planet forbids entry");
            Sink(b.Formation.Ships["corvette-a-01"]); b.Tick(0); Check(b.Result==null,"corvette is not victory target");
            Disarm(b.Formation.Ships["miner-01"]); b.Tick(0); Check(b.Result==null,"enemy neutralization does not win main battle");
            Sink(b.Formation.Ships["miner-01"]); b.RetreatHeld=true; b.Tick(10);
            Check(b.Result.outcome==BattleOutcome.Victory && b.RewardsSettled && !b.Result.returnToBase,"objective victory precedes retreat and settles rewards");
            var store=(InventoryStore)typeof(MainBattle).GetField("store",Hidden).GetValue(b);
            var count=store.Load().committedBattles.Count; b.Tick(2); Check(store.Load().committedBattles.Count==count,"reward exactly once");
        }
        finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
        b=Create(stage,()=>0);
        try
        {
            var store=(InventoryStore)typeof(MainBattle).GetField("store",Hidden).GetValue(b);
            var saved=File.ReadAllBytes(store.PathName); File.WriteAllText(store.PathName,"{}");
            Sink(b.Formation.Ships["miner-01"]); b.Tick(0);
            Check(b.Result.outcome==BattleOutcome.Victory && !b.RewardsSettled,"save failure retains outcome");
            b.ReturnToMap(); Check(!b.RewardsSettled,"save failure blocks return");
            File.WriteAllBytes(store.PathName,saved); b.Tick(0);
            Check(!b.RewardsSettled,"no implicit retry"); b.RetryRewards();
            Check(b.RewardsSettled && store.Load().committedBattles.Count==1,"retry commits original result once");
        }
        finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
        b=Create(stage);
        try
        {
            b.RetreatHeld=true; b.Tick(9); Check(b.Result==null,"retreat needs ten seconds"); b.RetreatHeld=false; b.Tick(.1f); Check(b.RetreatSeconds==0,"release resets retreat");
            b.RetreatHeld=true; b.Tick(10); Check(b.Result.outcome==BattleOutcome.Retreat && b.Result.returnToBase && b.Result.fullyRecovered,"retreat goes home healed");
        }
        finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
        b=Create(stage);
        try { Disarm(b.Player); Sink(b.Formation.Ships["miner-01"]); b.Tick(10); Check(b.Result.reason=="無力化" && b.RewardsSettled,"neutralization defeats simultaneous victory"); }
        finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
        var copy=UnityEngine.Object.Instantiate(stage); copy.formation=UnityEngine.Object.Instantiate(stage.formation);
        try
        {
            copy.protectionTargetIds=new[]{"corvette-a-01"}; b=Create(copy);
            Sink(b.Formation.Ships["corvette-a-01"]); Sink(b.Player); Sink(b.Formation.Ships["miner-01"]); b.Tick(10);
            Check(b.Result.reason=="護衛対象全滅","escort loss highest priority"); UnityEngine.Object.DestroyImmediate(b.gameObject);
            copy.protectionTargetIds=Array.Empty<string>(); copy.retreatFlagshipCount=1; copy.retreatHpRatio=1; copy.retreatDirection=Vector2.right; copy.retreatDirectionSpecified=true;
            b=Create(copy); b.Tick(0);
            var miner=b.Formation.Ships["miner-01"]; var motor=miner.GetComponent<ShipMovement>(); miner.transform.position=new Vector3(30000,0); motor.planets=Array.Empty<PlanetStageSettings>(); motor.Tick(.01f); b.Tick(0);
            Check(b.Result.outcome==BattleOutcome.Victory && b.Result.retreatingShips.Length==1 && b.Result.retreatingShips[0].instanceId=="miner-01" && b.Result.retreatingShips[0].coreHpRatio==1,"retreat boundary ID and HP result, objective disappearance wins");
            UnityEngine.Object.DestroyImmediate(b.gameObject);
            copy.planets=new[]{new PlanetStageSettings {center=new Vector2(29000,29000),radius=30000}}; copy.formation.ships[0].position=new Vector2(9000,29000);
            bool rejected=false; try { MainBattle.ValidateStage(copy); } catch(ArgumentException) { rejected=true; } Check(rejected,"invalid spawn rejected");
            copy.formation.ships[0].position=stage.formation.ships[0].position;
            copy.planets=new[]{stage.planets[0],new PlanetStageSettings {center=copy.playerPosition,radius=10}};
            rejected=false; try { MainBattle.ValidateStage(copy); } catch(ArgumentException) { rejected=true; } Check(rejected,"second planet rejects player spawn");
            copy.planets[1].center=new Vector2(-20000,20000);
            b=Create(copy);
            Check(b.GetComponentsInChildren<LineRenderer>().Count(l=>l.name.StartsWith("Planet "))==2,"two planets rendered");
            var movement=b.Player.GetComponent<ShipMovement>();
            movement.planets=new[]{new PlanetStageSettings {center=new Vector2(20000,20000),radius=100},new PlanetStageSettings {center=new Vector2(0,100),radius=50}};
            movement.transform.position=Vector3.zero; movement.transform.rotation=Quaternion.identity;
            movement.SetThrottle(ShipThrottle.AheadFull); movement.Tick(100f/movement.Performance.MaximumSpeed);
            Check(!movement.planets.Any(p=>p.Contains(movement.transform.position)),"second planet blocks movement");
            UnityEngine.Object.DestroyImmediate(b.gameObject);
            copy.planets=Array.Empty<PlanetStageSettings>(); MainBattle.ValidateStage(copy);
            b=Create(copy); Check(!b.GetComponentsInChildren<LineRenderer>().Any(l=>l.name.StartsWith("Planet ")),"empty planet list renders none");
            UnityEngine.Object.DestroyImmediate(b.gameObject);
            copy.planets=new[]{new PlanetStageSettings {center=new Vector2(float.NaN,0),radius=10}};
            rejected=false; try { MainBattle.ValidateStage(copy); } catch(ArgumentException) { rejected=true; } Check(rejected,"invalid planet rejected");
            Debug.Log("MULTI_PLANET_PASS: summed and cancelling gravity, multiple circles, second planet spawn/movement exclusion, no planets, invalid values");
        }
        finally { UnityEngine.Object.DestroyImmediate(copy.formation); UnityEngine.Object.DestroyImmediate(copy); }
        Debug.Log("PHASE16_RULES_PASS: P4, objective-only victory, priority, retreat timer, rewards, gravity, planet, boundary and retreat IDs");
    }
    static void ProjectileGravity()
    {
        var type=typeof(BattleshipProjectile).Assembly.GetType("Script.ProjectileFlight");
        var shot=Activator.CreateInstance(type,true);
        void Set(string name,object value)=>type.GetField(name,Hidden).SetValue(shot,value);
        object Get(string name)=>type.GetField(name,Hidden).GetValue(shot);
        Set("Position",new Vector2(-100000,-100000)); Set("Direction",Vector2.right); Set("Power",100d); Set("Penetration",100d);
        var advance=type.GetMethod("Advance",Hidden);
        advance.Invoke(shot,new object[]{1f,100f,0d,new Vector2(0,5)});
        var first=(Vector2)Get("Position");
        Check(Vector2.Distance(first,new Vector2(-99900,-99995))<.01,"shell speed plus drift");
        advance.Invoke(shot,new object[]{1f,100f,0d,new Vector2(0,5)});
        Check(Vector2.Distance((Vector2)Get("Position"),first+new Vector2(100,5))<.01,"gravity is velocity, not accumulated acceleration");
        Debug.Log("PHASE16_PROJECTILE_GRAVITY_PASS");
    }
    static void AmmoAndGravityScope(StageData stage)
    {
        int shells=0,missiles=0,beams=0;
        // Current construction permits at most five weapon types per ship.
        foreach(var counts in new[]{new[]{1,1,1,1,0,0,0},new[]{0,0,0,0,1,1,0}})
        {
            var b=Create(stage,null,new ShipBuildData {referenceSections=counts.Sum()+2,weaponCounts=counts});
            try
            {
                Check(b.MissileAmmo==BattleshipProjectile.Affect.HE,"initial missile ammo HE");
                b.SelectAmmo(0,BattleshipProjectile.Affect.APCR); b.SelectAmmo(1,BattleshipProjectile.Affect.Electron); b.SelectAmmo(2,BattleshipProjectile.Affect.HESH);
                foreach(var mount in b.Player.GetComponentsInChildren<BattleshipSection>())
                {
                    var weapon=typeof(BattleshipSection).GetProperty("ConstructionWeapon",Hidden).GetValue(mount); if(weapon==null) continue;
                    var t=weapon.GetType(); string kind=t.GetField("Kind").GetValue(weapon).ToString();
                    var affect=(BattleshipProjectile.Affect)t.GetField("Affect").GetValue(weapon);
                    bool beam=kind=="Beam" || kind=="PulseBeam",missile=kind=="AntiShipMissile";
                    Check(affect==(beam ? BattleshipProjectile.Affect.Electron : missile ? BattleshipProjectile.Affect.HESH : BattleshipProjectile.Affect.APCR),"ammo applied by category");
                    var root=new GameObject("Test shot"); root.transform.SetParent(b.transform);
                    b.Player.GetComponent<ShipMovement>().planets=new[]{new PlanetStageSettings {center=new Vector2(100,0),radius=1,gravitySpeed=2},new PlanetStageSettings {center=new Vector2(0,100),radius=1,gravitySpeed=3}};
                    typeof(BattleshipProjectile).GetMethod("Fire",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{mount,weapon,Vector2.up,null,root.transform});
                    var shot=root.GetComponentInChildren<BattleshipProjectile>();
                    var fields=(PlanetStageSettings[])typeof(BattleshipProjectile).GetField("planets",Hidden).GetValue(shot);
                    float gravity=fields.Sum(p=>p.gravitySpeed);
                    Check(gravity==(beam || missile ? 0 : 5) && fields.Length==(beam || missile ? 0 : 2),"only real shell weapons get all planetary gravity");
                    var flight=typeof(BattleshipProjectile).GetField("flight",Hidden).GetValue(shot);
                    var surfaces=(PlanetStageSettings[])flight.GetType().GetField("Planets",Hidden).GetValue(flight);
                    Check(surfaces.Length==2,"all weapon families receive planet surface collision settings");
                    b.Player.GetComponent<ShipMovement>().planets[0].gravitySpeed=99;
                    Check(fields.Length==0 || fields[0].gravitySpeed==2,"projectile planet snapshot is independent");
                    Check(surfaces[0].gravitySpeed==2,"surface collision snapshot is independent");
                    if(beam) beams++; else if(missile) missiles++; else shells++;
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(b.gameObject); }
        }
        Check(shells==3 && missiles==1 && beams==2,"all weapon families tested");
        Debug.Log("PHASE16_AMMO_GRAVITY_SCOPE_PASS: all six weapon families, missile HE default, immediate selection, missile/beam excluded from gravity");
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("PHASE16_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4 || Time.frameCount<frame) return;
        try
        {
            if(phase==0)
            {
                var map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>(); RunRules(map.p4MainStage); ProjectileGravity(); AmmoAndGravityScope(map.p4MainStage);
                hadSave=PlayerPrefs.HasKey("ShipBuild.Committed.v2"); oldSave=PlayerPrefs.GetString("ShipBuild.Committed.v2");
                Check(ShipBuildStore.TrySave(new ShipBuildData(),out var error),error);
                clock=UnityEngine.Object.FindFirstObjectByType<SystemController>(); clock.StopAt(123);
                map.StartP4MainBattle(); battle=MainBattleTransition.Active; Check(battle!=null,"map enters main battle"); battle.AutoReturn=false;
                Check(!map.gameObject.activeInHierarchy && Time.timeScale==1,"caller suspended, game time runs"); phase=1; frame=Time.frameCount+4;
            }
            else if(phase==1)
            {
                Check(clock.currentTime==123,"map clock frozen"); battle.RetreatHeld=true; battle.Tick(10); battle.Tick(battle.FadeSeconds); battle.ReturnToMap(); battle.ReturnToMap(); MainBattleTransition.Debrief.Back(); phase=2; frame=Time.frameCount+4;
            }
            else if(phase==2)
            {
                var map=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>();
                Check(SceneManager.GetActiveScene().name=="StellarSystem" && map.LastMainBattleResult.outcome==BattleOutcome.Retreat,"caller restored with result");
                Check(map.CaptureViewState().planetID==4 && map.CaptureViewState().lagrangeID==2 && clock.currentTime==123,"P4L2 return and clock preserved");
                Check(!MainBattleTransition.IsBusy && SceneManager.sceneCount==1,"temporary scene unloaded");
                Check(MainBattleTransition.TryStart(map.p4MainStage,new ShipBuildData(),r=>callbacks++,out var error),error);
                battle=MainBattleTransition.Active; Check(battle.Player.CoreHealth==battle.Player.CoreHealthLimit,"next battle fully recovered");
                battle.FadeSeconds=.25f; Sink(battle.Formation.Ships["miner-01"]); battle.Tick(0); battle.Tick(.1f);
                Check(MainBattleTransition.Active==battle && Time.timeScale==1,"fade keeps game time running before return");
                battle.Tick(.2f); battle.ReturnToMap(); MainBattleTransition.Debrief.Back(); phase=3; frame=Time.frameCount+4;
            }
            else
            {
                Check(callbacks==1 && !MainBattleTransition.IsBusy,"single delivery and cleanup");
                Debug.Log("PHASE16_TRANSITION_PASS: real map -> P4 -> P4L2, frozen map clock, recovered reentry, victory return, single delivery and scene cleanup"); Finish(0);
            }
        }
        catch(Exception ex) { Debug.LogException(ex); Finish(1); }
    }
    static void Finish(int code)
    {
        if(oldSave!=null) { if(hadSave) PlayerPrefs.SetString("ShipBuild.Committed.v2",oldSave); else PlayerPrefs.DeleteKey("ShipBuild.Committed.v2"); PlayerPrefs.Save(); }
        SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code);
    }
}
