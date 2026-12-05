using System;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlanetSurfaceChecks
{
    const string Pending="PlanetSurfaceChecks.Pending";
    const BindingFlags Fields=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly Type Flight=typeof(BattleshipProjectile).Assembly.GetType("Script.ProjectileFlight");
    static double deadline;
    static object Get(object f,string name)=>Flight.GetField(name,Fields).GetValue(f);
    static void Set(object f,string name,object value)=>Flight.GetField(name,Fields).SetValue(f,value);
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    static PlanetStageSettings Planet(float x=100,float y=0,float r=10)=>new PlanetStageSettings {center=new Vector2(x,y),radius=r};
    static object Shot(BattleshipProjectile.Affect affect,Vector2 position,PlanetStageSettings[] planets,float radius=0)
    {
        var f=Activator.CreateInstance(Flight,true);
        Set(f,"Position",position); Set(f,"Direction",Vector2.right); Set(f,"Power",10d); Set(f,"Penetration",10d);
        Set(f,"Affect",affect); Set(f,"Settings",new ProjectileEffectSettings()); Set(f,"BlastRadius",15f);
        Set(f,"Radius",radius); Set(f,"Planets",planets); return f;
    }
    static void Sweep(object f,float distance)=>Flight.GetMethod("Sweep",Fields).Invoke(f,new object[]{distance});
    static void Near(object f,Vector2 expected,string label)=>Check(Vector2.Distance((Vector2)Get(f,"Position"),expected)<.002f,label);
    static void ClearExplosions() { foreach(var e in UnityEngine.Object.FindObjectsByType<ExplosionEffect>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(e.gameObject); }
    static void Run()
    {
        foreach(BattleshipProjectile.Affect affect in Enum.GetValues(typeof(BattleshipProjectile.Affect)))
        {
            ClearExplosions();
            var f=Shot(affect,Vector2.zero,new[]{Planet(200),Planet()}); Sweep(f,1000);
            Near(f,new Vector2(90,0),"nearest planet / high speed "+affect);
            Check((double)Get(f,"Power")==0,"stopped "+affect);
            bool explosive=affect==BattleshipProjectile.Affect.HE || affect==BattleshipProjectile.Affect.HEAT || affect==BattleshipProjectile.Affect.HESH || affect==BattleshipProjectile.Affect.Plasma;
            var blasts=UnityEngine.Object.FindObjectsByType<ExplosionEffect>(FindObjectsSortMode.None);
            Check(blasts.Length==(explosive?1:0),"existing explosion classification "+affect);
            if(explosive) Check(Vector2.Distance(blasts[0].transform.position,new Vector2(90,0))<.002f,"surface explosion position");
            Sweep(f,1000); Check(UnityEngine.Object.FindObjectsByType<ExplosionEffect>(FindObjectsSortMode.None).Length==blasts.Length,"one explosion only");
        }
        ClearExplosions();
        var ap=BattleshipProjectile.Affect.AP;
        var shot=Shot(ap,Vector2.zero,new[]{Planet()},2); Sweep(shot,88);
        Near(shot,new Vector2(90,0),"finite projectile radius contacts surface"); Check((double)Get(shot,"Power")==0,"endpoint included");
        shot=Shot(ap,new Vector2(0,10),new[]{Planet()}); Sweep(shot,1000); Near(shot,new Vector2(100,10),"tangent contact");
        shot=Shot(ap,new Vector2(0,11),new[]{Planet()}); Sweep(shot,1000); Near(shot,new Vector2(1000,11),"near miss");
        foreach(var p in new[]{new Vector2(90,0),new Vector2(100,0)})
        { shot=Shot(ap,p,new[]{Planet()}); Sweep(shot,0); Check((double)Get(shot,"Power")==0,"initial surface/interior zero-step"); }
        shot=Shot(ap,Vector2.zero,new[]{Planet(1000010,0,1000000)}); Sweep(shot,1000); Near(shot,new Vector2(10,0),"large radius");
        shot=Shot(ap,Vector2.zero,new[]{Planet()}); Set(shot,"FuseDistance",50d); Sweep(shot,1000); Near(shot,new Vector2(50,0),"earlier fuse wins");
        shot=Shot(ap,Vector2.zero,Array.Empty<PlanetStageSettings>()); Sweep(shot,1000); Near(shot,new Vector2(1000,0),"no planets unchanged");
        shot=Shot(ap,Vector2.zero,new[]{Planet()}); Set(shot,"CollisionBody",true); Sweep(shot,1000); Near(shot,new Vector2(90,0),"instant collision body blocked");
        var targetObject=new GameObject("Surface ordering target");
        try
        {
            var playerType=typeof(BattleshipProjectile).Assembly.GetType("Script.Player");
            var target=targetObject.AddComponent(playerType);
            targetObject.AddComponent<CircleCollider2D>().radius=2;
            var health=playerType.GetField("Health");
            foreach(float x in new[]{50f,150f})
            {
                targetObject.transform.position=new Vector3(x,0); health.SetValue(target,100d);
                Physics2D.SyncTransforms();
                Check(Physics2D.Raycast(Vector2.zero,Vector2.right,1000).collider!=null,"ordering fixture collider visible");
                shot=Shot(ap,Vector2.zero,new[]{Planet()},1); Sweep(shot,1000);
                Check(((double)health.GetValue(target)<100)==(x<90),"target ordering x="+x+" health="+health.GetValue(target)+" shot="+Get(shot,"Position"));
            }
        }
        finally {UnityEngine.Object.DestroyImmediate(targetObject);}
        Debug.Log("PLANET_SURFACE_GEOMETRY_EXPLOSION_PASS");
        var host=new GameObject("Beam planet owner");
        try
        {
            var owner=host.AddComponent<BattleshipInstance>(); var movement=host.AddComponent<ShipMovement>(); movement.enabled=false; movement.planets=new[]{Planet()};
            foreach(var affect in new[]{BattleshipProjectile.Affect.Photon,BattleshipProjectile.Affect.Neutron})
            {
                var beamObject=new GameObject("Beam surface check"); beamObject.transform.SetParent(host.transform);
                var beam=beamObject.AddComponent<ProtectionTestProjectile>(); beam.enabled=false;
                beam.Initialize(null,Vector2.zero,Vector2.right,1,1,null,10,10,null,affect,15,
                    new ProjectileEffectSettings {beamRange=1000,beamDuration=1,photonInterval=.2f,photonDps=10},owner);
                typeof(ProtectionTestProjectile).GetMethod("SimulateStep",Fields).Invoke(beam,new object[]{.2f});
                var line=beamObject.GetComponent<LineRenderer>();
                Check(Vector2.Distance(line.GetPosition(line.positionCount-1),new Vector2(90,0))<.002f,"beam clipped "+affect);
                UnityEngine.Object.DestroyImmediate(beamObject);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
        Debug.Log("PLANET_SURFACE_BEAM_PASS");
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset");
        typeof(MainBattleChecks).GetMethod("AmmoAndGravityScope",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{stage});
        Debug.Log("PLANET_SURFACE_PLAYMODE_PASS");
    }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated validation copy");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    { EditorApplication.update-=Tick; if(SessionState.GetBool(Pending,false)) {deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick;} }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) {Debug.LogError("PLANET_SURFACE_TIMEOUT");Finish(1);return;}
        if(!Application.isPlaying || Time.frameCount<4)return;
        try {Run();Finish(0);} catch(Exception e) {Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code) {SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
