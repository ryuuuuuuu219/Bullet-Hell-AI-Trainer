using System;
using System.Linq;
using UnityEngine;
using StellarSystem;

namespace Script
{
    [Serializable] public sealed class IPFleetEntry
    {
        public int id;
        public string code, proposedStageId;
        public EnemyFormationData formation;
        public double semiMajorAxisAU,eccentricity,periapsisDegrees,phaseDegrees,periodDays,periodMultiplier;
        public float retreatHpRatio=.75f;
        public int retreatFlagshipCount;
        public Vector2 retreatDirection;
        public bool retreatDirectionSpecified=true;
        public void Validate()
        {
            double[] numbers={semiMajorAxisAU,eccentricity,periapsisDegrees,phaseDegrees,periodDays,periodMultiplier};
            if(id<0 || id>=174 || code!="IP"+id.ToString("000") || formation==null || formation.formationId!=code+"_Formation" ||
                formation.ships==null || formation.ships.Length<6 || formation.ships.Length>14 ||
                numbers.Any(v=>double.IsNaN(v)||double.IsInfinity(v)) ||
                Math.Abs(semiMajorAxisAU-((double)id+45)/219*40)>1e-10 || eccentricity<0 || eccentricity>.6 ||
                periapsisDegrees<0 || periapsisDegrees>=360 || phaseDegrees<0 || phaseDegrees>=360 ||
                periodMultiplier<.8 || periodMultiplier>=1.2 ||
                Math.Abs(periodDays-semiMajorAxisAU*semiMajorAxisAU*2*Math.PI/.2*periodMultiplier)>1e-6 ||
                retreatHpRatio!=.75f || retreatFlagshipCount!=2*formation.ships.Length/3 || !retreatDirectionSpecified ||
                !(retreatDirection.Equals(Vector2.up)||retreatDirection.Equals(Vector2.down)||retreatDirection.Equals(Vector2.left)||retreatDirection.Equals(Vector2.right)))
                throw new ArgumentException(code+": invalid IP fleet data");
        }
        // Explicit adapter for future map registration; importing the asset does not create map objects.
        public void ConfigureOrbit(EnemyFleet fleet)
        {
            Validate();if(fleet==null)throw new ArgumentNullException(nameof(fleet));
            fleet.fleetName=code;fleet.movementMode=EnemyMovementMode.EllipticalPatrol;fleet.centerX=fleet.centerY=0;
            fleet.semiMajorAxisAU=semiMajorAxisAU;fleet.eccentricity=eccentricity;
            fleet.periapsisDegrees=periapsisDegrees;fleet.phaseDegrees=phaseDegrees;fleet.periodDays=periodDays;
        }
    }
    [CreateAssetMenu(menuName="AYBS/IP fleet catalogue")]
    public sealed class IPFleetCatalog : ScriptableObject
    {
        public string sourceSha256;
        public IPFleetEntry[] fleets=Array.Empty<IPFleetEntry>();
        public void Validate()
        {
            if(string.IsNullOrEmpty(sourceSha256) || fleets==null || fleets.Length!=174 || fleets.Any(f=>f==null) ||
                fleets.Select(f=>f.id).Distinct().Count()!=174)throw new ArgumentException("Expected 174 unique IP fleets");
            foreach(var fleet in fleets)fleet.Validate();
        }
    }
}
