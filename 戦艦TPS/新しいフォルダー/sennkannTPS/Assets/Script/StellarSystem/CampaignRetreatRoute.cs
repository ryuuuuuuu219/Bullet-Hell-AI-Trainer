using System;
using System.Collections.Generic;

namespace StellarSystem
{
    // Deterministic sampled pursuit. Queries never move the campaign clock.
    public sealed class CampaignRetreatRoute
    {
        public const double Speed=.1, HeadStart=.3, StepDays=.1;
        readonly Func<double,Position2D> target;
        readonly List<double> times=new List<double>();
        readonly List<Position2D> points=new List<Position2D>();
        public double ArrivalDay {get;private set;}=double.PositiveInfinity;
        public double StartDay=>times[0];
        public Position2D OriginalPosition {get;}
        public CampaignRetreatRoute(Position2D origin,double day,Func<double,Position2D> destination)
        {
            OriginalPosition=origin;
            target=destination??throw new ArgumentNullException(nameof(destination));
            var delta=target(day)-origin;double distance=delta.Length;
            if(double.IsNaN(distance)||double.IsInfinity(distance)||double.IsNaN(day)||double.IsInfinity(day))throw new ArgumentException("Invalid retreat route");
            times.Add(day);
            if(distance<=HeadStart){points.Add(target(day));ArrivalDay=day;}
            else points.Add(origin+delta*(HeadStart/distance));
        }
        public void EnsureThrough(double day)
        {
            if(double.IsNaN(day)||double.IsInfinity(day))throw new ArgumentException("Invalid route query");
            while(times[times.Count-1]<day && double.IsPositiveInfinity(ArrivalDay))
            {
                int i=times.Count-1;double next=StartDay+times.Count*StepDays;
                if(next<=times[i])throw new InvalidOperationException("Retreat time precision exhausted");
                var destination=target(next);var delta=destination-points[i];double distance=delta.Length;
                if(double.IsNaN(distance)||double.IsInfinity(distance))throw new ArgumentException("Invalid retreat destination");
                double travel=Speed*(next-times[i]);
                // Steer toward the base at the start of this integration step.
                // The final step may meet its moving endpoint only within the same speed budget.
                var heading=target(times[i])-points[i];
                var position=distance<=travel ? destination : points[i]+heading*(travel/heading.Length);
                times.Add(next);points.Add(position);
                if(distance<=travel)ArrivalDay=next;
                if(times.Count>2000000)throw new InvalidOperationException("Retreat trajectory exceeded supported horizon");
            }
        }
        public Position2D PositionAt(double day)
        {
            if(day<=StartDay)return points[0];
            EnsureThrough(day);
            if(day>=ArrivalDay)return target(day);
            int index=times.BinarySearch(day);
            if(index>=0)return points[index];
            int hi=~index,lo=hi-1;
            return points[lo]+(points[hi]-points[lo])*((day-times[lo])/(times[hi]-times[lo]));
        }
    }
}
