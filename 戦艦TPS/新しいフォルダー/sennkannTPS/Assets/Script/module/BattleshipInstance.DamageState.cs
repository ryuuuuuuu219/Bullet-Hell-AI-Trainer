using System;
using System.Linq;
using UnityEngine;

namespace Script
{
    [Serializable] public sealed class ShipDamageState
    {
        public int version=1;
        public string constructionJson;
        public double coreHP;
        public int[] sectionIds;
        public double[] sectionHP;
        public bool[] attached;
        public ShipDamageState Snapshot()=>JsonUtility.FromJson<ShipDamageState>(JsonUtility.ToJson(this));
    }
    public sealed partial class BattleshipInstance
    {
        public ShipDamageState CaptureDamage()
        {
            return new ShipDamageState {constructionJson=JsonUtility.ToJson(constructionData),coreHP=coreHealth,
                sectionIds=sections.Select(s=>s.SectionId).ToArray(),sectionHP=sections.Select(s=>s.CurrentHealth).ToArray(),
                attached=sections.Select(s=>s.IsAttached).ToArray()};
        }
        // Restore only into a fresh reconstruction of the same design. Validate everything before mutation.
        public void RestoreDamage(ShipDamageState state)
        {
            if(state==null) return;
            if(state.version!=1 || state.constructionJson!=JsonUtility.ToJson(constructionData) ||
                state.sectionIds==null || state.sectionHP==null || state.attached==null ||
                state.sectionIds.Length!=sections.Count || state.sectionHP.Length!=sections.Count || state.attached.Length!=sections.Count ||
                double.IsNaN(state.coreHP) || double.IsInfinity(state.coreHP) || state.coreHP<=0 || state.coreHP>coreHealthLimit ||
                coreHealth!=coreHealthLimit || sections.Any(s=>!s.IsAttached || s.CurrentHealth!=s.MaximumHealth))
                throw new ArgumentException("Damage state requires the same fresh, living ship design");
            for(int i=0;i<sections.Count;i++)
                if(state.sectionIds[i]!=sections[i].SectionId || double.IsNaN(state.sectionHP[i]) || double.IsInfinity(state.sectionHP[i]) ||
                    state.sectionHP[i]<0 || state.sectionHP[i]>sections[i].MaximumHealth || (state.attached[i] && state.sectionHP[i]<=0))
                    throw new ArgumentException("Invalid damage section state");
            if(!state.attached[0]) throw new ArgumentException("Cannot restore a detached core");
            coreHealth=state.coreHP;
            for(int i=0;i<sections.Count;i++)
            {
                sections[i].ApplyDamage(sections[i].MaximumHealth-state.sectionHP[i]);
                if(!state.attached[i]) sections[i].Detach();
            }
        }
    }
}
