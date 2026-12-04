using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed partial class TilingTestScene
    {
        ShipWeaponSlot[] constructionSlots;
        int weaponSlotMenu=-1;
        string slotMigrationError;
        bool EnsureWeaponSlots()
        {
            if(constructionSlots!=null)return true;
            var legacy=new ShipBuildData {weaponIDs=Enumerable.Range(0,7).ToArray(),weaponCounts=(int[])requestedWeaponCounts.Clone()};
            return legacy.TryGetWeaponSlots(out constructionSlots,out slotMigrationError);
        }
        void SyncSlotTotals()
        {
            Array.Clear(requestedWeaponCounts,0,requestedWeaponCounts.Length);
            foreach(var slot in constructionSlots)if(slot.weaponId>=0)requestedWeaponCounts[slot.weaponId]+=slot.count;
        }
        public static int SlotCountLimit(ShipWeaponSlot[] slots,int index,int owned)
        {
            int id=slots[index].weaponId;
            if(id<0)return 0;
            int elsewhere=slots.Where((s,i)=>i!=index && s.weaponId==id).Sum(s=>s.count);
            return Mathf.Max(0,Mathf.Min(128,owned)-elsewhere);
        }
        void DrawWeaponSlots()
        {
            GUILayout.Label("兵装5スロット（各1種類）",labelStyle);
            bool usesInventory=UsesInventory;
            for(int i=0;i<constructionSlots.Length;i++)
            {
                var slot=constructionSlots[i];int oldId=slot.weaponId,oldCount=slot.count;
                GUILayout.BeginHorizontal();GUILayout.Label((i+1).ToString(),GUILayout.Width(24));
                if(GUILayout.Button((slot.weaponId<0?"未装備":MvpWeaponCatalog.Get(slot.weaponId).Name)+" ▼",GUILayout.Width(220)))weaponSlotMenu=weaponSlotMenu==i?-1:i;
                int owned=128;
                try {if(usesInventory)owned=slot.weaponId<0?0:GetOwnedWeaponCount(slot.weaponId);}
                catch(Exception ex){GUILayout.Label("所持兵装の読込失敗："+ex.Message);GUILayout.EndHorizontal();return;}
                GUILayout.Label(usesInventory?$"所持：{owned}":"試験用",GUILayout.Width(85));
                int limit=SlotCountLimit(constructionSlots,i,owned);slot.count=Mathf.Clamp(slot.count,0,limit);
                bool before=GUI.enabled;
                GUI.enabled=before && slot.count>0;if(GUILayout.Button("−",GUILayout.Width(30)))slot.count--;
                GUI.enabled=before;GUILayout.Label(slot.count.ToString(),GUILayout.Width(35));
                GUI.enabled=before && slot.count<limit;if(GUILayout.Button("＋",GUILayout.Width(30)))slot.count++;
                GUI.enabled=before;
                if(slot.weaponId>=0)DrawCannonMode(slot.weaponId);
                GUILayout.EndHorizontal();
                if(weaponSlotMenu==i)
                {
                    if(GUILayout.Button("未装備")){slot.weaponId=-1;slot.count=0;weaponSlotMenu=-1;}
                    foreach(var entry in MvpWeaponCatalog.Entries)
                        if(GUILayout.Button(entry.Name)){slot.weaponId=entry.LocalId;slot.count=0;weaponSlotMenu=-1;}
                }
                if(oldId!=slot.weaponId || oldCount!=slot.count){SyncSlotTotals();if(HasFinished)DrawFrame();}
            }
            SyncSlotTotals();
            GUILayout.Label($"指定砲塔数：{RequestedTurretTotal} ／ 使用可能区画：{Mathf.Max(0,DisplayedTileCount-1)}",labelStyle);
            GUILayout.Label("同じ兵装の所持数制限は全スロット合計。砲方式は同じ兵装種類で共通。",labelStyle);
        }
    }
}
