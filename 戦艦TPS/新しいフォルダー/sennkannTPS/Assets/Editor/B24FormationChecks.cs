using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class B24FormationChecks
{
    const string Pending="B24FormationChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        B24FormationImporter.Import();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+300; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("B24_IMPORT_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("B24_FORMATIONS_PLAYMODE_PASS"); Finish(0); }
        catch(Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
    static void Reject(Action action,string label)
    {try{action();}catch(ArgumentException){return;}throw new Exception("Expected rejection: "+label);}
    static StageData Fixture(EnemyFormationData formation)
    {
        var s=ScriptableObject.CreateInstance<StageData>();s.stageId="TEST ONLY";s.formation=formation;
        s.halfExtent=30000;s.playerPosition=Vector2.zero;s.playerHeading=0;
        // Test-only outcome/reward fields; these are not committed as encounter stage decisions.
        s.dropweight=new float[]{1,0,0,0,0,0,0};s.victoryTargetIds=formation.ships.Select(x=>x.instanceId).ToArray();return s;
    }
    static void Run()
    {
        B24FormationImporter.Import(); // Idempotence: never divide materialized coordinates again.
        var source=B24FormationImporter.ReadSource();
        var catalog=AssetDatabase.LoadAssetAtPath<B24EncounterFleetCatalog>(B24FormationImporter.CatalogPath);catalog.Validate();
        Check(catalog.sourceSha256==B24FormationImporter.SourceHash(),"source provenance");
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        int ships=0;
        try
        {
            foreach(var entry in catalog.fleets)
            {
                var raw=source.fleets.Single(f=>f.shortCode==entry.shortCode);
                Check(entry.retreatDirection.Equals(new Vector2(raw.retreatDirection[0],raw.retreatDirection[1])) && entry.retreatFlagshipCount==raw.retreatFlagshipCount,"stored retreat values");
                var formation=entry.formation;
                Check(formation.ships.Length==raw.shipCount,"ship count");
                for(int i=0;i<raw.ships.Length;i++)
                {
                    var actual=formation.ships[i];var expected=raw.ships[i];
                    Check(actual.instanceId==expected.instanceId && actual.position.Equals(new Vector2((float)(expected.position[0]/12d)*12f,(float)(expected.position[1]/12d)*12f)) &&
                        actual.rotationDeg==expected.rotationDeg && formation.shipTypes[i].ToString()==expected.shipType,"raw geometry and identity preserved");
                }
                var stage=Fixture(formation);stage.Validate();
                var player=ShipBuilder.Build(new ShipBuildData(),material,Vector2.zero,0,true,true);ResolvedStageFormation spawned=null;
                try
                {
                    spawned=StageFormationRuntime.Spawn(stage,player,material);
                    Check(spawned.Ships.Count==raw.shipCount+1 && spawned.Flagships.Length==raw.shipCount,"spawn count/flagships");
                    foreach(var input in formation.ships)
                    {
                        var ship=spawned.Ships[input.instanceId];Check(ship.IsAlive,"live generated hull");
                        var core=ship.GetComponentsInChildren<BattleshipSection>().Single(p=>p.Role==BattleshipSectionRole.Core);
                        Check(((Vector2)core.transform.position).Equals(input.position),"placement is core object position");
                        Check(Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,input.rotationDeg))<.01f,"stored heading");
                        var ai=ship.GetComponent<ShipSteeringAI>();
                        var settings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",Hidden).GetValue(ai);
                        Check(settings.major==AIType.C1 && settings.fallback==AIType.C1 && settings.attackTarget==player.transform && settings.fallbackTarget==player.transform,"C1 live targets");
                        ships++;
                    }
                }
                finally{if(spawned!=null)UnityEngine.Object.DestroyImmediate(spawned.Root);UnityEngine.Object.DestroyImmediate(player.gameObject);UnityEngine.Object.DestroyImmediate(stage);}
            }
            Check(ships==418,"418 ships generated");
            CorePlacementChecks(catalog.fleets[0].formation,material);
            Debug.Log("B24_41_FLEETS_418_SHIPS_PASS: source coordinates /12 rounded to float then expanded x12, headings, retreat records, presets, runtime core transforms, AI");
        }
        finally{UnityEngine.Object.DestroyImmediate(material);}
    }
    static void CorePlacementChecks(EnemyFormationData original,Material material)
    {
        var formation=UnityEngine.Object.Instantiate(original);
        formation.ships=formation.ships.Take(2).ToArray();formation.shipTypes=formation.shipTypes.Take(2).ToArray();
        formation.ships[0].position=new Vector2(1,0);formation.ships[1].position=new Vector2(2,0);
        var stage=Fixture(formation);var player=ShipBuilder.Build(new ShipBuildData(),material,Vector2.zero,0,true,true);ResolvedStageFormation spawned=null;
        try
        {
            stage.Validate();spawned=StageFormationRuntime.Spawn(stage,player,material);
            var a=spawned.Ships[formation.ships[0].instanceId].GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core).GetComponent<Renderer>().bounds;
            var b=spawned.Ships[formation.ships[1].instanceId].GetComponentsInChildren<BattleshipSection>().Single(s=>s.Role==BattleshipSectionRole.Core).GetComponent<Renderer>().bounds;
            Check(a.Intersects(b),"overlapping hulls allowed with distinct core objects");
            formation.ships[1].position=formation.ships[0].position;Reject(stage.Validate,"duplicate enemy cores");
            formation.ships[1].position=Vector2.zero;Reject(stage.Validate,"duplicate player core");
            formation.ships[1].position=new Vector2(2,0);formation.origin=new Vector2(10,0);
            stage.planets=new[]{new PlanetStageSettings {center=new Vector2(12,1),radius=1}};stage.Validate();
            // The second core is on the surface even though its hull crosses into the planet.
            formation.ships[1].position=new Vector2(2,1);Reject(stage.Validate,"absolute core inside planet");
            formation.ships[1].position=new Vector2(2,0);stage.planets=Array.Empty<PlanetStageSettings>();
            formation.ships[1].position=new Vector2(29990,0);stage.Validate(); // Core at square edge, hull may extend outside.
            formation.ships[1].position=new Vector2(29990.1f,0);Reject(stage.Validate,"core beyond square");
            var p7=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P7.asset");MainBattle.ValidateStage(p7);
            Debug.Log("CORE_ONLY_PLACEMENT_PASS: hull overlap allowed; duplicate cores/planet interior/bounds rejected; P7 unchanged");
        }
        finally{if(spawned!=null)UnityEngine.Object.DestroyImmediate(spawned.Root);UnityEngine.Object.DestroyImmediate(player.gameObject);UnityEngine.Object.DestroyImmediate(stage);UnityEngine.Object.DestroyImmediate(formation);}
    }
}
