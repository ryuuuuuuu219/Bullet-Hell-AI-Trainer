using System;
using UnityEngine;

namespace Script
{
    public sealed partial class MainBattle
    {
        public BattleshipProjectile.Affect ShellAmmo { get; private set; } = BattleshipProjectile.Affect.AP;
        public BattleshipProjectile.Affect MissileAmmo { get; private set; } = BattleshipProjectile.Affect.HE;
        public BattleshipProjectile.Affect BeamAmmo { get; private set; } = BattleshipProjectile.Affect.Photon;
        static readonly string[] ShellNames={"AP","APC","APCR","HE","HEAT","HESH"};
        static readonly string[] BeamNames={"F.Beam","Plasma","E.Beam","N.Beam"};
        int ammoMenu=-1;
        Vector2 ammoScroll;
        Rect AmmoRect=>new Rect(Screen.width*.8f,Screen.height*.6f,Screen.width*.2f,Screen.height*.4f);
        public void SelectAmmo(int category,BattleshipProjectile.Affect value)
        {
            int index=(int)value;
            if(category<0 || category>2 || (category==1 ? index<6 || index>9 : index<0 || index>5))
                throw new ArgumentOutOfRangeException(nameof(value));
            if(category==0) ShellAmmo=value; else if(category==1) BeamAmmo=value; else MissileAmmo=value;
            ApplyAmmo();
        }
        void ApplyAmmo()
        {
            foreach(var mount in mounts)
            {
                var weapon=mount.ConstructionWeapon; if(weapon==null) continue;
                if(weapon.Definition!=null && weapon.Definition.IsBeam) { MvpWeaponCatalog.ApplyBeamAmmo(weapon,BeamAmmo); continue; }
                weapon.Affect=weapon.Kind==BattleshipWeaponKind.AntiShipMissile ? MissileAmmo : ShellAmmo;
                weapon.ExplosionRadius=ProjectileEffects.ExplosionRadius(weapon.Power,weapon.Affect);
            }
        }
        void DrawAmmo()
        {
            GUILayout.BeginArea(AmmoRect,GUI.skin.box);
            ammoScroll=GUILayout.BeginScrollView(ammoScroll);
            Dropdown(0,"実弾砲："+ShellAmmo,ShellNames);
            Dropdown(1,"ビーム："+BeamNames[(int)BeamAmmo-6],BeamNames);
            Dropdown(2,"ミサイル："+MissileAmmo,ShellNames);
            GUILayout.Label("変更は次の発射から適用");
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }
        void Dropdown(int category,string title,string[] names)
        {
            if(GUILayout.Button(title+" ▼")) ammoMenu=ammoMenu==category ? -1 : category;
            if(ammoMenu!=category) return;
            for(int i=0;i<names.Length;i++) if(GUILayout.Button(names[i]))
            { SelectAmmo(category,(BattleshipProjectile.Affect)(i+(category==1 ? 6 : 0))); ammoMenu=-1; }
        }
    }
}
