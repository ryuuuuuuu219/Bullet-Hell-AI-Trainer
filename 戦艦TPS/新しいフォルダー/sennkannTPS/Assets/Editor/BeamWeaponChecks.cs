using System;
using System.Linq;
using System.Reflection;
using Script;
using UnityEngine;

public static class BeamWeaponChecks
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Near(double value, double expected, string message) => Check(Math.Abs(value-expected)<.001, $"{message}: {value} != {expected}");
    static object Weapon(BattleshipSection section) => typeof(BattleshipSection).GetProperty("ConstructionWeapon",Hidden).GetValue(section);
    static object Field(object value,string name) => value.GetType().GetField(name).GetValue(value);
    public static void Run()
    {
        var data = DuelSandbox.TestDesign();
        data.weaponCounts = new[] {0,0,0,0,2,2,0};
        Check(data.Validate(out _), "beam design valid");
        var material = new Material(Shader.Find("Battleship/TilingTest"));
        var host = new GameObject("Beam duel checks");
        var shots = new GameObject("Beam shots");
        bool saved = PlayerPrefs.HasKey(ShipBuildStore.Key); string old = PlayerPrefs.GetString(ShipBuildStore.Key);
        try
        {
            Check(ShipBuildStore.TrySave(data,out _), "save beam build");
            Check(ShipBuildStore.TryLoad(out var loaded,out _), "load beam build");
            Check(loaded.weaponCounts[4]==2 && loaded.weaponCounts[5]==2, "both beam counts retained");
            var duel = host.AddComponent<DuelSandbox>();
            Check(duel.Configure(loaded,DuelSandbox.TestDesign(),AIType.BS,AIType.BS,out _), "beam duel configure");
            duel.Restart(false);
            var mounts=duel.PlayerShip.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret).ToArray();
            Check(mounts.Length==4,"beam mounts generated");
            foreach(var affect in new[] {BattleshipProjectile.Affect.Photon,BattleshipProjectile.Affect.Plasma,BattleshipProjectile.Affect.Electron,BattleshipProjectile.Affect.Neutron})
            {
                duel.SelectBeamAmmo(affect);
                duel.SelectAmmo(false,BattleshipProjectile.Affect.HE);
                foreach(var mount in mounts)
                {
                    var weapon=Weapon(mount); var definition=(MvpWeaponDefinition)Field(weapon,"Definition");
                    bool pulse=definition.LocalId==5; float power=pulse?40:200;
                    var settings=(ProjectileEffectSettings)Field(weapon,"Effects");
                    Check((BattleshipProjectile.Affect)Field(weapon,"Affect")==affect,"shell selection does not overwrite beams");
                    Near((float)Field(weapon,"Power"),power,"beam power");
                    Near((double)Field(weapon,"Penetration"),pulse?.5:3,"beam penetration");
                    Near((float)Field(weapon,"Interval"),pulse?.5:3,"beam reload");
                    Near(settings.beamRange,pulse?4000:10000,"beam range");
                    Near(settings.photonDps,power,"photon DPS"); Near(settings.photonInterval,.2,"photon tick interval");
                    Near(settings.beamDuration,pulse?.5:1,"beam duration");
                    Near(settings.electronEm,affect==BattleshipProjectile.Affect.Electron?(pulse?1:20):0,"electron-only EM");
                    Near(settings.em,0,"no duplicate EM"); Near(settings.coreAttributeMultiplier,pulse?1.2:1.8,"core attribute multiplier");
                    bool ray=affect==BattleshipProjectile.Affect.Photon || affect==BattleshipProjectile.Affect.Neutron;
                    if(ray) Check(float.IsPositiveInfinity((float)Field(weapon,"Speed")),"ray aiming speed");
                    else Near((float)Field(weapon,"Speed"),pulse?400:500,"flight speed");
                    var fire=typeof(BattleshipProjectile).GetMethod("Fire",BindingFlags.Static|BindingFlags.NonPublic);
                    fire.Invoke(null,new object[]{mount,weapon,Vector2.up,(Vector2?)(mount.FiringPosition+Vector2.up*2000),shots.transform});
                    var shot=shots.transform.GetChild(shots.transform.childCount-1).gameObject;
                    if(ray)
                    {
                        var beam=shot.GetComponent<ProtectionTestProjectile>(); Check(beam!=null,"ray component");
                        var copy=(ProjectileEffectSettings)typeof(ProtectionTestProjectile).GetField("effects",Hidden).GetValue(beam);
                        Near(copy.photonDps,power,"emitted beam DPS");
                        duel.SelectBeamAmmo(BattleshipProjectile.Affect.Plasma);
                        Near(copy.photonDps,power,"emitted beam snapshot unaffected"); duel.SelectBeamAmmo(affect);
                    }
                    else Check(shot.GetComponent<BattleshipProjectile>().ProjectileAffect==affect,"flight component affect");
                    UnityEngine.Object.DestroyImmediate(shot);
                }
            }
            // Direct impact confirms electron EM is not HP damage and the multiplier applies only to core attributes.
            var target=duel.EnemyShip;
            var core=target.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Core);
            double before=target.CoreHealth;
            foreach(int id in new[]{4,5})
            {
                var source=mounts.First(s=>((MvpWeaponDefinition)Field(Weapon(s),"Definition")).LocalId==id);
                duel.SelectBeamAmmo(BattleshipProjectile.Affect.Electron);
                var settings=(ProjectileEffectSettings)Field(Weapon(source),"Effects");
                double oldEm=target.EmAccumulation, oldHeat=target.HeatAccumulation;
                object[] args={id==4?200d:40d,id==4?3d:.5d,core.WorldCenter,Vector2.right,Vector2.left,null,BattleshipProjectile.Affect.Electron,true,settings};
                typeof(BattleshipSection).GetMethod("HitEffect",Hidden).Invoke(core,args);
                Near(target.EmAccumulation-oldEm,id==4?36:1.2,"core EM applied once");
                Near(target.HeatAccumulation-oldHeat,id==4?9:1.2,"core heat multiplier");
                Near(target.CoreHealth,before,"electron does not apply HP damage");
            }
            Check(duel.EnemyShip.GetComponentsInChildren<BattleshipSection>().Where(s=>s.Role==BattleshipSectionRole.Turret)
                .All(s=>(BattleshipProjectile.Affect)Field(Weapon(s),"Affect")==BattleshipProjectile.Affect.AP),"enemy ammo unchanged");
            foreach(var section in target.GetComponentsInChildren<BattleshipSection>())
                section.GetComponent<Collider2D>().enabled=section==core;
            Physics2D.SyncTransforms();
            foreach(int id in new[]{4,5})
            {
                duel.SelectBeamAmmo(BattleshipProjectile.Affect.Photon);
                var source=mounts.First(s=>((MvpWeaponDefinition)Field(Weapon(s),"Definition")).LocalId==id);
                var settings=(ProjectileEffectSettings)Field(Weapon(source),"Effects");
                var beamObject=new GameObject("Photon damage check");beamObject.transform.SetParent(shots.transform);
                var beam=beamObject.AddComponent<ProtectionTestProjectile>();
                beam.Initialize(material,core.WorldCenter-Vector2.right*1000,Vector2.right,1,settings.beamDuration,
                    target,id==4?200:40,id==4?3:.5,null,BattleshipProjectile.Affect.Photon,0,settings,duel.PlayerShip);
                double hp=target.CoreHealth;
                typeof(ProtectionTestProjectile).GetMethod("SimulateStep",Hidden).Invoke(beam,new object[]{.2f});
                Near(hp-target.CoreHealth,id==4?40:8,"photon tick damage");
                typeof(ProtectionTestProjectile).GetMethod("SimulateStep",Hidden).Invoke(beam,new object[]{settings.beamDuration-.2f});
                Near(hp-target.CoreHealth,id==4?200:20,"photon full duration including pulse remainder");
                UnityEngine.Object.DestroyImmediate(beamObject);
            }
            Debug.Log("BEAM_WEAPON_PASS: build/save, both variants x four affects, speeds, range, DPS, EM/core attributes, firing routes, snapshots and UI selection isolation");
        }
        finally
        {
            if(saved)PlayerPrefs.SetString(ShipBuildStore.Key,old);else PlayerPrefs.DeleteKey(ShipBuildStore.Key); PlayerPrefs.Save();
            UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(shots);UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
