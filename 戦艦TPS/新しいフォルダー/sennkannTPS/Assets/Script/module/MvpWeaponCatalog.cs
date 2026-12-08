using System;
using System.Collections.Generic;

namespace Script
{
    public enum WeaponCatalogFamily { ProjectileCannon, Autocannon, AntiShipMissile, Beam, PulseBeam, CollisionBody }
    public enum enum_effect { other = 0, ballistic = 1, Beam = 2 }

    public static class AmmoExplosionRules
    {
        public static bool Allows(enum_effect group, BattleshipProjectile.Affect ammo, double radius)
        {
            if (!(radius > 0)) return false;
            switch (group)
            {
                case enum_effect.ballistic:
                    return ammo == BattleshipProjectile.Affect.HE || ammo == BattleshipProjectile.Affect.HEAT || ammo == BattleshipProjectile.Affect.HESH;
                case enum_effect.Beam: return ammo == BattleshipProjectile.Affect.Plasma;
                case enum_effect.other: return true;
                default: return false;
            }
        }
    }
    [Flags]
    public enum WeaponTargetCategory { None = 0, Ship = 1, Aircraft = 2, Missile = 4 }

    // Immutable confirmed catalogue values. LocalId preserves existing build saves;
    // it is NOT a final inventory/reward catalogue identifier.
    public sealed class MvpWeaponDefinition
    {
        public int LocalId { get; }
        // Catalogue IDs are unique within a family; LocalId remains the legacy build-slot key.
        public WeaponCatalogFamily Family { get; }
        public enum_effect EffectGroup => Family == WeaponCatalogFamily.ProjectileCannon || Family == WeaponCatalogFamily.AntiShipMissile
            ? enum_effect.ballistic : (Family == WeaponCatalogFamily.Beam || Family == WeaponCatalogFamily.PulseBeam ? enum_effect.Beam : enum_effect.other);
        public int CatalogId { get; }
        public string Name { get; }
        public float Power { get; }
        public double Penetration { get; }
        public float Speed { get; }
        public float Range { get; }
        public float ReloadSeconds { get; }
        public int ShotCount => 1;
        public float Heat { get; }
        public float Em { get; }
        public float CoreMultiplier { get; }
        /// <summary>Ship speed correction in percent; 100 means no correction. Not projectile speed.</summary>
        public float ShipSpeedCorrectionPercent { get; }
        public float BaseHitCoefficient => 1;
        public float? BaseSpreadDegrees => null; // Unspecified by the current catalogue.
        public WeaponTargetCategory? TargetCategories => null;
        public bool IsCollisionBody => Family == WeaponCatalogFamily.CollisionBody;
        public bool IsMissile => LocalId == 2;
        public bool IsBeam => LocalId == 4 || LocalId == 5;
        public float SpeedFor(BattleshipProjectile.Affect affect) => IsBeam &&
            (affect == BattleshipProjectile.Affect.Photon || affect == BattleshipProjectile.Affect.Neutron)
                ? float.PositiveInfinity : Speed;
        public float EmFor(BattleshipProjectile.Affect affect) => IsBeam && affect != BattleshipProjectile.Affect.Electron ? 0 : Em;
        public float MissileTurnSpeed => IsMissile ? 35 : 0;
        public float NavigationConstant => IsMissile ? 2.8f : 0;
        public float? DistanceLifetime => IsMissile ? 10000f : (float?)null;
        // Potential blast radius; the projectile affect determines whether it explodes.
        public double ExplosionRadius => WeaponExplosionCatalog.Get(LocalId);

        internal MvpWeaponDefinition(int id, string name, float power, double penetration,
            float speed, float range, float reload, float heat, float em, float coreMultiplier, float shipSpeedCorrectionPercent,
            WeaponCatalogFamily family, int catalogId)
        {
            LocalId = id; Name = name; Power = power; Penetration = penetration;
            Speed = speed; Range = range; ReloadSeconds = reload;
            Heat = heat; Em = em; CoreMultiplier = coreMultiplier;
            ShipSpeedCorrectionPercent = shipSpeedCorrectionPercent;
            Family = family; CatalogId = catalogId;
        }
    }

