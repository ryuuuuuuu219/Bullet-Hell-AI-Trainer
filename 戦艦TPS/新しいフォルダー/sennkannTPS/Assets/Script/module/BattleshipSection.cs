using System;
using System.Collections.Generic;
using UnityEngine;

namespace Script
{
    public enum BattleshipSectionRole { Core, Armor, Turret }
    public enum ArmorMode { [InspectorName("ベーシック")] Basic, ERA, [InspectorName("対電磁処理装甲")] AntiEM }
    internal enum BattleshipWeaponKind { SmallGun, HeavyGun, AntiShipMissile, MachineGun, Beam, PulseBeam, CollisionBody }

    internal sealed class BattleshipWeaponRuntime
    {
        public MvpWeaponDefinition Definition;
        public WeaponTargetCategory TargetCategories;
        public double Penetration = 1;
        public BattleshipWeaponKind Kind;
        public int Grade;
        public CannonMode CannonMode;
        public float Power;
        public BattleshipProjectile.Affect Affect = BattleshipProjectile.Affect.AP;
        public double ExplosionRadius = 1d;
        public ProjectileEffectSettings Effects = new ProjectileEffectSettings();
        public float Interval;
        public float Speed;
        public float Decay;
        public float Spread;
        public float SpCost;
        public float GuidanceTurnSpeed;
        public float NavigationConstant;
        public float Timer;
        public System.Random Random;
    }

    [RequireComponent(typeof(PolygonCollider2D))]
    public sealed class BattleshipSection : MonoBehaviour
    {
        private readonly List<BattleshipSection> neighbors = new List<BattleshipSection>();
        private BattleshipInstance owner;
        private BattleshipWeaponRuntime weapon;
        public int FireControlSlot {get;internal set;}
        public void ClearWeaponLock(){LockedWeaponTarget=null;ManualMissileTarget=null;}
        public WeaponTarget LockedWeaponTarget { get; private set; }
        public WeaponTarget ManualMissileTarget { get; set; }
        public Vector2 FiringPosition => GetComponent<Renderer>() != null ? (Vector2)GetComponent<Renderer>().bounds.center : (Vector2)transform.position;
        // Construction stores section placement in polygon vertices, not in the child Transform.
        public Vector2 WorldCenter
        {
            get
            {
                var polygon = GetComponent<PolygonCollider2D>();
                if (polygon != null && polygon.pathCount > 0)
                {
                    var points = polygon.GetPath(0);
                    double area2 = 0, x = 0, y = 0;
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector2 a = points[i], b = points[(i + 1) % points.Length];
                        double cross = (double)a.x * b.y - (double)b.x * a.y;
                        area2 += cross; x += (a.x + b.x) * cross; y += (a.y + b.y) * cross;
                    }
                    if (Math.Abs(area2) > 1e-12)
                        return transform.TransformPoint(new Vector2((float)(x / (3 * area2)),
                            (float)(y / (3 * area2))) + polygon.offset);
                }
                return FiringPosition;
            }
        }
        private Renderer sectionRenderer;
        private Collider2D sectionCollider;
        private MaterialPropertyBlock opacityProperties;
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        [SerializeField, Min(0f), InspectorName("実装甲厚")]
        private float armorThickness = 50f;
        [SerializeField, Min(0f), InspectorName("ERA印加ベクトルの絶対値")]
        private float eraVectorMagnitude = 50f;
        // Serialized for existing builds; version 2 no longer consumes this value on section hits.
        [SerializeField, Min(0f), InspectorName("旧装甲迎撃力（第2版では未使用）")]
        private double armorInterception = 0.1d;
        public double ArmorInterception { get => Math.Max(0d, armorInterception); set => armorInterception = Math.Max(0d, value); }
        public float ArmorThickness { get => armorThickness; set => armorThickness = Mathf.Max(0f, value); }
        public float EraVectorMagnitude { get => Mathf.Max(0f, eraVectorMagnitude); set => eraVectorMagnitude = Mathf.Max(0f, value); }
        [SerializeField, InspectorName("装甲モード")] private ArmorMode armorMode = ArmorMode.Basic;
        public ArmorMode Mode { get => armorMode; set => armorMode = value; }
        internal event Action<Vector2, double, double, double> HitResolved;

