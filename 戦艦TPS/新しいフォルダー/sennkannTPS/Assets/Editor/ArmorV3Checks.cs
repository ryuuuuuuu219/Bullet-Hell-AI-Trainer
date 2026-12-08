using System;
using Script;
using UnityEngine;
using UnityEditor;
public static class ArmorV3Checks
{
    static void Near(double a,double b){if(Math.Abs(a-b)>1e-8)throw new Exception($"{a} != {b}");}
    public static void Run()
    {
        var ap=BattleshipProjectile.Affect.AP;
        Near(ArmorV3.Apply(200,ArmorMode.Basic,1,ap,true,0),150);
        Near(ArmorV3.Apply(200,ArmorMode.Basic,2,ap,true,0),100);
        Near(ArmorV3.Apply(200,ArmorMode.ERA,1,ap,true,0),160);
        Near(ArmorV3.Apply(200,ArmorMode.ERA,2,ap,true,0),150);
        Near(ArmorV3.Apply(200,ArmorMode.AntiEM,2,ap,true,0),Math.Pow(200,.98));
        double a=ArmorV3.Apply(200,ArmorMode.Basic,1,ap,true,0);
        Near(ArmorV3.Apply(a,ArmorMode.ERA,1,ap,false,0),120);
        a=ArmorV3.Apply(200,ArmorMode.ERA,1,ap,true,0);
        Near(ArmorV3.Apply(a,ArmorMode.Basic,1,ap,false,0),110);
        Near(ArmorV3.Apply(200,ArmorMode.Basic,1,BattleshipProjectile.Affect.HEAT,true,0),200);
        Near(ArmorV3.Apply(200,ArmorMode.Basic,1,BattleshipProjectile.Affect.HEAT,true,90),150);
        Near(ArmorV3.Apply(200,ArmorMode.Basic,1,BattleshipProjectile.Affect.HESH,true,0),250);
        Near(ArmorV3.Apply(200,ArmorMode.Basic,1,BattleshipProjectile.Affect.APCR,true,0),195);
        Near(ArmorV3.Apply(200,ArmorMode.Basic,1,BattleshipProjectile.Affect.APCR,false,0),150);
        Near(ArmorV3.Coefficient(ArmorMode.Basic,0),50);
        Debug.Log("ARMOR_V3_FORMULA_PASS");
    }
    public static void RunBatch()
    {
        if(PlayerSettings.productName!="AYBSPhase16Validation")throw new Exception("Use QA");
        try{Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
