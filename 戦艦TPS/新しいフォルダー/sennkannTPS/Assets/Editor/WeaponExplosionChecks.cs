using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class WeaponExplosionChecks
{
    const string Pending="WeaponExplosionChecks.Pending";
    const BindingFlags H=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    public static void RunInPlayMode() => Start(true);
    public static void RunBundledInPlayMode() => Start(false);
    static void Start(bool sync)
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use QA");
        if(sync)WeaponExplosionCatalogSync.Sync();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false))EditorApplication.update+=Tick;}
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();if(!Application.isPlaying||Time.frameCount<4)return;
        SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;
        try{Run();Debug.Log("WEAPON_EXPLOSION_CSV_PLAYMODE_PASS");EditorApplication.Exit(0);}
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static int Count()=>UnityEngine.Object.FindObjectsByType<ExplosionEffect>(FindObjectsSortMode.None).Length;
    static void Run()
    {
        foreach(enum_effect group in Enum.GetValues(typeof(enum_effect)))
        foreach(BattleshipProjectile.Affect ammo in Enum.GetValues(typeof(BattleshipProjectile.Affect)))
        foreach(float r in new[]{0f,123f})
        {
            bool allowed=r>0 && (group==enum_effect.other || (group==enum_effect.ballistic && (ammo==BattleshipProjectile.Affect.HE || ammo==BattleshipProjectile.Affect.HEAT || ammo==BattleshipProjectile.Affect.HESH)) || (group==enum_effect.Beam && ammo==BattleshipProjectile.Affect.Plasma));
            var probe=new GameObject("Ammo matrix").AddComponent<ProtectionTestProjectile>();
            probe.Initialize(null,new Vector2(100000,0),Vector2.right,1,10,null,77,0,null,ammo,r,selectionGroup:group);
            var f=typeof(ProtectionTestProjectile).GetField("flight",H).GetValue(probe);
            int before=Count(); f.GetType().GetMethod("Finish",H).Invoke(f,new object[]{77d});
            Check(Count()==before+(allowed?1:0),"AoE matrix "+group+"/"+ammo+"/"+r);
            f.GetType().GetMethod("Finish",H).Invoke(f,new object[]{77d});
            Check(Count()==before+(allowed?1:0),"matrix duplicate guard");
            UnityEngine.Object.DestroyImmediate(probe.gameObject);
        }
        double[] expected={100,9500,10000,0,6000,160,500};
        float[] powers={20,50,200,5,200,40,2000};
        for(int id=0;id<7;id++)
        {
            Check(MvpWeaponCatalog.Get(id).ExplosionRadius==expected[id],"CSV radius "+id);
            Check(MvpWeaponCatalog.Get(id).Power==powers[id],"unmodified runtime power "+id);
            var runtime=typeof(MvpWeaponCatalog).GetMethod("CreateRuntime",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{id,1,1});
            Check((double)runtime.GetType().GetField("ExplosionRadius").GetValue(runtime)==expected[id],"runtime radius");
            if(id==4||id==5)
                foreach(var affect in new[]{BattleshipProjectile.Affect.Photon,BattleshipProjectile.Affect.Plasma,BattleshipProjectile.Affect.Electron,BattleshipProjectile.Affect.Neutron})
                {
                    typeof(MvpWeaponCatalog).GetMethod("ApplyBeamAmmo",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{runtime,(object)affect});
                    Check((double)runtime.GetType().GetField("ExplosionRadius").GetValue(runtime)==expected[id],"beam ammo retains CSV radius");
                }
        }
        // Verify the actual firing path, including Plasma which must retain the CSV radius.
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        var source=ShipBuilder.Build(DuelSandbox.TestDesign(),material,new Vector2(-100000,0),0,false,false,true);
        var turret=source.GetComponentsInChildren<BattleshipSection>().First(v=>v.Role==BattleshipSectionRole.Turret);
        foreach(int id in new[]{0,1,2,3,4,5})
        {
            var runtime=typeof(MvpWeaponCatalog).GetMethod("CreateRuntime",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{id,1,1});
            if(id==4||id==5)typeof(MvpWeaponCatalog).GetMethod("ApplyBeamAmmo",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{runtime,(object)BattleshipProjectile.Affect.Plasma});
            typeof(BattleshipProjectile).GetMethod("Fire",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{turret,runtime,Vector2.right,(Vector2?)new Vector2(-90000,0),null});
            var bullet=UnityEngine.Object.FindObjectsByType<BattleshipProjectile>(FindObjectsSortMode.None).Single(v=>v.WeaponDefinition.LocalId==id);
            Check((double)typeof(BattleshipProjectile).GetField("explosionRadius",H).GetValue(bullet)==expected[id],"firing path radius "+id);
            var expectedGroup=id<3?enum_effect.ballistic:(id==3?enum_effect.other:enum_effect.Beam);
            Check(bullet.EffectGroup==expectedGroup,"firing group "+id);
            runtime.GetType().GetField("EffectGroup").SetValue(runtime,enum_effect.other);
            runtime.GetType().GetField("Affect").SetValue(runtime,BattleshipProjectile.Affect.AP);
            var launched=typeof(BattleshipProjectile).GetField("flight",H).GetValue(bullet);
            Check((enum_effect)launched.GetType().GetField("EffectGroup",H).GetValue(launched)==expectedGroup,"launch group snapshot");
            Check((BattleshipProjectile.Affect)launched.GetType().GetField("Affect",H).GetValue(launched)==bullet.ProjectileAffect,"launch ammo snapshot");
            UnityEngine.Object.DestroyImmediate(bullet.gameObject);
        }
        UnityEngine.Object.DestroyImmediate(source.gameObject);UnityEngine.Object.DestroyImmediate(material);
        var parsed=WeaponExplosionCatalog.Parse("LegacyLocalId,Description,ExplosionRadius\n0,\"comma, quote \"\" ok\",123\n,unimplemented,NA\n");
        Check(parsed[0]==123&&parsed.Count==1,"quoted CSV and NA unimplemented rows");
        bool rejected=false;try{WeaponExplosionCatalog.Parse("LegacyLocalId,ExplosionRadius\n0,NA\n");}catch(FormatException){rejected=true;}
        Check(rejected,"implemented NA radius rejects");
        foreach(float radius in new[]{0f,123f})
        {
            var probe=new GameObject("Radius probe").AddComponent<ProtectionTestProjectile>();
            probe.Initialize(null,new Vector2(100000,0),Vector2.right,1,10,null,77,0,null,BattleshipProjectile.Affect.AP,radius,selectionGroup:enum_effect.other);
            var flight=typeof(ProtectionTestProjectile).GetField("flight",H).GetValue(probe);var type=flight.GetType();
            Check((float)type.GetField("BlastRadius",H).GetValue(flight)==radius,"explicit radius reaches flight");
            type.GetMethod("CaptureLaunchPower",H).Invoke(flight,null);
            type.GetField("Power",H).SetValue(flight,2d);
            Check((double)type.GetField("launchBlastPower",H).GetValue(flight)==77,"blast power frozen at launch");
            int count=Count();type.GetMethod("Finish",H).Invoke(flight,new object[]{2d});
            Check(Count()==count+(radius>0?1:0),"positive radius only, AP included");
            type.GetMethod("Finish",H).Invoke(flight,new object[]{2d});Check(Count()==count+(radius>0?1:0),"no duplicate explosion");
            if(radius>0)
            {
                var effect=UnityEngine.Object.FindObjectsByType<ExplosionEffect>(FindObjectsSortMode.None)[0];
                Check((float)typeof(ExplosionEffect).GetField("explosionRadius",H).GetValue(effect)==radius,"explosion uses supplied radius");
            }
            UnityEngine.Object.DestroyImmediate(probe.gameObject);
        }
    }
}