        public int SectionId { get; private set; }
        public BattleshipSectionRole Role { get; private set; }
        public double CurrentHealth { get; private set; }
        public double MaximumHealth { get; private set; } = 100d;
        public double Armor => Role == BattleshipSectionRole.Armor ? Math.Max(0, armorThickness) : 0d;
        public float LastImpactAngle { get; private set; }
        public double LastEffectiveArmor { get; private set; }
        public double Interception => Role == BattleshipSectionRole.Armor ? ArmorInterception : 0.0d;
        public bool IsAttached { get; private set; } = true;
        public BattleshipInstance Owner => owner;
        internal BattleshipWeaponRuntime ConstructionWeapon => weapon;
        public CannonMode CannonMode => weapon?.CannonMode ?? CannonMode.Powder;
        private float ReloadSeconds(float seconds) => Mathf.Max(0, seconds) *
            (CannonMode == CannonMode.Railgun && owner != null && owner.EmpActive
                ? 1 - Mathf.Clamp((float)owner.EmAccumulation, 0, 100) / 100f : 1);
        public IReadOnlyList<BattleshipSection> Neighbors => neighbors;

        internal void Initialize(BattleshipInstance value, int id, BattleshipSectionRole role,
            BattleshipWeaponRuntime assignedWeapon)
        {
            owner = value;
            SectionId = id;
            Role = role;
            weapon = assignedWeapon;
            CurrentHealth = MaximumHealth = 100d;
            IsAttached = true;
            sectionRenderer = GetComponent<Renderer>();
            sectionCollider = GetComponent<Collider2D>();
            if (sectionCollider != null) sectionCollider.isTrigger = true;
            UpdateOpacity();
        }

        internal void AddNeighbor(BattleshipSection neighbor)
        {
            if (neighbor != null && neighbor != this && !neighbors.Contains(neighbor)) neighbors.Add(neighbor);
        }

        internal void SetConstructionHealth(double health)
        {
            if (double.IsNaN(health) || double.IsInfinity(health) || health <= 0)
                throw new ArgumentOutOfRangeException(nameof(health));
            CurrentHealth = MaximumHealth = health;
            UpdateOpacity();
        }

        internal void ApplyDamage(double amount)
        {
            if (!IsAttached || amount <= 0) return;
            CurrentHealth = Math.Max(0, CurrentHealth - amount);
            UpdateOpacity();
        }

        internal void Recover(double amount)
        {
            if (!IsAttached || amount <= 0) return;
            CurrentHealth = Math.Min(MaximumHealth, CurrentHealth + amount);
            UpdateOpacity();
        }

        private void UpdateOpacity()
        {
            if (opacityProperties == null) opacityProperties = new MaterialPropertyBlock();
            float opacity = MaximumHealth > 0 ? Mathf.Clamp01((float)(CurrentHealth / MaximumHealth)) : 0f;
            foreach (Renderer visual in GetComponentsInChildren<Renderer>())
            {
                visual.GetPropertyBlock(opacityProperties);
                opacityProperties.SetFloat(OpacityId, opacity);
                visual.SetPropertyBlock(opacityProperties);
            }
        }

        internal double Hit(double power, double penetration = 1.0)
            => HitAt(power, penetration, sectionRenderer != null ? (Vector2)sectionRenderer.bounds.center : (Vector2)transform.position);

        internal double HitAt(double power, double penetration, Vector2 position)
            => HitSurface(power, penetration, position, Vector2.right, Vector2.left, out _);

        internal double HitSurface(double power, double penetration, Vector2 position,
            Vector2 incomingDirection, Vector2 surfaceNormal, out Vector2 outgoingDirection)
            => HitProjectile(power, ref penetration, position, incomingDirection, surfaceNormal, out outgoingDirection);

        internal double HitProjectile(double power, ref double penetration, Vector2 position,
            Vector2 incomingDirection, Vector2 surfaceNormal, out Vector2 outgoingDirection)
            => HitEffect(power, ref penetration, position, incomingDirection, surfaceNormal, out outgoingDirection,
                BattleshipProjectile.Affect.AP, false, null);

        internal double HitEffect(double power, ref double penetration, Vector2 position,
            Vector2 incomingDirection, Vector2 surfaceNormal, out Vector2 outgoingDirection,
            BattleshipProjectile.Affect affect, bool firstContact, ProjectileEffectSettings settings)
            => HitEffectCore(power, ref penetration, position, incomingDirection, surfaceNormal,
                out outgoingDirection, affect, firstContact, settings, false);