    public static class MvpWeaponCatalog
    {
        private static readonly IReadOnlyList<MvpWeaponDefinition> entries = Array.AsReadOnly(new[] {
            new MvpWeaponDefinition(0, "10.3cm実体弾砲", 20, 2, 300, 5000, 2, 5, 0, 1.1f, 100, WeaponCatalogFamily.ProjectileCannon, 0),
            new MvpWeaponDefinition(1, "57cm実体弾砲", 50, 5, 450, 8000, 3.5f, 12, 0, 1.2f, 100, WeaponCatalogFamily.ProjectileCannon, 8),
            new MvpWeaponDefinition(2, "ASM-Block1", 200, 3, 300, 10000, 5, 10, 1, 1.2f, 100, WeaponCatalogFamily.AntiShipMissile, 0),
            new MvpWeaponDefinition(3, "7.7mm機関砲", 5, .1, 500, 2000, .4f, .2f, 0, 1, 100, WeaponCatalogFamily.Autocannon, 0),
            new MvpWeaponDefinition(4, "1.5GWビーム砲", 200, 3, 500, 10000, 3, 5, 20, 1.8f, 100, WeaponCatalogFamily.Beam, 0),
            new MvpWeaponDefinition(5, "1.5GWビーム砲(パルス)", 40, .5, 400, 4000, .5f, 1, 1, 1.2f, 100, WeaponCatalogFamily.PulseBeam, 0),
            new MvpWeaponDefinition(6, "B24恒星系小惑星弾構成ハル", 2000, double.PositiveInfinity, float.PositiveInfinity, 50, 30, 100, 0, 1.5f, 100, WeaponCatalogFamily.CollisionBody, 0)
        });
        public static IReadOnlyList<MvpWeaponDefinition> Entries => entries;
        public static bool Contains(int localId) => localId >= 0 && localId < entries.Count;
        public static MvpWeaponDefinition Get(int localId)
            => Contains(localId) ? entries[localId] : throw new ArgumentOutOfRangeException(nameof(localId));

        public static float ComposeSpread(float baseFullAngle, int sameWeaponTurretCount)
        {
            if (float.IsNaN(baseFullAngle) || float.IsInfinity(baseFullAngle) || baseFullAngle < 0 || sameWeaponTurretCount < 0)
                throw new ArgumentOutOfRangeException(nameof(baseFullAngle));
            return baseFullAngle + sameWeaponTurretCount * .4f;
        }

        internal static BattleshipWeaponRuntime CreateRuntime(int localId, int seed, int sameWeaponTurretCount)
        {
            var data = Get(localId);
            var runtime = new BattleshipWeaponRuntime {
                Definition = data, EffectGroup = data.EffectGroup, Kind = (BattleshipWeaponKind)localId, Grade = 1,
                Power = data.Power, Penetration = data.Penetration, Speed = data.Speed,
                Interval = data.ReloadSeconds, Timer = data.ReloadSeconds,
                GuidanceTurnSpeed = data.MissileTurnSpeed, NavigationConstant = data.NavigationConstant,
                Random = new Random(seed),
                Affect = data.IsMissile ? BattleshipProjectile.Affect.HE : BattleshipProjectile.Affect.AP,
                ExplosionRadius = data.ExplosionRadius,
                // Explicit test defaults, not a decision about the missing catalogue values.
                TargetCategories = data.TargetCategories ?? WeaponTargetCategory.Ship,
                Spread = ComposeSpread(data.BaseSpreadDegrees ?? 0, sameWeaponTurretCount),
                Effects = new ProjectileEffectSettings { heat = data.Heat, em = data.Em,
                    coreAttributeMultiplier = data.CoreMultiplier, basicHitCoefficient = data.BaseHitCoefficient }
            };
            if (data.IsBeam) ApplyBeamAmmo(runtime, BattleshipProjectile.Affect.Photon);
            return runtime;
        }

        internal static void ApplyBeamAmmo(BattleshipWeaponRuntime weapon, BattleshipProjectile.Affect affect)
        {
            if (!weapon.Definition.IsBeam || !Enum.IsDefined(typeof(BattleshipProjectile.Affect), affect) || !ProjectileEffects.IsEnergy(affect))
                throw new ArgumentOutOfRangeException(nameof(affect));
            var data = weapon.Definition;
            weapon.Affect = affect; weapon.Speed = data.SpeedFor(affect);
            weapon.ExplosionRadius = data.ExplosionRadius;
            weapon.Effects.photonDps = data.Power;
            weapon.Effects.beamDuration = data.LocalId == 5 ? .5f : 1f;
            weapon.Effects.beamRange = data.Range;
            weapon.Effects.heat = data.Heat;
            // Electron has its own accumulation path; do not add EM twice.
            weapon.Effects.em = 0;
            weapon.Effects.electronEm = data.EmFor(affect);
            weapon.Effects.coreAttributeMultiplier = data.CoreMultiplier;
        }
    }
}
