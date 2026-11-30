using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    // Imported encounter formation and retreat records, not complete StageData or map orbit definitions.
    [Serializable] public sealed class B24EncounterFleetEntry
    {
        public string shortCode, fleetId, baseId, proposedStageId;
        public EnemyFormationData formation;
        public float retreatHpRatio;
        public int retreatFlagshipCount;
        public Vector2 retreatDirection;
        public bool retreatDirectionSpecified;
    }
    [CreateAssetMenu(menuName="AYBS/B24 encounter fleet catalogue")]
    public sealed class B24EncounterFleetCatalog : ScriptableObject
    {
        public string sourceSha256;
        public int sourceCoordinateDivisor=12;
        public B24EncounterFleetEntry[] fleets=Array.Empty<B24EncounterFleetEntry>();
        public void Validate()
        {
            if(sourceCoordinateDivisor!=12 || string.IsNullOrEmpty(sourceSha256) || fleets==null || fleets.Length!=41 ||
                fleets.Any(f=>f==null || f.formation==null || string.IsNullOrWhiteSpace(f.shortCode) ||
                    string.IsNullOrWhiteSpace(f.fleetId) || string.IsNullOrWhiteSpace(f.baseId) || string.IsNullOrWhiteSpace(f.proposedStageId)) ||
                fleets.Select(f=>f.shortCode).Distinct().Count()!=41 || fleets.Select(f=>f.fleetId).Distinct().Count()!=41 ||
                fleets.Select(f=>f.formation.formationId).Distinct().Count()!=41)
                throw new ArgumentException("Invalid B24 encounter catalogue identity");
            foreach(var f in fleets)
            {
                if(f.formation.ships==null || f.formation.ships.Length==0 || f.retreatHpRatio!=.75f ||
                    f.retreatFlagshipCount!=2*f.formation.ships.Length/3 || !f.retreatDirectionSpecified ||
                    !(f.retreatDirection.Equals(Vector2.up) || f.retreatDirection.Equals(Vector2.down) ||
                      f.retreatDirection.Equals(Vector2.left) || f.retreatDirection.Equals(Vector2.right)))
                    throw new ArgumentException(f.shortCode+": invalid retreat record");
            }
        }
    }
}
