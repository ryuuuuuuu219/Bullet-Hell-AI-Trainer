using System;
using System.Collections.Generic;
using Script;
using UnityEngine;

namespace StellarSystem
{
    public sealed partial class CampaignFleetRegistry
    {
        public CampaignProgressStore ProgressStore {get;set;}
        readonly HashSet<string> clearedBases=new HashSet<string>(StringComparer.Ordinal);
        public string ProgressError {get;private set;}
        string pendingClear;
        public bool IsBaseCleared(string id)=>clearedBases.Contains(id);
        void LoadProgress()
        {
            var data=(ProgressStore??CampaignProgressStore.Default).Load();
            clearedBases.Clear();foreach(var id in data.clearedBases)clearedBases.Add(id);
        }
        public void ReloadProgress()
        {
            LoadProgress();ProgressError=null;ResetSortie();UpdateProgressDisplay();
        }
        public void CompleteBaseBattle(string baseId,MainBattleResult result)
        {
            if(result==null)throw new ArgumentNullException(nameof(result));
            if(result.outcome!=BattleOutcome.Victory){ResetSortie();return;}
            pendingClear=baseId;RetryProgressSave();
        }
        public void RetryProgressSave()
        {
            try
            {
                if(pendingClear==null)LoadProgress();
                else
                {
                    var data=(ProgressStore??CampaignProgressStore.Default).MarkCleared(pendingClear);
                    clearedBases.Clear();foreach(var id in data.clearedBases)clearedBases.Add(id);
                    pendingClear=null;
                }
                ProgressError=null;ResetSortie();UpdateProgressDisplay();
            }
            catch(Exception ex){ProgressError="戦役の攻略状態を保存・読込できません: "+ex.Message;clock?.Pause();}
        }
        void ApplyPermanentDisables()
        {
            foreach(var entry in mapFleets.fleets)
                if(IsBaseCleared(entry.defeatDisablesAtBase) && fleets.TryGetValue(entry.fleetId,out var fleet))
                    fleet.GetComponent<EngageCollider>().encounterEnabled=false;
        }
        void UpdateProgressDisplay()
        {
            foreach(var stage in GetComponentsInChildren<StageManager>(true))
            {
                string id=MainBattleArrivalBridge.BaseId(stage.planetID,stage.lagrangeID);
                if(IsBaseCleared(id))stage.progress=StageProgress.Cleared;
            }
        }


        public void CommitBaseProgress(
            string baseId,
            MainBattleResult result)
        {
            if (result == null)
                throw new ArgumentNullException(nameof(result));

            if (result.outcome != BattleOutcome.Victory)
                return;

            try
            {
                var store = ProgressStore
                    ?? CampaignProgressStore.Default;

                var data = store.MarkCleared(baseId);

                clearedBases.Clear();

                foreach (var id in data.clearedBases)
                    clearedBases.Add(id);

                pendingClear = null;
                ProgressError = null;
            }
            catch (Exception ex)
            {
                ProgressError =
                    "攻略状態の保存に失敗しました: " + ex.Message;

                clock?.Pause();
                throw;
            }
        }

        public void RefreshProgressDisplay()
        {
            UpdateProgressDisplay();
        }

    }
}
