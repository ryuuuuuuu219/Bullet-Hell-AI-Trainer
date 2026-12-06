using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Script;
using UnityEngine;
using UnityEditor;

// Authoring only: consumes fixed values, never draws random values.
public static class EncounterStageImporter
{
    public const string JsonPath="Assets/Data/B24/encounter_stage_fixed_values.json";
    public const string Folder="Assets/Data/B24/EncounterStages";
    [Serializable] public sealed class Source { public string schema; public Entry[] stages; }
    [Serializable] public sealed class Planet { public float x,y,r,gravitySpeed; }
    [Serializable] public sealed class Entry
    {
        public string stageId,factionName,formationId,group;
        public int difficulty,retreatFlagshipCount;
        public float[] playerPosition,dropweight,retreatDirection;
        public float playerHeading,halfExtent,retreatHpRatio;
        public bool retreatDirectionSpecified;
        public Planet[] planets;
        public string[] victoryTargetIds,protectionTargetIds,unresolved;
    }
    // Keep asset paths and GUIDs stable while public stage IDs use short codes.
    public static string AssetPath(string stageId)
    {
        string file = stageId.StartsWith("IP", StringComparison.Ordinal) ? stageId+"_Encounter" : "B24-"+stageId;
        return Folder+"/"+file+".asset";
    }
    public static Source ReadSource()=>JsonUtility.FromJson<Source>(File.ReadAllText(JsonPath));
    public static StageData Build(Entry e)
    {
        if(e==null || string.IsNullOrWhiteSpace(e.stageId) || e.stageId.IndexOfAny(new[]{'/', '\\'})>=0 ||
            (e.group!="IP" && e.group!="attackDefense") || e.playerPosition?.Length!=2 || e.retreatDirection?.Length!=2 ||
            e.planets==null || e.planets.Length<1 || e.planets.Length>50)
            throw new ArgumentException("Invalid fixed encounter entry");
        string folder=e.group=="IP" ? IPFormationImporter.Folder : B24FormationImporter.Folder;
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(folder+"/"+e.formationId+".asset");
        if(formation==null)throw new ArgumentException("Missing formation: "+e.formationId);
        var s=ScriptableObject.CreateInstance<StageData>();
        try
        {
            s.stageId=e.stageId;s.factionName=e.factionName ?? "";s.formation=formation;s.difficulty=e.difficulty;
            s.playerPosition=new Vector2(e.playerPosition[0],e.playerPosition[1]);s.playerHeading=e.playerHeading;s.halfExtent=e.halfExtent;
            s.planets=e.planets.Select(p=>new PlanetStageSettings {center=new Vector2(p.x,p.y),radius=p.r,gravitySpeed=p.gravitySpeed}).ToArray();
            s.dropweight=e.dropweight;s.victoryTargetIds=e.victoryTargetIds;s.protectionTargetIds=e.protectionTargetIds;s.unresolved=e.unresolved;
            s.retreatHpRatio=e.retreatHpRatio;s.retreatFlagshipCount=e.retreatFlagshipCount;
            s.retreatDirection=new Vector2(e.retreatDirection[0],e.retreatDirection[1]);s.retreatDirectionSpecified=e.retreatDirectionSpecified;
            s.Validate();
            if(s.halfExtent!=30000 || !s.playerPosition.Equals(Vector2.zero) || s.playerHeading!=0 || s.protectionTargetIds.Length!=0 ||
                !s.victoryTargetIds.SequenceEqual(formation.ships.Select(x=>x.instanceId)) ||
                s.retreatHpRatio!=.75f || s.retreatFlagshipCount!=2*formation.ships.Length/3 || !s.retreatDirectionSpecified ||
                s.planets.Any(p=>p.center.x<=-60000 || p.center.x>=60000 || p.center.y<=-60000 || p.center.y>=60000 ||
                    p.radius<10 || p.radius>500 || !Mathf.Approximately(p.gravitySpeed,(float)((double)p.radius*p.radius/2000))))
                throw new ArgumentException(e.stageId+": fixed generation rule mismatch");
            return s;
        }
        catch{UnityEngine.Object.DestroyImmediate(s);throw;}
    }
    [MenuItem("戦艦TPS/工程14/固定JSONから道中215ステージを取り込み")]
    public static void Import()
    {
        var source=ReadSource();
        if(source?.schema!="B24-encounter-stage-fixed-v1" || source.stages?.Length!=215 ||
            source.stages.Select(s=>s.stageId).Distinct().Count()!=215 || source.stages.Select(s=>s.formationId).Distinct().Count()!=215 ||
            source.stages.Count(s=>s.group=="IP")!=174 || source.stages.Count(s=>s.group=="attackDefense")!=41)
            throw new ArgumentException("Expected 215 unique fixed stages");
        var prepared=new List<StageData>();
        try
        {
            foreach(var e in source.stages)
            {
                var s=Build(e);prepared.Add(s);
                var old=AssetDatabase.LoadAssetAtPath<StageData>(AssetPath(s.stageId));
                if(old!=null && JsonUtility.ToJson(old)!=JsonUtility.ToJson(s))
                    throw new ArgumentException(s.stageId+": existing stage differs; not overwritten");
            }
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Data/B24","EncounterStages");
            int created=0;
            foreach(var s in prepared)
            {
                string path=AssetPath(s.stageId);
                if(AssetDatabase.LoadAssetAtPath<StageData>(path)==null){AssetDatabase.CreateAsset(s,path);created++;}
            }
            AssetDatabase.SaveAssets();Debug.Log($"ENCOUNTER_STAGE_IMPORT_PASS: {created} created; 215 fixed stages");
        }
        finally{foreach(var s in prepared)if(s!=null && !AssetDatabase.Contains(s))UnityEngine.Object.DestroyImmediate(s);}
    }
}
