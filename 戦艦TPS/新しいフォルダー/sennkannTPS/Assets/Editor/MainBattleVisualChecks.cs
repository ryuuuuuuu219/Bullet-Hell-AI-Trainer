using System;
using System.IO;
using System.Reflection;
using Script;
using StellarSystem;
using UnityEditor;
using UnityEngine;

public static class MainBattleVisualChecks
{
    const string Pending="MainBattleVisualChecks.Pending";
    static int step,frame;
    static double deadline;
    static MainBattle battle;
    static string folder;
    public static void Capture()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Isolated project required");
        EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).position=new Rect(0,0,1280,800);
        MainBattleChecks.ConnectScene(); SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; Application.runInBackground=true; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<10 || Time.frameCount<frame) return;
        try
        {
            folder=Path.GetFullPath("../Phase16Images"); Directory.CreateDirectory(folder);
            if(step==0) { ScreenCapture.CaptureScreenshot(Path.Combine(folder,"map.png")); step++; frame=Time.frameCount+10; }
            else if(step==1)
            {
                var stage=UnityEngine.Object.FindFirstObjectByType<StellarSystemMap>().p4MainStage;
                if(!MainBattleTransition.TryStart(stage,new ShipBuildData(),null,out var error)) throw new Exception(error);
                battle=MainBattleTransition.Active; battle.AutoReturn=false; step++; frame=Time.frameCount+12;
            }
            else if(step==2) { ScreenCapture.CaptureScreenshot(Path.Combine(folder,"battle.png")); step++; frame=Time.frameCount+10; }
            else if(step==3)
            {
                typeof(MainBattle).GetField("ammoMenu",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(battle,2);
                step++; frame=Time.frameCount+10;
            }
            else if(step==4) { ScreenCapture.CaptureScreenshot(Path.Combine(folder,"ammo.png")); step++; frame=Time.frameCount+10; }
            else if(step==5) { Camera.main.orthographicSize=30000; step++; frame=Time.frameCount+10; }
            else if(step==6) { ScreenCapture.CaptureScreenshot(Path.Combine(folder,"overview.png")); step++; frame=Time.frameCount+10; }
            else { foreach(var name in new[]{"map","battle","ammo","overview"}) if(!File.Exists(Path.Combine(folder,name+".png"))) throw new Exception("Missing capture "+name); Debug.Log("PHASE16_VISUAL_CAPTURE_PASS: "+folder); Finish(0); }
        }
        catch(Exception ex) { Debug.LogException(ex); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
}
