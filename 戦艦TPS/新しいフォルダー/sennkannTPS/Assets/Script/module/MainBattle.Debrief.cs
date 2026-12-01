using System;
using System.Linq;

namespace Script
{
    public sealed partial class MainBattle
    {
        EnemyDebriefRecord[] CaptureEnemyRecords()
        {
            return stage.formation.ships.Select(data=>
            {
                string formationId=string.IsNullOrEmpty(data.originalFormationId)?Formation.FormationId:data.originalFormationId;
                string instanceId=string.IsNullOrEmpty(data.originalInstanceId)?data.instanceId:data.originalInstanceId;
                var ship=Formation.Ships[data.instanceId];
                bool escaped=retreating.Any(r=>r.formationId==formationId && r.instanceId==instanceId);
                EnemyDebriefState state;
                if(escaped)state=EnemyDebriefState.Retreated;
                else if(ship==null || ship.CoreHealth<=0)state=EnemyDebriefState.Destroyed;
                else if(ship.IsNeutralized)state=EnemyDebriefState.Neutralized;
                else
                {
                    // Unprocessed survivors are retreating at settlement, without waiting for movement.
                    state=EnemyDebriefState.Retreated;
                    retreating.Add(new RetreatShipResult{formationId=formationId,instanceId=instanceId,
                        coreHpRatio=(float)(ship.CoreHealth/ship.CoreHealthLimit)});
                }
                return new EnemyDebriefRecord{stageId=string.IsNullOrEmpty(data.originalStageId)?stage.stageId:data.originalStageId,
                    formationId=formationId,instanceId=instanceId,state=state};
            }).ToArray();
        }
    }
}
