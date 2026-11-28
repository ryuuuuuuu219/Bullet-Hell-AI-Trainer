using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Script
{
    public enum BattleshipClass
    {
        [InspectorName("フリゲート艦")]
        Frigate,
        [InspectorName("駆逐艦")]
        Destroyer,
        [InspectorName("巡洋艦")]
        Cruiser,
        [InspectorName("戦艦")]
        Battleship
    }

    /// <summary>区画、資源、移動、対象選択、砲撃をまとめる艦船の実行時本体。</summary>
    [DefaultExecutionOrder(20)]
    public sealed class BattleshipInstance : MonoBehaviour
    {
        // Shared center-to-center range for threat detection and attack acquisition.
        public const float EncounterDistance = 1500f;
        private static readonly List<BattleshipInstance> active = new List<BattleshipInstance>();
        internal static IReadOnlyList<BattleshipInstance> ActiveShips => active;
        public Vector2 CorePosition => sections.Count > 0 && sections[0] != null ? (Vector2)sections[0].transform.position : (Vector2)transform.position;
        [Header("電磁バリア")]
        public bool barrierEnabled;
        [Min(1)] public int barrierReferenceSections = 24;
        public bool barrierReduceOnExit;
        [Range(0f, 1f)] public float barrierReduction = .1f;
        public float BarrierRadius => Mathf.Min(LivingSectionCount * 40f, Mathf.Sqrt(Mathf.Max(1, barrierReferenceSections)) * 150f);
        [SerializeField] private double heatAccumulation;
        [SerializeField] private double emAccumulation;
        public double HeatAccumulation => heatAccumulation;
        public double EmAccumulation => emAccumulation;
        private bool empActive;
        public bool EmpActive => empActive;
        public bool CanFireRailgun => emAccumulation <= 0d;
        public float RadarCorrection => constructionData == null ? 1 : Mathf.Clamp(constructionData.radarCorrection, 1, 100);
        internal void AccumulateImpact(double heat, double em)
        {
            heatAccumulation += Math.Max(0, heat) * (1 - (constructionData?.heatGainReduction ?? 0));
            emAccumulation += Math.Max(0, em) * (1 - (constructionData?.emGainReduction ?? 0));
            if (constructionData != null) heatAccumulation = Math.Min(150 + constructionData.heatCapOffset, heatAccumulation);
            emAccumulation = Math.Min(150 + (constructionData?.emCapOffset ?? 0), emAccumulation);
            if (emAccumulation > 100) empActive = true;
        }

        [SerializeField] private BattleshipClass shipClass;
        [SerializeField] private int requestedSections;
        [SerializeField] private int actualSections;
        [SerializeField] private int generationSeed;
        [SerializeField] private double coreHealth;
        [SerializeField] private double coreHealthLimit;

        private readonly List<BattleshipSection> sections = new List<BattleshipSection>();
        private object attackTarget;
        private Vector2 observedVelocity;
        private Vector2 previousPosition;
        private bool dying;
        private bool stationaryTestTarget;
        private float nextTargetScan;
        private ShipMovement constructionMovement;
        private ShipBuildData constructionData;
        public ShipBuildData ConstructionSnapshot => constructionData?.Snapshot();
        public bool HasConstructionData => constructionData != null;

        internal void ApplyConstruction(ShipBuildData data, bool playerControlled)
        {
            constructionData = data.Snapshot();
            coreHealthLimit = coreHealth = ShipBuildData.CoreHP[data.coreHPSettingID];
            constructionMovement = GetComponent<ShipMovement>();
            if (constructionMovement == null) constructionMovement = gameObject.AddComponent<ShipMovement>();
            constructionMovement.Initialize(data.CalculatePerformance(), playerControlled);
        }

        public static IReadOnlyList<BattleshipInstance> Active => active;
        public BattleshipClass ShipClass => shipClass;
        public int RequestedSections => requestedSections;
        public int ActualSections => actualSections;
        public int GenerationSeed => generationSeed;
        public int LivingSectionCount => sections.Count(x => x != null && x.IsAttached);
        public int LivingTurretCount => sections.Count(x => x != null && x.IsAttached &&
            x.CurrentHealth > 0 && x.Role == BattleshipSectionRole.Turret);
        /// <summary>建造データの砲塔区画数。建造データがない艦は0。</summary>
        public int ConstructionTurretCount => constructionData?.weaponCounts?.Sum() ?? 0;
        /// <summary>UI用の残存数/建造数（例: 03/12）。各数値は最低2桁、100以上は省略しない。</summary>
        public string TurretCountText => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:D2}/{1:D2}", LivingTurretCount, ConstructionTurretCount);
        // Disarmed ships remain afloat; do not conflate defeat with physical destruction.
        public bool IsNeutralized => LivingTurretCount == 0;
        public double CoreHealth => coreHealth;
        public double CoreHealthLimit => coreHealthLimit;
        public bool IsAlive => isActiveAndEnabled && !dying && coreHealth > 0 && LivingSectionCount > 0;
        public Vector2 ObservedVelocity => observedVelocity;
        public Vector2 TranslationVelocity => constructionMovement != null ? constructionMovement.Velocity : observedVelocity;
        internal object AttackTarget => ValidTarget(attackTarget) && WithinEncounterRange(attackTarget) ? attackTarget : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => active.Clear();

        private void OnEnable()
        {
            previousPosition = transform.position;
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        internal void Initialize(BattleshipClass value,
            int requested, int actual, int seed, IReadOnlyList<BattleshipSection> createdSections,
            bool stationary = false)
        {
            stationaryTestTarget = stationary;
            shipClass = value;
            requestedSections = requested;
            actualSections = actual;
            generationSeed = seed;
            sections.Clear();
            sections.AddRange(createdSections);
            coreHealthLimit = coreHealth = sections.Sum(x => x.MaximumHealth);
            previousPosition = transform.position;
        }

        private void Update()
        {
            heatAccumulation = Math.Max(0, heatAccumulation - 5d * Time.deltaTime);
            emAccumulation = Math.Max(0, emAccumulation - 5d * Time.deltaTime);
            if (emAccumulation > 100) empActive = true;
            if (emAccumulation <= 0) empActive = false;
            if (stationaryTestTarget || !IsAlive || Time.deltaTime <= 0) return;
            float dt = Time.deltaTime;
            if (!IsAlive) return;

            if (Time.time >= nextTargetScan)
            {
                nextTargetScan = Time.time + 0.2f;
                SelectAttackTarget();
            }
            if (constructionMovement == null) Move(dt);
            TickTurrets(dt);
        }

        private void LateUpdate()
        {
            if (Time.deltaTime > 0)
                observedVelocity = ((Vector2)transform.position - previousPosition) / Time.deltaTime;
            previousPosition = transform.position;
        }

        public enum TargetSelectionMode
        {
            Closest,
            Farthest,
            Covered,
        }
        public TargetSelectionMode targetSelectionMode = TargetSelectionMode.Closest;

        private void SelectAttackTarget()
        {
            attackTarget = null;
            if (!TryGetComponent(out IFF iff)) return;
            double best = targetSelectionMode == TargetSelectionMode.Farthest
                ? double.NegativeInfinity : double.PositiveInfinity;
            var candidates = iff.IsFriend ? ObjectManager.EnemyObjects : ObjectManager.AllyObjects;
            foreach (var candidate in candidates)
            {
                if (candidate == null || candidate == gameObject || !candidate.activeInHierarchy ||
                    !candidate.TryGetComponent(out IFF other) || other.IsFriend == iff.IsFriend) continue;
                object target = candidate.GetComponent<BattleshipInstance>();
                if (target == null) target = candidate.GetComponent<Player>();
                if (!ValidTarget(target) || !WithinEncounterRange(target)) continue;
                double score = targetSelectionMode == TargetSelectionMode.Covered
                    ? CurrentHealth(target) : DistanceSquared(target);
                if (targetSelectionMode == TargetSelectionMode.Farthest ? score > best : score < best)
                {
                    best = score;
                    attackTarget = target;
                }
            }
        }
        public float half = 10f;

        private void Move(float seconds)
        {
            Vector2 position = transform.position;
            Vector2 desired;
            const float edgeMargin = 200f;
            if (Mathf.Abs(position.x) >= half - edgeMargin || Mathf.Abs(position.y) >= half - edgeMargin)
                desired = -position;
            else
            {
                BattleshipInstance threat = active
                    .Where(x => x != this && x.IsAlive && x.shipClass >= shipClass &&
                        ((Vector2)(x.transform.position - transform.position)).sqrMagnitude <= EncounterDistance * EncounterDistance)
                    .OrderBy(x => ((Vector2)(x.transform.position - transform.position)).sqrMagnitude)
                    .FirstOrDefault();
                if (threat != null) desired = position - (Vector2)threat.transform.position;
                else if (AttackTarget != null)
                {
                    Vector2 toward = TargetPosition(AttackTarget) - position;
                    desired = shipClass <= BattleshipClass.Destroyer
                        ? toward
                        : new Vector2(toward.y, -toward.x);
                }
                else desired = -position;
            }

            float speed = SpeedFor(shipClass);
            if (desired.sqrMagnitude <= 1f)
            {
                if (AttackTarget == null && position.sqrMagnitude <= 1f) return;
                desired = transform.up;
            }
            float desiredAngle = Mathf.Atan2(desired.y, desired.x) * Mathf.Rad2Deg - 90f;
            float angle = Mathf.MoveTowardsAngle(transform.eulerAngles.z, desiredAngle, TurnSpeedFor(shipClass) * seconds);
            transform.rotation = Quaternion.Euler(0, 0, angle);
            Vector2 next = position + (Vector2)transform.up * (speed * seconds);
            transform.position = new Vector3(Mathf.Clamp(next.x, -half, half - 0.001f),
                Mathf.Clamp(next.y, -half, half - 0.001f), transform.position.z);
        }

        private void TickTurrets(float seconds)
        {
            if (HasConstructionData) return; // Constructed mounts are updated by ShipFiringAI after movement.
            foreach (BattleshipSection section in sections)
                if (section != null && section.IsAttached) section.TickWeapon(seconds);
        }

        internal void ReceiveSingleSectionHit(BattleshipSection section, double damage)
        {
            if (!IsAlive || section == null || !section.IsAttached || damage <= 0) return;
            double before = section.CurrentHealth;
            section.ApplyDamage(damage);

            if (section.Role == BattleshipSectionRole.Core)
                coreHealth = Math.Max(0, coreHealth - (before - section.CurrentHealth));

            ProcessDestroyedSections();
        }

        internal void ReceiveHit(BattleshipSection hitSection, double power)
            => ReceiveHitWithArmor(hitSection, power, hitSection != null ? hitSection.Armor : 0d);

        internal void ReceiveHitWithArmor(
    BattleshipSection hitSection,
    double power,
    double effectiveArmor)
        {
            if (!IsAlive || hitSection == null ||
                !hitSection.IsAttached || power <= 0)
                return;

            double damage = Math.Min(
                hitSection.CurrentHealth,
                Math.Max(0, power - effectiveArmor));

            double before = hitSection.CurrentHealth;
            hitSection.ApplyDamage(damage);

            if (hitSection.Role == BattleshipSectionRole.Core)
                coreHealth = Math.Max(
                    0,
                    coreHealth - (before - hitSection.CurrentHealth));

            ProcessDestroyedSections();
        }

        private void ProcessDestroyedSections()
        {
            foreach (BattleshipSection section in sections.OrderBy(x => x.SectionId).ToList())
                if (section.IsAttached && section.CurrentHealth <= 0) Detach(section, false);
            if (sections.Count == 0 || !sections[0].IsAttached) { Die(); return; }

            var connected = new HashSet<BattleshipSection>();
            var queue = new Queue<BattleshipSection>();
            connected.Add(sections[0]); queue.Enqueue(sections[0]);
            while (queue.Count > 0)
            {
                BattleshipSection current = queue.Dequeue();
                foreach (BattleshipSection neighbor in current.Neighbors)
                    if (neighbor != null && neighbor.IsAttached && connected.Add(neighbor)) queue.Enqueue(neighbor);
            }
            foreach (BattleshipSection section in sections.OrderBy(x => x.SectionId))
                if (section.IsAttached && !connected.Contains(section)) Detach(section, true);
            if (coreHealth <= 0 || !sections[0].IsAttached) Die();
        }

        private void Detach(BattleshipSection section, bool disconnected)
        {
            int before = LivingSectionCount;
            if (before <= 0 || !section.IsAttached) return;
            section.Detach();
        }
        
        internal Vector2 CurrentTargetPosition => AttackTarget == null
            ? (Vector2)transform.position + (Vector2)transform.up * 1000f
            : TargetPosition(AttackTarget);

        private void Die()
        {
            if (dying) return;
            dying = true;
            foreach (BattleshipSection section in sections.OrderBy(x => x.SectionId))
            {
                if (section == null || !section.IsAttached) continue;
                section.Detach();
            }
            // Keep the test target and its final HP available for inspection/reset.
            if (stationaryTestTarget) return;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }


        private string Id => "battleship-" + shipClass.ToString().ToLowerInvariant();

        private bool ValidTarget(object target) => target switch
        {
            BattleshipInstance ship => ship != null && ship.IsAlive,
            Player body => body != null && body.isActiveAndEnabled && body.Health > 0,
            _ => false
        };

        private Vector2 TargetPosition(object target) => target switch
        {
            BattleshipInstance ship => ship.transform.position,
            Player body => body.transform.position,
            _ => transform.position
        };

        private double CurrentHealth(object target) => target switch
        {
            BattleshipInstance ship => ship.coreHealth,
            Player body => body.Health,
            _ => 0
        };

        private bool WithinEncounterRange(object target) => DistanceSquared(target) <= EncounterDistance * EncounterDistance;

        private float DistanceSquared(object target) => (TargetPosition(target) - (Vector2)transform.position).sqrMagnitude;

        private static float SpeedFor(BattleshipClass value) => value switch
        {
            BattleshipClass.Frigate => 100f,
            BattleshipClass.Destroyer => 80f,
            BattleshipClass.Cruiser => 50f,
            _ => 30f
        };

        private static float TurnSpeedFor(BattleshipClass value) => value switch
        {
            BattleshipClass.Frigate => 120f,
            BattleshipClass.Destroyer => 90f,
            BattleshipClass.Cruiser => 60f,
            _ => 30f
        };
    }
}
