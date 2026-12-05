using System;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlanetGravityPlayModeChecks
{
    const string Pending="PlanetGravityPlayModeChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated validation project.");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Near(Vector2 actual,Vector2 expected,string label)
    { if(Vector2.Distance(actual,expected)>.002f) throw new Exception(label+": "+actual+" expected "+expected); }
    static PlanetStageSettings Planet(float x,float y,float g=20) => new PlanetStageSettings {center=new Vector2(x,y),radius=10,gravitySpeed=g};
    static void Run()
    {
        var obj=new GameObject("Gravity ship");
        try
        {
            var movement=obj.AddComponent<ShipMovement>(); movement.enabled=false;
            movement.Initialize(new ShipPerformance(40,0),false);
            movement.planets=new[]{Planet(100,0)};
            movement.Tick(.5f); Near(obj.transform.position,new Vector2(1,0),"ship stop plus gravity dt");
            movement.Tick(.5f); Near(obj.transform.position,new Vector2(1+100f/99,0),"ship recomputes distance without accumulating acceleration");
            obj.transform.position=Vector3.zero; movement.SetThrottle(ShipThrottle.AheadFull);
            movement.Tick(.25f); Near(obj.transform.position,new Vector2(.5f,10),"normal velocity plus gravity");
            movement.SetThrottle(ShipThrottle.Stop); obj.transform.position=Vector3.zero;
            movement.planets=new[]{Planet(100,0),Planet(-100,0)};
            movement.Tick(.5f); Near(obj.transform.position,Vector2.zero,"cancelling planets");
            movement.planets=new[]{Planet(100,0),Planet(200,0)};
            movement.halfExtent=50; movement.Tick(.5f);
            Near(obj.transform.position,new Vector2(1.5f,0),"outside centers contribute");
            movement.planets=new[]{Planet(0,0)}; obj.transform.position=new Vector3(10,0);
            movement.Tick(.5f); Near(obj.transform.position,new Vector2(10,0),"surface collision projection preserved");
            Debug.Log("PLANET_GRAVITY_SHIP_PLAY_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(obj); }
        obj=new GameObject("Gravity shell");
        try
        {
            obj.AddComponent<LineRenderer>();
            var shot=obj.AddComponent<BattleshipProjectile>(); shot.enabled=false;
            void Set(string name,object value)=>typeof(BattleshipProjectile).GetField(name,Hidden).SetValue(shot,value);
            Set("planets",new[]{Planet(0,100)}); Set("direction",Vector2.right);
            Set("speed",40f); Set("power",100d); Set("penetration",100d); Set("explosionRadius",0d);
            var advance=typeof(BattleshipProjectile).GetMethod("Advance",Hidden);
            advance.Invoke(shot,new object[]{.5f});
            Near(obj.transform.position,new Vector2(20,1),"shell normal velocity plus attenuated drift");
            // Independent analytical second step: d=(-20,99), |d|^2=10201.
            advance.Invoke(shot,new object[]{.5f});
            Near(obj.transform.position,new Vector2(40-2000f/10201,1+9900f/10201),"shell recomputes current position, no acceleration accumulation");
            Debug.Log("PLANET_GRAVITY_SHELL_PLAY_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(obj); }
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset");
        typeof(MainBattleChecks).GetMethod("AmmoAndGravityScope",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{stage});
        Debug.Log("PLANET_GRAVITY_PLAYMODE_PASS");
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("PLANET_GRAVITY_PLAYMODE_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Finish(0); } catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
}
