using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Script
{
    [Serializable]
    public struct PlanetStageSettings
    {
        public Vector2 center;
        public float radius, gravitySpeed;
        public bool Contains(Vector2 position)
        {
            // Large B24 radii need double intermediates; a point exactly on the surface is outside.
            double x=(double)position.x-center.x, y=(double)position.y-center.y;
            return x*x+y*y < (double)radius*radius;
        }
        public static Vector2 GravityAt(PlanetStageSettings[] planets, Vector2 position)
        {
            Vector2 sum=Vector2.zero;
            foreach(var planet in planets)
            {
                // gravitySpeed is the surface velocity contribution (U/s), not acceleration.
                // Double intermediates retain nonzero directions close to the center and
                // avoid overflow for large battle coordinates. Only exact coincidence is zero.
                double dx=(double)planet.center.x-position.x, dy=(double)planet.center.y-position.y;
                double r=Math.Sqrt(dx*dx+dy*dy);
                if(r==0 || planet.gravitySpeed==0) continue;
                double strength=(double)planet.gravitySpeed*planet.radius/Math.Max(r,planet.radius);
                sum+=new Vector2((float)(dx/r*strength),(float)(dy/r*strength));
            }
            return sum;
        }
    }

    [CreateAssetMenu(menuName="AYBS/Stage")]
    public sealed class StageData : ScriptableObject
    {
        public string stageId;
        [Tooltip("ステージ定義メモの表示名称。空欄は未指定。識別キーには使用しない。")]
        public string factionName = "";

        // Compatibility for suspended sorties saved before short-code IDs.
        public static string NormalizeLegacyId(string id)
        {
            if (id == null) return null;
            id = System.Text.RegularExpressions.Regex.Replace(id, @"^B24-(P(?:\d+|X)(?:L\d+)?(?:[AD]\d+)?)$", "$1");
            return System.Text.RegularExpressions.Regex.Replace(id, @"^(IP\d{3})_Encounter$", "$1");
        }
        [Range(1,10000)] public int difficulty=1;
        public EnemyFormationData formation;
        public Vector2 playerPosition;
        public float playerHeading;
        public float halfExtent=30000;
        public PlanetStageSettings[] planets=Array.Empty<PlanetStageSettings>();
        public float retreatHpRatio;
        public int retreatFlagshipCount;
        public Vector2 retreatDirection;
        public bool retreatDirectionSpecified;
        public float[] dropweight=new float[7];
        public string[] victoryTargetIds=Array.Empty<string>();
        public string[] protectionTargetIds=Array.Empty<string>();
        public string[] unresolved=Array.Empty<string>();

        internal static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
        internal static bool Finite(Vector2 p) => Finite(p.x) && Finite(p.y);
        static void Require(bool ok,string message) { if(!ok) throw new ArgumentException(message); }
        public void Validate()
        {
            Require(!string.IsNullOrWhiteSpace(stageId),"Stage ID is required");
            Require(difficulty>=1 && difficulty<=10000,"Difficulty must be 1..10000");
            Require(unresolved!=null && unresolved.Length==0,"Unresolved stage fields");
            Require(Finite(halfExtent) && halfExtent>0 && Finite(playerPosition) && Finite(playerHeading),"Invalid player spawn/extent");
            Require(Mathf.Abs(playerPosition.x)<=halfExtent && Mathf.Abs(playerPosition.y)<=halfExtent,"Player spawn outside battle bounds");
            Require(planets!=null,"Missing planet array");
            foreach(var planet in planets)
                Require(Finite(planet.center) && Finite(planet.radius) && planet.radius>0 && Finite(planet.gravitySpeed) && planet.gravitySpeed>=0,"Invalid planet fields");
            Require(Finite(retreatHpRatio) && retreatHpRatio>=0 && retreatHpRatio<=1 && retreatFlagshipCount>=0,"Invalid retreat condition");
            Require(Finite(retreatDirection) && (!retreatDirectionSpecified || retreatDirection.sqrMagnitude>0),"Invalid retreat direction");
            Require(retreatFlagshipCount==0 || retreatDirectionSpecified,"Retreat direction required");
            new BattleRewardRules { dropweight=dropweight }.Validate();
            Require(formation!=null && !string.IsNullOrWhiteSpace(formation.formationId),"Formation ID is required");
            Require(!formation.formationId.Contains("/"),"Formation ID cannot contain /");
            Require(formation.unresolved!=null && formation.unresolved.Length==0,"Unresolved formation fields");
            Require(Finite(formation.origin),"Invalid formation origin");
            Require(formation.shipTypes!=null && formation.ships!=null && formation.ships.Length>0 && formation.shipTypes.Length==formation.ships.Length,"ShipType/ship count mismatch");
            Require(formation.presets!=null,"Missing preset table");
            var presets=new Dictionary<ShipType,ShipPresetData>();
            foreach(var preset in formation.presets)
            {
                Require(preset!=null,"Null preset"); preset.Resolve();
                Require(!presets.ContainsKey(preset.shipType),"Duplicate preset type"); presets.Add(preset.shipType,preset);
            }
            var ids=new HashSet<string>(StringComparer.Ordinal) { "player" };
            // Placement uses the core object's transform position only. Meshes, colliders,
            // section centroids and hull extents may overlap or cross the battle bounds.
            Require(!planets.Any(p=>p.Contains(playerPosition)),"Player core position inside planet");
            var originals=new HashSet<string>(StringComparer.Ordinal);
            var positions=new HashSet<Vector2> { playerPosition };
            for(int i=0;i<formation.ships.Length;i++)
            {
                var ship=formation.ships[i];
                Require(ship!=null && !string.IsNullOrWhiteSpace(ship.instanceId),"Missing ship ID");
                Require(!ship.instanceId.Contains("/"),"Ship ID cannot contain /");
                Require(ids.Add(ship.instanceId),"Duplicate/reserved ship ID");
                Require(string.IsNullOrEmpty(ship.originalFormationId)==string.IsNullOrEmpty(ship.originalInstanceId),"Incomplete original ship identity");
                Require(string.IsNullOrEmpty(ship.originalFormationId) || (!string.IsNullOrWhiteSpace(ship.originalFormationId) && !string.IsNullOrWhiteSpace(ship.originalInstanceId) && !ship.originalFormationId.Contains("/") && !ship.originalInstanceId.Contains("/")),"Invalid original ship identity");
                Require(originals.Add(RetreatFormationRuntime.OriginalKey(formation,ship)),"Duplicate original ship identity");
                Require(presets.ContainsKey(formation.shipTypes[i]),"Unknown or unmapped ShipType");
                var position=formation.origin+ship.position;
                Require(Finite(position) && Finite(ship.rotationDeg) && Mathf.Abs(position.x)<=halfExtent && Mathf.Abs(position.y)<=halfExtent,"Invalid enemy placement");
                Require(positions.Add(position),"Duplicate initial core position");
                Require(!planets.Any(p=>p.Contains(position)),"Enemy core position inside planet");
                Require(ship.steeringSpecified,"Steering AI is unspecified");
                Require(ship.major!=AIType.Obs || ship.orbitCenterSpecified,"Fixed orbit center is unspecified");
                new ShipSteeringSettings { major=ship.major,fallback=ship.fallback,orbitCenterPosition=ship.orbitCenterPosition,orbitRadius=ship.orbitRadius }.Validate();
            }
            void Target(string id,bool required)
            {
                Require(!required || !string.IsNullOrWhiteSpace(id),"Required steering target is missing");
                Require(string.IsNullOrEmpty(id) || ids.Contains(id),"Unknown target ID: "+id);
            }
            foreach(var ship in formation.ships)
            {
                Target(ship.attackTargetId,ship.major!=AIType.AC && ship.major!=AIType.DF);
                Target(ship.escortTargetId,ship.major==AIType.DF);
                Target(ship.fallbackTargetId,ship.fallback!=AIType.AC);
                Require(ship.attackTargetId!=ship.instanceId && ship.escortTargetId!=ship.instanceId && ship.fallbackTargetId!=ship.instanceId,"Self steering reference");
            }
            void Targets(string[] values,bool required)
            {
                Require(values!=null && (!required || values.Length>0),"Missing outcome targets");
                Require(values.Distinct(StringComparer.Ordinal).Count()==values.Length,"Duplicate outcome target");
                foreach(var id in values) { Require(!string.IsNullOrWhiteSpace(id),"Empty outcome target ID"); Target(id,true); }
            }
            Targets(victoryTargetIds,true); Targets(protectionTargetIds,false);
        }
    }
}
