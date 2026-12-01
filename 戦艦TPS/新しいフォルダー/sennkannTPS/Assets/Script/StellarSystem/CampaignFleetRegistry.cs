using System;
using System.Collections.Generic;
using System.Linq;
using Script;
using UnityEngine;

namespace StellarSystem
{
    [DisallowMultipleComponent]
    public sealed partial class CampaignFleetRegistry : MonoBehaviour
    {
        public B24MapFleetCatalog mapFleets;
        public IPFleetCatalog ipFleets;
        public StageData[] stages=Array.Empty<StageData>();
        public IReadOnlyDictionary<string,EnemyFleet> Fleets=>fleets;
        readonly Dictionary<string,EnemyFleet> fleets=new Dictionary<string,EnemyFleet>();
        readonly Dictionary<string,double> attempts=new Dictionary<string,double>();
        StellarSystemMap map;
        SystemController clock;
        FleetManager player;
        GameObject root;
        public bool Ready=>root!=null;
        void Start(){try{Initialize();}catch(Exception ex){ProgressError=ex.Message;GetComponent<SystemController>()?.Pause();}}
        public void Initialize()
        {
            if(Ready)return;
            map=GetComponent<StellarSystemMap>();clock=GetComponent<SystemController>();player=GetComponent<FleetManager>();
            if(map==null||clock==null||player==null||mapFleets==null||ipFleets==null)throw new ArgumentException("Missing campaign fleet input");
            mapFleets.Validate();ipFleets.Validate();LoadProgress();
            var stageMap=stages.ToDictionary(s=>s.stageId,StringComparer.Ordinal);
            // Preflight every reference before creating any objects.
            foreach(var e in ipFleets.fleets)
                if(!stageMap.TryGetValue(e.proposedStageId,out var stage)||stage.formation!=e.formation)throw new ArgumentException("IP stage link: "+e.code);
            foreach(var e in mapFleets.fleets){BasePosition(map,e.baseId,clock.currentTime);BaseSpeedBound(map,e.baseId);}
            root=new GameObject("B24 campaign fleets");root.transform.SetParent(transform,false);root.SetActive(false);
            try
            {
                foreach(var e in mapFleets.fleets)
                {
                    var fleet=NewFleet(e.fleetId,e.stage);fleet.fleetName=e.fleetId;
                    if(e.movementMode=="CircularDefense")
                    {
                        fleet.movementMode=EnemyMovementMode.CircularDefense;fleet.centerMap=map;fleet.centerBaseId=e.baseId;
                        fleet.orbitRadiusAU=e.orbitRadiusAU;fleet.periodDays=e.periodDays;fleet.phaseDegrees=e.phaseDegrees;
                    }
                    else {fleet.movementMode=EnemyMovementMode.LinearAttack;fleet.GetComponent<EngageCollider>().encounterEnabled=false;}
                }
                foreach(var e in ipFleets.fleets){var fleet=NewFleet(e.code,stageMap[e.proposedStageId]);e.ConfigureOrbit(fleet);}
                ApplyPermanentDisables();UpdateProgressDisplay();root.SetActive(true);
            }
            catch{Destroy(root);root=null;fleets.Clear();throw;}
        }
        EnemyFleet NewFleet(string id,StageData stage)
        {
            var go=new GameObject(id);go.transform.SetParent(root.transform,false);
            var fleet=go.AddComponent<EnemyFleet>();fleet.encounterStage=stage;fleets.Add(id,fleet);return fleet;
        }
        public static void ParseBase(string id,out int index,out int point)
        {
            if(id=="PX"){index=7;point=0;return;}
            var split=id.Split('L');
            if(split.Length>2||!split[0].StartsWith("P")||!int.TryParse(split[0].Substring(1),out int planet)||planet<1||planet>7)
                throw new ArgumentException("Unknown B24 base: "+id);
            index=planet-1;point=0;
            if(split.Length==2 && (!int.TryParse(split[1],out point)||point<1||point>5))throw new ArgumentException("Unknown L point");
        }
        public static Position2D BasePosition(StellarSystemMap map,string id,double day)
        {ParseBase(id,out int i,out int p);return p==0 ? map.PlanetPosition(i,day) : map.LagrangePosition(i,p,day);}
        public static double BaseSpeedBound(StellarSystemMap map,string id)
        {
            ParseBase(id,out int i,out int p);var o=map.planets[i].orbitData;
            double factor=p==0 ? 1 : map.LagrangePosition(i,p,0).Length/map.PlanetPosition(i,0).Length;
            return factor*2*Math.PI*o.semiMajorAxis/o.periodDays*Math.Sqrt((1+o.eccentricity)/(1-o.eccentricity));
        }
        // Pure fixed-course intercept. No target reacquisition or course change is introduced here.
        public static bool TryIntercept(Position2D origin,double start,Position2D target,Position2D velocity,double speed,double end,out double day,out Position2D point)
        {
            day=0;point=origin;
            double[] values={origin.X,origin.Y,target.X,target.Y,velocity.X,velocity.Y,start,end,speed};
            if(values.Any(x=>double.IsNaN(x)||double.IsInfinity(x))||speed<=0||end<start)return false;
            var r=target-origin;
            double a=velocity.X*velocity.X+velocity.Y*velocity.Y-speed*speed;
            double b=2*(r.X*velocity.X+r.Y*velocity.Y),c=r.X*r.X+r.Y*r.Y;
            double t=double.PositiveInfinity;
            if(c==0)t=0;
            else if(Math.Abs(a)<1e-14){if(Math.Abs(b)>1e-14 && -c/b>=0)t=-c/b;}
            else
            {
                double disc=b*b-4*a*c;
                if(disc>=0)
                {
                    double q=-.5*(b+(b>=0?1:-1)*Math.Sqrt(disc));
                    double t1=q/a,t2=q==0 ? double.PositiveInfinity : c/q;
                    if(t1>=0)t=t1;if(t2>=0)t=Math.Min(t,t2);
                }
            }
            if(double.IsNaN(t)||double.IsInfinity(t)||speed<=0||start+t>end)return false;
            day=start+t;point=target+velocity*t;return true;
        }

