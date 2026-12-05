using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Script;

public static class PlanetGravityChecks
{
    [Serializable] public class Point { public string id; public Vector2 position, vector; }
    [Serializable] public class Case { public string id; public float halfExtent; public PlanetStageSettings[] planets; public Point[] points; }
    [Serializable] public class Results { public List<Case> cases=new List<Case>(); }
    static Point Evaluate(string id, PlanetStageSettings[] planets, Vector2 p) => new Point { id=id,position=p,vector=PlanetStageSettings.GravityAt(planets,p) };
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    public static void Execute()
    {
        var results=new Results();
        var planet=new PlanetStageSettings {center=Vector2.zero,radius=10,gravitySpeed=100};
        var points=new List<Point>();
        foreach(float r in new[]{0f, .000001f, 5f,10f,20f,50f,100f})
        {
            var p=Evaluate("r="+r,new[]{planet},new Vector2(r,0));
            float expected=r==0?0:-100*10/Math.Max(r,10);
            Check(Math.Abs(p.vector.x-expected)<.0001f && p.vector.y==0,"single planet "+r);
            points.Add(p);
        }
        results.cases.Add(new Case {id="single",planets=new[]{planet},points=points.ToArray()});
        foreach(var center in new[]{new Vector2(-20,0),new Vector2(20,0),new Vector2(0,20)})
        {
            var pair=new[]{new PlanetStageSettings {center=new Vector2(20,0),radius=10,gravitySpeed=100},new PlanetStageSettings {center=center,radius=10,gravitySpeed=100}};
            var p=Evaluate("pair",pair,Vector2.zero);
            var expected=center.x<0?Vector2.zero:center.x>0?new Vector2(100,0):new Vector2(50,50);
            Check(Vector2.Distance(p.vector,expected)<.0001f,"vector sum");
            results.cases.Add(new Case {id="pair",planets=pair,points=new[]{p}});
        }
        planet.gravitySpeed=0;
        var zero=Evaluate("zero",new[]{planet},Vector2.right);
        Check(zero.vector==Vector2.zero,"zero gravity");
        results.cases.Add(new Case {id="zero",planets=new[]{planet},points=new[]{zero}});
        Check(PlanetStageSettings.GravityAt(Array.Empty<PlanetStageSettings>(),Vector2.zero)==Vector2.zero,"empty");
        Check(!planet.Contains(new Vector2(10,0)) && planet.Contains(new Vector2(9,0)),"surface placement unchanged");
        foreach(var guid in AssetDatabase.FindAssets("t:StageData"))
        {
            var stage=AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(guid));
            var samples=new List<Point> {Evaluate("player",stage.planets,stage.playerPosition)};
            if(stage.formation!=null) foreach(var ship in stage.formation.ships)
                samples.Add(Evaluate(ship.instanceId,stage.planets,stage.formation.origin+ship.position));
            for(int y=0;y<21;y++) for(int x=0;x<21;x++)
                samples.Add(Evaluate("grid",stage.planets,new Vector2(-stage.halfExtent+2*stage.halfExtent*x/20,-stage.halfExtent+2*stage.halfExtent*y/20)));
            results.cases.Add(new Case {id=stage.stageId,halfExtent=stage.halfExtent,planets=stage.planets,points=samples.ToArray()});
        }
        var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../ValidationWork/planet_gravity_unity.json"));
        File.WriteAllText(output,JsonUtility.ToJson(results,true));
        Debug.Log("PLANET_GRAVITY_PASS cases="+results.cases.Count+" output="+output);
    }
}
