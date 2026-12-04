using System;
using System.IO;
using System.Linq;
using Script;
using StellarSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class DebriefUIChecks
{
    const string Pending="DebriefUIChecks.Pending";
    static int phase,frames,settled;
    static DebriefScene screen;
    static CampaignDebriefSnapshot data;
    static double deadline;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true);Install();EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)){deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;}
    }
    static void Tick()
    {
        EditorApplication.isPaused=false;EditorApplication.QueuePlayerLoopUpdate();
        if(!Application.isPlaying||Time.frameCount<4)return;
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"timeout");
            if(phase==0)
            {
                var battle=new MainBattleResult{battleId="ui-check",stageId="P4",factionName="宇宙海賊",outcome=BattleOutcome.Victory,reason="攻撃対象クリア"};
                var ledger=new SortieDebriefState{distanceAU=12.345};
                ledger.drops.Add(RewardCatalog.Equipment(4));ledger.drops.Add(RewardCatalog.Weapon(0));
                ledger.drops.Add(RewardCatalog.Equipment(4));
                var different=RewardCatalog.Equipment(4);different.performance[0].value="0.1234";ledger.drops.Add(different);
                for(int i=0;i<12;i++)if(i!=4)ledger.drops.Add(RewardCatalog.Equipment(i));
                ledger.enemies.Add(new EnemyDebriefRecord{stageId="IP001",formationId="f",instanceId="1",state=EnemyDebriefState.Destroyed});
                data=new CampaignDebriefSnapshot{destinationStageId="P4",destinationFactionName="宇宙海賊",battle=battle,cumulative=ledger};
                screen=new GameObject("UI check").AddComponent<DebriefScene>();
                int providerCalls=0;
                screen.Initialize(battle,()=>settled++,()=>{},()=>{if(++providerCalls==1)throw new IOException("snapshot retry");return data;});
                Check(!screen.Ready&&settled==1,"failed snapshot blocks Back");
                screen.Retry();screen.Retry();Check(screen.Ready&&settled==1,"presentation retry does not repeat settlement");
                Check(screen.HeaderText.Contains("航行距離：12.35AU\n撃破数：1"),"cumulative rounded stats");
                Check(screen.DisplayedDropCount==14,"duplicate exclusion and different performance");
                Check(screen.GetComponentsInChildren<TextMeshProUGUI>().First(t=>t.name=="Name").text.StartsWith("（兵装）"),"category order");
                Check(DebriefScene.PerformanceLines(different).Split('\n').Length==2,"one field per line");
                foreach(var reason in new[]{"沈没","無力化","護衛対象全滅","プレイヤー撤退"})
                {
                    var copy=data.Snapshot();copy.battle.outcome=BattleOutcome.Defeat;copy.battle.reason=reason;
                    Check(!DebriefScene.FormatHeader(copy).Contains("出撃結果：勝利"),"defeat labels");
                }
                var encounter=data.Snapshot();encounter.battle.isEncounter=true;
                Check(DebriefScene.FormatHeader(encounter).Contains("このまま進軍する"),"encounter victory");
                data.cumulative.distanceAU=99;Check(screen.DisplaySnapshot.cumulative.distanceAU==12.345,"snapshot retained");
                phase=1;frames=Time.frameCount;
            }
            else if(phase==1&&Time.frameCount>frames+5)
            {
                Canvas.ForceUpdateCanvases();
                var scroll=screen.GetComponentInChildren<ScrollRect>();
                Check(scroll.content.rect.height>scroll.viewport.rect.height,"many drops overflow viewport");
                foreach(var text in screen.GetComponentsInChildren<TextMeshProUGUI>())
                {text.ForceMeshUpdate();Check(text.font.HasCharacters(text.text,out uint[] missing,true,true),"missing Japanese glyphs: "+text.name);}
                Capture("DebriefUI-top.png",1280,900);
                scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
                phase=3;frames=Time.frameCount;
            }
            else if(phase==3&&Time.frameCount>frames+5)
            {
                Capture("DebriefUI-bottom.png",1280,900);
                UnityEngine.Object.Destroy(screen.gameObject);phase=2;frames=Time.frameCount;
            }
            else if(phase==2&&Time.frameCount>frames+2)
            {
                data.cumulative=new SortieDebriefState();
                screen=new GameObject("Empty UI").AddComponent<DebriefScene>();screen.Initialize(data.battle,()=>{},()=>{},()=>data);
                Check(screen.Ready&&screen.DisplayedDropCount==0,"zero drops retains view");
                Check(screen.GetComponentInChildren<ScrollRect>().gameObject.activeInHierarchy,"empty scroll visible");
                Capture("DebriefUI-empty.png",960,720);
                Debug.Log("DEBRIEF_UI_PLAYMODE_PASS");Finish(0);
            }
        }
        catch(Exception ex){Debug.LogException(ex);Finish(1);}
    }
    static void Capture(string name,int width,int height)
    {
        var camera=screen.GetComponentInChildren<Camera>();
        if(camera==null){camera=new GameObject("Capture").AddComponent<Camera>();camera.transform.SetParent(screen.transform);}
        camera.clearFlags=CameraClearFlags.SolidColor;
        var target=new RenderTexture(width,height,24);camera.targetTexture=target;
        var canvas=screen.GetComponentInChildren<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();foreach(var text in screen.GetComponentsInChildren<TextMeshProUGUI>())text.ForceMeshUpdate();camera.Render();
        var previous=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
        File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath,"../../",name)),image.EncodeToPNG());
        RenderTexture.active=previous;
        camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(image);
    }
    static void Finish(int code){SessionState.SetBool(Pending,false);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
