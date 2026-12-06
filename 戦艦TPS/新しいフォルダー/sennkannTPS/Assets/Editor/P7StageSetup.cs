using System;
using System.Linq;
using Script;
using UnityEditor;
using UnityEngine;

public static class P7StageSetup
{
    [MenuItem("戦艦TPS/工程14/P7の不足アセットを作成")]
    public static void CreateMissingAssets()
    {
        StageDataSetup.CreateMissingAssets();
        string folder=StageDataSetup.Folder;
        ShipPresetData Preset(string name,ShipType type,ShipBuildData build)
        {
            string path=folder+"/"+name+".asset";
            var p=AssetDatabase.LoadAssetAtPath<ShipPresetData>(path);
            if(p==null) {p=ScriptableObject.CreateInstance<ShipPresetData>();p.shipType=type;p.displayName=name;p.build=build;p.Resolve();AssetDatabase.CreateAsset(p,path);}
            return p;
        }
        ShipArmorSettings Armor(int count)=>new ShipArmorSettings {count=count,hpSettingID=2,defenseThicknessSettingID=2};
        var core=Preset("P7ControlCore",ShipType.P7ControlCore,new ShipBuildData {
            seed=7,referenceSections=39,coreHPSettingID=6,turretHPOverride=5000,
            weaponCounts=new[]{0,0,4,0,0,0,0},armor=new[]{Armor(15),Armor(10),Armor(10)}});
        var asteroid=Preset("AsteroidProjectile",ShipType.AsteroidProjectile,new ShipBuildData {
            seed=132,referenceSections=8,coreHPSettingID=1,turretHPOverride=200,
            weaponIDs=new[]{0,1,2,3,4,5,6},weaponCounts=new[]{0,0,0,0,0,0,4},armor=new[]{Armor(4),Armor(0),Armor(0)}});
        string formationPath=folder+"/P7_Formation.asset";
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(formationPath);
        if(formation==null)
        {
            formation=ScriptableObject.CreateInstance<EnemyFormationData>();formation.formationId="P7_Formation";
            formation.shipTypes=new[]{ShipType.P7ControlCore}.Concat(Enumerable.Repeat(ShipType.AsteroidProjectile,8)).ToArray();
            formation.presets=new[]{core,asteroid};
            int[] xs={-27823,-19997,-12048,-4024,4024,12048,19997,27823};
            formation.ships=new EnemyShipData[9];
            formation.ships[0]=new EnemyShipData {instanceId="P7_Ship_001",position=new Vector2(0,28000),rotationDeg=0,
                isFlagship=true,steeringSpecified=true,major=AIType.AC,fallback=AIType.AC,attackTargetId="player"};
            for(int i=0;i<8;i++)
            {
                Vector2 p=new Vector2(xs[i],(float)(2028000-Math.Sqrt(2002500d*2002500-xs[i]*(double)xs[i])));
                Vector2 direction=new Vector2(0,-25000)-p;
                formation.ships[i+1]=new EnemyShipData {instanceId="P7_Ship_"+(i+2).ToString("000"),position=p,
                    rotationDeg=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg,steeringSpecified=true,
                    major=AIType.C2,fallback=AIType.C1,attackTargetId="player",fallbackTargetId="player"};
            }
            AssetDatabase.CreateAsset(formation,formationPath);
        }
        string stagePath=folder+"/P7.asset";
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(stagePath);
        if(stage==null)
        {
            stage=ScriptableObject.CreateInstance<StageData>();stage.stageId="P7";stage.factionName="小惑星弾管制システム";stage.formation=formation;
            stage.playerPosition=new Vector2(0,-25000);stage.playerHeading=90;stage.difficulty=5;
            stage.planets=new[]{new PlanetStageSettings {center=new Vector2(0,2028000),radius=200000,gravitySpeed=.5f}};
            stage.victoryTargetIds=new[]{"P7_Ship_001"};stage.dropweight=new float[]{.5f,1,0,0,0,0,0};
            MainBattle.ValidateStage(stage);AssetDatabase.CreateAsset(stage,stagePath);
        }
        else stage.Validate();
        AssetDatabase.SaveAssets();Debug.Log("P7_ASSETS_READY");
    }
}
