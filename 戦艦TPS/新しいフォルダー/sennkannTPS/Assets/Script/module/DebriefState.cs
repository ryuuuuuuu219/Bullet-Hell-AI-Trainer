using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Script
{
    public enum EnemyDebriefState { Retreated, Destroyed, Neutralized }
    [Serializable] public sealed class EnemyDebriefRecord
    {
        public string stageId,formationId,instanceId;
        public EnemyDebriefState state;
        public string Key => stageId+"/"+formationId+"/"+instanceId;
        public void Validate()
        {
            if(new[]{stageId,formationId,instanceId}.Any(s=>string.IsNullOrWhiteSpace(s)||s.Contains("/")) ||
                !Enum.IsDefined(typeof(EnemyDebriefState),state))throw new ArgumentException("Invalid debrief enemy identity/state");
        }
    }
    public sealed partial class MainBattleResult
    {
        public string factionName;
        public bool isEncounter;
        public EnemyDebriefRecord[] enemyRecords=Array.Empty<EnemyDebriefRecord>();
        public OwnedItem[] awardedItems=Array.Empty<OwnedItem>();
    }
    // Value-only ledger. Apply is atomic in memory; snapshots never share mutable reward objects.
    [Serializable] public sealed class SortieDebriefState
    {
        public string sortieId=Guid.NewGuid().ToString("N");
        public double distanceAU,originX,originY;
        public List<EnemyDebriefRecord> enemies=new List<EnemyDebriefRecord>();
        public List<OwnedItem> drops=new List<OwnedItem>();
        public List<string> appliedBattles=new List<string>();
        public int Destroyed=>enemies.Count(e=>e.state==EnemyDebriefState.Destroyed);
        public int Retreated=>enemies.Count(e=>e.state==EnemyDebriefState.Retreated);
        public int Neutralized=>enemies.Count(e=>e.state==EnemyDebriefState.Neutralized);
        public string DistanceText=>Math.Round(distanceAU,2,MidpointRounding.AwayFromZero).ToString("F2",CultureInfo.InvariantCulture);
        public SortieDebriefState Snapshot()=>JsonUtility.FromJson<SortieDebriefState>(JsonUtility.ToJson(this));
        public void Validate()
        {
            if(string.IsNullOrWhiteSpace(sortieId) || new[]{distanceAU,originX,originY}.Any(v=>double.IsNaN(v)||double.IsInfinity(v)) || distanceAU<0 ||
                enemies==null || drops==null || appliedBattles==null)throw new ArgumentException("Invalid saved debrief ledger");
            foreach(var row in enemies){if(row==null)throw new ArgumentException("Null enemy record");row.Validate();}
            if(enemies.Select(e=>e.Key).Distinct().Count()!=enemies.Count || appliedBattles.Any(string.IsNullOrWhiteSpace) ||
                appliedBattles.Distinct().Count()!=appliedBattles.Count)throw new ArgumentException("Duplicate/invalid ledger identity");
            foreach(var item in drops)RewardCatalog.Validate(item);
        }
        public void AddDistance(double value)
        {
            double next=distanceAU+value;
            if(value<0 || double.IsNaN(value) || double.IsInfinity(value) || double.IsInfinity(next))throw new ArgumentException("Invalid sailed distance");
            distanceAU=next;
        }
        public bool Apply(MainBattleResult source)
        {
            if(source==null || string.IsNullOrWhiteSpace(source.battleId))throw new ArgumentException("Missing battle identity");
            if(appliedBattles.Contains(source.battleId))return false;
            var result=source.Snapshot();
            if(result.enemyRecords==null || result.awardedItems==null)throw new ArgumentException("Missing debrief data");
            var unique=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in result.enemyRecords)
            {
                if(row==null)throw new ArgumentException("Null enemy record");
                row.Validate();if(!unique.Add(row.Key))throw new ArgumentException("Duplicate enemy record");
            }
            if(result.outcome!=BattleOutcome.Victory && result.outcome!=BattleOutcome.Retreat && result.awardedItems.Length!=0)
                throw new ArgumentException("Discarded rewards cannot enter debrief history");
            foreach(var item in result.awardedItems)RewardCatalog.Validate(item);
            // All validation precedes mutations, so a rejected result can be retried safely.
            var updated=enemies.ToDictionary(e=>e.Key,StringComparer.Ordinal);
            foreach(var row in result.enemyRecords)updated[row.Key]=row;
            enemies=updated.Values.ToList();drops.AddRange(result.awardedItems);appliedBattles.Add(result.battleId);
            return true;
        }
        public OwnedItem[] DisplayDrops()
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            return drops.Where(i=>seen.Add(i.kind+"/"+i.family+"/"+i.catalogId+"/"+i.PerformanceText))
                .OrderBy(i=>i.kind).Select(i=>JsonUtility.FromJson<OwnedItem>(JsonUtility.ToJson(i))).ToArray();
        }
    }
}
