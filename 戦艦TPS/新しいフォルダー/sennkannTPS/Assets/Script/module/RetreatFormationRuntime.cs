using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    // A temporary encounter definition. Never modifies the source asset or its ship rows.
    public static class RetreatFormationRuntime
    {
        public static StageData CreateEncounter(StageData source, RetreatShipResult[] survivors)
        {
            if(source==null || survivors==null || survivors.Length==0)
                throw new ArgumentException("Retreat encounter requires surviving ships");
            source.Validate();
            var ids=MapHealth(source,survivors).Select(r=>r.instanceId).ToHashSet(StringComparer.Ordinal);
            var stage=UnityEngine.Object.Instantiate(source);
            stage.formation=UnityEngine.Object.Instantiate(source.formation);
            try
            {
                var indices=Enumerable.Range(0,source.formation.ships.Length).Where(i=>ids.Contains(source.formation.ships[i].instanceId)).ToArray();
                stage.formation.ships=indices.Select(i=>JsonUtility.FromJson<EnemyShipData>(JsonUtility.ToJson(source.formation.ships[i]))).ToArray();
                stage.formation.shipTypes=indices.Select(i=>source.formation.shipTypes[i]).ToArray();
                stage.victoryTargetIds=stage.formation.ships.Select(s=>s.instanceId).ToArray();
                stage.protectionTargetIds=Array.Empty<string>();
                // Preserve coordinates and AI; a reference to a missing ship is an error, not guessed.
                stage.Validate();
                return stage;
            }
            catch { Release(stage); throw; }
        }
        public static string OriginalKey(EnemyFormationData formation,EnemyShipData ship)
            => (string.IsNullOrEmpty(ship.originalFormationId)?formation.formationId:ship.originalFormationId)+"/"+
               (string.IsNullOrEmpty(ship.originalInstanceId)?ship.instanceId:ship.originalInstanceId);
        public static RetreatShipResult[] MapHealth(StageData stage,RetreatShipResult[] survivors)
        {
            if(stage==null || survivors==null)throw new ArgumentNullException();
            var rows=stage.formation.ships.ToDictionary(s=>OriginalKey(stage.formation,s),StringComparer.Ordinal);
            var used=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            return survivors.Select(row=>{
                string key=row==null?null:row.formationId+"/"+row.instanceId;
                if(row==null || !used.Add(key) || !rows.TryGetValue(key,out var ship) ||
                    !StageData.Finite(row.coreHpRatio) || row.coreHpRatio<=0 || row.coreHpRatio>1)
                    throw new ArgumentException("Invalid retreat survivor identity or HP ratio");
                return new RetreatShipResult{formationId=stage.formation.formationId,instanceId=ship.instanceId,coreHpRatio=row.coreHpRatio};
            }).ToArray();
        }
        public static void ApplyHealth(ResolvedStageFormation formation, RetreatShipResult[] survivors)
        {
            if(formation==null || survivors==null)throw new ArgumentNullException();
            var states=new System.Collections.Generic.List<(BattleshipInstance ship,ShipDamageState state)>();
            var ids=new System.Collections.Generic.HashSet<string>();
            foreach(var row in survivors)
            {
                if(row==null || row.formationId!=formation.FormationId || !ids.Add(row.instanceId) ||
                    !formation.Ships.TryGetValue(row.instanceId,out var ship) || row.instanceId=="player" ||
                    !StageData.Finite(row.coreHpRatio) || row.coreHpRatio<=0 || row.coreHpRatio>1)
                    throw new ArgumentException("Invalid retreat HP restoration");
                var state=ship.CaptureDamage();
                if(state.coreHP!=ship.CoreHealthLimit || state.attached.Any(a=>!a))
                    throw new ArgumentException("Retreat restoration requires fresh ships");
                state.coreHP*=row.coreHpRatio;
                for(int i=0;i<state.sectionHP.Length;i++)state.sectionHP[i]*=row.coreHpRatio;
                states.Add((ship,state));
            }
            foreach(var item in states)item.ship.RestoreDamage(item.state);
        }
        public static void Release(StageData stage)
        {
            if(stage==null)return;
            UnityEngine.Object.Destroy(stage.formation);
            UnityEngine.Object.Destroy(stage);
        }
    }
}
