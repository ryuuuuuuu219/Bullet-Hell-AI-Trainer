using System;
using UnityEngine;

namespace Script
{
    // Transition shell. The final TMP layout is implemented in roadmap step 17d-3.
    public sealed class DebriefScene : MonoBehaviour
    {
        MainBattleResult result;
        Action apply, back;
        public bool Ready {get;private set;}
        public string Error {get;private set;}
        public MainBattleResult Result=>result?.Snapshot();

        public void Initialize(MainBattleResult value,Action settle,Action returnToCaller)
        {
            result=value.Snapshot();apply=settle;back=returnToCaller;Retry();
        }
        public void Retry()
        {
            if(Ready)return;
            try {apply?.Invoke();Ready=true;Error=null;apply=null;}
            catch(Exception ex){Error="結果の反映に失敗しました: "+ex.Message;}
        }
        public void Back(){if(Ready)back?.Invoke();}
        void OnGUI()
        {
            if(result==null)return;
            GUILayout.BeginArea(new Rect(30,30,Mathf.Max(300,Screen.width-60),Screen.height-60),GUI.skin.box);
            GUILayout.Label("戦闘結果："+result.reason);
            GUILayout.Label("交戦部隊コード："+result.stageId+"\n交戦勢力："+result.factionName);
            if(Error!=null){GUILayout.Label(Error);if(GUILayout.Button("結果反映を再試行"))Retry();}
            GUI.enabled=Ready;
            if(GUILayout.Button("戻る"))Back();
            GUI.enabled=true;GUILayout.EndArea();
        }
    }
}
