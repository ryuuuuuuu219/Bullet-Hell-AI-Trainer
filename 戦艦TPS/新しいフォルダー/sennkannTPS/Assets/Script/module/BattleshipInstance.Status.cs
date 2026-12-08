using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed partial class BattleshipInstance
    {
        private bool fireActive;
        private double fireElapsed;
        public bool FireActive => fireActive;
        public event Action<string> StatusOccurred;
        public double HeatCapacity => 150 + (constructionData?.heatCapOffset ?? 0);
        public double EmCapacity => 150 + (constructionData?.emCapOffset ?? 0);
        public double FireRecoverySeconds => fireActive ? heatAccumulation / 5 : 0;
        // Existing fire only: no further impacts or random ignition explosions.
        public double ExpectedFireDamage
        {
            get
            {
                if (!fireActive) return 0;
                double damage = 0;
                for (double t = 2 - fireElapsed; t < FireRecoverySeconds; t += 2)
                {
                    double heat = heatAccumulation - 5 * t;
                    if (heat <= .0000001) break;
                    damage += coreHealthLimit * (heat / 100) * .02;
                }
                return damage;
            }
        }
        private double fireSituation;
        private bool improvisedIgnited, magazineIgnited;
        public double FireSituation => fireSituation;
        public bool ImprovisedIgnited => improvisedIgnited;
        public bool MagazineIgnited => magazineIgnited;
        internal Func<int,int> IgnitionIndex = count => UnityEngine.Random.Range(0,count);
        private BattleshipSection[] PowderMounts() => sections.Where(s => s != null && s.IsAttached && s.CurrentHealth > 0 &&
            s.Role == BattleshipSectionRole.Turret && s.CannonMode == CannonMode.Powder && s.ConstructionWeapon != null &&
            (s.ConstructionWeapon.Kind == BattleshipWeaponKind.SmallGun || s.ConstructionWeapon.Kind == BattleshipWeaponKind.HeavyGun ||
             s.ConstructionWeapon.Kind == BattleshipWeaponKind.MachineGun)).ToArray();
        public double MagazineThreshold => Math.Max(200,1000-200*PowderMounts().Length);
        public double ImprovisedThreshold
        {
            get
            {
                int mounts=PowderMounts().Length;
                int count=sections.Count(s=>s!=null&&s.IsAttached&&s.CurrentHealth>0);
                return mounts==0?double.PositiveInfinity:1000*(1-(double)mounts/Math.Max(1,count));
            }
        }
        internal void ResetBattleStatus()
        {
            heatAccumulation=0;fireActive=false;fireElapsed=0;fireSituation=0;
            improvisedIgnited=magazineIgnited=false;
        }
        private void RollIgnitions(BattleshipSection core)
        {
            // Capture both thresholds and the random center before either explosion destroys sections.
            var mounts=PowderMounts();
            bool improvised=!improvisedIgnited && mounts.Length>0 && fireSituation>=ImprovisedThreshold;
            bool magazine=!magazineIgnited && fireSituation>=MagazineThreshold;
            Vector2 center=improvised?mounts[IgnitionIndex(mounts.Length)].WorldCenter:Vector2.zero;
            Vector2 coreCenter=core.WorldCenter;
            if(improvised)improvisedIgnited=true;
            if(magazine)magazineIgnited=true;
            if(improvised)ApplyIgnition(center,coreHealthLimit*.25);
            if(magazine)ApplyIgnition(coreCenter,coreHealthLimit*.75);
        }

        internal void ApplyIgnition(Vector2 center, double power)
        {
            StatusOccurred?.Invoke("引火発生");
            foreach (var section in sections.ToArray())
            {
                if (section == null || !section.IsAttached || section.CurrentHealth <= 0) continue;
                double distance = Vector2.Distance(center, section.WorldCenter);
                if (distance <= power * 3)
                    ReceiveSingleSectionHit(section, power / Math.Max(1, distance));
            }
        }

        // Advance at status-event boundaries so long frames do not skip fire ticks or recovery.
        internal void TickStatus(double seconds)
        {
            if (!IsAlive || seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            if (heatAccumulation >= 100 && !fireActive) { fireActive=true; fireElapsed=0; StatusOccurred?.Invoke("火災発生"); }
            if (emAccumulation > 100 && !empActive) { empActive=true; StatusOccurred?.Invoke("電磁障害発生"); }
            while (seconds > .0000001 && IsAlive)
            {
                double step = fireActive ? Math.Min(seconds, Math.Min(2-fireElapsed, heatAccumulation/5)) : seconds;
                heatAccumulation=Math.Max(0,heatAccumulation-5*step);
                emAccumulation=Math.Max(0,emAccumulation-5*step);
                if (emAccumulation <= 0) empActive=false;
                seconds-=step;
                if (!fireActive) continue;
                fireElapsed+=step;
                if (heatAccumulation <= .0000001) { heatAccumulation=0; fireActive=false; fireElapsed=0; continue; }
                if (fireElapsed + .0000001 < 2) continue;
                fireElapsed=0;
                var core=sections.FirstOrDefault(s=>s!=null && s.IsAttached && s.Role==BattleshipSectionRole.Core);
                if (core != null)
                {
                    fireSituation+=heatAccumulation/10;
                    ReceiveSingleSectionHit(core,coreHealthLimit*(heatAccumulation/100)*.02);
                    if (IsAlive) RollIgnitions(core);
                }
            }
        }
    }
}
