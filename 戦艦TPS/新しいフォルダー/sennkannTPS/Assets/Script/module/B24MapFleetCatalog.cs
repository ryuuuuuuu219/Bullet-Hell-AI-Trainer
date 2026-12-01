using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    [Serializable] public sealed class B24MapFleetEntry
    {
        public string shortCode,fleetId,baseId,movementMode,formationId,stageId,defeatDisablesAtBase;
        public string centerRef,orbitDirection,spawnPositionRef;
        public double orbitRadiusAU,periodDays,phaseDegrees,activationDistanceAU,speedAUPerDay;
        public bool requireOutsideToInside,oncePerSortie,waitForReentryWhenInitiallyInside,freezeSpawnPosition,cancelWithoutIntercept;
        public StageData stage;
        public void Validate()
        {
            if(string.IsNullOrWhiteSpace(fleetId)||string.IsNullOrWhiteSpace(baseId)||defeatDisablesAtBase!=baseId ||
                stage==null||stage.stageId!=stageId||stage.formation.formationId!=formationId || formationId!=shortCode+"_Formation")
                throw new ArgumentException("Invalid map fleet identity: "+shortCode);
            stage.Validate();
            double[] numbers={orbitRadiusAU,periodDays,phaseDegrees,activationDistanceAU,speedAUPerDay};
            if(numbers.Any(x=>double.IsNaN(x)||double.IsInfinity(x)))throw new ArgumentException("Nonfinite map values");
            if(movementMode=="CircularDefense")
            {
                if(centerRef!=baseId+"(t)" || orbitDirection!="CCW" || orbitRadiusAU<=0 ||
                    Math.Abs(periodDays-50*orbitRadiusAU)>1e-9 || phaseDegrees!=(shortCode.EndsWith("D1")?0:180) ||
                    ((baseId=="P6"||baseId=="P6L1"||baseId=="P6L2") && orbitRadiusAU!=.75))
                    throw new ArgumentException("Invalid defense orbit: "+shortCode);
            }
            else if(movementMode=="LinearAttack")
            {
                if(spawnPositionRef!=baseId+"(t_spawn)" || activationDistanceAU<=0 || speedAUPerDay!=.3 ||
                    !requireOutsideToInside||!oncePerSortie||!waitForReentryWhenInitiallyInside||!freezeSpawnPosition||!cancelWithoutIntercept)
                    throw new ArgumentException("Invalid attack rules: "+shortCode);
            }
            else throw new ArgumentException("Unknown map movement mode");
        }
    }
    [CreateAssetMenu(menuName="AYBS/B24 map fleet catalogue")]
    public sealed class B24MapFleetCatalog : ScriptableObject
    {
        public string sourceSha256;
        public B24MapFleetEntry[] fleets;
        public void Validate()
        {
            if(fleets==null||fleets.Length!=41||fleets.Any(f=>f==null)||fleets.Select(f=>f.fleetId).Distinct().Count()!=41||
                fleets.Select(f=>f.stageId).Distinct().Count()!=41||fleets.Count(f=>f.movementMode=="CircularDefense")!=20||
                fleets.Count(f=>f.movementMode=="LinearAttack")!=21)throw new ArgumentException("Expected 41 unique map fleets");
            foreach(var fleet in fleets)fleet.Validate();
        }
    }
}
