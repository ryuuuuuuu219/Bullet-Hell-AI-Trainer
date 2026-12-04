using System;
using System.Linq;

namespace Script
{
    [Serializable]
    public sealed class ShipWeaponSlot
    {
        public int weaponId=-1;
        public int count;
        public ShipWeaponSlot Copy()=>new ShipWeaponSlot {weaponId=weaponId,count=count};
    }

    public sealed partial class ShipBuildData
    {
        public const int WeaponSlotCount=5;
        // Null is the legacy seven-row format. Counts remain an aggregate for existing presets/tools.
        public ShipWeaponSlot[] weaponSlots;

        public bool TryGetWeaponSlots(out ShipWeaponSlot[] slots,out string error)
        {
            slots=null;error=null;
            if(weaponSlots!=null && weaponSlots.Length>0)
            {
                if(!ValidateWeaponSlots(out error))return false;
                slots=weaponSlots.Select(s=>s.Copy()).ToArray();return true;
            }
            var ids=weaponIDs.Where((id,i)=>id>=0 && weaponCounts[i]>0).Distinct().ToArray();
            if(ids.Length>WeaponSlotCount){error="搭載中の兵装が5種類を超えています。旧構成を5種類以下へ変更してください（保存済みデータは保持）。";return false;}
            slots=Enumerable.Range(0,WeaponSlotCount).Select(_=>new ShipWeaponSlot()).ToArray();
            for(int i=0;i<ids.Length;i++)slots[i]=new ShipWeaponSlot {weaponId=ids[i],count=weaponIDs.Select((id,row)=>id==ids[i]?weaponCounts[row]:0).Sum()};
            return true;
        }
        public void SetWeaponSlots(ShipWeaponSlot[] slots)
        {
            if(slots==null || slots.Length!=WeaponSlotCount || slots.Any(s=>s==null || s.count<0 || s.count>128 ||
                (s.weaponId==-1 ? s.count!=0 : !MvpWeaponCatalog.Contains(s.weaponId))))throw new ArgumentException("兵装スロットが不正です。");
            var totals=Enumerable.Range(0,7).Select(id=>slots.Where(s=>s.weaponId==id).Sum(s=>s.count)).ToArray();
            if(totals.Any(n=>n>128))throw new ArgumentException("同じ兵装の合計搭載数は128以下です。");
            weaponSlots=slots.Select(s=>s.Copy()).ToArray();weaponIDs=Enumerable.Range(0,7).ToArray();weaponCounts=totals;
        }
        bool ValidateWeaponSlots(out string error)
        {
            error=null;
            if(weaponSlots==null || weaponSlots.Length==0)return true;
            if(weaponSlots.Length!=WeaponSlotCount || weaponSlots.Any(s=>s==null || s.count<0 || s.count>128 ||
                (s.weaponId==-1 ? s.count!=0 : !MvpWeaponCatalog.Contains(s.weaponId))))
                error="兵装は5スロット・各1種類で指定してください。";
            else if(Enumerable.Range(0,7).Any(id=>weaponSlots.Where(s=>s.weaponId==id).Sum(s=>s.count)!=
                weaponIDs.Select((value,row)=>value==id?weaponCounts[row]:0).Sum()))
                error="スロット数量と兵装の合計数量が一致しません。";
            return error==null;
        }
    }
}
