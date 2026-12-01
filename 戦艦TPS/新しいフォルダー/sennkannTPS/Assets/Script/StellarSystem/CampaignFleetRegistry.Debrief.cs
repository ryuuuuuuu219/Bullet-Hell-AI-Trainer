using System;
using System.Linq;
using Script;
using UnityEngine;

namespace StellarSystem
{
    [Serializable] public sealed class CampaignDebriefSnapshot
    {
        public string destinationStageId,destinationFactionName;
        public MainBattleResult battle;
        public SortieDebriefState cumulative;
        public CampaignDebriefSnapshot Snapshot()
        {
            var copy=JsonUtility.FromJson<CampaignDebriefSnapshot>(JsonUtility.ToJson(this));
            copy.battle=battle?.Snapshot();
            return copy;
        }
    }
    public sealed partial class CampaignFleetRegistry
    {
        SortieDebriefState debrief=new SortieDebriefState();
        CampaignDebriefSnapshot lastDebrief;
        bool debriefActive,trackingCourse;
        double accountedCourseDistance;
        public SortieDebriefState DebriefState=>debrief.Snapshot();
        public CampaignDebriefSnapshot LastDebrief=>lastDebrief?.Snapshot();
        public void BeginDebriefCourse()
        {
            var fleet=GetComponent<FleetManager>();
            if(!debriefActive)
            {
                debrief=new SortieDebriefState{originX=fleet.CourseStart.X,originY=fleet.CourseStart.Y};
                debriefActive=true;
            }
            trackingCourse=true;accountedCourseDistance=0;
        }
        double CourseDistance(double day)
        {
            var fleet=GetComponent<FleetManager>();
            double duration=fleet.ArrivalDay-fleet.DepartureDay;
            double fraction=duration<=0?0:Math.Max(0,Math.Min(1,(day-fleet.DepartureDay)/duration));
            return (fleet.CourseEnd-fleet.CourseStart).Length*fraction;
        }
        public void AccrueDebriefDistance(double day,bool endCourse=false)
        {
            if(trackingCourse)
            {
                double distance=CourseDistance(day);
                debrief.AddDistance(Math.Max(0,distance-accountedCourseDistance));
                accountedCourseDistance=Math.Max(accountedCourseDistance,distance);
            }
            if(endCourse)trackingCourse=false;
        }
        public void RecordDebrief(MainBattleResult result,StageData destinationOverride=null)
        {
            if(result==null)throw new ArgumentNullException(nameof(result));
            // Retain the final snapshot across reset, including repeated completion callbacks.
            if(lastDebrief?.battle.battleId==result.battleId)return;
            var fleet=GetComponent<FleetManager>();
            if(!debriefActive)
            {
                debrief=new SortieDebriefState{originX=fleet.CurrentPosition.X,originY=fleet.CurrentPosition.Y};
                debriefActive=true;
            }
            AccrueDebriefDistance(GetComponent<SystemController>().currentTime);
            string destination=MainBattleArrivalBridge.BaseId(fleet.DestinationPlanetID,fleet.DestinationLagrangeID);
            var binding=GetComponent<MainBattleArrivalBridge>()?.stages.SingleOrDefault(s=>s.baseId==destination);
            var destinationStage=destinationOverride!=null?destinationOverride:binding?.stage;
            var candidate=debrief.Snapshot();
            if(!candidate.Apply(result))return;
            var snapshot=new CampaignDebriefSnapshot{destinationStageId=destinationStage?.stageId??destination,
                destinationFactionName=destinationStage?.factionName??"",battle=result.Snapshot(),cumulative=candidate.Snapshot()};
            debrief=candidate;lastDebrief=snapshot;
        }
        void ResetDebriefSortie()
        {
            debrief=new SortieDebriefState();debriefActive=false;trackingCourse=false;accountedCourseDistance=0;
        }
        void RestoreDebrief(SortieSuspendData data)
        {
            debrief=data.debrief.Snapshot();debriefActive=data.debriefActive;lastDebrief=null;
            trackingCourse=data.course.traveling;accountedCourseDistance=trackingCourse?CourseDistance(data.day):0;
        }
    }
}
