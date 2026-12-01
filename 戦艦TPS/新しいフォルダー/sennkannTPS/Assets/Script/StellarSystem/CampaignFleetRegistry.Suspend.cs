using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using Script;
using UnityEngine;

namespace StellarSystem
{
    [Serializable] public sealed class SortieFleetState
    {
        public string id;
        public bool active,attempted;
        public double available,start,x,y,vx,vy,attempt;
    }
    [Serializable] public sealed class SortieRetreatState
    {
        public string stageId,destination,excluded;
        public double x,y,start;
        public RetreatShipResult[] survivors;
    }
    [Serializable] public sealed class SortieSuspendData
    {
        public int version;
        public SortieDebriefState debrief;
        public bool debriefActive;
        public double day,sortieDay,timeScale;
        public string buildJson;
        public PlayerCourseSnapshot course;
        public bool hasDamage;
        public ShipDamageState damage;
        public SortieFleetState[] fleets;
        public SortieRetreatState[] retreats;
    }
    public sealed partial class CampaignFleetRegistry
    {
        // Overrides are for isolated tests. Production uses the per-product persistent directory.
        public string SuspendPathOverride {get;set;}
        string SuspendPath=>SuspendPathOverride??Path.Combine(Application.persistentDataPath,"b24-sortie-v1.json");
        public bool SuspendBlocked=>File.Exists(SuspendPath);
        public string SuspendError {get;private set;}
        static void Finite(params double[] values)
        {if(values.Any(v=>double.IsNaN(v)||double.IsInfinity(v)))throw new InvalidDataException("Nonfinite sortie value");}
        void CheckMapIdle()
        {
            if(!Ready)Initialize();
            if(MainBattleTransition.IsBusy || BattleTransition.IsBusy || GetComponent<EncounterManager>().IsEncounterOpen ||
                GetComponent<EncounterBattleBridge>().HasPendingResult || !string.IsNullOrEmpty(GetComponent<MainBattleArrivalBridge>()?.PendingBaseId) ||
                !string.IsNullOrEmpty(ProgressError))throw new InvalidOperationException("戦闘・結果処理・攻略保存の完了後に操作してください。");
        }
        static string CurrentBuild()
        {
            if(!ShipBuildStore.TryLoad(out var build,out string error))throw new InvalidOperationException(error??"自艦を建造・保存してください。");
            return JsonUtility.ToJson(build);
        }
        public SortieSuspendData CaptureSortie()
        {
            CheckMapIdle();
            AccrueDebriefDistance(clock.currentTime);
            return new SortieSuspendData{version=2,debrief=debrief.Snapshot(),debriefActive=debriefActive,day=clock.currentTime,sortieDay=clock.SortieTime,timeScale=clock.timeScale,
                buildJson=CurrentBuild(),course=player.CaptureCourse(),hasDamage=GetComponent<EncounterBattleBridge>().PlayerDamage!=null,
                damage=GetComponent<EncounterBattleBridge>().PlayerDamage,
                fleets=fleets.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new SortieFleetState{id=p.Key,
                    active=p.Value.GetComponent<EngageCollider>().encounterEnabled,available=p.Value.availableFromDay,
                    start=p.Value.startDay,x=p.Value.centerX,y=p.Value.centerY,vx=p.Value.velocityX,vy=p.Value.velocityY,
                    attempted=attempts.ContainsKey(p.Key),attempt=attempts.TryGetValue(p.Key,out double day)?day:0}).ToArray(),
                retreats=retreats.Select(g=>new SortieRetreatState{stageId=g.source.stageId,destination=g.destinationBaseId,excluded=g.excludedBaseId,
                    x=g.fleet.retreatRoute.OriginalPosition.X,y=g.fleet.retreatRoute.OriginalPosition.Y,start=g.fleet.retreatRoute.StartDay,
                    survivors=g.survivors.Select(CopySurvivor).ToArray()}).ToArray()};
        }
        List<RetreatGroup> PrepareRestore(SortieSuspendData data)
        {
            CheckMapIdle();
            if(data!=null && data.version==1)throw new InvalidDataException("旧形式の中断保存には累積履歴がありません。対応版で再開してください（保存は保持します）。");
            if(data==null||data.version!=2||data.debrief==null||data.course==null||data.fleets==null||data.retreats==null)throw new InvalidDataException("Unsupported/incomplete sortie save");
            data.debrief.Validate();
            if(data.course.traveling && !data.debriefActive)throw new InvalidDataException("Traveling sortie is missing its active ledger");
            Finite(data.day,data.sortieDay,data.timeScale);
            if(data.day<0||data.sortieDay<0||data.sortieDay>data.day||data.timeScale<0)throw new InvalidDataException("Invalid sortie time");
            data.course.Validate(data.day);
            if(data.buildJson!=CurrentBuild())throw new InvalidDataException("保存後に自艦の建造データが変更されています。");
            var progress=(ProgressStore??CampaignProgressStore.Default).Load();
            if(data.fleets.Length!=fleets.Count || data.fleets.Any(f=>f==null||string.IsNullOrEmpty(f.id)||!fleets.ContainsKey(f.id)) ||
                data.fleets.Select(f=>f.id).Distinct().Count()!=fleets.Count)throw new InvalidDataException("Saved fleet IDs differ from current catalog");
            foreach(var f in data.fleets)
            {
                Finite(f.available,f.start,f.x,f.y,f.vx,f.vy,f.attempt);
                if(f.available<0||f.start<0||f.attempt<0 || (f.attempted && fleets[f.id].movementMode!=EnemyMovementMode.LinearAttack))throw new InvalidDataException("Invalid fleet schedule");
            }
            if(data.hasDamage)
            {
                if(data.damage==null)throw new InvalidDataException("Missing damage");
                var build=JsonUtility.FromJson<ShipBuildData>(data.buildJson);var owned=InventoryStore.Default.Load();
                InventoryStore.ApplyEquipment(build,owned);InventoryStore.ValidateWeapons(build,owned);InventoryStore.ValidateTactic(build,owned);
                var ship=ShipBuilder.Build(build,null,Vector2.zero,0,true,false);
                ship.gameObject.SetActive(false);
                try{ship.RestoreDamage(data.damage);}finally{Destroy(ship.gameObject);}
            }
            var result=new List<RetreatGroup>();
            try
            {
                var identities=new HashSet<string>();
                foreach(var row in data.retreats)
                {
                    if(row==null||row.survivors==null||row.survivors.Length==0)throw new InvalidDataException("Empty retreat group");
                    Finite(row.x,row.y,row.start);
                    if(row.start<0||row.start>data.day)throw new InvalidDataException("Invalid retreat time");
                    ParseBase(row.destination,out _,out _);
                    if(!string.IsNullOrEmpty(row.excluded))ParseBase(row.excluded,out _,out _);
                    if(row.destination==row.excluded||progress.clearedBases.Contains(row.destination))throw new InvalidDataException("Saved retreat destination is no longer available");
                    var stage=stages.SingleOrDefault(s=>s.stageId==StageData.NormalizeLegacyId(row.stageId))??mapFleets.fleets.Select(e=>e.stage).FirstOrDefault(s=>s.stageId==StageData.NormalizeLegacyId(row.stageId));
                    if(stage==null)throw new InvalidDataException("Missing retreat stage: "+row.stageId);
                    var check=RetreatFormationRuntime.CreateEncounter(stage,row.survivors);RetreatFormationRuntime.Release(check);
                    foreach(var survivor in row.survivors)if(!identities.Add(survivor.formationId+"/"+survivor.instanceId))throw new InvalidDataException("Duplicate retreat survivor");
                    var route=new CampaignRetreatRoute(new Position2D(row.x,row.y),row.start,t=>BasePosition(map,row.destination,t));route.EnsureThrough(data.day);
                    var go=new GameObject("Restored retreat "+row.stageId);go.SetActive(false);go.transform.SetParent(root.transform,false);
                    var enemy=go.AddComponent<EnemyFleet>();enemy.fleetName=go.name;enemy.encounterStage=stage;enemy.retreatRoute=route;enemy.availableFromDay=row.start;
                    enemy.GetComponent<EngageCollider>().encounterEnabled=route.ArrivalDay>data.day;
                    result.Add(new RetreatGroup{source=stage,survivors=row.survivors.Select(CopySurvivor).ToArray(),destinationBaseId=row.destination,excludedBaseId=row.excluded,fleet=enemy});
                }
                return result;
            }
            catch{foreach(var group in result)Destroy(group.fleet.gameObject);throw;}
        }
        void ApplyRestore(SortieSuspendData data,List<RetreatGroup> restored)
        {
            clock.StopAt(data.day);clock.SortieTime=data.sortieDay;clock.SetTimeScale(data.timeScale);
            ClearRetreats();attempts.Clear();
            foreach(var row in data.fleets)
            {
                var f=fleets[row.id];f.availableFromDay=row.available;f.startDay=row.start;
                f.centerX=row.x;f.centerY=row.y;f.velocityX=row.vx;f.velocityY=row.vy;
                f.GetComponent<EngageCollider>().encounterEnabled=row.active;
                if(row.attempted)attempts.Add(row.id,row.attempt);
            }
            retreats.AddRange(restored);foreach(var group in restored)group.fleet.gameObject.SetActive(true);
            LoadProgress();ApplyPermanentDisables();UpdateProgressDisplay();
            player.RestoreCourse(data.course);RestoreDebrief(data);GetComponent<EncounterBattleBridge>().RestoreSavedDamage(data.hasDamage?data.damage:null);
            GetComponent<EncounterManager>().RefreshAfterRestore();clock.Pause();
        }
        public bool SuspendSortie()
        {
            try
            {
                if(SuspendBlocked)throw new InvalidOperationException("既に中断保存があります。再開してください。");
                var data=CaptureSortie();var validation=PrepareRestore(data);foreach(var g in validation)Destroy(g.fleet.gameObject);
                Directory.CreateDirectory(Path.GetDirectoryName(SuspendPath));string temporary=SuspendPath+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    byte[] bytes=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data,true));
                    using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(bytes,0,bytes.Length);file.Flush(true);}
                    File.Move(temporary,SuspendPath);
                }
                finally{if(File.Exists(temporary))File.Delete(temporary);}
                clock.Pause();SuspendError=null;return true;
            }
            catch(Exception ex){SuspendError=ex.Message;return false;}
        }
        public bool ResumeSortie()
        {
            List<RetreatGroup> prepared=null;bool applied=false;
            try
            {
                var data=JsonUtility.FromJson<SortieSuspendData>(File.ReadAllText(SuspendPath,Encoding.UTF8));
                prepared=PrepareRestore(data);ApplyRestore(data,prepared);applied=true;
                // Nothing may advance until deletion succeeds. A failed delete leaves the save retryable.
                File.Delete(SuspendPath);SuspendError=null;return true;
            }
            catch(Exception ex)
            {
                if(!applied && prepared!=null)foreach(var g in prepared)if(g.fleet!=null)Destroy(g.fleet.gameObject);
                clock?.Pause();SuspendError=ex.Message;return false;
            }
        }
    }
}
