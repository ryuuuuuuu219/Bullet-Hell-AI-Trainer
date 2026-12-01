using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed partial class TilingTestScene
    {
        private InventoryData ownedInventory;
        private string[] selectedEquipment = Array.Empty<string>();
        private string selectedTactic;
        private bool UsesInventory
        {
            get
            {
                // The real construction scene keeps its return UI on a separate object.
                return FindObjectsByType<StellarSystem.ShipConstructionReturnUI>(FindObjectsSortMode.None)
                    .Any(ui=>ui.gameObject.scene==gameObject.scene);
            }
        }

        private bool TryApplyOwnedEquipment(ShipBuildData build,out string error)
        {
            error=null;
            try
            {
                if(ownedInventory==null) ownedInventory=InventoryStore.Default.Load();
                build.equipmentInstanceIds=(string[])selectedEquipment.Clone();
                build.tacticInstanceId=selectedTactic;
                InventoryStore.ApplyEquipment(build,ownedInventory);
                selectedEquipment=(string[])build.equipmentInstanceIds.Clone();
                return true;
            }
            catch(Exception ex) { error="所持設備を読み込めません："+ex.Message; return false; }
        }
        private void DrawOwnedEquipment()
        {
            var data=new ShipBuildData();
            if(!TryApplyOwnedEquipment(data,out string error)) { GUILayout.Label(error); return; }
            GUILayout.Label("所持設備を選択（交換前の個体も保持）");
            for(int family=0;family<12;family++)
            {
                var choices=ownedInventory.items.Where(i=>i.kind==OwnedItemKind.Equipment && i.family==family).ToArray();
                GUILayout.Label(RewardCatalog.EquipmentNames[family]+" / 所持 "+choices.Length);
                for(int index=0;index<choices.Length;index++)
                {
                    var item=choices[index]; bool active=selectedEquipment[family]==item.instanceId;
                    if(GUILayout.Button((active ? "選択中 " : "選択 ")+(index+1)+": "+item.PerformanceText) && !active)
                    { selectedEquipment[family]=item.instanceId; if(HasFinished) DrawFrame(); }
                }
            }
        }


        private int GetOwnedWeaponCount(int weaponID)
        {
            if (ownedInventory == null)
                ownedInventory = InventoryStore.Default.Load();

            var definition = MvpWeaponCatalog.Get(weaponID);

            return ownedInventory.items
                .Where(item =>
                    item.kind == OwnedItemKind.Weapon &&
                    item.family == (int)definition.Family &&
                    item.catalogId == definition.CatalogId)
                .Sum(item => item.quantity);
        }

    }
}
