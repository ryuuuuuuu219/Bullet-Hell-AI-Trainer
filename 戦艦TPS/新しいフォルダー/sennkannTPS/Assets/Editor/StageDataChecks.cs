using System;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StageDataChecks
{
    const string Pending="StageDataChecks.Pending";
    static double deadline;
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    public static void RunInPlayMode()
    {
        StageDataSetup.CreateMissingAssets();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending,true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update-=Tick;
        if(SessionState.GetBool(Pending,false)) { deadline=EditorApplication.timeSinceStartup+180; EditorApplication.update+=Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; EditorApplication.QueuePlayerLoopUpdate();
        if(EditorApplication.timeSinceStartup>deadline) { Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Finish(0); } catch(Exception ex) { Debug.LogException(ex); Finish(1); }
    }
    static void Reject(StageData original,Action<StageData> change,string label)
    {
        var stage=UnityEngine.Object.Instantiate(original); stage.formation=UnityEngine.Object.Instantiate(original.formation);
        try
        {
            change(stage); bool rejected=false;
            try { stage.Validate(); } catch(ArgumentException) { rejected=true; }
            Check(rejected,"Accepted invalid data: "+label);
        }
        finally { UnityEngine.Object.DestroyImmediate(stage.formation); UnityEngine.Object.DestroyImmediate(stage); }
    }
    static void Run()
    {
        var legacyJson=JsonUtility.ToJson(new ShipBuildData()).Insert(1,"\"shipClass\":3,");
        var legacyBuild=JsonUtility.FromJson<ShipBuildData>(legacyJson);
        Check(legacyBuild.Validate(out _) && !JsonUtility.ToJson(legacyBuild).Contains("shipClass"),"removed class ignored in legacy JSON and absent in new JSON");
        var stage=AssetDatabase.LoadAssetAtPath<StageData>(StageDataSetup.Folder+"/P4.asset"); stage.Validate();
        Check(stage.formation.shipTypes.Length==12 && stage.formation.shipTypes.Count(t=>t==ShipType.CorvetteA)==5 && stage.formation.shipTypes.Count(t=>t==ShipType.CorvetteB)==6,"P4 1+5+6 composition");
        Check(stage.playerPosition==new Vector2(-10000,0) && stage.planets.Length==1 && stage.planets[0].radius==36342 && stage.planets[0].center==new Vector2(284553.867f,-284553.954f) && stage.planets[0].gravitySpeed==.25f,"P4 stage data");
        Reject(stage,s=>s.formation.shipTypes=new[]{ShipType.CorvetteA},"array mismatch");
        Reject(stage,s=>s.formation.shipTypes[0]=(ShipType)999,"unknown type");
        Reject(stage,s=>s.formation.ships[0].instanceId="player","reserved ID");
        Reject(stage,s=>s.formation.ships[1].instanceId=s.formation.ships[0].instanceId,"duplicate ID");
        Reject(stage,s=>s.formation.ships[0].attackTargetId="missing","unknown anchor");
        Reject(stage,s=>s.formation.ships[0].steeringSpecified=false,"unspecified AI");
        Reject(stage,s=>s.formation.ships[0].major=AIType.Obs,"unspecified fixed center");
        Reject(stage,s=>s.formation.ships[0].major=AIType.DF,"missing escort and radius");
        Reject(stage,s=>s.formation.ships[0].fallback=AIType.C2,"missing fallback anchor");
        Reject(stage,s=>s.formation.ships[0].position=new Vector2(float.NaN,0),"nonfinite position");
        Reject(stage,s=>s.formation.ships[1].position=s.formation.ships[0].position,"duplicate initial position");
        Reject(stage,s=>s.victoryTargetIds=new[]{"missing"},"unknown victory reference");
        Reject(stage,s=>s.dropweight=new float[7],"zero weights");
        Reject(stage,s=>s.unresolved=new[]{"unfilled orbit"},"unresolved draft");
        Debug.Log("PHASE14_VALIDATION_PASS");
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        BattleshipInstance player=null; ResolvedStageFormation runtime=null; StageData copy=null;
        try
        {
            var presets=AssetDatabase.FindAssets("t:ShipPresetData",new[]{StageDataSetup.Folder}); Check(presets.Length>=17,"baseline presets retained");
            foreach(var guid in presets)
            {
                var preset=AssetDatabase.LoadAssetAtPath<ShipPresetData>(AssetDatabase.GUIDToAssetPath(guid)); var build=preset.Resolve();
                var ship=ShipBuilder.Build(build,material,Vector2.zero,0,false,false);
                Check(ship.CoreHealth==ShipBuildData.CoreHP[build.coreHPSettingID],"preset core HP");
                Check(ship.GetComponent<ShipMovement>().Velocity==Vector2.zero,"zero initial velocity");
                if(preset.shipType==ShipType.HydrogenTransport)
                {
                    Check((int)preset.shipType==17 && build.referenceSections==44 && build.seed==5,"transport stable ID and generation data");
                    Check(build.weaponCounts.SequenceEqual(new[]{12,0,0,4,0,0,0}),"transport weapon counts");
                    Check(build.armor.Select(a=>a.count).SequenceEqual(new[]{12,10,6}) &&
                        build.armor.Select(a=>a.hpSettingID).SequenceEqual(new[]{2,2,3}) &&
                        build.armor.Select(a=>a.defenseThicknessSettingID).SequenceEqual(new[]{3,4,1}),"transport armor data");
                    Check(ship.CoreHealth==1000 && ship.LivingTurretCount==16,"transport core and mounted turrets");
                    var parts=ship.GetComponentsInChildren<BattleshipSection>();
                    Check(parts.Where(p=>p.Role==BattleshipSectionRole.Turret).All(p=>p.CurrentHealth==200),"transport turret HP");
                    foreach(var part in parts.Where(p=>p.Role==BattleshipSectionRole.Armor))
                    {
                        int index=(int)part.Mode; var setting=build.armor[index];
                        Check(part.CurrentHealth==ShipBuildData.ArmorHP[setting.hpSettingID] &&
                            part.ArmorThickness==ShipBuildData.Thickness[setting.defenseThicknessSettingID] &&
                            Math.Abs(part.ArmorInterception-ShipBuildData.Interception[setting.defenseThicknessSettingID])<.00001,"transport runtime armor values");
                    }
                    Check(build.equipmentInstanceIds.Length==0 && build.baseSpeed==250 && build.baseTurnSpeed==25 &&
                        build.generatorSpeed==1 && build.generatorTurn==1 && build.radarCorrection==1 &&
                        build.aircraftCapacity==0 && build.launchInterval==2 && build.barrierRefraction==.9f && build.barrierReduction==0,"transport initial mean equipment without player inventory");
                    Debug.Log("HYDROGEN_TRANSPORT_PRESET_PASS: registered ID, 44 reference sections, 16 turrets, core/turret/armor HP and defense, seed and equipment");
                }
                UnityEngine.Object.DestroyImmediate(ship.gameObject);
            }
            Debug.Log("PHASE14_PRESETS_PASS: all registered presets build");
            player=ShipBuilder.Build(new ShipBuildData(),material,stage.playerPosition,stage.playerHeading,true,true);
            runtime=StageFormationRuntime.Spawn(stage,player,material);
            Check(runtime.Ships.Count==13 && runtime.Flagships.Length==1 && runtime.VictoryTargets.Length==1 && runtime.ProtectionTargets.Length==0,"resolved arrays");
            Check(runtime.VictoryTargets[0]==runtime.Ships["miner-01"].gameObject,"victory target excludes corvettes");
            foreach(var data in stage.formation.ships)
            {
                var ship=runtime.Ships[data.instanceId];
                Check((Vector2)ship.transform.position==stage.formation.origin+data.position,"fixed origin plus relative placement");
                Check(Mathf.Abs(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,data.rotationDeg))<.001f,"heading conversion");
                var ai=ship.GetComponent<ShipSteeringAI>();
                var settings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(ai);
                Check(settings.attackTarget==player.transform && settings.fallback==AIType.AC,"live player anchor and AC fallback");
            }
            player.gameObject.SetActive(false);
            foreach(var ship in runtime.Ships.Values.Where(s=>s!=player))
            { var ai=ship.GetComponent<ShipSteeringAI>(); ai.Tick(.1f); Check(ai.UsingFallback && ai.ActiveType==AIType.AC,"target loss fallback"); }
            UnityEngine.Object.DestroyImmediate(runtime.Root); runtime=null; player.gameObject.SetActive(true);
            copy=UnityEngine.Object.Instantiate(stage); copy.formation=UnityEngine.Object.Instantiate(stage.formation);
            copy.formation.ships[1].major=AIType.DF; copy.formation.ships[1].escortTargetId="player"; copy.formation.ships[1].orbitRadius=1000;
            copy.formation.ships[1].isFlagship=true; copy.protectionTargetIds=new[]{"corvette-a-01"};
            copy.formation.ships[2].attackTargetId="corvette-b-06"; copy.formation.ships[2].fallback=AIType.C2; copy.formation.ships[2].fallbackTargetId="miner-01";
            Array.Reverse(copy.formation.shipTypes); Array.Reverse(copy.formation.ships);
            runtime=StageFormationRuntime.Spawn(copy,player,material);
            Check(runtime.Flagships.Length==2 && runtime.ProtectionTargets[0]==runtime.Ships["corvette-a-01"].gameObject,"multiple flags and separate protection array");
            Check(runtime.PersistentShipId("miner-01")=="B24-P4-defense/miner-01","persistent ID independent of index");
            var escortAI=runtime.Ships["corvette-a-01"].GetComponent<ShipSteeringAI>();
            var escortSettings=(ShipSteeringSettings)typeof(ShipSteeringAI).GetField("settings",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(escortAI);
            Check(escortSettings.escortTarget==player.transform && escortSettings.orbitRadius==1000,"cross-side escort uses its own live anchor");
            runtime.Ships["corvette-b-06"].gameObject.SetActive(false);
            var fallbackAI=runtime.Ships["corvette-a-02"].GetComponent<ShipSteeringAI>(); fallbackAI.Tick(.1f);
            Check(fallbackAI.UsingFallback && fallbackAI.ActiveType==AIType.C2 && !fallbackAI.MissingTarget,"forward reference and fallback target resolution");
            Debug.Log("PHASE14_FORMATION_PLAYMODE_PASS: P4 12 ships, fixed positions, headings, independent outcome arrays, cross-side escort, multiple flags, stable IDs, live anchors and target-loss fallback");
        }
        finally
        {
            if(runtime!=null) UnityEngine.Object.DestroyImmediate(runtime.Root);
            if(player!=null) UnityEngine.Object.DestroyImmediate(player.gameObject);
            if(copy!=null) { UnityEngine.Object.DestroyImmediate(copy.formation); UnityEngine.Object.DestroyImmediate(copy); }
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
    static void Finish(int code) { SessionState.SetBool(Pending,false); EditorApplication.update-=Tick; EditorApplication.Exit(code); }
}
