using System;
using System.Linq;
using System.Collections.Generic;
using Script;
using UnityEditor;
using UnityEngine;

public static class StageIdentityChecks
{
    public static void Run()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use isolated QA project");
        try
        {
            var stages=AssetDatabase.FindAssets("t:StageData",new[]{"Assets/Data"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            if(stages.Length!=224 || stages.Select(s=>s.stageId).Distinct().Count()!=224)throw new Exception("Expected 224 unique stages");
            var names=new Dictionary<string,string>{{"P1","停泊中水素輸送船団"},{"P2","停泊中水素輸送船団"},
                {"P5L3","廃棄戦艦回収体"},{"P5L4","廃棄戦艦回収体"},{"P5L5","廃棄戦艦回収体"},
                {"P6L2","長距離打撃中隊"},{"P7","小惑星弾管制システム"},{"PX","インテグラルプローブ第一障害班"}};
            foreach(var s in stages)
            {
                s.Validate();
                if(!System.Text.RegularExpressions.Regex.IsMatch(s.stageId,@"^(P(?:\d+|X)(?:L\d+)?(?:[AD]\d+)?|IP\d{3})$"))throw new Exception("Not a short code: "+s.stageId);
                if(s.factionName!=(names.TryGetValue(s.stageId,out var expected)?expected:ExpectedFleetName(s.stageId)))throw new Exception("Unexpected name: "+s.stageId);
                string old=s.stageId.StartsWith("IP")?s.stageId+"_Encounter":"B24-"+s.stageId;
                if(s.stageId!="PX" && StageData.NormalizeLegacyId(old)!=s.stageId)throw new Exception("Legacy alias: "+old);
            }
            if(StageData.NormalizeLegacyId("B24-P4-defense")!="B24-P4-defense")throw new Exception("Formation ID must not be changed");
            EncounterStageImporter.Import();
            B24FormationImporter.Import();
            IPFormationImporter.Import();
            B24MapFleetImporter.Import();
            var map=AssetDatabase.LoadAssetAtPath<B24MapFleetCatalog>(B24MapFleetImporter.Output);
            map.Validate();
            foreach(var entry in map.fleets)
                if(entry.stage==null || entry.stage.stageId!=entry.shortCode || entry.stageId!=entry.shortCode)throw new Exception("Map stage link: "+entry.shortCode);
            var ip=AssetDatabase.LoadAssetAtPath<IPFleetCatalog>(IPFormationImporter.CatalogPath);
            foreach(var entry in ip.fleets)
                if(entry.proposedStageId!=entry.code || !stages.Any(s=>s.stageId==entry.code && s.formation==entry.formation))throw new Exception("IP stage link: "+entry.code);
            Debug.Log("STAGE_IDENTITY_PASS: 224 unique short codes; 9 main names and 215 fleet names; no unspecified names; legacy aliases; fixed import and map links");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static string ExpectedFleetName(string code)
    {
        if(code=="P4")return "宇宙海賊";
        if(code.StartsWith("IP",StringComparison.Ordinal))return "第"+int.Parse(code.Substring(2))+"遊弋部隊";
        var match=System.Text.RegularExpressions.Regex.Match(code,@"^P(\d+|X)(L\d+)?([DA])(\d+)$");
        if(!match.Success)throw new Exception("Unknown fleet code: "+code);
        return "第"+match.Groups[1].Value+"惑星"+match.Groups[2].Value+"第"+int.Parse(match.Groups[4].Value)+
            (match.Groups[3].Value=="D"?"直掩部隊":"迎撃部隊");
    }
}
