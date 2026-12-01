using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Script;
using UnityEngine;
using UnityEditor;

public static class B24MapFleetImporter
{
    const string Input="Assets/Data/B24/map_fleet_definitions.json";
    public const string Output="Assets/Data/B24/MapFleets.asset";
    [Serializable] public sealed class Source {public string schema;public B24MapFleetEntry[] fleets;}
    [MenuItem("戦艦TPS/工程14/正式マップ部隊データを取り込み")]
    public static void Import()
    {
        var source=JsonUtility.FromJson<Source>(File.ReadAllText(Input));
        if(source.schema!="B24-map-fleets-approved-v1")throw new ArgumentException("Wrong map schema");
        var catalog=ScriptableObject.CreateInstance<B24MapFleetCatalog>();
        try
        {
            catalog.fleets=source.fleets;
            using(var hash=SHA256.Create())catalog.sourceSha256=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(Input))).Replace("-","").ToLowerInvariant();
            foreach(var entry in catalog.fleets)entry.stage=AssetDatabase.LoadAssetAtPath<StageData>(EncounterStageImporter.AssetPath(entry.stageId));
            catalog.Validate();
            var old=AssetDatabase.LoadAssetAtPath<B24MapFleetCatalog>(Output);
            if(old==null)AssetDatabase.CreateAsset(catalog,Output);
            else if(JsonUtility.ToJson(old)!=JsonUtility.ToJson(catalog))throw new ArgumentException("Existing map catalogue differs; not overwritten");
            AssetDatabase.SaveAssets();
            Debug.Log("B24_MAP_FLEETS_PASS: 41 stage links; P6 defense radius .75 AU / period 37.5 days");
        }
        finally{if(!AssetDatabase.Contains(catalog))UnityEngine.Object.DestroyImmediate(catalog);}
    }
    public static void RunChecks()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA");
        Import();Import();
        var catalog=AssetDatabase.LoadAssetAtPath<B24MapFleetCatalog>(Output);catalog.Validate();
        var original=B24FormationImporter.ReadSource();
        foreach(var f in catalog.fleets)
        {
            var raw=original.fleets.Single(x=>x.fleetId==f.fleetId);
            if(raw.stageId!=f.stageId||raw.baseId!=f.baseId||raw.formationId!=f.formationId)throw new Exception("Original identity mismatch");
        }
        Debug.Log("B24_MAP_CATALOGUE_CHECKS_PASS");
        EditorApplication.Exit(0);
    }
}
