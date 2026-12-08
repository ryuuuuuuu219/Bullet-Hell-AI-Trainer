using System;
using System.Linq;
using System.Reflection;
using Script;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class ArmorIgnitionV3Checks
{
    const BindingFlags H=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Pending="ArmorIgnitionV3Checks.Pending";
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,H).Invoke(o,args);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,H).SetValue(o,value);
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Near(double a,double b,string label){Check(Math.Abs(a-b)<1e-6,$"{label}: {a} != {b}");}
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use QA");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false))EditorApplication.update+=Tick;}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(!Application.isPlaying||Time.frameCount<4)return;
        SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;
        try{Run();Debug.Log("ARMOR_IGNITION_V3_PLAYMODE_PASS");EditorApplication.Exit(0);}
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Run()
    {
        ArmorV3Checks.Run();
        var ship=(BattleshipInstance)typeof(PenetrationV2Checks).GetMethod("Ship",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{false,Vector2.zero});
        var parts=ship.GetComponentsInChildren<BattleshipSection>();
        parts[0].transform.localPosition=new Vector3(30,0,0);
        parts[1].transform.localPosition=Vector3.zero;parts[2].transform.localPosition=new Vector3(10,0,0);
        parts[1].Mode=ArmorMode.Basic;parts[2].Mode=ArmorMode.ERA;
        var probe=new GameObject("V3 probe").AddComponent<ProtectionTestProjectile>();
        probe.Initialize(null,new Vector2(-10,0),Vector2.right*100,0.1f,10,ship,50,0,null,BattleshipProjectile.Affect.AP,0);
        double hp1=parts[1].CurrentHealth,hp2=parts[2].CurrentHealth;
        Physics2D.SyncTransforms();Call(probe,"SimulateStep",.12f);
        var pendingFlight=typeof(ProtectionTestProjectile).GetField("flight",H).GetValue(probe);
        Check(!(bool)pendingFlight.GetType().GetProperty("Stopped",H).GetValue(pendingFlight),"zero residual survives between frames");
        Call(pendingFlight,"Advance",.02f,100f,10d,Vector2.zero);
        Check(!(bool)pendingFlight.GetType().GetProperty("Stopped",H).GetValue(pendingFlight),"decay must not cancel minimum impact");
        Call(probe,"SimulateStep",.5f);
        Near(parts[1].CurrentHealth,hp1,"post armor zero does not damage or heal first armor");
        Near(parts[2].CurrentHealth,hp2-1,"next section receives exactly one before armor");
        var flight=typeof(ProtectionTestProjectile).GetField("flight",H).GetValue(probe);
        Check((bool)flight.GetType().GetProperty("Stopped",H).GetValue(flight),"explicit stop without penetration");
        // Equal-to-one entrance also stops before an exponent can change it.
        double penetration=999;
        object[] args={1d,penetration,parts[0].WorldCenter,Vector2.right,Vector2.left,null,BattleshipProjectile.Affect.AP,false,null};
        double hp=parts[0].CurrentHealth;Call(parts[0],"HitEffect",args);Near(parts[0].CurrentHealth,hp-1,"one boundary");
        Check((Vector2)args[5]==Vector2.zero,"one gate stops direction");
        UnityEngine.Object.DestroyImmediate(ship.gameObject);UnityEngine.Object.DestroyImmediate(probe.gameObject);

        var material=new Material(Shader.Find("Battleship/TilingTest"));
        var data=DuelSandbox.TestDesign();data.coreHPSettingID=10;
        var fire=ShipBuilder.Build(data,material,new Vector2(10000,0),0,false,false,true);
        Call(fire,"AccumulateImpact",100d,0d);Check(fire.FireActive,"100 activates fire");
        Call(fire,"AccumulateImpact",50d,0d);Call(fire,"TickStatus",2d);
        Near(fire.FireSituation,14,"fire tick accumulates current heat /10");
        Call(fire,"TickStatus",40d);double accumulated=fire.FireSituation;
        Check(!fire.FireActive&&accumulated>14,"extinguish preserves situation");
        var core=fire.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
        int events=0,selections=0;fire.StatusOccurred+=message=>{if(message=="引火発生")events++;};
        Set(fire,"magazineIgnited",true);Set(fire,"fireSituation",1000d);
        Set(fire,"IgnitionIndex",(Func<int,int>)(count=>{selections++;Check(count>0,"eligible powder mounts");return count-1;}));
        Call(fire,"RollIgnitions",core);
        Check(fire.ImprovisedIgnited&&events==1&&selections==1,"exactly one random mount explosion");
        Call(fire,"RollIgnitions",core);Check(events==1&&selections==1,"once per battle");
        Call(fire,"ResetBattleStatus");Near(fire.FireSituation,0,"battle reset situation");Near(fire.HeatAccumulation,0,"battle reset heat");
        Check(!fire.ImprovisedIgnited&&!fire.MagazineIgnited,"battle reset flags");
        UnityEngine.Object.DestroyImmediate(fire.gameObject);UnityEngine.Object.DestroyImmediate(material);
        data.weaponCounts=new int[7];data.weaponSlots=null;data.referenceSections=data.armor.Sum(a=>a.count);
        var empty=ShipBuilder.Build(data,null,new Vector2(20000,0),0,false,false,true);
        Near(empty.MagazineThreshold,1000,"zero guns magazine threshold");Check(double.IsPositiveInfinity(empty.ImprovisedThreshold),"zero guns improvised disabled");
        core=empty.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
        Set(empty,"fireSituation",1000d);Call(empty,"RollIgnitions",core);Check(empty.MagazineIgnited&&!empty.ImprovisedIgnited,"zero guns magazine still ignites");
        UnityEngine.Object.DestroyImmediate(empty.gameObject);
    }
}
