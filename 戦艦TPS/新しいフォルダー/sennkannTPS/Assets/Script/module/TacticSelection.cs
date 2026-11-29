using System;
using System.Globalization;
using System.Linq;

namespace Script
{
    public sealed class TacticSelection
    {
        private readonly InventoryData inventory;
        public int TypeId { get; private set; } = -1;
        public bool CanCommit => TypeId<0 || Selected!=null;
        public int Index { get; private set; }
        public OwnedItem[] Individuals => inventory.items.Where(i=>i.kind==OwnedItemKind.Tactics && i.catalogId==TypeId).ToArray();
        public OwnedItem Selected => Individuals.Length==0 ? null : Individuals[Index];
        public TacticSelection(InventoryData inventory) { this.inventory=inventory ?? throw new ArgumentNullException(nameof(inventory)); }
        public void SelectType(int id)
        {
            if(id< -1 || id>=7) throw new ArgumentOutOfRangeException(nameof(id));
            TypeId=id; Index=0;
        }
        public void Cycle(int direction)
        {
            int count=Individuals.Length;
            if(count==0) return;
            Index=(Index+(direction<0 ? count-1 : 1))%count;
        }
        public bool Restore(string instanceId)
        {
            if(string.IsNullOrEmpty(instanceId)) { SelectType(-1); return true; }
            var item=inventory.items.FirstOrDefault(i=>i.kind==OwnedItemKind.Tactics && i.instanceId==instanceId);
            if(item==null) return false;
            SelectType(item.catalogId); Index=Array.FindIndex(Individuals,i=>i.instanceId==instanceId); return true;
        }
    }

    public static class TacticPresentation
    {
        public static readonly string[] Descriptions={
            "目標手前にて砲火を交差させることによって敵弾の迎撃率を引き上げる戦術。",
            "マウスによって攻撃指示を伝達する戦術。",
            "ミサイルの誘導を遅延させ、迂回させることによって被迎撃率を下げる戦術。",
            "ミサイルの誘導をコントロールし、迂回させることによって被迎撃率を下げる戦術。",
            "機関砲の散布界を広げることによって敵弾の迎撃率を引き上げる戦術。",
            "艦載機の飛行中編隊を組ませる戦術。","艦載機の飛行中編隊を組ませる戦術。"};
        public static readonly string[] Formations={"逆V字","ダイヤモンド","斜陣","単縦陣"};
        public static string Performance(int id,OwnedItem item)
        {
            if(id<0 || id>=7) throw new ArgumentOutOfRangeException(nameof(id));
            string Value(string key,string range) => item==null ? "（"+range+"）" :
                decimal.Parse(item.performance.Single(p=>p.key==key).value,CultureInfo.InvariantCulture).ToString("0.####",CultureInfo.InvariantCulture);
            switch(id)
            {
                case 0:return "照準距離"+Value("照準距離","0～500")+"U";
                case 1:return "倍率x"+Value("倍率","1.2～10");
                case 2:return "誘導遅延"+Value("誘導遅延","0.8～10")+"秒";
                case 3:return "マウス誘導終了条件（対象までの距離"+Value("マウス誘導接近距離","500～3000")+"以内・発射後"+
                    Value("マウス誘導秒数","2～20")+"秒経過・のうち"+Value("マウス誘導条件数","1～2")+"個を満たす）";
                case 4:return "機関砲の散布界を"+Value("散布界","5～45")+"°増加させる。";
                default:
                    string prefix=id==5 ? "編隊飛行小" : "編隊飛行中";
                    string formation=item==null ? "（"+string.Join("／",Formations)+"）" : Formations[(int)item.Value("陣形")];
                    return "陣形："+formation+"\n配置間隔："+Value("配置間隔","50～400")+"U\n解除条件：（対象までの距離"+
                        Value(prefix+"接近距離","500～3000")+"以内・敵砲弾が隊長機の"+Value(prefix+"保安距離","100～2000")+
                        "U以内に侵入・のうち"+Value(prefix+"条件数","1～2")+"個を満たす）";
            }
        }
        public static string Details(int id,OwnedItem item) => Performance(id,item)+"\n\n"+Descriptions[id];
    }
}
