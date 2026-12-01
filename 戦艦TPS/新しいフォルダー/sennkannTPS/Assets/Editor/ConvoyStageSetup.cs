using System;
using System.Linq;
using Script;
using UnityEditor;
using UnityEngine;

public static class ConvoyStageSetup
{
    [MenuItem("戦艦TPS/工程14/P1・P2船団の不足アセットを作成")]
    public static void CreateMissingAssets()
    {
        StageDataSetup.CreateMissingAssets();
        string folder=StageDataSetup.Folder;
        string path=folder+"/P1P2ConvoyFormation.asset";
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(path);
        if(formation==null)
        {
            formation=ScriptableObject.CreateInstance<EnemyFormationData>();
            formation.formationId="B24-P1P2-convoy";
            formation.origin=new Vector2(20500,-20500);
            Vector2[] positions={new Vector2(1850,-1600),
            new Vector2(-2400,1950),
            new Vector2(1700,2550),
            new Vector2(-2200,-2150),
            new Vector2(-400,0),
            new Vector2(3050,500),
            new Vector2(0,-3100),
            new Vector2(-450,3050),
            new Vector2(-3050,-150),
            new Vector2(1250,800),
            new Vector2(-600,-1600),
            new Vector2(-850,1550),
            new Vector2(-1750,-750),
            new Vector2(850,-600),
            new Vector2(400,2000),
            new Vector2(-1900,650),
            new Vector2(2950,-850),
            new Vector2(1350,-2800),
            new Vector2(2550,1650),
            new Vector2(600,-1800),
            new Vector2(-1150,-2850)};
            int[] escorted={4,6,7,8,5,1,3,2};
            formation.shipTypes=Enumerable.Range(0,21).Select(i=>i<8 ? ShipType.HydrogenTransport : i<12 ? ShipType.RailSniperBoatA : i<16 ? ShipType.RailSniperBoatB : ShipType.FastGunboatB).ToArray();
            formation.ships=positions.Select((position,i)=>new EnemyShipData {
                instanceId=ShipId(i+1),position=position,rotationDeg=180,isFlagship=i<8,steeringSpecified=true,
                major=i<8 ? AIType.AC : i<16 ? AIType.DF : AIType.C1,fallback=AIType.AC,attackTargetId="player",
                escortTargetId=i>=8 && i<16 ? ShipId(escorted[i-8]) : null,orbitRadius=i>=8 && i<16 ? 1000 : 0
            }).ToArray();
            formation.presets=formation.shipTypes.Distinct().Select(t=>AssetDatabase.LoadAssetAtPath<ShipPresetData>(folder+"/"+t+".asset")).ToArray();
            AssetDatabase.CreateAsset(formation,path);
        }
        for(int n=1;n<=2;n++)
        {
            string stagePath=folder+"/P"+n+".asset";
            var stage=AssetDatabase.LoadAssetAtPath<StageData>(stagePath);
            if(stage!=null) { stage.Validate(); continue; }
            stage=ScriptableObject.CreateInstance<StageData>(); stage.stageId="P"+n; stage.factionName="停泊中水素輸送船団";
            stage.formation=formation; stage.difficulty=1;
            stage.playerPosition=new Vector2(-22500,22500); stage.playerHeading=0;
            stage.planets=new[]{new PlanetStageSettings {center=new Vector2(n==1 ? 1650300 : 1644380,0),radius=n==1 ? 1608300 : 1602380,gravitySpeed=6}};
            stage.dropweight=new float[]{0,0,0,0,1,0,0};
            stage.victoryTargetIds=Enumerable.Range(1,8).Select(ShipId).ToArray();
            MainBattle.ValidateStage(stage); AssetDatabase.CreateAsset(stage,stagePath);
        }
        AssetDatabase.SaveAssets(); Debug.Log("CONVOY_ASSETS_READY: two stages, shared formation, existing assets preserved");
    }
    public static string ShipId(int number)=>"convoy-"+number.ToString("00");
}
