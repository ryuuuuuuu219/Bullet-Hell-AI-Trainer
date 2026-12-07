using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Script;
using UnityEditor;
using UnityEngine;

public static class B24FormationImporter
{
    public const string JsonPath="Assets/Data/B24/fleet_definitions.json";
    public const string Folder="Assets/Data/B24/Formations";
    public const string CatalogPath="Assets/Data/B24/EncounterFleets.asset";
    [Serializable] public sealed class Source {public string schema;public Fleet[] fleets;}
    [Serializable] public sealed class Fleet
    {
        public string shortCode,fleetId,baseId,stageId,formationId;
        public int shipCount,retreatFlagshipCount;public float retreatHpRatio;
        public float[] retreatDirection;public bool retreatDirectionSpecified;public Ship[] ships;
    }
    [Serializable] public sealed class Ship
    {
        public string instanceId,shipType,major,fallback,attackTargetId,fallbackTargetId;
        public double[] position;public float rotationDeg;public bool isFlagship,steeringSpecified;
    }
    public static Source ReadSource()
    {
        var source=JsonUtility.FromJson<Source>(File.ReadAllText(JsonPath));
        // Preserve the ZIP source; apply the 2026-12-07 attack-fleet reductions by stable ship IDs.
        foreach(var fleet in source.fleets)
        {
            int[] keep=null;
            switch(fleet.shortCode)
            {
                case "P1A1": keep=new[]{1,7}; break;
                case "P1A2": keep=new[]{4,7}; break;
                case "P2A1": case "P2A2": keep=new[]{1,4,7,8}; break;
                case "P5L3A1": case "P5L3A2": case "P5L4A1": case "P5L4A2":
                case "P5L5A1": case "P5L5A2": keep=new[]{1,7,13,19,20}; break;
            }
            if(keep==null) continue;
            var ids=keep.Select(i=>fleet.shortCode+"_Ship_"+i.ToString("000")).ToArray();
            fleet.ships=fleet.ships.Where(s=>ids.Contains(s.instanceId)).ToArray();
            if(fleet.ships.Length!=keep.Length) throw new ArgumentException(fleet.shortCode+": reduction source IDs missing");
            fleet.shipCount=fleet.ships.Length;
            fleet.retreatFlagshipCount=2*fleet.shipCount/3;
        }
        return source;
    }
    public static string SourceHash()
    {using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(JsonPath))).Replace("-","").ToLowerInvariant();}
    [MenuItem("戦艦TPS/工程14/B24 ZIP生データから41編成を取り込み")]
    public static void Import()
    {
        var source=ReadSource();
        if(source?.schema!="B24-fleet-definition-v1" || source.fleets?.Length!=41 || source.fleets.Sum(f=>f.ships.Length)!=418)
            throw new ArgumentException("Expected 41 fleets and 418 ships from B24 ZIP");
        var presets=AssetDatabase.FindAssets("t:ShipPresetData",new[]{StageDataSetup.Folder})
            .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ShipPresetData>).GroupBy(p=>p.shipType).ToDictionary(g=>g.Key,g=>g.ToArray());
        var entries=new List<B24EncounterFleetEntry>();
        var prepared=new List<EnemyFormationData>();
        // Validate the entire import before creating assets. Never run the ZIP generator or reroll values.
        try
        {
            foreach(var raw in source.fleets)
            {
                if(raw.shipCount!=raw.ships.Length || raw.retreatDirection?.Length!=2 ||
                    raw.shortCode.Any(c=>!char.IsLetterOrDigit(c)) || raw.formationId!=raw.shortCode+"_Formation")
                    throw new ArgumentException("Invalid source identity/count");
                var formation=ScriptableObject.CreateInstance<EnemyFormationData>();prepared.Add(formation);
                formation.formationId=raw.formationId;formation.origin=Vector2.zero;
                formation.shipTypes=raw.ships.Select(s=>(ShipType)Enum.Parse(typeof(ShipType),s.shipType)).ToArray();
                formation.presets=formation.shipTypes.Distinct().Select(type=>{
                    if(!presets.TryGetValue(type,out var values) || values.Length!=1)throw new ArgumentException("Missing/ambiguous preset: "+type);
                    values[0].Resolve();return values[0];}).ToArray();
                formation.ships=raw.ships.Select(s=>{
                    if(s.position?.Length!=2 || s.position.Any(v=>double.IsNaN(v)||double.IsInfinity(v)) ||
                        s.rotationDeg<0 || s.rotationDeg>=360 || s.rotationDeg%45!=0 || !s.isFlagship || !s.steeringSpecified ||
                        s.major!="C1" || s.fallback!="C1" || s.attackTargetId!="player" || s.fallbackTargetId!="player")
                        throw new ArgumentException("Invalid source ship: "+s.instanceId);
                    // Preserve prior float rounding before the 12x battle-coordinate expansion.
                    return new EnemyShipData {instanceId=s.instanceId,position=new Vector2((float)(s.position[0]/12d)*12f,(float)(s.position[1]/12d)*12f),
                        rotationDeg=s.rotationDeg,isFlagship=true,steeringSpecified=true,major=AIType.C1,fallback=AIType.C1,
                        attackTargetId=s.attackTargetId,fallbackTargetId=s.fallbackTargetId};}).ToArray();
                if(formation.ships.Any(s=>s.position.Equals(Vector2.zero) || s.position.sqrMagnitude>30000f*30000f) ||
                    formation.ships.Select(s=>s.position).Distinct().Count()!=raw.shipCount || formation.ships.Select(s=>s.instanceId).Distinct().Count()!=raw.shipCount)
                    throw new ArgumentException(raw.shortCode+": invalid/duplicate core positions or IDs");
                entries.Add(new B24EncounterFleetEntry {shortCode=raw.shortCode,fleetId=raw.fleetId,baseId=raw.baseId,proposedStageId=raw.stageId,
                    formation=formation,retreatHpRatio=raw.retreatHpRatio,retreatFlagshipCount=raw.retreatFlagshipCount,
                    retreatDirection=new Vector2(raw.retreatDirection[0],raw.retreatDirection[1]),retreatDirectionSpecified=raw.retreatDirectionSpecified});
            }
            var catalog=ScriptableObject.CreateInstance<B24EncounterFleetCatalog>();
            catalog.sourceSha256=SourceHash();catalog.fleets=entries.ToArray();catalog.Validate();
            // An existing import must agree with the source; no partial or silent replacement.
            foreach(var entry in entries)
            {
                string path=Folder+"/"+entry.formation.formationId+".asset";
                var old=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(path);
                if(old!=null && JsonUtility.ToJson(old)!=JsonUtility.ToJson(entry.formation))
                    throw new ArgumentException(path+": existing formation differs; not overwritten");
            }
            var existingCatalog=AssetDatabase.LoadAssetAtPath<B24EncounterFleetCatalog>(CatalogPath);
            if(existingCatalog!=null)
            {
                existingCatalog.Validate();
                if(existingCatalog.sourceSha256!=catalog.sourceSha256)throw new ArgumentException("Existing source hash differs");
            }
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Data/B24","Formations");
            int created=0;
            foreach(var entry in entries)
            {
                string path=Folder+"/"+entry.formation.formationId+".asset";
                var old=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(path);
                if(old==null){AssetDatabase.CreateAsset(entry.formation,path);created++;}
                else entry.formation=old;
            }
            if(existingCatalog==null)AssetDatabase.CreateAsset(catalog,CatalogPath);
            else UnityEngine.Object.DestroyImmediate(catalog);
            AssetDatabase.SaveAssets();Debug.Log($"B24_IMPORT_PASS: {created} created, 41 formations, 418 ships; stored headings/retreat preserved; source positions /12 rounded then x12; attack reductions applied");
        }
        finally {foreach(var p in prepared)if(p!=null && !AssetDatabase.Contains(p))UnityEngine.Object.DestroyImmediate(p);}
    }
}
