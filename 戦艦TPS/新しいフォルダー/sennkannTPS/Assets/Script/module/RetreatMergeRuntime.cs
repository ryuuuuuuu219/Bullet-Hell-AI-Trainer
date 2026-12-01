using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed class RetreatMergeInput
    {
        public StageData source;
        public RetreatShipResult[] survivors;
    }
    public static class RetreatMergeRuntime
    {
        public static StageData Create(StageData destination,RetreatMergeInput[] incoming)
        {
            if(destination==null || incoming==null)throw new ArgumentNullException();
            destination.Validate();
            var result=UnityEngine.Object.Instantiate(destination);
            result.formation=UnityEngine.Object.Instantiate(destination.formation);
            try
            {
                var ships=destination.formation.ships.Select(Clone).ToList();
                var types=destination.formation.shipTypes.ToList();
                var presets=destination.formation.presets.ToDictionary(p=>p.shipType);
                var targets=destination.victoryTargetIds.ToList();
                var identities=new HashSet<string>(ships.Select(s=>RetreatFormationRuntime.OriginalKey(destination.formation,s)),StringComparer.Ordinal);
                var ids=new HashSet<string>(ships.Select(s=>s.instanceId),StringComparer.Ordinal){"player"};
                var positions=new HashSet<Vector2>(ships.Select(s=>destination.formation.origin+s.position)){destination.playerPosition};
                int serial=0;
                foreach(var batch in incoming)
                {
                    if(batch==null)throw new ArgumentException("Missing retreat merge batch");
                    var subset=RetreatFormationRuntime.CreateEncounter(batch.source,batch.survivors);
                    try
                    {
                        var remap=new Dictionary<string,string>(StringComparer.Ordinal);
                        foreach(var row in subset.formation.ships)
                        {
                            string id;do{id="retreat_"+(serial++).ToString("D6");}while(!ids.Add(id));
                            remap.Add(row.instanceId,id);
                        }
                        string Target(string id)
                        {
                            if(string.IsNullOrEmpty(id)||id=="player")return id;
                            if(!remap.TryGetValue(id,out string mapped))throw new ArgumentException("Merged ship references a missing survivor: "+id);
                            return mapped;
                        }
                        for(int i=0;i<subset.formation.ships.Length;i++)
                        {
                            var row=Clone(subset.formation.ships[i]);string key=RetreatFormationRuntime.OriginalKey(subset.formation,row);
                            if(!identities.Add(key))throw new ArgumentException("Duplicate original ship in merge: "+key);
                            var parts=key.Split('/');row.originalFormationId=parts[0];row.originalInstanceId=parts[1];
                            if(string.IsNullOrEmpty(row.originalStageId))row.originalStageId=subset.stageId;
                            row.instanceId=remap[row.instanceId];
                            row.attackTargetId=Target(row.attackTargetId);row.escortTargetId=Target(row.escortTargetId);row.fallbackTargetId=Target(row.fallbackTargetId);
                            var position=subset.formation.origin+row.position;
                            int corrections=0;
                            while(positions.Contains(position) && corrections<5){position.x+=50;corrections++;}
                            if(!positions.Add(position))throw new ArgumentException("Merged core overlap remains after five +50 U corrections");
                            row.position=position-result.formation.origin;
                            var type=subset.formation.shipTypes[i];var preset=subset.formation.presets.Single(p=>p.shipType==type);
                            if(presets.TryGetValue(type,out var existing))
                            {
                                if(JsonUtility.ToJson(existing.Resolve())!=JsonUtility.ToJson(preset.Resolve()))throw new ArgumentException("Conflicting preset for merged ship type: "+type);
                            }
                            else presets.Add(type,preset);
                            ships.Add(row);types.Add(type);targets.Add(row.instanceId);
                        }
                    }
                    finally{RetreatFormationRuntime.Release(subset);}
                }
                result.formation.ships=ships.ToArray();result.formation.shipTypes=types.ToArray();result.formation.presets=presets.Values.ToArray();
                result.victoryTargetIds=targets.ToArray();
                // Core-only bounds/planet validation also runs after collision correction.
                result.Validate();return result;
            }
            catch{RetreatFormationRuntime.Release(result);throw;}
        }
        static EnemyShipData Clone(EnemyShipData row)=>JsonUtility.FromJson<EnemyShipData>(JsonUtility.ToJson(row));
    }
}
