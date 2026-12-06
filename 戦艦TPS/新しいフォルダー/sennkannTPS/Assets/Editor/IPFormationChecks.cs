using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class IPFormationChecks
{
    const string Pending="IPFormationChecks.Pending";
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static double deadline;
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }
    public static void RunInPlayMode()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation") throw new Exception("Use isolated QA project");
        IPFormationImporter.Import();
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
        if(EditorApplication.timeSinceStartup>deadline) { Debug.LogError("IP_IMPORT_TIMEOUT"); Finish(1); return; }
        if(!Application.isPlaying || Time.frameCount<4) return;
        try { Run(); Debug.Log("IP_FORMATIONS_PLAYMODE_PASS"); Finish(0); }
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
        IPFormationImporter.Import(); // Idempotence: never divide materialized coordinates again.
        var source=IPFormationImporter.ReadSource();
        var catalog=AssetDatabase.LoadAssetAtPath<IPFleetCatalog>(IPFormationImporter.CatalogPath);catalog.Validate();
        Check(catalog.sourceSha256==IPFormationImporter.SourceHash(),"source provenance");
        var material=new Material(Shader.Find("Battleship/TilingTest"));
        int ships=0;
        try
        {
            foreach(var entry in catalog.fleets)
            {
                var raw=source.fleets.Single(f=>f.code==entry.code);
                Check(entry.retreatDirection.Equals(new[]{Vector2.right,Vector2.up,Vector2.left,Vector2.down}[raw.retreatDirectionCandidateDegrees/90]) && entry.retreatFlagshipCount==2*raw.shipCount/3 && entry.retreatHpRatio==.75f,"approved retreat values");
                Check(entry.semiMajorAxisAU==raw.semiMajorAxisAU && entry.eccentricity==raw.eccentricity && entry.periapsisDegrees==raw.periapsisDegrees && entry.phaseDegrees==raw.phaseDegrees && entry.periodDays==raw.periodDays && entry.periodMultiplier==raw.periodMultiplier,"stored orbit values");
                OrbitChecks(entry);
                var formation=entry.formation;
                Check(formation.ships.Length==raw.shipCount,"ship count");
                for(int i=0;i<raw.ships.Length;i++)
                {
                    var actual=formation.ships[i];var expected=raw.ships[i];
                    Check(actual.instanceId==expected.instanceId && actual.position.Equals(new Vector2((float)expected.position[0]*12f,(float)expected.position[1]*12f)) &&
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
            Check(ships==1766,"1766 ships generated");
            foreach(var guid in AssetDatabase.FindAssets("t:StageData",new[]{StageDataSetup.Folder})) AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(guid)).Validate();
            Debug.Log("IP_174_FLEETS_1766_SHIPS_PASS: raw coordinates, headings, approved retreat, presets, runtime core transforms, AI, periodic elliptical orbits");
        }
        finally{UnityEngine.Object.DestroyImmediate(material);}
    }
    static void OrbitChecks(IPFleetEntry entry)
    {
        var go=new GameObject("IP orbit verification");
        try
        {
            var fleet=go.AddComponent<StellarSystem.EnemyFleet>();entry.ConfigureOrbit(fleet);
            foreach(double fraction in new[]{-1.25,0,.125,.25,.5,.75,1,2.25})
            {
                var p=fleet.PositionAt(entry.periodDays*fraction);
                var q=fleet.PositionAt(entry.periodDays*(fraction+1));
                Check(!double.IsNaN(p.X) && !double.IsInfinity(p.X) && !double.IsNaN(p.Y) && !double.IsInfinity(p.Y),"finite orbit");
                Check(Math.Abs(p.X-q.X)<1e-8 && Math.Abs(p.Y-q.Y)<1e-8,"periodic orbit");
                double angle=-entry.periapsisDegrees*Math.PI/180;
                double x=p.X*Math.Cos(angle)-p.Y*Math.Sin(angle),y=p.X*Math.Sin(angle)+p.Y*Math.Cos(angle);
                double a=entry.semiMajorAxisAU,e=entry.eccentricity;
                Check(Math.Abs(Math.Pow(x/a+e,2)+y*y/(a*a*(1-e*e))-1)<1e-9,"stored ellipse geometry");
            }
            Check(fleet.MaxSpeedAUPerDay>0 && !double.IsInfinity(fleet.MaxSpeedAUPerDay),"finite speed bound");
        }
        finally{UnityEngine.Object.DestroyImmediate(go);}
    }
}
