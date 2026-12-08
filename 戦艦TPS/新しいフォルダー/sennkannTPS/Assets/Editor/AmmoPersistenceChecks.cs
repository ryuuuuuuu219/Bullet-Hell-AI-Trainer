using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Script;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class AmmoPersistenceChecks
{
 const BindingFlags H=BindingFlags.Instance|BindingFlags.NonPublic;
 const string Pending="AmmoPersistenceChecks.Pending";
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 public static void RunInPlayMode(){if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("QA only");EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();}
 [InitializeOnLoadMethod]static void Install(){EditorApplication.update-=Tick;if(SessionState.GetBool(Pending,false))EditorApplication.update+=Tick;}
 static void Tick(){EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();if(!Application.isPlaying||Time.frameCount<4)return;SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;try{Run();Debug.Log("AMMO_PERSISTENCE_PLAYMODE_PASS");EditorApplication.Exit(0);}catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}}
 static void Run()
 {
  bool had=PlayerPrefs.HasKey(ShipBuildStore.Key);string saved=PlayerPrefs.GetString(ShipBuildStore.Key);
  try {
   var original=new ShipBuildData();
   string legacy=Regex.Replace(JsonUtility.ToJson(original),"\"(?:ammoVersion|shellAmmo|missileAmmo|beamAmmo)\":-?[0-9]+,?","");
   var old=JsonUtility.FromJson<ShipBuildData>(legacy).Snapshot();
   Check(old.shellAmmo==BattleshipProjectile.Affect.AP && old.missileAmmo==BattleshipProjectile.Affect.HE && old.beamAmmo==BattleshipProjectile.Affect.Photon,"legacy defaults");
   original.SetAmmo(BattleshipProjectile.Affect.HEAT,BattleshipProjectile.Affect.APCR,BattleshipProjectile.Affect.Electron);
   Check(ShipBuildStore.TrySave(original,out var error),error);Check(ShipBuildStore.TryLoad(out var loaded,out error),error);
   Check(loaded.shellAmmo==original.shellAmmo&&loaded.missileAmmo==original.missileAmmo&&loaded.beamAmmo==original.beamAmmo,"save/load all ammo");
   loaded.beamAmmo=BattleshipProjectile.Affect.AP;Check(!loaded.Validate(out _),"invalid beam rejected");
   var enemyBuild=original.Snapshot();enemyBuild.weaponIDs=new[]{0,1,2,3,4,5,6};enemyBuild.weaponCounts=new[]{2,0,2,0,2,0,0};enemyBuild.referenceSections=8;
   var mat=new Material(Shader.Find("Battleship/TilingTest"));
   var enemy=ShipBuilder.Build(enemyBuild,mat,new Vector2(90000,90000),0,false,false,true);
   foreach(var section in enemy.GetComponentsInChildren<BattleshipSection>())
   {
    var runtime=typeof(BattleshipSection).GetField("weapon",H).GetValue(section);if(runtime==null)continue;
    var def=(MvpWeaponDefinition)runtime.GetType().GetField("Definition").GetValue(runtime);
    var ammo=(BattleshipProjectile.Affect)runtime.GetType().GetField("Affect").GetValue(runtime);
    Check(ammo==(def.IsBeam?enemyBuild.beamAmmo:def.IsMissile?enemyBuild.missileAmmo:enemyBuild.shellAmmo),"enemy initial ammo");
   }
   UnityEngine.Object.DestroyImmediate(enemy.gameObject);UnityEngine.Object.DestroyImmediate(mat);
   var stage=AssetDatabase.LoadAssetAtPath<StageData>("Assets/Data/Stages/P4.asset");
   string[] enemyBefore=stage.formation.presets.Select(JsonUtility.ToJson).ToArray();
   var camera=new GameObject("Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;
   foreach(var outcome in new[]{BattleOutcome.Victory,BattleOutcome.Defeat,BattleOutcome.Retreat})
   {
    var battle=new GameObject("Ammo persistence battle").AddComponent<MainBattle>();battle.AutoReturn=false;
    battle.Initialize(stage,original,new InventoryStore(Path.Combine(Application.temporaryCachePath,"ammo-"+Guid.NewGuid()+".json")));
    Check(battle.ShellAmmo==original.shellAmmo && battle.MissileAmmo==original.missileAmmo && battle.BeamAmmo==original.beamAmmo,"battle initializes saved ammo");
    battle.SelectAmmo(0,BattleshipProjectile.Affect.HESH);battle.SelectAmmo(2,BattleshipProjectile.Affect.HEAT);battle.SelectAmmo(1,BattleshipProjectile.Affect.Plasma);
    var saveBuild=(ShipBuildData)typeof(MainBattle).GetField("ammoSaveBuild",H).GetValue(battle);
    if(outcome==BattleOutcome.Retreat)saveBuild.version=99;
    typeof(MainBattle).GetMethod("Complete",H).Invoke(battle,new object[]{outcome,outcome==BattleOutcome.Defeat?"沈没":"test"});
    if(outcome==BattleOutcome.Retreat){Check(!battle.RewardsSettled,"failed ammo save blocks transition");saveBuild.version=1;Check(battle.RetryRewards(),"save retry");}
    Check(battle.RewardsSettled,"settled "+outcome);
    Check(ShipBuildStore.TryLoad(out loaded,out error),error);
    Check(loaded.shellAmmo==BattleshipProjectile.Affect.HESH&&loaded.missileAmmo==BattleshipProjectile.Affect.HEAT&&loaded.beamAmmo==BattleshipProjectile.Affect.Plasma,"end saves "+outcome);
    Check(original.shellAmmo==BattleshipProjectile.Affect.HEAT,"input unchanged");
    UnityEngine.Object.DestroyImmediate(battle.gameObject);
   }
   Check(stage.formation.presets.Select(JsonUtility.ToJson).SequenceEqual(enemyBefore),"enemy assets unchanged");
   UnityEngine.Object.DestroyImmediate(camera.gameObject);
  } finally {if(had)PlayerPrefs.SetString(ShipBuildStore.Key,saved);else PlayerPrefs.DeleteKey(ShipBuildStore.Key);PlayerPrefs.Save();}
 }
}
