using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

public static class TacticTabChecks
{
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static TilingTestScene view;
    static GameObject root;
    static string path, directory;
    static int stage,frame;
    static bool prepared;
    static readonly string[] Shots={"unselected","owned","unowned","formation","dropdown","formation-bottom","dropdown-bottom"};
    static void Check(bool value,string label) { if(!value) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        SessionState.SetBool("TacticTabChecks.Pending",true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool("TacticTabChecks.Pending",false)) EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(!Application.isPlaying || Time.frameCount<3) return;
        try
        {
            if(root==null)
            {
                var gameView=EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
                gameView.position=new Rect(0,0,1280,800);
                root=new GameObject("Tactic tab check"); view=root.AddComponent<TilingTestScene>();
                frame=Time.frameCount; return;
            }
            if(!prepared)
            {
                if(Time.frameCount<frame+3) return;
                Run(); stage=0; directory=Path.GetFullPath("../Phase12aImages"); Directory.CreateDirectory(directory); SetView();
                prepared=true;
            }
            if(Time.frameCount<frame+12) return;
            if(stage%2==0)
            { ScreenCapture.CaptureScreenshot(Path.Combine(directory,Shots[stage/2]+".png")); stage++; frame=Time.frameCount; }
            else
            {
                Check(File.Exists(Path.Combine(directory,Shots[stage/2]+".png")),"screenshot output");
                stage++;
                if(stage==Shots.Length*2) { Debug.Log("TACTIC_TAB_PLAYMODE_PASS: selection, cyclic individuals, ranges, ownership gate, save/restore, seven UI captures"); Finish(0); }
                else SetView();
            }
        }
        catch(Exception ex) { Debug.LogException(ex); Finish(1); }
    }
    static void Run()
    {
        path=Path.Combine(Application.temporaryCachePath,"tactics-check-"+Guid.NewGuid().ToString("N")+".json");
        var store=new InventoryStore(path);
        var fixtures=new[]{RewardCatalog.Tactics(0,new RewardRandom(()=>.1)),RewardCatalog.Tactics(0,new RewardRandom(()=>.2)),
            RewardCatalog.Tactics(0,new RewardRandom(()=>.3)),RewardCatalog.Tactics(1,new RewardRandom(()=>.4)),RewardCatalog.Tactics(5,new RewardRandom(()=>.5))};
        store.Commit("fixtures",fixtures); var inventory=store.Load();
        var state=new TacticSelection(inventory);
        Check(state.TypeId==-1 && state.CanCommit,"initial unselected permitted");
        state.SelectType(0); Check(state.Selected.instanceId==fixtures[0].instanceId,"first acquired individual");
        state.Cycle(-1); Check(state.Index==2,"left wraps by owned count");
        state.Cycle(1); Check(state.Index==0,"right wraps by owned count");
        state.Cycle(1); state.SelectType(1); Check(state.TypeId==1 && state.Index==0,"type change resets index not type");
        state.Cycle(1); Check(state.Index==0,"single individual cycles");
        state.SelectType(3); state.Cycle(-1); Check(state.Selected==null && !state.CanCommit,"zero individuals without modulo");
        Check(state.Restore(fixtures[2].instanceId) && state.TypeId==0 && state.Index==2,"restore exact acquired individual");
        Check(TacticPresentation.Details(0,null)=="照準距離（0～500）U\n\n"+TacticPresentation.Descriptions[0],"range and two newlines");
        Check(TacticPresentation.Performance(1,null)=="倍率x（1.2～10）","multiplier range");
        Check(TacticPresentation.Performance(2,null)=="誘導遅延（0.8～10）秒","delay range");
        Check(TacticPresentation.Performance(3,null).Contains("（1～2）個"),"integer conditions range");
        Check(TacticPresentation.Performance(4,null).Contains("（5～45）°"),"spread range");
        foreach(int id in new[]{5,6}) Check(TacticPresentation.Performance(id,null).Contains("配置間隔：（50～400）U"),"formation range");
        Check(TilingTestScene.UnownedTacticColor==new Color(.7f,.1f,.1f,.7f),"specified RGBA");
        typeof(TilingTestScene).GetField("ownedInventory",Hidden).SetValue(view,inventory);
        typeof(TilingTestScene).GetMethod("ApplySavedBuild",Hidden).Invoke(view,new object[]{new ShipBuildData()});
        var returnUI=root.AddComponent<ShipConstructionReturnUI>();
        typeof(ShipConstructionReturnUI).GetField("inventoryStore",Hidden).SetValue(returnUI,store);
        Check(view.ValidateTacticSelection(out string error),error);
        typeof(TilingTestScene).GetMethod("ApplySavedBuild",Hidden).Invoke(view,new object[]{new ShipBuildData { tacticInstanceId="missing-individual" }});
        Check(!view.ValidateTacticSelection(out error),"missing saved individual is rejected");
        view.SelectTacticType(-1); Check(view.ValidateTacticSelection(out error),"explicit unequip recovers missing reference");
        view.SelectTacticType(3);
        Check(!returnUI.TryCommitAndReturn(out error) && error.Contains("未取得"),"return handler blocks unowned before saving/loading scene");
        view.SelectTacticType(-1); Check(view.ValidateTacticSelection(out error),error);
        view.SelectTacticType(0); view.CycleTactic(-1);
        Check(view.TryGetBuild(out var build,out error),error);
        Check(build.tacticInstanceId==fixtures[2].instanceId,"selected ID reaches build");
        bool had=PlayerPrefs.HasKey(ShipBuildStore.Key); string previous=PlayerPrefs.GetString(ShipBuildStore.Key);
        try
        {
            Check(ShipBuildStore.TrySave(build,out error),error); Check(ShipBuildStore.TryLoad(out var restored,out error),error);
            typeof(TilingTestScene).GetMethod("ApplySavedBuild",Hidden).Invoke(view,new object[]{restored});
            Check(view.ValidateTacticSelection(out error),error);
            var restoredSelection=(TacticSelection)typeof(TilingTestScene).GetField("tacticSelection",Hidden).GetValue(view);
            Check(restoredSelection.Index==2 && restoredSelection.Selected.instanceId==fixtures[2].instanceId,"UI restore after disk save");
            view.SelectTacticType(-1); Check(view.TryGetBuild(out build,out error),error);
            Check(string.IsNullOrEmpty(build.tacticInstanceId),"unselected clears equipped ID");
        }
        finally { if(had) PlayerPrefs.SetString(ShipBuildStore.Key,previous); else PlayerPrefs.DeleteKey(ShipBuildStore.Key); PlayerPrefs.Save(); }
        Debug.Log("TACTIC_SELECTION_SAVE_PASS");
    }
    static void SetView()
    {
        var field=typeof(TilingTestScene).GetField("constructionTab",Hidden); field.SetValue(view,Enum.Parse(field.FieldType,"Tactics"));
        int shot=stage/2;
        view.SelectTacticType(shot==0 ? -1 : shot==1 ? 0 : shot==2 ? 3 : shot==3 || shot==5 ? 5 : 6);
        typeof(TilingTestScene).GetField("tacticMenuOpen",Hidden).SetValue(view,shot==4 || shot==6);
        typeof(TilingTestScene).GetField("panelScroll",Hidden).SetValue(view,shot>=5 ? new Vector2(0,10000) : Vector2.zero);
        frame=Time.frameCount;
    }
    static void Finish(int code)
    {
        SessionState.SetBool("TacticTabChecks.Pending",false); EditorApplication.update-=Tick;
        if(root!=null) UnityEngine.Object.DestroyImmediate(root);
        if(path!=null && File.Exists(path)) File.Delete(path);
        EditorApplication.Exit(code);
    }
}
