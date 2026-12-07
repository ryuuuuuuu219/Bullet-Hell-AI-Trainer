using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EncounterStageChecks
{
    const string Pending="EncounterStageChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        EncounterStageImporter.Import();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+600; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("ENCOUNTER_STAGE_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("ENCOUNTER_STAGES_PLAYMODE_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Reject(Action action,string label)
    {try{action();}catch(ArgumentException){return;}throw new Exception("Expected rejection: "+label);}
    static void Run()
    {
        EncounterStageImporter.Import();
        var source=EncounterStageImporter.ReadSource();
        var ip=AssetDatabase.LoadAssetAtPath<IPFleetCatalog>(IPFormationImporter.CatalogPath);
        var ad=AssetDatabase.LoadAssetAtPath<B24EncounterFleetCatalog>(B24FormationImporter.CatalogPath);
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        int ships=0,planets=0;
        try
        {
            foreach(var raw in source.stages)
            {
                var stage=AssetDatabase.LoadAssetAtPath<StageData>(EncounterStageImporter.AssetPath(raw.stageId));
                stage.Validate();
                var expected=EncounterStageImporter.Build(raw);
                try{Check(JsonUtility.ToJson(stage)==JsonUtility.ToJson(expected),"exact fixed data match");}
                finally{UnityEngine.Object.DestroyImmediate(expected);}
                if(raw.group=="IP")
                {
                    var entry=ip.fleets.Single(x=>x.proposedStageId==stage.stageId);
                    Check(entry.formation==stage.formation && entry.retreatDirection.Equals(stage.retreatDirection) && entry.retreatFlagshipCount==stage.retreatFlagshipCount,"IP catalogue link");
                }
                else
                {
                    var entry=ad.fleets.Single(x=>x.proposedStageId==stage.stageId);
                    Check(entry.formation==stage.formation && entry.retreatDirection.Equals(stage.retreatDirection) && entry.retreatFlagshipCount==stage.retreatFlagshipCount,"attack/defense catalogue link");
                }
                planets+=stage.planets.Length;
                var player=ShipBuilder.Build(new ShipBuildData(),material,stage.playerPosition,stage.playerHeading,true,true);
                ResolvedStageFormation spawned=null;
                try
                {
                    spawned=StageFormationRuntime.Spawn(stage,player,material);
                    Check(spawned.VictoryTargets.Length==stage.formation.ships.Length && spawned.ProtectionTargets.Length==0,"outcome targets");
                    Check(spawned.Flagships.Length==stage.formation.ships.Length,"all flagship");
                    foreach(var input in stage.formation.ships)
                    {
                        var ship=spawned.Ships[input.instanceId];
                        var core=ship.GetComponentsInChildren<BattleshipSection>().Single(x=>x.Role==BattleshipSectionRole.Core);
                        Check(((Vector2)core.transform.position).Equals(stage.formation.origin+input.position),"core transform");
                        Check(!stage.planets.Any(x=>x.Contains(core.transform.position)),"core outside planets");
                        Check(Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,input.rotationDeg))<.01f,"heading");
                        Check(ship.GetComponent<ShipMovement>().halfExtent==30000,"battle bounds");
                        var ai=ship.GetComponent<ShipSteeringAI>();
                        var settings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",Hidden).GetValue(ai);
                        Check(settings.major==AIType.C1 && settings.fallback==AIType.C1 && settings.attackTarget==player.transform,"AI references");
                        ships++;
                    }
                    Check(!stage.planets.Any(x=>x.Contains(player.CorePosition)),"player outside planets");
                }
                finally
                {
                    if(spawned!=null)UnityEngine.Object.DestroyImmediate(spawned.Root);
                    UnityEngine.Object.DestroyImmediate(player.gameObject);
                }
            }
            Check(ships==2184 && planets==5165,"complete counts");
            var sample=AssetDatabase.LoadAssetAtPath<StageData>(EncounterStageImporter.AssetPath(source.stages[0].stageId));
            var invalid=UnityEngine.Object.Instantiate(sample);
            try
            {
                invalid.victoryTargetIds=Array.Empty<string>();Reject(invalid.Validate,"empty victory");
                invalid.victoryTargetIds=sample.victoryTargetIds;
                invalid.planets=new[]{new PlanetStageSettings {center=Vector2.zero,radius=100,gravitySpeed=1}};
                Reject(invalid.Validate,"player inside planet");
            }
            finally{UnityEngine.Object.DestroyImmediate(invalid);}
            Debug.Log("ENCOUNTER_215_STAGES_2184_SHIPS_5165_PLANETS_PASS");
        }
        finally{UnityEngine.Object.DestroyImmediate(material);}
    }
}
