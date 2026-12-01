using System;
using System.Linq;
using Script;
using UnityEditor;
using UnityEngine;

public static class P6StageSetup
{
    [MenuItem("戦艦TPS/工程14/P6L2の不足アセットを作成")]
    public static void CreateMissingAssets()
    {
        StageDataSetup.CreateMissingAssets();
        string folder=StageDataSetup.Folder;
        string presetPath=folder+"/LongRangeGunboat.asset";
        var preset=AssetDatabase.LoadAssetAtPath<ShipPresetData>(presetPath);
        if(preset==null)
        {
            preset=ScriptableObject.CreateInstance<ShipPresetData>(); preset.shipType=ShipType.LongRangeGunboat; preset.displayName="長距離砲艇";
            preset.build=new ShipBuildData {seed=6,referenceSections=12,coreHPSettingID=2,turretHPOverride=1000,
                weaponCounts=new[]{0,2,2,0,0,0,0},armor=new[]{
                    new ShipArmorSettings {count=8,hpSettingID=2,defenseThicknessSettingID=2},
                    new ShipArmorSettings {hpSettingID=2,defenseThicknessSettingID=2},new ShipArmorSettings {hpSettingID=2,defenseThicknessSettingID=2}}};
            preset.build.cannonModes[1]=CannonMode.Railgun;
            preset.Resolve(); AssetDatabase.CreateAsset(preset,presetPath);
        }
        string formationPath=folder+"/P6L2Formation.asset";
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(formationPath);
        if(formation==null)
        {
            formation=ScriptableObject.CreateInstance<EnemyFormationData>(); formation.formationId="P6L2_Formation"; formation.origin=new Vector2(0,20000);
            Vector2[] positions={new Vector2(-6850,1250),new Vector2(-4350,1250),new Vector2(-1850,1250),new Vector2(650,1250),new Vector2(3150,1250),new Vector2(5650,1250),new Vector2(-5600,-1250),new Vector2(-3100,-1250),new Vector2(-600,-1250),new Vector2(1900,-1250),new Vector2(4400,-1250),new Vector2(6900,-1250)};
            formation.shipTypes=Enumerable.Repeat(ShipType.LongRangeGunboat,12).ToArray();
            formation.presets=new[]{preset};
            formation.ships=positions.Select((p,i)=>new EnemyShipData {instanceId="P6L2_Ship_"+(i+1).ToString("000"),
                position=p,rotationDeg=-90,isFlagship=true,steeringSpecified=true,major=AIType.AC,fallback=AIType.AC,attackTargetId="player"}).ToArray();
            AssetDatabase.CreateAsset(formation,formationPath);
        }
        string path=folder+"/P6L2.asset"; var stage=AssetDatabase.LoadAssetAtPath<StageData>(path);
        if(stage==null)
        {
            stage=ScriptableObject.CreateInstance<StageData>();stage.stageId="P6L2";stage.factionName="長距離打撃中隊";stage.formation=formation;
            stage.playerPosition=new Vector2(0,-25000);stage.playerHeading=90;stage.difficulty=4;
            stage.retreatHpRatio=.25f;stage.retreatFlagshipCount=8;stage.retreatDirection=Vector2.up;stage.retreatDirectionSpecified=true;
            stage.dropweight=new float[]{0,1,0,.5f,0,0,0};stage.victoryTargetIds=formation.ships.Select(s=>s.instanceId).ToArray();
            MainBattle.ValidateStage(stage);AssetDatabase.CreateAsset(stage,path);
        }
        else stage.Validate();
        AssetDatabase.SaveAssets();Debug.Log("P6_ASSETS_READY");
    }
}
