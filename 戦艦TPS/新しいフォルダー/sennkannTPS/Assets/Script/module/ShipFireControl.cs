using System;
using UnityEngine;

namespace Script
{
    public enum FireControlMode { Manual, NearestShip, NearestAircraft, NearestMissile, NearestAny, Stop }

    public sealed class ShipFireControl : MonoBehaviour
    {
        static readonly string[] Labels={"手動","自動（対艦・近距離）","自動（対空・近距離）","自動（対ミサイル・近距離）","自動（全目標・近距離）","停止"};
        readonly FireControlMode[] modes=new FireControlMode[ShipBuildData.WeaponSlotCount];
        ShipWeaponSlot[] slots;
        BattleshipSection[] mounts;
        ShipFiringAI firing;
        readonly DropdownHitRegions dropdownHits = new DropdownHitRegions();
        public bool IsPointerOverDropdown(Vector2 position) => dropdownHits.Contains(position);
        int menu=-1;
        Vector2 scroll;
        public float PanelTop=170;
        public Rect? PanelOverride { get; set; }
        public Rect PanelRect=>PanelOverride ?? new Rect(10,PanelTop,Mathf.Min(400,Screen.width-20),Mathf.Max(80,Mathf.Min(340,Screen.height-PanelTop-10)));
        public void Initialize(ShipWeaponSlot[] value)
        {
            slots=Array.ConvertAll(value,s=>s.Copy());
            mounts=GetComponentsInChildren<BattleshipSection>();firing=GetComponent<ShipFiringAI>();
        }
        public FireControlMode GetMode(int slot)=>modes[slot];
        public void SetMode(int slot,FireControlMode mode)
        {
            if(slot<0 || slot>=modes.Length || !Enum.IsDefined(typeof(FireControlMode),mode))throw new ArgumentOutOfRangeException();
            modes[slot]=mode;
            foreach(var mount in mounts)if(mount!=null && mount.FireControlSlot==slot)mount.ClearWeaponLock();
        }
        public static WeaponTargetCategory Categories(FireControlMode mode)=>mode switch {
            FireControlMode.NearestShip=>WeaponTargetCategory.Ship,
            FireControlMode.NearestAircraft=>WeaponTargetCategory.Aircraft,
            FireControlMode.NearestMissile=>WeaponTargetCategory.Missile,
            FireControlMode.NearestAny=>WeaponTargetCategory.Ship|WeaponTargetCategory.Aircraft|WeaponTargetCategory.Missile,
            _=>WeaponTargetCategory.None};
        public void Tick(float seconds,Vector2? aim,Transform projectileRoot)
        {
            if(seconds<=0 || float.IsNaN(seconds) || float.IsInfinity(seconds) || mounts==null)return;
            firing.ProjectileRoot=projectileRoot;
            foreach(var mount in mounts)
            {
                if(mount==null || mount.Role!=BattleshipSectionRole.Turret)continue;
                var mode=modes[mount.FireControlSlot];
                if(mode==FireControlMode.Manual)mount.TickManualWeapon(seconds,aim,projectileRoot);
                else if(mode==FireControlMode.Stop)mount.TickManualWeapon(seconds,null,projectileRoot);
                else mount.TickAutomaticWeapon(seconds,firing,Categories(mode),true);
            }
        }
        public void DrawPanel()
        {
            if(slots==null)return;
            dropdownHits.Begin();
            GUILayout.BeginArea(PanelRect,GUI.skin.box);scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("照準設定");
            for(int i=0;i<slots.Length;i++)
            {
                var slot=slots[i];
                GUILayout.Label($"{i+1}: "+(slot.weaponId<0?"未装備":MvpWeaponCatalog.Get(slot.weaponId).Name)+$" ×{slot.count}");
                bool before=GUI.enabled;GUI.enabled=before && slot.count>0;
                if(dropdownHits.Button(Labels[(int)modes[i]]+" ▼"))menu=menu==i?-1:i;
                if(menu==i)for(int j=0;j<Labels.Length;j++)if(dropdownHits.Button(Labels[j])){SetMode(i,(FireControlMode)j);menu=-1;}
                GUI.enabled=before;
            }
            GUILayout.EndScrollView();dropdownHits.EndScrollView();GUILayout.EndArea();
        }
    }
}
