using System;
using System.Collections.Generic;
using System.Linq;
using Script;
using UnityEngine;

namespace StellarSystem
{
    public sealed partial class CampaignFleetRegistry
    {
        public sealed class RetreatGroup
        {
            public string destinationBaseId, excludedBaseId;
            public StageData source;
            public RetreatShipResult[] survivors;
            public EnemyFleet fleet;
            public bool HasArrived(double day){fleet.retreatRoute.EnsureThrough(day);return day>=fleet.retreatRoute.ArrivalDay;}
        }
        readonly List<RetreatGroup> retreats=new List<RetreatGroup>();
        public IReadOnlyList<RetreatGroup> RetreatGroups=>retreats;
        public RetreatShipResult[] SurvivorsFor(EnemyFleet enemy)
        {
            var group=retreats.FirstOrDefault(g=>g.fleet==enemy);
            return group==null ? null : group.survivors.Select(CopySurvivor).ToArray();
        }
        static RetreatShipResult CopySurvivor(RetreatShipResult row)=>new RetreatShipResult{formationId=row.formationId,instanceId=row.instanceId,coreHpRatio=row.coreHpRatio};

        public void AcceptRetreatResult(
            EnemyFleet defeated,
            MainBattleResult result)
        {
            if (result == null ||
                result.outcome != BattleOutcome.Victory)
                return;

            var previous = retreats.FirstOrDefault(
                g => g.fleet == defeated);

            var survivors = result.retreatingShips
                ?? Array.Empty<RetreatShipResult>();

            EngageCollider previousCollider = null;

            // 旧部隊の参照を事前検証
            if (previous != null)
            {
                if (previous.fleet == null)
                    throw new InvalidOperationException(
                        "旧撤退部隊が存在しません。");

                previousCollider =
                    previous.fleet.GetComponent<EngageCollider>();

                if (previousCollider == null)
                    throw new InvalidOperationException(
                        "旧撤退部隊のEngageColliderがありません。");
            }

            RetreatGroup created = null;
            GameObject go = null;

            try
            {
                if (survivors.Length > 0)
                {
                    if (defeated == null ||
                        defeated.encounterStage == null)
                        throw new ArgumentException(
                            "Missing retreat source stage");

                    // 編成データを検証
                    var check = RetreatFormationRuntime.CreateEncounter(
                        defeated.encounterStage, survivors);

                    RetreatFormationRuntime.Release(check);

                    // 撤退先の選定
                    string excluded = previous != null
                        ? previous.excludedBaseId
                        : mapFleets.fleets.FirstOrDefault(
                            e => e.fleetId == defeated.fleetName)?.baseId;

                    var origin = defeated.PositionAt(clock.currentTime);

                    var candidates = mapFleets.fleets
                        .Select(e => e.baseId)
                        .Concat(map.p4MainStage != null
                            ? new[] { "P4" }
                            : Array.Empty<string>())
                        .Distinct()
                        .Where(id =>
                            id != excluded && !IsBaseCleared(id))
                        .OrderBy(id =>
                            (BasePosition(map, id, clock.currentTime)
                            - origin).Length)
                        .ThenBy(id => id, StringComparer.Ordinal)
                        .ToArray();

                    if (candidates.Length == 0)
                        throw new InvalidOperationException(
                            "No other enemy base for retreat");

                    string destination = candidates[0];

                    // 航路を生成
                    var route = new CampaignRetreatRoute(
                        origin,
                        clock.currentTime,
                        t => BasePosition(map, destination, t));

                    // 非アクティブ状態で新部隊を構築
                    go = new GameObject(
                        "Retreat " + defeated.fleetName);

                    go.SetActive(false);
                    go.transform.SetParent(root.transform, false);

                    var fleet = go.AddComponent<EnemyFleet>();

                    fleet.fleetName = go.name;
                    fleet.encounterStage = defeated.encounterStage;
                    fleet.retreatRoute = route;
                    fleet.availableFromDay = clock.currentTime;

                    var collider =
                        fleet.GetComponent<EngageCollider>();

                    if (collider == null)
                        throw new InvalidOperationException(
                            "撤退部隊のEngageColliderがありません。");

                    collider.encounterEnabled =
                        route.ArrivalDay > clock.currentTime;

                    created = new RetreatGroup
                    {
                        destinationBaseId = destination,
                        excludedBaseId = excluded,
                        source = defeated.encounterStage,
                        survivors = survivors
                            .Select(CopySurvivor)
                            .ToArray(),
                        fleet = fleet
                    };

                    // 構築成功後に登録
                    retreats.Add(created);
                    go.SetActive(true);
                }
            }
            catch
            {
                // 新部隊の生成・登録を取り消す
                if (created != null)
                    retreats.Remove(created);

                if (go != null)
                {
                    go.SetActive(false);
                    Destroy(go);
                }

                // 上位のDebriefSettlementへ失敗を通知
                throw;
            }

            // 新部隊の準備成功後に旧部隊を削除
            if (previous != null)
            {
                previousCollider.encounterEnabled = false;
                retreats.Remove(previous);
                Destroy(previous.fleet.gameObject);
            }
        }

        // The caller owns the temporary stage and releases it after the transition clones it.
        public StageData PrepareBaseBattle(string baseId,StageData source,out RetreatShipResult[] health)
        {
            if(!Ready)Initialize();
            ParseBase(baseId,out _,out _);
            var arrived=retreats.Where(g=>g.destinationBaseId==baseId && g.HasArrived(clock.currentTime)).ToArray();
            health=arrived.SelectMany(g=>g.survivors).Select(CopySurvivor).ToArray();
            return RetreatMergeRuntime.Create(source,arrived.Select(g=>new RetreatMergeInput{source=g.source,survivors=g.survivors}).ToArray());
        }
        void ClearRetreats()
        {
            foreach(var group in retreats)if(group.fleet!=null){group.fleet.GetComponent<EngageCollider>().encounterEnabled=false;Destroy(group.fleet.gameObject);}
            retreats.Clear();
        }
        void Update()
        {
            if(clock==null)return;
            foreach(var group in retreats)
                if(group.HasArrived(clock.currentTime))group.fleet.GetComponent<EngageCollider>().encounterEnabled=false;
        }
    }
}