        public void ResetSortie()
        {
            if (!Ready) return;

            // 状態変更前に必要な参照を検証
            var targets = fleets.Values.Select(fleet =>
            {
                if (fleet == null)
                    throw new InvalidOperationException(
                        "マップ部隊が存在しません。");

                var collider = fleet.GetComponent<EngageCollider>();

                if (collider == null)
                    throw new InvalidOperationException(
                        fleet.fleetName + ": EngageColliderがありません。");

                return new
                {
                    Fleet = fleet,
                    Collider = collider
                };
            }).ToArray();

            foreach (var group in retreats)
            {
                if (group.fleet != null &&
                    group.fleet.GetComponent<EngageCollider>() == null)
                {
                    throw new InvalidOperationException(
                        "撤退部隊のEngageColliderがありません。");
                }
            }

            // 検証成功後に状態を変更
            ClearRetreats();
            attempts.Clear();

            foreach (var target in targets)
            {
                target.Fleet.availableFromDay = 0;

                target.Collider.encounterEnabled =
                    target.Fleet.movementMode !=
                        EnemyMovementMode.LinearAttack;
            }

            ApplyPermanentDisables();

            // 最後に累積台帳を初期化
            ResetDebriefSortie();
        }


        public void PlanAttacks()
        {
            if(!Ready)Initialize();if(!player.IsTraveling)return;
            double from=clock.currentTime,end=player.ArrivalDay;
            foreach(var e in mapFleets.fleets.Where(f=>f.movementMode=="LinearAttack"))
            {
                if(IsBaseCleared(e.defeatDisablesAtBase)){fleets[e.fleetId].GetComponent<EngageCollider>().encounterEnabled=false;continue;}
                if(attempts.TryGetValue(e.fleetId,out double old) && old<=from)continue;
                attempts.Remove(e.fleetId);
                var fleet=fleets[e.fleetId];fleet.GetComponent<EngageCollider>().encounterEnabled=false;
                if(!FindEntry(e,from,end,out double launch))continue;
                attempts[e.fleetId]=launch;
                var origin=BasePosition(map,e.baseId,launch);
                double duration=player.ArrivalDay-player.DepartureDay;
                var velocity=(player.CourseEnd-player.CourseStart)*(1/duration);
                if(!TryIntercept(origin,launch,player.PositionAt(launch),velocity,e.speedAUPerDay,end,out double meet,out var target))continue;
                fleet.centerMap=null;fleet.centerBaseId=null;fleet.centerX=origin.X;fleet.centerY=origin.Y;
                fleet.startDay=launch;fleet.availableFromDay=launch;
                var delta=target-origin;double distance=delta.Length;
                fleet.velocityX=distance==0?0:delta.X/distance*e.speedAUPerDay;fleet.velocityY=distance==0?0:delta.Y/distance*e.speedAUPerDay;
                fleet.GetComponent<EngageCollider>().encounterEnabled=true;
            }
        }
        bool FindEntry(B24MapFleetEntry entry,double from,double end,out double launch)
        {
            launch=0;double speed=player.CourseSpeedAUPerDay+BaseSpeedBound(map,entry.baseId);
            Func<double,double> gap=t=>(player.PositionAt(t)-BasePosition(map,entry.baseId,t)).Length-entry.activationDistanceAU;
            double day=from,value=gap(day);bool outside=value>0;
            for(int i=0;i<100000 && day<end;i++)
            {
                double step=Math.Min(.5,Math.Max(1e-7,.8*Math.Abs(value)/Math.Max(speed,1e-12)));
                double next=Math.Min(end,day+step),nv=gap(next);
                if(outside && value>0 && nv<=0)
                {
                    double lo=day,hi=next;for(int k=0;k<50;k++){double mid=(lo+hi)/2;if(gap(mid)>0)lo=mid;else hi=mid;}
                    launch=hi;return true;
                }
                if(nv>0)outside=true;day=next;value=nv;
            }
            if(day<end)throw new InvalidOperationException("Attack entry search exhausted: "+entry.fleetId);
            return false;
        }
    }
}