        internal double HitEffectCore(double power, ref double penetration, Vector2 position,
            Vector2 incomingDirection, Vector2 surfaceNormal, out Vector2 outgoingDirection,
            BattleshipProjectile.Affect affect, bool firstContact, ProjectileEffectSettings settings, bool collisionBody)
        {
            // Change this output to apply deflection/reflection after impact.
            // Zero stops movement; a non-zero vector supplies the new heading (speed is preserved).
            outgoingDirection = incomingDirection;
            if (!IsAttached || owner == null || power <= 0) return power;
            bool physical = !ProjectileEffects.IsEnergy(affect);
            if (physical && Role == BattleshipSectionRole.Armor && armorMode == ArmorMode.ERA)
                outgoingDirection += surfaceNormal.normalized * EraVectorMagnitude;
            if (affect == BattleshipProjectile.Affect.APC)
                outgoingDirection = ProjectileEffects.Refract(outgoingDirection, surfaceNormal, .8f);
            // Angle is measured from the face normal: 0 degrees is perpendicular impact.
            float cosine = outgoingDirection.sqrMagnitude > .000001f && surfaceNormal.sqrMagnitude > .000001f
                ? Mathf.Clamp01(Mathf.Abs(Vector2.Dot(outgoingDirection.normalized, surfaceNormal.normalized)))
                : 1f; // Legacy/non-geometric hits use perpendicular impact.
            LastImpactAngle = Mathf.Acos(cosine) * Mathf.Rad2Deg;
            LastEffectiveArmor = Armor <= 0 ? 0 : cosine <= .000001f ? double.PositiveInfinity : Armor / cosine;
            if (!physical && Role == BattleshipSectionRole.Armor && armorMode == ArmorMode.AntiEM)
                LastEffectiveArmor *= 1.5;
            double before = CurrentHealth;
            // Version 2 applies HP damage even when armor stops the projectile.
            double gateArmor = affect == BattleshipProjectile.Affect.HESH ? Armor : LastEffectiveArmor;
            bool bonus = affect == BattleshipProjectile.Affect.APCR && firstContact;
            double workingPenetration = penetration * (bonus ? 2d : 1d);
            // Only the collision-body path may retain infinite penetration. Tangential infinite armor stops it.
            double afterPenetration = collisionBody && double.IsPositiveInfinity(workingPenetration)
                ? (double.IsNaN(gateArmor) || double.IsInfinity(gateArmor) ? 0 : double.PositiveInfinity)
                : ProjectilePenetration.AfterArmor(power, workingPenetration, gateArmor);
            double damage = power;
            bool singleSection = affect == BattleshipProjectile.Affect.HEAT || affect == BattleshipProjectile.Affect.HESH;
            if (singleSection && (afterPenetration <= 0 ||
                (affect == BattleshipProjectile.Affect.HEAT && LastImpactAngle >= 50f)))
            {
                penetration = 0;
                outgoingDirection = Vector2.zero;
                HitResolved?.Invoke(position, CurrentHealth, 0d, MaximumHealth);
                return power;
            }
            if (affect == BattleshipProjectile.Affect.HEAT)
                damage = armorMode == ArmorMode.ERA && Role == BattleshipSectionRole.Armor ? 50d : 100d;
            if (affect == BattleshipProjectile.Affect.HESH) damage = Armor;
            if (affect == BattleshipProjectile.Affect.Electron) damage = 0;
            if (singleSection) owner.ReceiveSingleSectionHit(this, damage);
            else owner.ReceiveHitWithArmor(this, damage, 0d);
            if (settings != null)
            {
                float multiplier = Role == BattleshipSectionRole.Core ? settings.coreAttributeMultiplier : 1;
                owner.AccumulateImpact(settings.heat * multiplier,
                    (affect == BattleshipProjectile.Affect.Electron ? settings.electronEm : settings.em) * multiplier);
            }
            UpdateOpacity();
            HitResolved?.Invoke(position, CurrentHealth, before - CurrentHealth, MaximumHealth);
            penetration = afterPenetration / (bonus ? 2d : 1d);
            if (penetration <= 0d || singleSection || affect == BattleshipProjectile.Affect.Electron)
            {
                penetration = 0d;
                outgoingDirection = Vector2.zero;
                return power;
            }
            return power;
        }

        internal void HitBlast(double power, Vector2 position)
        {
            if (!IsAttached || owner == null || power <= 0) return;
            double before = CurrentHealth;
            owner.ReceiveHitWithArmor(this, power, 0d);
            UpdateOpacity();
            HitResolved?.Invoke(position, CurrentHealth, before - CurrentHealth, MaximumHealth);
        }

