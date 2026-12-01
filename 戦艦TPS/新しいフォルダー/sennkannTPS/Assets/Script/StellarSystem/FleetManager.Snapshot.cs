using System;
using UnityEngine;

namespace StellarSystem
{
    [Serializable] public sealed class PlayerCourseSnapshot
    {
        public bool traveling,arrived;
        public int planetId,lagrangeId;
        public double departureDay,arrivalDay,startX,startY,endX,endY,currentX,currentY;
        public float speed;
        public void Validate(double now)
        {
            MainBattleArrivalBridge.BaseId(planetId,lagrangeId);
            double[] values={now,departureDay,arrivalDay,startX,startY,endX,endY,currentX,currentY,speed};
            foreach(double value in values)if(double.IsNaN(value)||double.IsInfinity(value))throw new ArgumentException("Nonfinite saved player course");
            if(now<0 || speed<=0 || departureDay<0 || (traveling && (departureDay>now || arrivalDay<=now || arrivalDay<=departureDay || arrived)))throw new ArgumentException("Invalid saved player course time");
        }
    }
    public sealed partial class FleetManager
    {
        public PlayerCourseSnapshot CaptureCourse()=>new PlayerCourseSnapshot{traveling=traveling,arrived=arrived,
            planetId=stationedPlanetID,lagrangeId=stationedLagrangeID,departureDay=departureDay,arrivalDay=arrivalDay,
            startX=departurePosition.X,startY=departurePosition.Y,endX=arrivalPosition.X,endY=arrivalPosition.Y,
            currentX=currentPosition.X,currentY=currentPosition.Y,speed=speedAUPerDay};
        public void RestoreCourse(PlayerCourseSnapshot state)
        {
            state.Validate(clock.currentTime);
            traveling=state.traveling;arrived=state.arrived;stationedPlanetID=state.planetId;stationedLagrangeID=state.lagrangeId;
            departureDay=state.departureDay;arrivalDay=state.arrivalDay;
            departurePosition=new Position2D(state.startX,state.startY);arrivalPosition=new Position2D(state.endX,state.endY);
            currentPosition=new Position2D(state.currentX,state.currentY);speedAUPerDay=state.speed;
            if(traveling)currentPosition=PositionAt(clock.currentTime);
            CreateRoute();if(route!=null)route.enabled=traveling;message=traveling?"保存した航路を再開":"保存した位置を復元";
        }
    }
}
