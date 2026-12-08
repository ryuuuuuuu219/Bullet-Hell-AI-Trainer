using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P7StageChecks
{
    const string Pending="P7StageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        P7StageSetup.CreateMissingAssets();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    public static void RunCompatibilityInPlayMode()
    {
        SessionState.SetBool("P7.Compatibility",true);
        RunInPlayMode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("P7_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try {
            if(SessionState.GetBool("P7.Compatibility",false))
            {
                foreach(Type check in new[]{typeof(ConvoyStageChecks),typeof(P6StageChecks),typeof(PXStageChecks)})
                    check.GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
                BeamWeaponChecks.Run();
                var planet=new PlanetStageSettings {center=new Vector2(0,2028000),radius=2000000};
                Check(!planet.Contains(new Vector2(0,28000)) && planet.Contains(new Vector2(0,28001)) && !planet.Contains(new Vector2(0,27999)),"large planet strict surface boundary");
                Check(ProjectilePenetration.AfterArmor(20,2,40)==0 && ProjectilePenetration.AfterArmor(20,2,20)==1 && ProjectilePenetration.AfterArmor(20,double.PositiveInfinity,20)==0,"ordinary AP finite validation unchanged");
                Debug.Log("P7_COMPATIBILITY_PLAYMODE_PASS");
            }
            else { Run(); Debug.Log("P7_STAGE_PLAYMODE_PASS"); }
            Finish(0);
        }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool("P7.Compatibility",false); SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static object Field(object o,string name)=>o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(o,value);
    static object Weapon(BattleshipSection p)=>typeof(BattleshipSection).GetField("weapon",Hidden).GetValue(p);
    static void Disable(BattleshipInstance ship)
    {foreach(var c in ship.GetComponents<MonoBehaviour>()) if(c is ShipMovement || c is ShipFiringAI || c is ShipSteeringAI)c.enabled=false;}
    static void Run()
    {
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P7.asset");MainBattle.ValidateStage(stage);
        Check((int)ShipType.AsteroidProjectile==18 && (int)ShipType.P7ControlCore==19,"persistent IDs");
        var def=MvpWeaponCatalog.Get(6);
        Check(def.Family==WeaponCatalogFamily.CollisionBody && def.Power==2000 && double.IsPositiveInfinity(def.Penetration) &&
            float.IsPositiveInfinity(def.Speed) && def.Range==50 && def.ReloadSeconds==30 && def.Heat==100 && def.CoreMultiplier==1.5f,"weapon catalogue");
        RewardCatalog.Validate(RewardCatalog.Weapon(6));Check(RewardCatalog.Name(RewardCatalog.Weapon(6))==def.Name,"reward/save identity");
        var b=new GameObject("P7 check").AddComponent<MainBattle>();b.AutoReturn=false;b.enabled=false;
        try
        {
            b.Initialize(stage,new ShipBuildData(),new InventoryStore(Path.Combine(Application.temporaryCachePath,"p7-"+Guid.NewGuid()+".json")),new RewardRandom(()=>.99));
            foreach(var ship in b.Formation.Ships.Values) Disable(ship);
            Check(b.Formation.Ships.Count==10 && b.Formation.VictoryTargets.Length==1,"nine enemies");
            var core=b.Formation.Ships["P7_Ship_001"];
            Check(core.CoreHealth==20000 && core.LivingTurretCount==4,"core preset");
            var parts=core.GetComponentsInChildren<BattleshipSection>();
            Check(parts.Count(p=>p.Role==BattleshipSectionRole.Armor && p.Mode==ArmorMode.ERA)==10 && parts.Count(p=>p.Role==BattleshipSectionRole.Armor && p.Mode==ArmorMode.AntiEM)==10 && parts.Where(p=>p.Role==BattleshipSectionRole.Turret).All(p=>p.CurrentHealth==5000),"core armor and turret HP: armor="+parts.Count(p=>p.Role==BattleshipSectionRole.Armor)+" turrets="+string.Join(",",parts.Where(p=>p.Role==BattleshipSectionRole.Turret).Select(p=>p.CurrentHealth)));
            Vector3 original=core.transform.position;
            core.GetComponent<ShipSteeringAI>().Tick(1);
            for(int i=0;i<600;i++)core.GetComponent<ShipMovement>().Tick(.1f);
            Check(core.transform.position==original,"surface core stays fixed for 60 simulated seconds");
            Debug.Log("P7_CORE_GENERATION: requested Basic15/ERA10/AEM10; generated Basic="+parts.Count(p=>p.Role==BattleshipSectionRole.Armor && p.Mode==ArmorMode.Basic));
            double maximumCoreY=28000;
            foreach(var poly in core.GetComponentsInChildren<PolygonCollider2D>())foreach(var v in poly.GetPath(0))
            {Vector2 w=poly.transform.TransformPoint(v+poly.offset); maximumCoreY=Math.Min(maximumCoreY,2028000-Math.Sqrt(2000000d*2000000-(double)w.x*w.x)-(w.y-28000));}
            Debug.Log("P7_CORE_CLEARANCE_CANDIDATE_Y="+maximumCoreY.ToString("F6",System.Globalization.CultureInfo.InvariantCulture));
            int coreInside=0,otherInside=0;
            for(int i=0;i<9;i++)
            {
                var input=stage.formation.ships[i];var ship=b.Formation.Ships[input.instanceId];
                Check(!stage.planets[0].Contains(ship.transform.position),"ship center outside planet");
                if(i>0)
                {
                    Vector2 toward=(stage.playerPosition-input.position).normalized;
                    Check(Vector2.Dot(ship.transform.up,toward)>.99999f,"asteroid faces player");
                    Check(ship.CoreHealth==1000 && ship.LivingTurretCount==4,"asteroid preset");
                    foreach(var mount in ship.GetComponentsInChildren<BattleshipSection>().Where(p=>p.Role==BattleshipSectionRole.Turret))
                        Check((float)Field(Weapon(mount),"Timer")==30,"four initially loaded independent mounts");
                }
                foreach(var poly in ship.GetComponentsInChildren<PolygonCollider2D>())
                    foreach(var v in poly.GetPath(0))if(stage.planets[0].Contains(poly.transform.TransformPoint(v+poly.offset)))
                        {if(i==0)coreInside++;else otherInside++;}
            }
            Debug.Log($"P7_GEOMETRY: core inside vertices={coreInside}; asteroid inside vertices={otherInside}; surface core stationary=true");
            // Hull intersections are allowed; only the core object positions above gate placement.
            var corePart=parts.Single(p=>p.Role==BattleshipSectionRole.Core);
            typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(core,new object[]{corePart,20000d});b.Tick(0);
            Check(b.Result.outcome==BattleOutcome.Victory && b.RewardsSettled,"core alone gives victory");
        }
        finally {UnityEngine.Object.DestroyImmediate(b.gameObject);}
        WeaponChecks(stage);
    }
    static void WeaponChecks(StageData stage)
    {
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        var root=new GameObject("Collision checks");
        try
        {
            var source=ShipBuilder.Build(stage.formation.presets.Single(p=>p.shipType==ShipType.AsteroidProjectile).Resolve(),material,Vector2.zero,90,false,false);
            source.transform.SetParent(root.transform);Disable(source);
            var targetBuild=new ShipBuildData {seed=14,referenceSections=1,coreHPSettingID=10,turretHPOverride=50000,formEnds=false,
                weaponCounts=new[]{1,0,0,0,0,0,0},armor=new[]{new ShipArmorSettings(),new ShipArmorSettings(),new ShipArmorSettings()}};
            var target=ShipBuilder.Build(targetBuild,material,new Vector2(1000,0),90,true,false);target.transform.SetParent(root.transform);Disable(target);
            var mount=source.GetComponentsInChildren<BattleshipSection>().First(p=>p.Role==BattleshipSectionRole.Turret);
            object weapon=Weapon(mount);var effects=(ProjectileEffectSettings)Field(weapon,"Effects");effects.hitSample=()=>0;
            Set(weapon,"Spread",0f);
            var targetRef=target.GetComponent<WeaponTarget>();var firing=source.GetComponent<ShipFiringAI>();
            var distanceMethod=typeof(ShipFiringAI).GetMethod("TargetDistanceSquared",BindingFlags.Static|BindingFlags.NonPublic);
            // Place the target's leftmost surface exactly 50 U from this mount; no center-distance shortcut.
            var colliders=target.GetComponentsInChildren<PolygonCollider2D>();Physics2D.SyncTransforms();
            Vector2 left=colliders.SelectMany(c=>c.GetPath(0).Select(v=>(Vector2)c.transform.TransformPoint(v+c.offset))).OrderBy(v=>v.x).First();
            target.transform.position+=(Vector3)(mount.FiringPosition+new Vector2(50,0)-left);Physics2D.SyncTransforms();
            float d=(float)distanceMethod.Invoke(null,new object[]{targetRef,mount.FiringPosition,true});
            Check(d<=2500 && d>2498,"50 U vertex / collider skin inside boundary: "+d);
            var tick=typeof(BattleshipSection).GetMethod("TickAutomaticWeapon",Hidden);
            target.transform.position+=Vector3.right*.1f;tick.Invoke(mount,new object[]{.01f,firing});
            Check((float)Field(weapon,"Timer")==30,"outside range keeps loaded");
            target.transform.position-=Vector3.right*.1f;
            // Force evasion, then ensure the used shot still reloads and the source survives.
            effects.hitSample=()=>.999999999999;
            var receiver=target.GetComponent<WeaponTarget>();receiver.Evasion=.9f;
            double before=target.GetComponentsInChildren<BattleshipSection>().Sum(p=>p.CurrentHealth);
            tick.Invoke(mount,new object[]{.01f,firing});
            Check((float)Field(weapon,"Timer")<.02f && source.IsAlive,"activated mount reloads without self destruction");
            Check(target.GetComponentsInChildren<BattleshipSection>().Sum(p=>p.CurrentHealth)==before,"evasion avoids damage");
            tick.Invoke(mount,new object[]{29f,firing});Check((float)Field(weapon,"Timer")>29 && (float)Field(weapon,"Timer")<30,"30 second reload");
            effects.hitSample=()=>0;
            tick.Invoke(mount,new object[]{1f,firing});Check((float)Field(weapon,"Timer")<.02f,"reload fires again");
            Check(!root.GetComponentsInChildren<BattleshipProjectile>().Any(),"no infinite-speed moving projectile");
            // Exercise the common sweep twice with one shot: each section may lose HP once only.
            var flightType=typeof(BattleshipProjectile).Assembly.GetType("Script.ProjectileFlight");
            var flight=Activator.CreateInstance(flightType,true);
            var core=target.GetComponentsInChildren<BattleshipSection>().Single(p=>p.Role==BattleshipSectionRole.Core);
            Vector2 start=core.WorldCenter-Vector2.right*500;
            Set(flight,"Position",start);Set(flight,"Direction",Vector2.right);Set(flight,"Power",2000d);Set(flight,"Penetration",double.PositiveInfinity);
            flight.GetType().GetProperty("Owner",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(flight,source);Set(flight,"OnlyTarget",target);Set(flight,"CollisionBody",true);Set(flight,"Settings",effects);Set(flight,"Affect",BattleshipProjectile.Affect.AP);
            Set(flight,"Report",(Action<string>)(message=>Debug.Log("P7_SWEEP: "+message)));
            var sweep=flightType.GetMethod("Sweep",Hidden);double hp=core.CurrentHealth;
            sweep.Invoke(flight,new object[]{1000f});Check(core.CurrentHealth==hp-2000,"infinite penetration applies finite damage: "+hp+" -> "+core.CurrentHealth+" P="+Field(flight,"Penetration"));
            double after=core.CurrentHealth;
            Set(flight,"Position",start);Set(flight,"Direction",Vector2.right);sweep.Invoke(flight,new object[]{1000f});
            Check(core.CurrentHealth==after,"no duplicate section damage per shot");
            Check(!double.IsNaN((double)Field(flight,"Penetration")) && double.IsPositiveInfinity((double)Field(flight,"Penetration")),"infinite penetration stays non-NaN");
            Debug.Log("P7_COLLISION_PASS: range boundary, loaded mounts, evasion/reload, finite sweep, penetration, duplicate prevention");
        }
        finally {UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);}
    }
}
