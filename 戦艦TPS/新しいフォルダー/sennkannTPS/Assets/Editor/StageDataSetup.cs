using System;
using System.Globalization;
using System.Linq;
using Script;
using UnityEditor;
using UnityEngine;

public static class StageDataSetup
{
    public const string Folder="Assets/Data/Stages";
    static readonly string[] Seeds={
            "コルベットA,CorvetteA,4,0,6,0,2,0,0,0,12,0,500,100,1101,350.0000,35.0000",
            "コルベットB,CorvetteB,6,0,3,0,3,0,0,0,12,0,500,100,1102,340.0000,38.0000",
            "高速砲艇A,FastGunboatA,4,2,2,0,4,0,0,0,12,0,500,100,1103,450.0000,40.0000",
            "高速砲艇B,FastGunboatB,2,3,1,0,6,0,0,0,12,0,500,100,1104,420.0000,35.0000",
            "ミサイル艇A,MissileBoatA,2,0,2,4,4,0,0,1,12,1,1000,200,1105,330.0000,30.0000",
            "ミサイル艇B,MissileBoatB,1,0,1,6,3,0,0,1,11,1,1000,200,1106,310.0000,28.0000",
            "ミサイル艇C,MissileBoatC,3,0,3,3,5,0,0,1,14,1,1000,200,1107,340.0000,32.0000",
            "レールガン狙撃砲艇A,RailSniperBoatA,0,2,2,0,4,0,2,1,10,1,1000,200,1108,300.0000,25.0000",
            "レールガン狙撃砲艇B,RailSniperBoatB,0,3,1,0,3,0,1,1,8,1,1000,200,1109,280.0000,22.0000",
            "重砲艇A,HeavyGunboatA,2,4,2,0,8,2,0,2,18,2,2000,400,1110,280.0000,25.0000",
            "重砲艇B,HeavyGunboatB,0,6,1,0,7,1,0,2,15,2,2000,400,1111,260.0000,22.0000",
            "重砲艇C,HeavyGunboatC,3,3,3,0,10,3,0,2,22,2,2000,400,1112,290.0000,27.0000",
            "重コルベットA,HeavyCorvetteA,6,1,6,0,8,1,1,1,23,2,2000,400,1113,330.0000,32.0000",
            "重コルベットB,HeavyCorvetteB,4,0,4,3,7,1,1,1,20,2,2000,400,1114,320.0000,30.0000",
            "重コルベットC,HeavyCorvetteC,8,0,4,0,10,2,2,1,26,2,2000,400,1115,340.0000,34.0000",
    };
    [MenuItem("戦艦TPS/工程14/P4と汎用敵艦データの不足アセットを作成")]
    public static void CreateMissingAssets()
    {
        if(!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets","Data");
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Data","Stages");
        foreach(var row in Seeds)
        {
            var c=row.Split(','); var type=(ShipType)Enum.Parse(typeof(ShipType),c[1]);
            string path=Folder+"/"+type+".asset";
            if(AssetDatabase.LoadAssetAtPath<ShipPresetData>(path)!=null) continue;
            int N(int i)=>int.Parse(c[i],CultureInfo.InvariantCulture);
            float F(int i)=>float.Parse(c[i],CultureInfo.InvariantCulture);
            var preset=ScriptableObject.CreateInstance<ShipPresetData>(); preset.shipType=type; preset.displayName=c[0];
            preset.build=new ShipBuildData { referenceSections=N(10),coreHPSettingID=N(11),seed=N(14),baseSpeed=F(15),baseTurnSpeed=F(16),
                weaponCounts=new[]{N(2),N(3),N(5),N(4),0,0,0},
                armor=new[]{new ShipArmorSettings {count=N(6),hpSettingID=N(9),defenseThicknessSettingID=N(9)},
                    new ShipArmorSettings {count=N(7),hpSettingID=N(9),defenseThicknessSettingID=N(9)},
                    new ShipArmorSettings {count=N(8),hpSettingID=N(9),defenseThicknessSettingID=N(9)}} };
            if(type==ShipType.RailSniperBoatA || type==ShipType.RailSniperBoatB) preset.build.cannonModes[1]=CannonMode.Railgun;
            preset.Resolve(); AssetDatabase.CreateAsset(preset,path);
        }
        string minerPath=Folder+"/ModifiedMiningBoat.asset";
        if(AssetDatabase.LoadAssetAtPath<ShipPresetData>(minerPath)==null)
        {
            var miner=ScriptableObject.CreateInstance<ShipPresetData>(); miner.shipType=ShipType.ModifiedMiningBoat; miner.displayName="改造採掘艇";
            miner.build=new ShipBuildData { referenceSections=25,seed=0,coreHPSettingID=2,
                weaponCounts=new[]{8,0,0,12,0,0,0},armor=new[]{new ShipArmorSettings {count=5,hpSettingID=1,defenseThicknessSettingID=2},new ShipArmorSettings(),new ShipArmorSettings()} };
            miner.Resolve(); AssetDatabase.CreateAsset(miner,minerPath);
        }
        string transportPath=Folder+"/HydrogenTransport.asset";
        if(AssetDatabase.LoadAssetAtPath<ShipPresetData>(transportPath)==null)
        {
            var transport=ScriptableObject.CreateInstance<ShipPresetData>();
            transport.shipType=ShipType.HydrogenTransport; transport.displayName="水素運搬船";
            transport.build=new ShipBuildData { referenceSections=44,seed=5,coreHPSettingID=1,
                weaponCounts=new[]{12,0,0,4,0,0,0},
                armor=new[]{new ShipArmorSettings {count=12,hpSettingID=2,defenseThicknessSettingID=3},
                    new ShipArmorSettings {count=10,hpSettingID=2,defenseThicknessSettingID=4},
                    new ShipArmorSettings {count=6,hpSettingID=3,defenseThicknessSettingID=1}} };
            transport.Resolve();
            AssetDatabase.CreateAsset(transport,transportPath);
        }
        string formationPath=Folder+"/P4Formation.asset";
        var formation=AssetDatabase.LoadAssetAtPath<EnemyFormationData>(formationPath);
        if(formation==null)
        {
            formation=ScriptableObject.CreateInstance<EnemyFormationData>(); formation.formationId="B24-P4-defense"; formation.origin=new Vector2(20000,0);
            formation.shipTypes=new[]{ShipType.ModifiedMiningBoat,ShipType.CorvetteA,ShipType.CorvetteA,ShipType.CorvetteA,ShipType.CorvetteA,ShipType.CorvetteA,
                ShipType.CorvetteB,ShipType.CorvetteB,ShipType.CorvetteB,ShipType.CorvetteB,ShipType.CorvetteB,ShipType.CorvetteB};
            Vector2[] positions={Vector2.zero,new Vector2(500,-800),new Vector2(500,-200),new Vector2(500,0),new Vector2(500,200),new Vector2(500,800),
                new Vector2(-1500,-1200),new Vector2(-1800,-600),new Vector2(-2000,-200),new Vector2(-2000,200),new Vector2(-1800,600),new Vector2(-1500,1200)};
            formation.ships=positions.Select((pos,i)=>new EnemyShipData {instanceId=i==0 ? "miner-01" : i<6 ? "corvette-a-"+i.ToString("00") : "corvette-b-"+(i-5).ToString("00"),
                position=pos,rotationDeg=180,isFlagship=i==0,steeringSpecified=true,major=i==0 ? AIType.BS : AIType.C1,fallback=AIType.AC,attackTargetId="player"}).ToArray();
            formation.presets=formation.shipTypes.Distinct().Select(t=>AssetDatabase.LoadAssetAtPath<ShipPresetData>(Folder+"/"+t+".asset")).ToArray();
            AssetDatabase.CreateAsset(formation,formationPath);
        }
        string stagePath=Folder+"/P4.asset";
        if(AssetDatabase.LoadAssetAtPath<StageData>(stagePath)==null)
        {
            var stage=ScriptableObject.CreateInstance<StageData>(); stage.stageId="P4"; stage.factionName="宇宙海賊"; stage.formation=formation;
            stage.playerPosition=new Vector2(-10000,0); stage.playerHeading=0;
            stage.planets=new[]{new PlanetStageSettings {center=new Vector2(284553.867f,-284553.954f),radius=36342,gravitySpeed=.25f}};
            stage.dropweight=new[]{1,.2f,0,0,0,0,0}; stage.victoryTargetIds=new[]{"miner-01"};
            stage.Validate(); AssetDatabase.CreateAsset(stage,stagePath);
        }
        AssetDatabase.SaveAssets(); Debug.Log("PHASE14_ASSETS_READY: 17 presets including hydrogen transport, P4 formation, P4 stage; existing assets preserved");
    }
    [MenuItem("戦艦TPS/工程14/選択ステージを検証")]
    public static void ValidateSelected()
    {
        if(!(Selection.activeObject is StageData stage)) throw new ArgumentException("Select a StageData asset");
        stage.Validate(); Debug.Log("STAGE_DATA_VALID: "+stage.stageId);
    }
}
