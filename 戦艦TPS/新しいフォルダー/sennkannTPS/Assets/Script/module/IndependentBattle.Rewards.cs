using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed partial class IndependentBattle
    {
        private BattleRewardSession<OwnedItem> rewards;
        private RewardRandom rewardRandom;
        private InventoryStore inventoryStore;
        private string rewardError;
        private bool retreatHeld;
        private float retreatSeconds;
        private string rewardSummary;
        public bool RewardsSettled => rewards==null || rewards.Finished;
        internal void InitializeRewards()
        {
            if(start.rewards==null) return;
            start.rewards.Validate();
            inventoryStore=inventoryStore ?? InventoryStore.Default; inventoryStore.Load();
            rewardRandom=rewardRandom ?? new RewardRandom(new System.Random());
            rewards=new BattleRewardSession<OwnedItem>(start.encounterId,rewardRandom);
        }
        private void ObserveRewardKill()
        {
            if(rewards==null || Duel==null) return;
            bool sunk=Duel.EnemyShip==null || Duel.EnemyShip.CoreHealth<=0;
            if(!sunk) return;
            rewards.OnEnemyDefeated("enemy",true,()=> {
                int[] candidates=start.enemy.weaponIDs.Where((id,i)=>id>=0 && start.enemy.weaponCounts[i]>0).Distinct().ToArray();
                if(candidates.Length==0) throw new InvalidOperationException("敵の搭載兵装テーブルが空です。");
                return RewardCatalog.Weapon(candidates[(int)(rewardRandom.Unit()*candidates.Length)]);
            },()=>RewardCatalog.Equipment((int)(rewardRandom.Unit()*12),rewardRandom,start.rewards.difficulty));
        }
        private bool SettleRewards()
        {
            if(rewards==null || result==null || rewards.Finished) return true;
            try
            {
                var reason=result.outcome==BattleOutcome.Victory ? RewardBattleEnd.Victory :
                    result.outcome==BattleOutcome.Retreat ? RewardBattleEnd.Retreat :
                    result.outcome==BattleOutcome.Cancelled ? RewardBattleEnd.Interrupted :
                    result.player.coreHP<=0 ? RewardBattleEnd.Sunk : RewardBattleEnd.Neutralized;
                bool neutralVictory=result.outcome==BattleOutcome.Victory && result.enemy.coreHP>0 && result.enemy.neutralized;
                bool ok=rewards.Finish(reason,start.rewards.stageClear,neutralVictory,()=>start.rewards.RollTactics(rewardRandom),(id,items)=> {
                    var before=inventoryStore.Load();
                    string summary=items.Count==0 ? "獲得品なし" : string.Join("\n",items.Select(item=>
                        RewardCatalog.Name(item)+(item.kind==OwnedItemKind.Tactics && before.items.Any(i=>i.SameTactics(item)) ? "：同一性能を所持済み（追加なし）" : " ×1")+
                        (item.performance.Count==0 ? "" : " / "+item.PerformanceText)));
                    bool saved=inventoryStore.Commit(id,items);
                    if(saved) rewardSummary=summary;
                    return saved;
                });
                rewardError=ok ? null : "報酬を保存できません。再試行してください。";
                return ok;
            }
            catch(Exception ex) { rewardError="報酬を保存できません："+ex.Message; return false; }
        }
        private void TickRetreat()
        {
            if(start.rewards==null || result!=null) return;
            if(!retreatHeld) { retreatSeconds=0; return; }
            retreatSeconds+=Time.deltaTime;
            if(retreatSeconds>=10) Capture(BattleOutcome.Retreat);
        }
        private void DrawRewards()
        {
            if(rewards==null) return;
            GUILayout.Label("仮報酬 "+rewards.Pending.Count+" / 勝利・撤退時に保存、敗北・中断で破棄");
            if(!string.IsNullOrEmpty(rewardSummary)) GUILayout.Label(rewardSummary);
            if(result==null)
                retreatHeld=GUILayout.RepeatButton("撤退：長押し10秒（"+retreatSeconds.ToString("0.0")+"秒）");
            else if(!rewards.Finished && GUILayout.Button("報酬保存を再試行")) SettleRewards();
            if(!string.IsNullOrEmpty(rewardError)) GUILayout.Label(rewardError);
        }
    }
}
