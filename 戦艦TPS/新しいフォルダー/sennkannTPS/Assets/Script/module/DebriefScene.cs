using System;
using UnityEngine;
using StellarSystem;

namespace Script
{
    public sealed partial class DebriefScene : MonoBehaviour
    {
        MainBattleResult result;
        Action apply, back;
        Func<CampaignDebriefSnapshot> snapshotProvider;
        CampaignDebriefSnapshot snapshot;
        public bool Ready {get;private set;}
        public string Error {get;private set;}
        public MainBattleResult Result=>result?.Snapshot();
        public CampaignDebriefSnapshot DisplaySnapshot=>snapshot?.Snapshot();

        public void Initialize(MainBattleResult value,Action settle,Action returnToCaller,
            Func<CampaignDebriefSnapshot> getSnapshot=null)
        {
            result=value.Snapshot();apply=settle;back=returnToCaller;snapshotProvider=getSnapshot;
            BuildView();Retry();
        }
        public void Retry()
        {
            if(Ready)return;
            try
            {
                apply?.Invoke();apply=null; // A presentation retry must not repeat successful settlement.
                snapshot=snapshotProvider?.Invoke()?.Snapshot();
                if(snapshot==null)
                {
                    var ledger=new SortieDebriefState();ledger.Apply(result);
                    snapshot=new CampaignDebriefSnapshot{battle=result.Snapshot(),cumulative=ledger};
                }
                if(snapshot.battle?.battleId!=result.battleId)throw new InvalidOperationException("結果データが一致しません。");
                PopulateView(snapshot);Ready=true;Error=null;
            }
            catch(Exception ex){Error="結果の反映に失敗しました: "+ex.Message;}
            RefreshStatus();
        }
        public void Back(){if(Ready)back?.Invoke();}
    }
}
