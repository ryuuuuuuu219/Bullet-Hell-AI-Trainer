using System;
using System.Linq;
using Script;
using UnityEngine;

namespace StellarSystem
{
    [Serializable] public sealed class MainStageBinding
    {
        public string baseId;
        public StageData stage;
    }
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FleetManager))]
    [RequireComponent(typeof(SystemController),typeof(EncounterManager))]
    public sealed class MainBattleArrivalBridge : MonoBehaviour
    {
        public MainStageBinding[] stages=Array.Empty<MainStageBinding>();
        public string Error {get;private set;}
        public string PendingBaseId {get;private set;}
        public MainBattleResult LastResult {get;private set;}
        FleetManager fleet;SystemController clock;StellarSystemMap map;EncounterManager encounters;
        bool requested;
        void Awake(){fleet=GetComponent<FleetManager>();clock=GetComponent<SystemController>();map=GetComponent<StellarSystemMap>();encounters=GetComponent<EncounterManager>();}
        void Start(){Awake();}
        void OnEnable(){if(fleet==null)Awake();fleet.CourseArrived+=OnArrival;}
        void OnDisable(){if(fleet!=null)fleet.CourseArrived-=OnArrival;}
        public static string BaseId(int planet,int lagrange)
        {
            if(planet<1||planet>8||lagrange==0||lagrange< -1||lagrange>5)throw new ArgumentException("Invalid arrival destination");
            return (planet==8?"PX":"P"+planet)+(lagrange>0?"L"+lagrange:"");
        }
        void OnArrival()
        {
            PendingBaseId=BaseId(fleet.DestinationPlanetID,fleet.DestinationLagrangeID);
            requested=true;Error=null;clock.Pause();
        }
        void Update()
        {
            // Arrival and an encounter can share a scheduled stop. Finish that encounter first.
            if(!requested || MainBattleTransition.IsBusy || BattleTransition.IsBusy || (encounters!=null && encounters.IsEncounterOpen))return;
            requested=false;TryBegin();
        }
        public bool TryBegin()
        {
            if(GetComponent<CampaignFleetRegistry>()?.SuspendBlocked==true)return false;
            if(string.IsNullOrEmpty(PendingBaseId) || MainBattleTransition.IsBusy || BattleTransition.IsBusy ||
                (encounters!=null && encounters.IsEncounterOpen))return false;
            if(fleet.IsTraveling || BaseId(fleet.DestinationPlanetID,fleet.DestinationLagrangeID)!=PendingBaseId)
            {PendingBaseId=null;requested=false;return false;}
            clock.Pause();StageData prepared=null;
            try
            {
                var matches=stages.Where(s=>s!=null && s.baseId==PendingBaseId).ToArray();
                if(matches.Length!=1 || matches[0].stage==null)throw new ArgumentException(PendingBaseId+" の正式な主戦闘データが未登録、または重複しています。");
                var stage=matches[0].stage;MainBattle.ValidateStage(stage);
                if(!ShipBuildStore.TryLoad(out var build,out string error)){Error=error;return false;}
                var registry=GetComponent<CampaignFleetRegistry>();RetreatShipResult[] health=null;
                if(registry!=null)prepared=registry.PrepareBaseBattle(PendingBaseId,stage,out health);
                if(!string.IsNullOrEmpty(registry?.ProgressError)){Error=registry.ProgressError;return false;}

                string completedBase = PendingBaseId;

                DebriefSettlement settlement = null;

                bool ok = MainBattleTransition.TryStart(
                    prepared != null ? prepared : stage,
                    build,
                    result =>
                    {
                        settlement ??= new DebriefSettlement(
                            // 1. 累積戦果の確定
                            () => registry?.RecordDebrief(result),

                            // 2. 攻略保存・ソーティー終了
                            () =>
                            {
                                registry?.CompleteBaseBattle(
                                    completedBase, result);

                                if (!string.IsNullOrEmpty(registry?.ProgressError))
                                    throw new InvalidOperationException(
                                        registry.ProgressError);
                            },

                            // 3. 自艦損傷の消去
                            () =>
                            {
                                GetComponent<EncounterBattleBridge>()
                                    ?.ClearDamage();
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

                                var view = map.CaptureViewState();

                                view.planetID = 4;
                                view.lagrangeID = 2;

                                map.RestoreViewState(view);
                            },

                            // 6. マップ時刻停止
                            () => clock.Pause(),

                            // 7. 結果通知の確定
                            () => LastResult = result.Snapshot()
                        );

                        settlement.Apply();
                    },
                    out error,
                    GetComponent<EncounterBattleBridge>()?.PlayerDamage,
                    health
                );

                Error = ok?null:error;
                if(ok){PendingBaseId=null;requested=false;}
                return ok;
            }
            catch(Exception ex){Error=ex.Message;return false;}
            finally{RetreatFormationRuntime.Release(prepared);}
        }
    }
}
