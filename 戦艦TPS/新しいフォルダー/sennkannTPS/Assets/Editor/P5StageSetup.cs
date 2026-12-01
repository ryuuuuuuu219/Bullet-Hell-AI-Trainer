using System;
using System.Linq;
using Script;
using UnityEditor;
using UnityEngine;

public static class P5StageSetup
{
    [MenuItem("戦艦TPS/工程14/P5L3・L4・L5の不足アセットを作成")]
    public static void CreateMissingAssets()
    {
        StageDataSetup.CreateMissingAssets();
        Create("P5L3",new[]{4,0,8,8,0,0,0},12,
            new Vector2[]{new Vector2(0,0),
                new Vector2(2750,1150),
                new Vector2(1150,2750),
                new Vector2(-1150,2750),
                new Vector2(-2750,1150),
                new Vector2(-2750,-1150),
                new Vector2(-1150,-2750),
                new Vector2(1150,-2750),
                new Vector2(2750,-1150),
                new Vector2(7500,0),
                new Vector2(6950,2850),
                new Vector2(5300,5300),
                new Vector2(2850,6950),
                new Vector2(0,7500),
                new Vector2(-2850,6950),
                new Vector2(-5300,5300),
                new Vector2(-6950,2850),
                new Vector2(-7500,0),
                new Vector2(-6950,-2850),
                new Vector2(-5300,-5300),
                new Vector2(-2850,-6950),
                new Vector2(0,-7500),
                new Vector2(2850,-6950),
                new Vector2(5300,-5300),
                new Vector2(6950,-2850),
                new Vector2(11550,3100),
                new Vector2(8450,8450),
                new Vector2(3100,11550),
                new Vector2(-3100,11550),
                new Vector2(-8450,8450),
                new Vector2(-11550,3100),
                new Vector2(-11550,-3100),
                new Vector2(-8450,-8450),
                new Vector2(-3100,-11550),
                new Vector2(3100,-11550),
                new Vector2(8450,-8450),
                new Vector2(11550,-3100)},
            new[]{ShipType.MissileDestroyer,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB},new float[]{ 0, 0, 1, 0.8f, 0, 0, 0 });
        Create("P5L4",new[]{2,0,5,4,0,0,0},10,
            new Vector2[]{new Vector2(0,0),
                new Vector2(-2350,1800),
                new Vector2(-2950,-400),
                new Vector2(-1800,-2350),
                new Vector2(400,-2950),
                new Vector2(2350,-1800),
                new Vector2(2950,400),
                new Vector2(1800,2350),
                new Vector2(-400,2950),
                new Vector2(-3750,6500),
                new Vector2(-5950,4600),
                new Vector2(-7250,1950),
                new Vector2(-7450,-1000),
                new Vector2(-6500,-3750),
                new Vector2(-4600,-5950),
                new Vector2(-1950,-7250),
                new Vector2(1000,-7450),
                new Vector2(3750,-6500),
                new Vector2(5950,-4600),
                new Vector2(7250,-1950),
                new Vector2(7450,1000),
                new Vector2(6500,3750),
                new Vector2(4600,5950),
                new Vector2(1950,7250),
                new Vector2(-1000,7450),
                new Vector2(-8450,8450),
                new Vector2(-11550,3100),
                new Vector2(-11550,-3100),
                new Vector2(-8450,-8450),
                new Vector2(-3100,-11550),
                new Vector2(3100,-11550),
                new Vector2(8450,-8450),
                new Vector2(11550,-3100),
                new Vector2(11550,3100),
                new Vector2(8450,8450),
                new Vector2(3100,11550),
                new Vector2(-3100,11550)},
            new[]{ShipType.MissileDestroyer,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB},new float[]{ 0, 0, 1, 0.8f, 0, 0, 0 });
        Create("P5L5",new[]{6,0,4,3,0,0,0},14,
            new Vector2[]{new Vector2(0,0),
                new Vector2(-400,-2950),
                new Vector2(1800,-2350),
                new Vector2(2950,-400),
                new Vector2(2350,1800),
                new Vector2(400,2950),
                new Vector2(-1800,2350),
                new Vector2(-2950,400),
                new Vector2(-2350,-1800),
                new Vector2(-3750,-6500),
                new Vector2(-1000,-7450),
                new Vector2(1950,-7250),
                new Vector2(4600,-5950),
                new Vector2(6500,-3750),
                new Vector2(7450,-1000),
                new Vector2(7250,1950),
                new Vector2(5950,4600),
                new Vector2(3750,6500),
                new Vector2(1000,7450),
                new Vector2(-1950,7250),
                new Vector2(-4600,5950),
                new Vector2(-6500,3750),
                new Vector2(-7450,1000),
                new Vector2(-7250,-1950),
                new Vector2(-5950,-4600),
                new Vector2(-3100,-11550),
                new Vector2(3100,-11550),
                new Vector2(8450,-8450),
                new Vector2(11550,-3100),
                new Vector2(11550,3100),
                new Vector2(8450,8450),
                new Vector2(3100,11550),
                new Vector2(-3100,11550),
                new Vector2(-8450,8450),
                new Vector2(-11550,3100),
                new Vector2(-11550,-3100),
                new Vector2(-8450,-8450)},
            new[]{ShipType.MissileDestroyer,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatA,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.MissileBoatB,ShipType.MissileBoatC,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB,ShipType.HeavyGunboatB},new float[]{ 0, 0, 1, 0.8f, 0, 0, 0 });
        AssetDatabase.SaveAssets(); Debug.Log("P5_ASSETS_READY");
    }
    static void Create(string id,int[] weapons,int armor,Vector2[] positions,ShipType[] types,float[] weights)
    {
        string folder=StageDataSetup.Folder;
        string presetPath=folder+"/"+id+"MissileDestroyer.asset";
        var flagship=AssetDatabase.LoadAssetAtPath<ShipPresetData>(presetPath);
        if(flagship==null)
        {
            flagship=ScriptableObject.CreateInstance<ShipPresetData>(); flagship.shipType=ShipType.MissileDestroyer;
            flagship.displayName=id+" ミサイル駆逐艦";
            flagship.build=new ShipBuildData {seed=5,coreHPSettingID=2,turretHPOverride=1000,
                referenceSections=weapons.Sum()+armor,weaponCounts=weapons,
                armor=new[]{new ShipArmorSettings {count=armor,hpSettingID=3,defenseThicknessSettingID=3},
                    new ShipArmorSettings {hpSettingID=2,defenseThicknessSettingID=2},new ShipArmorSettings {hpSettingID=2,defenseThicknessSettingID=2}}};
            flagship.Resolve(); AssetDatabase.CreateAsset(flagship,presetPath);
        }
        string formationPath=folder+"/"+id+"Formation.asset";
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(formationPath);
        if(formation==null)
        {
            formation=ScriptableObject.CreateInstance<EnemyFormationData>(); formation.formationId=id+"_Formation";
            formation.origin=new Vector2(15000,15000); formation.shipTypes=types;
            formation.ships=positions.Select((p,i)=>new EnemyShipData {
                instanceId=id+"_Ship_"+(i+1).ToString("000"),position=p,rotationDeg=180,isFlagship=i==0,steeringSpecified=true,
                major=i==0 ? AIType.BS : i<25 ? AIType.C2 : AIType.TOr,fallback=i<25 ? AIType.BS : AIType.AC,
                attackTargetId="player",fallbackTargetId=i<25 ? "player" : null,orbitRadius=i>=25 ? 3000 : 0
            }).ToArray();
            formation.presets=types.Distinct().Select(t=>t==ShipType.MissileDestroyer ? flagship : AssetDatabase.LoadAssetAtPath<ShipPresetData>(folder+"/"+t+".asset")).ToArray();
            AssetDatabase.CreateAsset(formation,formationPath);
        }
        string path=folder+"/"+id+".asset"; var stage=AssetDatabase.LoadAssetAtPath<StageData>(path);
        if(stage==null)
        {
            stage=ScriptableObject.CreateInstance<StageData>(); stage.stageId=id; stage.factionName="廃棄戦艦回収体"; stage.formation=formation;
            stage.playerPosition=new Vector2(-30000,-30000); stage.playerHeading=0; stage.difficulty=3;
            stage.retreatHpRatio=.25f; stage.retreatFlagshipCount=1; stage.retreatDirection=new Vector2(1,1); stage.retreatDirectionSpecified=true;
            stage.dropweight=weights; stage.victoryTargetIds=new[]{id+"_Ship_001"};
            MainBattle.ValidateStage(stage); AssetDatabase.CreateAsset(stage,path);
        }
        else stage.Validate();
    }
}