        internal void TickAutomaticWeapon(float seconds, ShipFiringAI firing, WeaponTargetCategory? categoryOverride=null, bool preferNearest=false)
        {
            if (!IsAttached || CurrentHealth <= 0 || weapon?.Definition == null || owner == null || !owner.IsAlive) return;
            int id = weapon.Definition.LocalId;
            var categories = categoryOverride ?? (firing.weaponCategories != null && id < firing.weaponCategories.Length
                ? firing.weaponCategories[id] : weapon.Definition.IsCollisionBody ? weapon.TargetCategories : WeaponTargetCategory.None);
            LockedWeaponTarget = firing.FindTarget(FiringPosition, weapon.Definition.Range, categories, preferNearest ? null : LockedWeaponTarget, weapon.Definition.IsCollisionBody);
            if (weapon.Interval <= 0 || float.IsNaN(weapon.Interval) || float.IsInfinity(weapon.Interval)) return;
            weapon.Timer += ReloadSeconds(seconds);
            if (LockedWeaponTarget == null)
            { weapon.Timer = Mathf.Min(weapon.Timer, weapon.Interval); return; }
            while (weapon.Timer >= weapon.Interval)
            {
                if (!firing.TryAim(LockedWeaponTarget, weapon.Random, out Vector2 point))
                { weapon.Timer = weapon.Interval; return; }
                Vector2 direction = weapon.Kind == BattleshipWeaponKind.AntiShipMissile
                    ? (point - FiringPosition).normalized
                    : FiringSolution.Direction(FiringPosition, point, 
                        LockedWeaponTarget.Velocity, weapon.Speed, out _);
                if (float.IsNaN(direction.x) || float.IsNaN(direction.y) || direction.sqrMagnitude == 0)
                { weapon.Timer = weapon.Interval; return; }
                weapon.Timer -= weapon.Interval;
                float scatter = ((float)weapon.Random.NextDouble() - .5f) * weapon.Spread;
                direction = Quaternion.Euler(0, 0, scatter) * direction;
                BattleshipProjectile.FireTracked(this, weapon, direction, point, firing.ProjectileRoot, LockedWeaponTarget);
            }
        }

        internal void TickWeapon(float seconds)
        {
            if (weapon == null || owner == null || !owner.IsAlive) return;
            weapon.Timer += ReloadSeconds(seconds);
            while (weapon.Timer >= weapon.Interval)
            {
                weapon.Timer -= weapon.Interval;
                Vector2 direction = owner.CurrentTargetPosition - (Vector2)transform.position;
                if (direction.sqrMagnitude <= 0.000001f) direction = owner.transform.up;
                float scatter = weapon.Spread <= 0 ? 0 : ((float)weapon.Random.NextDouble() - 0.5f) * weapon.Spread;
                direction = Quaternion.Euler(0, 0, scatter) * direction.normalized;
                BattleshipProjectile.Fire(this, weapon, direction);
            }
        }

        internal void TickManualWeapon(float seconds, Vector2? aimPoint, Transform projectileRoot)
        {
            if (!IsAttached || weapon == null || owner == null || !owner.IsAlive || weapon.Interval <= 0) return;
            // Idle time loads one shot, never a backlog of volleys.
            weapon.Timer = Mathf.Min(weapon.Interval, weapon.Timer + ReloadSeconds(seconds));
            if (!aimPoint.HasValue || weapon.Timer < weapon.Interval) return;
            weapon.Timer = 0;
            Vector2 direction = aimPoint.Value - FiringPosition;
            if (direction.sqrMagnitude <= .000001f) direction = owner.transform.up;
            float scatter = weapon.Spread <= 0 ? 0 : ((float)weapon.Random.NextDouble() - .5f) * weapon.Spread;
            direction = Quaternion.Euler(0, 0, scatter) * direction.normalized;
            BattleshipProjectile.FireTracked(this, weapon, direction, aimPoint, projectileRoot, ManualMissileTarget);
        }

        internal void Detach()
        {
            if (!IsAttached) return;
            IsAttached = false;
            if (sectionRenderer != null) sectionRenderer.enabled = false;
            foreach (Renderer child in GetComponentsInChildren<Renderer>()) child.enabled = false;
            if (sectionCollider != null) sectionCollider.enabled = false;
        }
    }
}
