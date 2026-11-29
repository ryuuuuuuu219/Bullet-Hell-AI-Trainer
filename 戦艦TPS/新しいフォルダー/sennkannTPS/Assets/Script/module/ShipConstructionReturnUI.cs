using UnityEngine;

namespace StellarSystem
{
    // Added to the existing TilingTest scene by ConstructionSceneSetup.
    // Intentionally independent of TilingTestScene's generation and test UI.
    public sealed class ShipConstructionReturnUI : MonoBehaviour
    {
        private string error;
        private Script.InventoryStore inventoryStore;
        public static Rect PanelRect
        {
            get {
                float width = Mathf.Min(245f, Mathf.Max(1f, Screen.width - 16f));
                return new Rect(Mathf.Max(0f, Screen.width - width - 8f), Mathf.Max(0f, Screen.height - 128f), width, 120f);
            }
        }

        public bool TryCommitAndReturn(out string failure)
        {
            var construction = GetComponent<Script.TilingTestScene>();
            if (construction == null) construction = FindFirstObjectByType<Script.TilingTestScene>();
            failure = "建造画面が見つかりません。";
            if (construction == null || !construction.TryGetBuild(out var data, out failure)) return false;
            if (!construction.ValidateTacticSelection(out failure)) return false;
            if (!ValidateInventory(data,out failure)) return false;
            if (!Application.CanStreamedLevelBeLoaded(SceneTransitionManager.MapSceneName)) {
                failure = "恒星系マップがBuild Settingsに登録されていません。";
                return false;
            }
            return Script.ShipBuildStore.TrySave(data, out failure) && SceneTransitionManager.ReturnToMap(out failure);
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(PanelRect, GUI.skin.box);
            GUILayout.Label("艦船建造 / タイリング試験");
            var construction = GetComponent<Script.TilingTestScene>();
            if (construction == null) construction = FindFirstObjectByType<Script.TilingTestScene>();
            Script.ShipBuildData data = null;
            string validation = "建造画面が見つかりません。";
            bool valid = construction != null && construction.TryGetBuild(out data, out validation);
            if(valid) valid=construction.ValidateTacticSelection(out validation);
            if (valid) valid=ValidateInventory(data,out validation);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && valid;
            if (GUILayout.Button("恒星系マップへ戻る", GUILayout.Height(30f)))
            {
                if (!TryCommitAndReturn(out error))
                    Debug.LogWarning("[ShipConstructionReturnUI] " + error);
            }
            GUI.enabled = previousEnabled;
            if (!valid) GUILayout.Label(validation);
            if (!string.IsNullOrEmpty(error)) GUILayout.Label(error);
            GUILayout.EndArea();
        }
        private bool ValidateInventory(Script.ShipBuildData data,out string error)
        {
            error=null;
            try
            {
                if(inventoryStore==null) inventoryStore=Script.InventoryStore.Default;
                var inventory=inventoryStore.Load();
                Script.InventoryStore.ApplyEquipment(data,inventory);
                Script.InventoryStore.ValidateWeapons(data,inventory);
                Script.InventoryStore.ValidateTactic(data,inventory);
                return true;
            }
            catch(System.Exception ex) { error=ex.Message; return false; }
        }
    }
}
