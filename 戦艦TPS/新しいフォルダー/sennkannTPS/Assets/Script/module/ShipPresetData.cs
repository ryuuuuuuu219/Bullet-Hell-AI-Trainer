using System;
using UnityEngine;

namespace Script
{
    // Persistent IDs. Append new values; never reorder or reuse them.
    public enum ShipType
    {
        Unspecified=0, CorvetteA=1, CorvetteB=2, FastGunboatA=3, FastGunboatB=4,
        MissileBoatA=5, MissileBoatB=6, MissileBoatC=7, RailSniperBoatA=8, RailSniperBoatB=9,
        HeavyGunboatA=10, HeavyGunboatB=11, HeavyGunboatC=12,
        HeavyCorvetteA=13, HeavyCorvetteB=14, HeavyCorvetteC=15, ModifiedMiningBoat=16,
        HydrogenTransport=17,
        AsteroidProjectile=18, P7ControlCore=19,
        PXFastGunboat=20, LongRangeGunboat=21, MissileDestroyer=22
    }

    [CreateAssetMenu(menuName="AYBS/Ship preset")]
    public sealed class ShipPresetData : ScriptableObject
    {
        public ShipType shipType;
        public string displayName;
        public ShipBuildData build=new ShipBuildData();
        [Tooltip("Unresolved design fields block spawning; they are not zero values.")]
        public string[] unresolved=Array.Empty<string>();
        public ShipBuildData Resolve()
        {
            if(shipType==ShipType.Unspecified || !Enum.IsDefined(typeof(ShipType),shipType) || string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException(name+": invalid ship type/name");
            if(unresolved==null || unresolved.Length>0) throw new ArgumentException(name+": unresolved preset fields");
            if(build==null || !build.TryCreateConstructionSnapshot(out var snapshot,out var error))
                throw new ArgumentException(name+": invalid construction data");
            if(snapshot.equipmentInstanceIds==null || snapshot.equipmentInstanceIds.Length>0 || !string.IsNullOrEmpty(snapshot.tacticInstanceId))
                throw new ArgumentException(name+": enemy presets must not reference player inventory");
            return snapshot;
        }
    }
}
