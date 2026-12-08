using System;
using System.IO;
using System.Linq;
using Script;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
public sealed class WeaponExplosionCatalogSync : IPreprocessBuildWithReport
{
    public int callbackOrder=>0;
    public void OnPreprocessBuild(BuildReport report)=>Sync();
    [InitializeOnLoadMethod]static void Install()=>EditorApplication.delayCall+=SyncIfSourceExists;
    static string Source=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../../メモ/wiki/兵装/WeaponCatalog.csv"));
    static void SyncIfSourceExists(){if(File.Exists(Source))Sync();}
    [MenuItem("AYBS/Sync weapon explosion radii")]
    public static void Sync()
    {
        if(!File.Exists(Source))throw new FileNotFoundException("Weapon radius source CSV",Source);
        byte[] bytes=File.ReadAllBytes(Source);
        var map=WeaponExplosionCatalog.Parse(File.ReadAllText(Source));
        foreach(var weapon in MvpWeaponCatalog.Entries)
            if(!map.ContainsKey(weapon.LocalId))throw new InvalidDataException("Missing radius for "+weapon.Name);
        const string target="Assets/Resources/WeaponCatalog.csv";
        if(File.Exists(target)&&File.ReadAllBytes(target).SequenceEqual(bytes))return;
        Directory.CreateDirectory("Assets/Resources");File.WriteAllBytes(target,bytes);
        AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceUpdate);
    }
}
