using System;
using UnityEngine;

namespace Script
{
    [Serializable]
    public sealed class EnemyShipData
    {
        public string instanceId;
        public string originalFormationId, originalInstanceId;
        public string originalStageId;
        public Vector2 position;
        public float rotationDeg;
        public bool isFlagship;
        public bool steeringSpecified;
        public AIType major=AIType.C1, fallback=AIType.AC;
        [Tooltip("Stable ship ID or reserved ID player. Independent of stage victory targets.")]
        public string attackTargetId, escortTargetId, fallbackTargetId;
        public Vector2 orbitCenterPosition;
        public bool orbitCenterSpecified;
        public float orbitRadius;
    }

    [CreateAssetMenu(menuName="AYBS/Enemy formation")]
    public sealed class EnemyFormationData : ScriptableObject
    {
        public string formationId;
        public Vector2 origin;
        public ShipType[] shipTypes=Array.Empty<ShipType>();
        public EnemyShipData[] ships=Array.Empty<EnemyShipData>();
        public ShipPresetData[] presets=Array.Empty<ShipPresetData>();
        public string[] unresolved=Array.Empty<string>();
    }
}
