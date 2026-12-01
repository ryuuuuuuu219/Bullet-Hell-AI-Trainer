using Script;
using UnityEngine;

namespace StellarSystem
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EncounterManager))]
    public sealed class EncounterBattleBridge : MonoBehaviour
    {
        public StageData[] stages=System.Array.Empty<StageData>();
        public B24MapFleetCatalog mapFleets;
        public string Error {get; private set;}
        public MainBattleResult LastResult {get; private set;}
        public ShipDamageState PlayerDamage=>damage?.Snapshot();
        ShipDamageState damage;
        EncounterManager encounters;
        SystemController clock;
        FleetManager fleet;
        MainBattleResult pending;
        bool starting;
        void Awake(){encounters=GetComponent<EncounterManager>();clock=GetComponent<SystemController>();fleet=GetComponent<FleetManager>();}
        void OnEnable(){if(encounters==null)Awake();encounters.EncounterTriggered+=OnEncounter;}
        void OnDisable(){if(encounters!=null)encounters.EncounterTriggered-=OnEncounter;}
        void OnEncounter(EnemyFleet enemy,double day){TryBegin();}
        public void ClearDamage(){damage=null;}
        public bool HasPendingResult=>pending!=null || starting;
        public void RestoreSavedDamage(ShipDamageState state){damage=state?.Snapshot();Error=null;}
        public bool TryBegin()
        {
            if(GetComponent<CampaignFleetRegistry>()?.SuspendBlocked==true)return false;
            if(starting || pending!=null || MainBattleTransition.IsBusy || !encounters.IsEncounterOpen)return false;
            var enemy=encounters.EncounteredEnemy;
            if(enemy!=null && enemy.encounterStage==null)
            {
                string id=enemy.fleetName;
                if(mapFleets!=null)foreach(var entry in mapFleets.fleets)
                    if(entry.fleetId==id || entry.shortCode==id){enemy.encounterStage=entry.stage;break;}
                if(enemy.encounterStage==null)foreach(var candidate in stages)
                    if(candidate!=null && (candidate.stageId==id || candidate.formation.formationId==id+"_Formation")){enemy.encounterStage=candidate;break;}
            }
            if(enemy==null || enemy.encounterStage==null){Error="この部隊の道中StageDataが未登録です。";return false;}
            if(!ShipBuildStore.TryLoad(out var build,out string error)){Error=error;return false;}

            clock.Pause();
            starting = true;

            DebriefSettlement settlement = null;

            bool ok = MainBattleTransition.TryStartEncounter(
                enemy.encounterStage,
                build,
                damage,
                result =>
                {
                    var registry = GetComponent<CampaignFleetRegistry>();

                    settlement ??= new DebriefSettlement(
                        // 1. 累積戦果の確定
                        () => registry?.RecordDebrief(result),

                        // 2. 敵部隊状態の更新
                        () =>
                        {
                            if (!result.returnToBase)
                                registry?.AcceptRetreatResult(enemy, result);
                        },

                        // 3. ソーティーのリセット
                        () =>
                        {
                            if (result.returnToBase)
                                registry?.ResetSortie();
                        },

                        // 4. 帰還処理
                        () =>
                        {
                            if (result.returnToBase)
                                fleet.ReturnToHomeBase();
                        },

                        // 5. マップ表示位置の更新
                        () =>
                        {
                            if (!result.returnToBase) return;

                            var map = GetComponent<StellarSystemMap>();
                            var state = map.CaptureViewState();

                            state.planetID = 4;
                            state.lagrangeID = 2;

                            map.RestoreViewState(state);
                        },

                        // 6. 自艦損傷の更新
                        () =>
                        {
                            damage = result.fullyRecovered
                                ? null
                                : result.playerDamage?.Snapshot();
                        },

                        // 7. 結果通知の確定
                        () =>
                        {
                            LastResult = result.Snapshot();
                            pending = result.Snapshot();
                        }
                    );

                    settlement.Apply();
                },
                out error,
                GetComponent<CampaignFleetRegistry>()?.SurvivorsFor(enemy)
            );

            starting = false;
            Error = ok ? null : error;
            return ok;

        }
        void Update()
        {
            // Resume only after the temporary battle scene has unloaded, avoiding nested transitions.
            if(pending==null || MainBattleTransition.IsBusy)return;
            var result=pending;pending=null;
            if(result.returnToBase)
            {
                encounters.CloseEncounterWithoutResume();
            }
            else
            {
                encounters.CompleteEncounterAndResume();
            }
        }
    }
}
