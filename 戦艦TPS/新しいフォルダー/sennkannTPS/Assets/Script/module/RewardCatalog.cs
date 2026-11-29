using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Script
{
    [Serializable] public sealed class ItemPerformance
    {
        public string key, value;
        public ItemPerformance(string key, double value) { this.key = key; this.value = RewardRandom.Format(value); }
        public double Number => double.Parse(value, CultureInfo.InvariantCulture);
    }
    public enum OwnedItemKind { Weapon, Equipment, Tactics }
    [Serializable] public sealed class OwnedItem
    {
        public OwnedItemKind kind;
        public int family, catalogId, quantity = 1;
        public string instanceId;
        public List<ItemPerformance> performance = new List<ItemPerformance>();
        public float Value(string key) => (float)performance.Single(p => p.key == key).Number;
        public string PerformanceText => string.Join(",", performance.OrderBy(p => p.key, StringComparer.Ordinal).Select(p => p.key + "=" + p.value));
        public bool SameTactics(OwnedItem other) => kind == OwnedItemKind.Tactics && other.kind == kind &&
            catalogId == other.catalogId && PerformanceText == other.PerformanceText;
    }
    public sealed class EquipmentField
    {
        public readonly string Key;
        public readonly double Mean, Sigma;
        public readonly bool Integer;
        public EquipmentField(string key, double mean, double sigma, bool integer = false)
        { Key = key; Mean = mean; Sigma = sigma; Integer = integer; }
    }
    public static class RewardCatalog
    {
        public static readonly string[] TacticNames={"十字砲火","座標攻撃指示","ミサイル誘導遅延","ミサイルのセミアクティブ誘導","機関砲の拡散","編隊飛行（小隊単位）","編隊飛行（中隊単位）"};
        public static string Name(OwnedItem item)
        {
            if(item.kind==OwnedItemKind.Equipment) return EquipmentNames[item.family];
            if(item.kind==OwnedItemKind.Tactics) return TacticNames[item.catalogId];
            return Enumerable.Range(0,6).Select(MvpWeaponCatalog.Get).Single(w=>(int)w.Family==item.family && w.CatalogId==item.catalogId).Name;
        }
        // Stable inventory family numbers; catalogue ID is 0 within each equipment family.
        public static readonly string[] EquipmentNames = { "発砲遅延装置", "装填装置", "カタパルト", "レーダー", "電磁バリア",
            "バウスラスター", "スラスター", "ジェネレーター", "耐火素材の装甲", "ビームコーティング", "火薬搭載量", "絶縁層" };
        public static readonly EquipmentField[][] EquipmentFields = {
            new[]{new EquipmentField("spreadCorrection",0,-.25)},
            new[]{new EquipmentField("reloadCorrection",0,-.25)},
            new[]{new EquipmentField("aircraftCapacity",0,10,true),new EquipmentField("launchInterval",2,-.475)},
            new[]{new EquipmentField("hitCorrection",1,.25)},
            new[]{new EquipmentField("refraction",.9,-.08),new EquipmentField("damageReduction",0,.249975)},
            new[]{new EquipmentField("turnSpeed",25,50)}, new[]{new EquipmentField("speed",250,187.5)},
            new[]{new EquipmentField("speedMultiplier",1,.65),new EquipmentField("turnMultiplier",1,.16)},
            new[]{new EquipmentField("heatCorrection",0,-.2475)}, new[]{new EquipmentField("emCorrection",0,-.2475)},
            new[]{new EquipmentField("heatCapOffset",0,-12.25)},new[]{new EquipmentField("emCapOffset",0,-12.25)}
        };
        public static readonly string[][] TacticKeys = {
            new[]{"照準距離"},new[]{"倍率"},new[]{"誘導遅延"},
            new[]{"マウス誘導接近距離","マウス誘導秒数","マウス誘導条件数"},new[]{"散布界"},
            new[]{"編隊飛行小接近距離","編隊飛行小保安距離","編隊飛行小条件数","陣形","配置間隔"},
            new[]{"編隊飛行中接近距離","編隊飛行中保安距離","編隊飛行中条件数","陣形","配置間隔"}
        };
        public static OwnedItem Weapon(int localId, int quantity = 1)
        {
            var definition = MvpWeaponCatalog.Get(localId);
            return new OwnedItem { kind = OwnedItemKind.Weapon, family = (int)definition.Family, catalogId = definition.CatalogId, quantity = quantity };
        }
        public static OwnedItem Equipment(int family, RewardRandom random = null, int difficulty = 1)
        {
            if (family < 0 || family >= EquipmentFields.Length) throw new ArgumentOutOfRangeException(nameof(family));
            var item = new OwnedItem { kind = OwnedItemKind.Equipment, family = family, instanceId = Guid.NewGuid().ToString("N") };
            foreach (var field in EquipmentFields[family])
                item.performance.Add(new ItemPerformance(field.Key, random == null ? field.Mean : random.Equipment(field.Mean, field.Sigma, difficulty, field.Integer)));
            return item;
        }
        public static OwnedItem Tactics(int id, RewardRandom random)
        {
            if (id < 0 || id > 6) throw new ArgumentOutOfRangeException(nameof(id));
            double[] values;
            switch (id)
            {
                case 0: values = new[]{random.Uniform(0,500)}; break;
                case 1: values = new[]{Math.Max(1.2,Math.Min(10,1.2+3*random.Normal()))}; break;
                case 2: values = new[]{random.Uniform(.8,10)}; break;
                case 3: values = new[]{random.Uniform(500,3000),random.Uniform(2,20),(double)(1+(int)(random.Unit()*2))}; break;
                case 4: values = new[]{random.Uniform(5,45)}; break;
                default: values = new[]{random.Uniform(500,3000),random.Uniform(100,2000),(double)(1+(int)(random.Unit()*2)),
                    (double)(int)(random.Unit()*4),random.Uniform(50,400)}; break;
            }
            var item = new OwnedItem { kind = OwnedItemKind.Tactics, catalogId = id, instanceId = Guid.NewGuid().ToString("N") };
            for (int i=0;i<values.Length;i++) item.performance.Add(new ItemPerformance(TacticKeys[id][i],values[i]));
            return item;
        }
        public static void Validate(OwnedItem item)
        {
            if (item == null || !Enum.IsDefined(typeof(OwnedItemKind),item.kind) || item.quantity < 1 || item.performance == null)
                throw new ArgumentException("所持品データが不正です。");
            if (item.kind == OwnedItemKind.Weapon)
            {
                if (!Enumerable.Range(0,6).Any(i => { var w=MvpWeaponCatalog.Get(i); return (int)w.Family==item.family && w.CatalogId==item.catalogId; }) || item.performance.Count != 0)
                    throw new ArgumentException("兵装カタログIDが不正です。");
                return;
            }
            if (item.quantity != 1 || string.IsNullOrWhiteSpace(item.instanceId)) throw new ArgumentException("個体IDが必要です。");
            string[] keys;
            if (item.kind == OwnedItemKind.Equipment)
            {
                if (item.family < 0 || item.family >= 12 || item.catalogId != 0) throw new ArgumentException("設備IDが不正です。");
                keys = EquipmentFields[item.family].Select(f=>f.Key).ToArray();
            }
            else
            {
                if (item.family != 0 || item.catalogId < 0 || item.catalogId >= 7) throw new ArgumentException("戦術IDが不正です。");
                keys = TacticKeys[item.catalogId];
            }
            if (item.performance.Any(p=>p==null || p.key==null || p.value==null) ||
                !item.performance.Select(p=>p.key).OrderBy(k=>k,StringComparer.Ordinal).SequenceEqual(keys.OrderBy(k=>k,StringComparer.Ordinal)))
                throw new ArgumentException("性能キーが不正です。");
            foreach(var value in item.performance)
                if (!decimal.TryParse(value.value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal parsed) ||
                    decimal.Truncate(parsed*10000m)/10000m!=parsed || parsed.ToString("0.0000",CultureInfo.InvariantCulture)!=value.value)
                    throw new ArgumentException("性能の保存精度が不正です。");
            if (item.kind == OwnedItemKind.Equipment) foreach(var field in EquipmentFields[item.family])
            {
                double value=item.performance.Single(p=>p.key==field.Key).Number;
                double a=field.Mean, b=field.Mean+4*field.Sigma;
                if(value < Math.Min(a,b)-.0000001 || value > Math.Max(a,b)+.0000001 || (field.Integer && value!=Math.Truncate(value)))
                    throw new ArgumentException("設備性能が定義範囲外です。");
            }
            if(item.kind == OwnedItemKind.Tactics)
            {
                double[][] lower={new[]{0d},new[]{1.2},new[]{.8},new[]{500d,2,1},new[]{5d},new[]{500d,100,1,0,50},new[]{500d,100,1,0,50}};
                double[][] upper={new[]{500d},new[]{10d},new[]{10d},new[]{3000d,20,2},new[]{45d},new[]{3000d,2000,2,3,400},new[]{3000d,2000,2,3,400}};
                for(int i=0;i<keys.Length;i++)
                {
                    double value=item.performance.Single(p=>p.key==keys[i]).Number;
                    if(value<lower[item.catalogId][i] || value>upper[item.catalogId][i] ||
                        ((keys[i].EndsWith("条件数",StringComparison.Ordinal)||keys[i]=="陣形") && value!=Math.Truncate(value)))
                        throw new ArgumentException("戦術性能が定義範囲外です。");
                }
            }
        }
    }
    [Serializable] public sealed class BattleRewardRules
    {
        public int difficulty = 1;
        public bool stageClear;
        public float[] dropweight = { 1,.2f,0,0,0,0,0 };
        public void Validate()
        {
            RewardRandom.DifficultyScale(difficulty);
            if (dropweight == null || dropweight.Length != 7 || dropweight.Any(v=>float.IsNaN(v)||float.IsInfinity(v)||v<0) || dropweight.Sum(v=>(double)v)<=0)
                throw new ArgumentException("戦術重みは7要素・非負有限値・合計が正である必要があります。");
        }
        public OwnedItem RollTactics(RewardRandom random)
        {
            Validate(); double draw=random.Unit()*dropweight.Sum(v=>(double)v);
            for(int i=0;i<7;i++) { if(draw<dropweight[i]) return RewardCatalog.Tactics(i,random); draw-=dropweight[i]; }
            throw new InvalidOperationException("戦術の重み選択に失敗しました。");
        }
    }
}
