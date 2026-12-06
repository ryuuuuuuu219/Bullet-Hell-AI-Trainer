using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Script;
using UnityEditor;
using UnityEngine;

public static class IPFormationImporter
{
    public const string JsonPath="Assets/Data/B24/ip_fleet_definitions.json";
    public const string Folder="Assets/Data/B24/IPFormations";
    public const string CatalogPath="Assets/Data/B24/IPFleets.asset";
    [Serializable] public sealed class Source {public string schema;public int fleetCount;public string[] presetOrder;public Fleet[] fleets;}
    [Serializable] public sealed class Fleet
    {
        public int id,tableID,shipCount,retreatDirectionCandidateDegrees;public int[] presetRangeInclusive;
        public string code,formationId,stageIdCandidate,movementMode;public double[] centerAU;
        public double semiMajorAxisAU,eccentricity,periapsisDegrees,phaseDegrees,periodMultiplier,periodDays;
        public Ship[] ships;
    }
    [Serializable] public sealed class Ship
    {public string instanceId,shipType;public int presetIndex;public double[] position;public float rotationDeg;}
    public static Source ReadSource()=>JsonUtility.FromJson<Source>(File.ReadAllText(JsonPath));
    public static string SourceHash()
    {using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(JsonPath))).Replace("-","").ToLowerInvariant();}
    [MenuItem("戦艦TPS/工程14/IP ZIP生データから174編成を取り込み")]
    public static void Import()
    {
        var source=ReadSource();
        if(source?.schema!="B24-IP-v1" || source.fleetCount!=174 || source.fleets?.Length!=174 ||
            source.fleets.Sum(f=>f.ships.Length)!=1766 || source.presetOrder?.Length!=15 || source.presetOrder.Distinct().Count()!=15)
            throw new ArgumentException("Invalid IP source manifest");
        var presets=AssetDatabase.FindAssets("t:ShipPresetData",new[]{StageDataSetup.Folder}).Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<ShipPresetData>).GroupBy(p=>p.shipType).ToDictionary(g=>g.Key,g=>g.ToArray());
        var prepared=new List<EnemyFormationData>();var entries=new List<IPFleetEntry>();
        var directions=new[]{Vector2.right,Vector2.up,Vector2.left,Vector2.down};
        IPFleetCatalog catalog=null;
        try
        {
            foreach(var raw in source.fleets)
            {
                if(raw.code!="IP"+raw.id.ToString("000") || raw.formationId!=raw.code+"_Formation" || raw.shipCount!=raw.ships.Length ||
                    raw.tableID!=raw.id/13 || raw.presetRangeInclusive?.Length!=2 || raw.presetRangeInclusive[0]!=(int)Math.Floor(raw.tableID*.6) ||
                    raw.presetRangeInclusive[1]!=Math.Min(14,raw.tableID) || raw.movementMode!="EllipticalPatrol" ||
                    raw.centerAU?.Length!=2 || raw.centerAU.Any(v=>v!=0) || raw.retreatDirectionCandidateDegrees<0 ||
                    raw.retreatDirectionCandidateDegrees>=360 || raw.retreatDirectionCandidateDegrees%90!=0)
                    throw new ArgumentException(raw.code+": invalid source values");
                var f=ScriptableObject.CreateInstance<EnemyFormationData>();prepared.Add(f);f.formationId=raw.formationId;
                f.shipTypes=raw.ships.Select(s=>(ShipType)Enum.Parse(typeof(ShipType),s.shipType)).ToArray();
                f.presets=f.shipTypes.Distinct().Select(type=>{
                    if(!presets.TryGetValue(type,out var values)||values.Length!=1)throw new ArgumentException("Missing/ambiguous IP preset: "+type);
                    values[0].Resolve();return values[0];}).ToArray();
                f.ships=raw.ships.Select(s=>{
                    if(s.presetIndex<raw.presetRangeInclusive[0] || s.presetIndex>raw.presetRangeInclusive[1] ||
                        source.presetOrder[s.presetIndex]!=s.shipType || s.position?.Length!=2 ||
                        s.position.Any(v=>double.IsNaN(v)||double.IsInfinity(v)) || s.rotationDeg<0 || s.rotationDeg>=360 || s.rotationDeg%45!=0)
                        throw new ArgumentException("Invalid IP ship: "+s.instanceId);
                    // Preserve the original float coordinates, then expand battle placement by 12.
                    return new EnemyShipData {instanceId=s.instanceId,position=new Vector2((float)s.position[0]*12f,(float)s.position[1]*12f),
                        rotationDeg=s.rotationDeg,isFlagship=true,steeringSpecified=true,major=AIType.C1,fallback=AIType.C1,
                        attackTargetId="player",fallbackTargetId="player"};}).ToArray();
                if(f.ships.Any(s=>s.position.Equals(Vector2.zero)||s.position.sqrMagnitude>30000f*30000f)||
                    f.ships.Select(s=>s.position).Distinct().Count()!=raw.shipCount || f.ships.Select(s=>s.instanceId).Distinct().Count()!=raw.shipCount)
                    throw new ArgumentException(raw.code+": invalid/duplicate core positions or IDs");
                entries.Add(new IPFleetEntry {id=raw.id,code=raw.code,proposedStageId=raw.stageIdCandidate,formation=f,
                    semiMajorAxisAU=raw.semiMajorAxisAU,eccentricity=raw.eccentricity,periapsisDegrees=raw.periapsisDegrees,
                    phaseDegrees=raw.phaseDegrees,periodDays=raw.periodDays,periodMultiplier=raw.periodMultiplier,
                    retreatFlagshipCount=2*raw.shipCount/3,retreatDirection=directions[raw.retreatDirectionCandidateDegrees/90]});
            }
            catalog=ScriptableObject.CreateInstance<IPFleetCatalog>();catalog.sourceSha256=SourceHash();catalog.fleets=entries.ToArray();catalog.Validate();
            foreach(var e in entries)
            {
                var old=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(Folder+"/"+e.formation.formationId+".asset");
                if(old!=null && JsonUtility.ToJson(old)!=JsonUtility.ToJson(e.formation))throw new ArgumentException(e.code+": existing formation differs; not overwritten");
            }
            var oldCatalog=AssetDatabase.LoadAssetAtPath<IPFleetCatalog>(CatalogPath);
            if(oldCatalog!=null){oldCatalog.Validate();if(oldCatalog.sourceSha256!=catalog.sourceSha256)throw new ArgumentException("IP source hash differs");}
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Data/B24","IPFormations");
            int created=0;
            foreach(var e in entries)
            {
                string path=Folder+"/"+e.formation.formationId+".asset";var old=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(path);
                if(old==null){AssetDatabase.CreateAsset(e.formation,path);created++;}else e.formation=old;
            }
            if(oldCatalog==null)AssetDatabase.CreateAsset(catalog,CatalogPath);
            AssetDatabase.SaveAssets();Debug.Log($"IP_IMPORT_PASS: {created} created, 174 formations, 1766 ships; raw positions/headings/orbits preserved");
        }
        finally
        {
            foreach(var f in prepared)if(f!=null && !AssetDatabase.Contains(f))UnityEngine.Object.DestroyImmediate(f);
            if(catalog!=null && !AssetDatabase.Contains(catalog))UnityEngine.Object.DestroyImmediate(catalog);
        }
    }
}
