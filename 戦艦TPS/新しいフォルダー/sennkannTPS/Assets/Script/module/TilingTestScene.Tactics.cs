using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    public sealed partial class TilingTestScene
    {
        private TacticSelection tacticSelection;
        private bool tacticMenuOpen;
        private string tacticLoadError;
        public static Color UnownedTacticColor => new Color(.7f,.1f,.1f,.7f);

        private bool EnsureTacticSelection(out string error)
        {
            error=null;
            try
            {
                if(ownedInventory==null) ownedInventory=InventoryStore.Default.Load();
                if(tacticSelection==null)
                {
                    tacticSelection=new TacticSelection(ownedInventory);
                    if(!tacticSelection.Restore(selectedTactic)) tacticLoadError="保存された戦術個体を所持していません。選択し直してください。";
                }
                return true;
            }
            catch(Exception ex) { error="戦術所持品を読み込めません："+ex.Message; return false; }
        }
        public bool ValidateTacticSelection(out string error)
        {
            if(!EnsureTacticSelection(out error)) return false;
            if(tacticLoadError!=null) { error=tacticLoadError; return false; }
            if(!tacticSelection.CanCommit) { error="未取得の戦術です。所持個体または未選択を選んでください。"; return false; }
            return true;
        }
        public void SelectTacticType(int id)
        {
            if(!EnsureTacticSelection(out string error)) throw new InvalidOperationException(error);
            tacticSelection.SelectType(id); tacticLoadError=null; selectedTactic=tacticSelection.Selected?.instanceId;
        }
        public void CycleTactic(int direction)
        {
            if(!EnsureTacticSelection(out string error)) throw new InvalidOperationException(error);
            tacticSelection.Cycle(direction); selectedTactic=tacticSelection.Selected?.instanceId;
        }
        private void DrawTacticsTab()
        {
            if(!EnsureTacticSelection(out string error)) { GUILayout.Label(error); return; }
            int type=tacticSelection.TypeId; int count=tacticSelection.Individuals.Length;
            string title=type<0 ? "未選択（装着なし）" : RewardCatalog.TacticNames[type];
            GUILayout.BeginHorizontal();
            GUILayout.Label("選択中："+title,labelStyle,GUILayout.MinWidth(150),GUILayout.MaxWidth(310));
            Color old=GUI.backgroundColor;
            if(type>=0 && count==0) GUI.backgroundColor=UnownedTacticColor;
            if(GUILayout.Button(title+" ▼",GUILayout.MinWidth(180),GUILayout.MaxWidth(310))) tacticMenuOpen=!tacticMenuOpen;
            GUI.backgroundColor=old;
            bool wasEnabled=GUI.enabled; GUI.enabled=wasEnabled && count>0;
            if(GUILayout.Button("左",GUILayout.Width(42))) CycleTactic(-1);
            if(GUILayout.Button("右",GUILayout.Width(42))) CycleTactic(1);
            GUI.enabled=wasEnabled;
            GUILayout.EndHorizontal();
            if(tacticMenuOpen)
            {
                for(int id=-1;id<7;id++)
                {
                    GUI.backgroundColor=id>=0 && !ownedInventory.items.Any(item=>item.kind==OwnedItemKind.Tactics && item.catalogId==id) ? UnownedTacticColor : old;
                    if(GUILayout.Button(id<0 ? "未選択（装着なし）" : RewardCatalog.TacticNames[id]))
                    { SelectTacticType(id); tacticMenuOpen=false; }
                }
                GUI.backgroundColor=old;
            }
            // Selection may have changed during this GUI event.
            type=tacticSelection.TypeId; count=tacticSelection.Individuals.Length;
            if(type<0) GUILayout.Label("戦術を装着せずに出撃します。",labelStyle);
            else
            {
                GUILayout.Label(count==0 ? "未取得" : $"所持個体 {tacticSelection.Index+1}/{count}（取得順）",labelStyle);
                GUILayout.Label(TacticPresentation.Details(type,tacticSelection.Selected),labelStyle);
            }
            if(!ValidateTacticSelection(out error)) GUILayout.Label(error,labelStyle);
        }
    }
}
