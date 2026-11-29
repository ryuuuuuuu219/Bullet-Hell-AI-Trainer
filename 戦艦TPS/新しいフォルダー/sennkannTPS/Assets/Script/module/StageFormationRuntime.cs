using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed class ResolvedStageFormation
    {
        public GameObject Root { get; internal set; }
        public IReadOnlyDictionary<string,BattleshipInstance> Ships { get; internal set; }
        public GameObject[] VictoryTargets { get; internal set; }
        public GameObject[] ProtectionTargets { get; internal set; }
        public GameObject[] Flagships { get; internal set; }
        public string FormationId { get; internal set; }
        public string PersistentShipId(string instanceId) => Ships.ContainsKey(instanceId) && instanceId!="player"
            ? FormationId+"/"+instanceId : throw new ArgumentException("Not a formation member");
    }

    public static class StageFormationRuntime
    {
        // Two passes: construct all ships first, then resolve live target references.
        // Victory/protection arrays are returned to the battle-mode controller, not used as steering anchors.
        public static ResolvedStageFormation Spawn(StageData stage,BattleshipInstance player,Material material)
        {
            if(stage==null || player==null || material==null) throw new ArgumentNullException("Stage, player and material are required");
            stage.Validate();
            var formation=stage.formation;
            var root=new GameObject("Formation "+formation.formationId); root.SetActive(false);
            var ships=new Dictionary<string,BattleshipInstance>(StringComparer.Ordinal) { ["player"]=player };
            try
            {
                for(int i=0;i<formation.ships.Length;i++)
                {
                    var data=formation.ships[i];
                    var build=formation.presets.Single(p=>p.shipType==formation.shipTypes[i]).Resolve();
                    var ship=ShipBuilder.Build(build,material,formation.origin+data.position,data.rotationDeg,false,false);
                    ship.name=data.instanceId; ship.transform.SetParent(root.transform,true); ships.Add(data.instanceId,ship);
                    ship.GetComponent<ShipMovement>().halfExtent=stage.halfExtent;
                }
                Transform Target(string id) => string.IsNullOrEmpty(id) ? null : ships[id].transform;
                foreach(var data in formation.ships)
                    ships[data.instanceId].gameObject.AddComponent<ShipSteeringAI>().Configure(new ShipSteeringSettings {
                        major=data.major,fallback=data.fallback,attackTarget=Target(data.attackTargetId),escortTarget=Target(data.escortTargetId),
                        fallbackTarget=Target(data.fallbackTargetId),orbitCenterPosition=data.orbitCenterPosition,orbitRadius=data.orbitRadius });
                GameObject[] Resolve(string[] ids) => ids.Select(id=>ships[id].gameObject).ToArray();
                var result=new ResolvedStageFormation { Root=root,Ships=ships,FormationId=formation.formationId,
                    VictoryTargets=Resolve(stage.victoryTargetIds),ProtectionTargets=Resolve(stage.protectionTargetIds),
                    Flagships=formation.ships.Where(s=>s.isFlagship).Select(s=>ships[s.instanceId].gameObject).ToArray() };
                root.SetActive(true); return result;
            }
            catch { UnityEngine.Object.Destroy(root); throw; }
        }
    }
}
