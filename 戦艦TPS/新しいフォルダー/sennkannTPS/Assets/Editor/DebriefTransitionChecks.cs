using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DebriefTransitionChecks
{
    const string Pending="DebriefTransitionChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static int phase, attempts;
    static double deadline;
    static GameObject caller;
    static Scene callerScene;
    static string inventoryPath,temp;
    static byte[] inventoryBackup;
    static MainBattle battle;
    static SystemController clock;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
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
        if(!Application.isPlaying || Time.frameCount<4)return;
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"timeout");
            if(phase==0)
            {
                phase=1;callerScene=SceneManager.GetActiveScene();caller=new GameObject("Retained caller");
                clock=caller.AddComponent<SystemController>();clock.currentTime=77;clock.Resume();
                inventoryPath=InventoryStore.Default.PathName;
                inventoryBackup=File.Exists(inventoryPath)?File.ReadAllBytes(inventoryPath):null;
                var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset");
                Check(MainBattleTransition.TryStart(stage,new ShipBuildData(),r=>{
                    attempts++;Check(!caller.activeSelf,"caller inactive during settlement");
                    if(attempts==1)throw new IOException("injected progress failure");
                },out var error),error);
                battle=MainBattleTransition.Active;battle.AutoReturn=false;
                temp=Path.Combine(Application.temporaryCachePath,"debrief-transition-"+Guid.NewGuid()+".json");
                var store=new InventoryStore(temp);store.Load();
                typeof(MainBattle).GetField("store",Hidden).SetValue(battle,store);
                // Corrupt only the disposable store after initialization to fail reward persistence.
                File.WriteAllText(temp,"invalid json");
                foreach(var pair in battle.Formation.Ships.Where(p=>p.Key!="player"))
                {
                    var core=pair.Value.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
                    typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit",Hidden).Invoke(pair.Value,new object[]{core,1e12});
                }
                battle.Tick(0);Check(battle.Result!=null && !battle.RewardsSettled,"failed reward persistence");
                Time.timeScale=0;battle.Tick(1);
                Check(battle.FadeProgress==1 && !battle.RewardsSettled,"fade independent of failed save");
                File.Delete(temp);store.Load();
                battle.Tick(0);Check(!battle.RewardsSettled,"no automatic retry");
                Check(battle.RetryRewards(),"explicit reward retry");
                int count=store.Load().committedBattles.Count;
                Check(battle.RetryRewards() && store.Load().committedBattles.Count==count,"idempotent reward retry");
                battle.ReturnToMap();
                Check(MainBattleTransition.Debrief!=null && MainBattleTransition.IsBusy,"dedicated result scene");
                Check(SceneManager.GetActiveScene().name=="Debriefing" && !caller.activeSelf,"caller held until Back");
                var screen=MainBattleTransition.Debrief;
                Check(!screen.Ready && screen.Error!=null && attempts==1,"failed apply held");
                screen.Back();Check(!caller.activeSelf,"Back blocked on failure");
            }
            else if(phase==1)
            {
                Check(attempts==1,"no frame-based result retry");
                Check(clock.isPaused && clock.currentTime==77,"map time held through result scene");
                var screen=MainBattleTransition.Debrief;screen.Retry();screen.Retry();
                Check(screen.Ready && attempts==2,"explicit result retry once");
                Check(!caller.activeSelf,"still held after successful retry");
                screen.Back();screen.Back();phase=2;
            }
            else if(!MainBattleTransition.IsBusy)
            {
                Check(caller.activeSelf && SceneManager.GetActiveScene()==callerScene,"same caller restored");
                Check(!SceneManager.GetSceneByName("Debriefing").isLoaded && !SceneManager.GetSceneByName("MainBattle").isLoaded,"temporary scenes unloaded");
                Check(attempts==2,"Back does not settle again");
                Debug.Log("DEBRIEF_TRANSITION_PLAYMODE_PASS");Finish(0);
            }
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void Finish(int code)
    {
        if(inventoryPath!=null){if(inventoryBackup!=null)File.WriteAllBytes(inventoryPath,inventoryBackup);else if(File.Exists(inventoryPath))File.Delete(inventoryPath);}
        if(temp!=null && File.Exists(temp))File.Delete(temp);
        SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);
    }
}
