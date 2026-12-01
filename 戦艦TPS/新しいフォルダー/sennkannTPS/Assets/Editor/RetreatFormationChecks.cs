using System;
using System.Linq;
using Script;
using UnityEditor;
using UnityEngine;

public static class RetreatFormationChecks
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run()
    {
        var source=AssetDatabase.LoadAssetAtPath<StageData>("Assets/Data/B24/EncounterStages/IP000.asset");
        if(source==null)source=AssetDatabase.FindAssets("t:StageData",new[]{"Assets/Data/B24/EncounterStages"})
            .Select(g=>AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(g))).First(s=>s.formation.ships.Length>1);
        string before=JsonUtility.ToJson(source.formation);
        var row=new RetreatShipResult{formationId=source.formation.formationId,instanceId=source.formation.ships[0].instanceId,coreHpRatio=.375f};
        var stage=RetreatFormationRuntime.CreateEncounter(source,new[]{row});
        Material material=null;BattleshipInstance player=null;ResolvedStageFormation formation=null;
        try
        {
            Check(stage.formation.ships.Length==1 && stage.victoryTargetIds.SequenceEqual(new[]{row.instanceId}),"replacement only survivors");
            Check(!ReferenceEquals(stage.formation.ships[0],source.formation.ships[0]),"ship rows isolated");
            material=new Material(Shader.Find("Battleship/TilingTest"));
            player=ShipBuilder.Build(source.formation.presets[0].Resolve(),material,stage.playerPosition,0,true,false);
            formation=StageFormationRuntime.Spawn(stage,player,material);
            var ship=formation.Ships[row.instanceId];var fresh=ship.CaptureDamage();
            RetreatFormationRuntime.ApplyHealth(formation,new[]{row});var damaged=ship.CaptureDamage();
            Check(Math.Abs(damaged.coreHP/fresh.coreHP-.375)<1e-10,"core ratio");
            for(int i=0;i<fresh.sectionHP.Length;i++)Check(Math.Abs(damaged.sectionHP[i]/fresh.sectionHP[i]-.375)<1e-10 && damaged.attached[i],"all sections rebuilt with ratio");
            Check(JsonUtility.ToJson(source.formation)==before,"source untouched");
            bool rejected=false;try{RetreatFormationRuntime.CreateEncounter(source,new[]{row,row});}catch(ArgumentException){rejected=true;}
            Check(rejected,"duplicate identity rejected");
            foreach(float ratio in new[]{0f,-1f,1.01f,float.NaN,float.PositiveInfinity})
            {
                row.coreHpRatio=ratio;rejected=false;
                try{RetreatFormationRuntime.CreateEncounter(source,new[]{row});}catch(ArgumentException){rejected=true;}
                Check(rejected,"invalid ratio rejected");
            }
            Debug.Log("RETREAT_FORMATION_REPLACEMENT_HP_PASS");
        }
        finally
        {
            if(formation!=null)UnityEngine.Object.Destroy(formation.Root);
            if(player!=null)UnityEngine.Object.Destroy(player.gameObject);
            if(material!=null)UnityEngine.Object.Destroy(material);
            RetreatFormationRuntime.Release(stage);
        }
    }
}
