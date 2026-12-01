using System;
using Script;
using UnityEditor;
using UnityEngine;

public static class PXStageSetup
{
    [MenuItem("戦艦TPS/工程14/PXの不足アセットを作成")]
    public static void CreateMissingAssets()
    {
        StageDataSetup.CreateMissingAssets();
        string folder=StageDataSetup.Folder;
        string presetPath=folder+"/PXFastGunboat.asset";
        var preset=AssetDatabase.LoadAssetAtPath<ShipPresetData>(presetPath);
        if(preset==null)
        {
            preset=ScriptableObject.CreateInstance<ShipPresetData>();preset.shipType=ShipType.PXFastGunboat;preset.displayName="PX 高速砲艦";
            preset.build=new ShipBuildData {seed=233,triangleStart=true,startAngle=270,referenceSections=36,coreHPSettingID=2,
                weaponCounts=new[]{0,4,0,6,0,0,0},armor=new[]{
                    new ShipArmorSettings {count=16,hpSettingID=2,defenseThicknessSettingID=2},
                    new ShipArmorSettings {count=5,hpSettingID=2,defenseThicknessSettingID=2},new ShipArmorSettings {count=5,hpSettingID=2,defenseThicknessSettingID=2}},
                baseSpeed=600,baseTurnSpeed=50};
            preset.Resolve();AssetDatabase.CreateAsset(preset,presetPath);
        }
        string formationPath=folder+"/PX_Formation.asset";
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(formationPath);
        if(formation==null)
        {
            formation=ScriptableObject.CreateInstance<EnemyFormationData>();formation.formationId="PX_Formation";
            formation.shipTypes=new[]{ShipType.PXFastGunboat};formation.presets=new[]{preset};
            formation.ships=new[]{new EnemyShipData {instanceId="PX_Ship_001",position=Vector2.zero,rotationDeg=270,isFlagship=true,
                steeringSpecified=true,major=AIType.TOr,fallback=AIType.C1,attackTargetId="player",fallbackTargetId="player",orbitRadius=3000}};
            AssetDatabase.CreateAsset(formation,formationPath);
        }
        string path=folder+"/PX.asset";var stage=AssetDatabase.LoadAssetAtPath<StageData>(path);
        if(stage==null)
        {
            stage=ScriptableObject.CreateInstance<StageData>();stage.stageId="PX";stage.factionName="インテグラルプローブ第一障害班";stage.formation=formation;
            stage.playerPosition=new Vector2(0,-25000);stage.playerHeading=90;stage.difficulty=6;
            stage.victoryTargetIds=new[]{"PX_Ship_001"};stage.dropweight=new float[]{1,1,0,0,0,0,0};
            MainBattle.ValidateStage(stage);AssetDatabase.CreateAsset(stage,path);
        }
        else stage.Validate();
        AssetDatabase.SaveAssets();Debug.Log("PX_ASSETS_READY");
    }
}
