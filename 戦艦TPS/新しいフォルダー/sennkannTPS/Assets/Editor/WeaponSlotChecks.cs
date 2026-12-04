using System;
using System.Linq;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WeaponSlotChecks
{
    const string Pending="WeaponSlotChecks.Pending";
    static double deadline;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;}
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline){Finish(1);return;}
        if(!Application.isPlaying || Time.frameCount<4)return;
        try{Run();Debug.Log("WEAPON_SLOTS_19BCD_PASS");Finish(0);}
        catch(Exception e){Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code){SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
    static WeaponTarget Target(string name,WeaponTargetCategory category,Vector2 position,bool friend=false)
    {
        var go=new GameObject(name);go.transform.position=position;var target=go.AddComponent<WeaponTarget>();target.category=category;target.friend=friend;return target;
    }
    static void Run()
    {
        var legacy=new ShipBuildData {weaponSlots=Array.Empty<ShipWeaponSlot>()};
        Check(legacy.TryGetWeaponSlots(out var migrated,out var error),error);
        Check(migrated.Length==5 && migrated[0].weaponId==0 && migrated[0].count==4 && migrated[1].weaponId==3 && migrated[1].count==6,"legacy counts migrate losslessly");
        legacy.weaponCounts=new[]{1,1,1,1,1,1,0};
        Check(!legacy.TryGetWeaponSlots(out _,out _) && legacy.weaponCounts.Sum()==6,"legacy >5 kinds retained and rejected");
        var build=new ShipBuildData {referenceSections=7};
        var slots=Enumerable.Range(0,5).Select(_=>new ShipWeaponSlot {weaponId=0,count=1}).ToArray();
        build.SetWeaponSlots(slots);
        Check(build.Validate(out error),error);
        InventoryStore.ValidateWeapons(build,InventoryData.Initial());
        Check(TilingTestScene.SlotCountLimit(slots,0,6)==2,"shared ownership across slots");
        Check(TilingTestScene.SlotCountLimit(slots,0,0)==0,"no owned stock");
        slots[0].count=3;build.referenceSections=9;build.SetWeaponSlots(slots);
        bool rejected=false;try{InventoryStore.ValidateWeapons(build,InventoryData.Initial());}catch(ArgumentException){rejected=true;}
        Check(rejected,"save/departure validation rejects total over owned");
        build.weaponCounts[0]--;Check(!build.Validate(out _),"aggregate cannot bypass slot ownership");
        slots[0].count=1;build.SetWeaponSlots(slots);build.referenceSections=7;
        bool saved=PlayerPrefs.HasKey(ShipBuildStore.Key);string backup=PlayerPrefs.GetString(ShipBuildStore.Key);
        try
        {
            Check(ShipBuildStore.TrySave(build,out error),error);Check(ShipBuildStore.TryLoad(out var loaded,out error),error);
            Check(loaded.weaponSlots.Length==5 && loaded.weaponSlots.All(s=>s.weaponId==0 && s.count==1),"slot save roundtrip");
        }
        finally{if(saved)PlayerPrefs.SetString(ShipBuildStore.Key,backup);else PlayerPrefs.DeleteKey(ShipBuildStore.Key);PlayerPrefs.Save();}
        var editorObject=new GameObject("construction input fixture");editorObject.SetActive(false);
        var editor=editorObject.AddComponent<TilingTestScene>();
        typeof(TilingTestScene).GetMethod("ApplySavedBuild",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(editor,new object[]{build});
        Check(editor.TryGetBuild(out var edited,out error),error);
        Check(edited.weaponSlots.Length==5 && edited.weaponSlots.All(s=>s.count==1) && edited.weaponCounts[0]==5,"construction UI retains slots and totals");
        UnityEngine.Object.DestroyImmediate(editorObject);
        var material=new Material(Shader.Find("Sprites/Default"));
        var ship=ShipBuilder.Build(build,material,Vector2.zero,0,true,true,true);
        var control=ship.GetComponent<ShipFireControl>();
        var mounts=ship.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret).ToArray();
        Check(mounts.Length==5 && mounts.Select(s=>s.FireControlSlot).Distinct().Count()==5,"generated mounts preserve five slot identities");
        var enemy=Target("enemy",WeaponTargetCategory.Ship,new Vector2(1200,0));
        var aircraft=Target("aircraft",WeaponTargetCategory.Aircraft,new Vector2(1400,0));
        var missile=Target("missile",WeaponTargetCategory.Missile,new Vector2(1600,0));
        var friendly=Target("friendly",WeaponTargetCategory.Ship,new Vector2(400,0),true);
        var bullets=new GameObject("shots");
        control.SetMode(0,FireControlMode.Manual);control.SetMode(1,FireControlMode.NearestShip);
        control.SetMode(2,FireControlMode.NearestAircraft);control.SetMode(3,FireControlMode.NearestMissile);control.SetMode(4,FireControlMode.Stop);
        control.Tick(.01f,new Vector2(1000,0),bullets.transform);
        Check(bullets.transform.childCount==4,"manual + three automatic slots fire; stop holds");
        Check(mounts.Single(m=>m.FireControlSlot==1).LockedWeaponTarget==enemy,"ship filter excludes friend");
        Check(mounts.Single(m=>m.FireControlSlot==2).LockedWeaponTarget==aircraft,"aircraft filter");
        Check(mounts.Single(m=>m.FireControlSlot==3).LockedWeaponTarget==missile,"missile filter");
        var nearer=Target("nearer",WeaponTargetCategory.Ship,new Vector2(600,0));
        control.Tick(.01f,null,bullets.transform);
        Check(mounts.Single(m=>m.FireControlSlot==1).LockedWeaponTarget==nearer,"nearest target reselected");
        control.SetMode(1,FireControlMode.NearestAny);control.Tick(.01f,null,bullets.transform);
        Check(mounts.Single(m=>m.FireControlSlot==1).LockedWeaponTarget==nearer,"all targets nearest");
        control.SetMode(1,FireControlMode.Stop);Check(mounts.Single(m=>m.FireControlSlot==1).LockedWeaponTarget==null,"switch clears old target");
        foreach(var t in new[]{enemy,nearer,aircraft,missile,friendly})UnityEngine.Object.DestroyImmediate(t.gameObject);
        var missileBuild=new ShipBuildData {referenceSections=3};
        var missileSlots=Enumerable.Range(0,5).Select(_=>new ShipWeaponSlot()).ToArray();missileSlots[0]=new ShipWeaponSlot {weaponId=2,count=1};missileBuild.SetWeaponSlots(missileSlots);
        var launcher=ShipBuilder.Build(missileBuild,material,new Vector2(2500,0),0,false,true,true);
        launcher.GetComponent<ShipFireControl>().Tick(.01f,Vector2.zero,bullets.transform);
        Check(bullets.GetComponentsInChildren<WeaponTarget>().Any(t=>t.category==WeaponTargetCategory.Missile && !t.IsFriend),"actual launched missile registered");
        control.SetMode(3,FireControlMode.NearestMissile);control.Tick(.01f,null,bullets.transform);
        Check(mounts.Single(m=>m.FireControlSlot==3).LockedWeaponTarget?.category==WeaponTargetCategory.Missile,"automatic defense selects actual missile");
        UnityEngine.Object.DestroyImmediate(launcher.gameObject);UnityEngine.Object.DestroyImmediate(ship.gameObject);UnityEngine.Object.DestroyImmediate(bullets);UnityEngine.Object.DestroyImmediate(material);
    }
}
