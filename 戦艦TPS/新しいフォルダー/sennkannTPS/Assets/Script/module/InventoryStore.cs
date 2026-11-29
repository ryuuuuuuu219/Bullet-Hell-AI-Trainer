using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Script
{
    [Serializable] public sealed class InventoryData
    {
        public int version;
        public List<OwnedItem> items = new List<OwnedItem>();
        public List<string> committedBattles = new List<string>();
        public InventoryData Snapshot() => JsonUtility.FromJson<InventoryData>(JsonUtility.ToJson(this));
        public void Validate()
        {
            if(version!=1 || items==null || committedBattles==null || committedBattles.Any(string.IsNullOrWhiteSpace) ||
                committedBattles.Distinct(StringComparer.Ordinal).Count()!=committedBattles.Count) throw new ArgumentException("所持品保存形式が不正です。");
            foreach(var item in items) RewardCatalog.Validate(item);
            if(Enumerable.Range(0,12).Any(f=>!items.Any(i=>i.kind==OwnedItemKind.Equipment && i.family==f)))
                throw new ArgumentException("標準搭載設備の系列が不足しています。");
            var individuals=items.Where(i=>i.kind!=OwnedItemKind.Weapon).ToArray();
            if(individuals.Select(i=>i.instanceId).Distinct(StringComparer.Ordinal).Count()!=individuals.Length) throw new ArgumentException("個体IDが重複しています。");
            var weapons=items.Where(i=>i.kind==OwnedItemKind.Weapon).ToArray();
            if(weapons.Select(i=>i.family+":"+i.catalogId).Distinct().Count()!=weapons.Length) throw new ArgumentException("兵装数量が重複しています。");
            var tactics=items.Where(i=>i.kind==OwnedItemKind.Tactics).ToArray();
            for(int i=0;i<tactics.Length;i++) for(int j=0;j<i;j++) if(tactics[i].SameTactics(tactics[j])) throw new ArgumentException("同一戦術が重複しています。");
        }
        public static InventoryData Initial()
        {
            var data=new InventoryData { version=1 };
            int[] counts={6,4,4,12,4,8}; // Existing local weapon order: cannon, heavy cannon, missile, autocannon, beam, pulse.
            for(int i=0;i<counts.Length;i++) data.items.Add(RewardCatalog.Weapon(i,counts[i]));
            for(int i=0;i<12;i++) data.items.Add(RewardCatalog.Equipment(i));
            return data;
        }
    }
    public sealed class InventoryStore
    {
        private static readonly object Gate=new object();
        public static InventoryStore Default => new InventoryStore(Path.Combine(Application.persistentDataPath,"inventory-v1.json"));
        public string PathName { get; }
        public InventoryStore(string path) { PathName=Path.GetFullPath(path); }
        public InventoryData Load()
        {
            lock(Gate)
            {
                if(!File.Exists(PathName)) { var initial=InventoryData.Initial(); Write(initial); return initial.Snapshot(); }
                var data=JsonUtility.FromJson<InventoryData>(File.ReadAllText(PathName,Encoding.UTF8));
                if(data==null) throw new InvalidDataException("所持品データが空です。");
                data.Validate(); return data;
            }
        }
        private void Write(InventoryData data)
        {
            data.Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(PathName));
            string temporary=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                byte[] bytes=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data,true));
                using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)) { file.Write(bytes,0,bytes.Length); file.Flush(true); }
                if(File.Exists(PathName)) File.Replace(temporary,PathName,null); else File.Move(temporary,PathName);
            }
            finally { if(File.Exists(temporary)) File.Delete(temporary); }
        }
        public bool Commit(string battleId,IReadOnlyList<OwnedItem> rewards)
        {
            if(string.IsNullOrWhiteSpace(battleId) || rewards==null) throw new ArgumentException("報酬確定データが不正です。");
            lock(Gate)
            {
                var data=Load();
                if(data.committedBattles.Contains(battleId)) return true;
                foreach(var source in rewards)
                {
                    RewardCatalog.Validate(source);
                    var item=JsonUtility.FromJson<OwnedItem>(JsonUtility.ToJson(source));
                    if(item.kind==OwnedItemKind.Weapon)
                    {
                        var existing=data.items.FirstOrDefault(i=>i.kind==item.kind && i.family==item.family && i.catalogId==item.catalogId);
                        if(existing!=null) existing.quantity=checked(existing.quantity+item.quantity); else data.items.Add(item);
                    }
                    else if(item.kind!=OwnedItemKind.Tactics || !data.items.Any(i=>i.SameTactics(item))) data.items.Add(item);
                }
                data.committedBattles.Add(battleId); Write(data); return true;
            }
        }
        public static void ApplyEquipment(ShipBuildData build,InventoryData inventory)
        {
            inventory.Validate();
            if(build.equipmentInstanceIds==null || build.equipmentInstanceIds.Length==0)
                build.equipmentInstanceIds=Enumerable.Range(0,12).Select(f=>inventory.items.First(i=>i.kind==OwnedItemKind.Equipment && i.family==f).instanceId).ToArray();
            if(build.equipmentInstanceIds.Length!=12) throw new ArgumentException("設備は12系列を指定してください。");
            var selected=new OwnedItem[12];
            for(int f=0;f<12;f++)
            {
                selected[f]=inventory.items.SingleOrDefault(i=>i.kind==OwnedItemKind.Equipment && i.family==f && i.instanceId==build.equipmentInstanceIds[f]);
                if(selected[f]==null) throw new ArgumentException("未所持の設備を選択しています。");
            }
            build.spreadReduction=-selected[0].Value("spreadCorrection"); build.reloadReduction=-selected[1].Value("reloadCorrection");
            build.aircraftCapacity=(int)selected[2].Value("aircraftCapacity"); build.launchInterval=selected[2].Value("launchInterval");
            build.radarCorrection=selected[3].Value("hitCorrection"); build.barrierRefraction=selected[4].Value("refraction"); build.barrierReduction=selected[4].Value("damageReduction");
            build.baseTurnSpeed=selected[5].Value("turnSpeed"); build.baseSpeed=selected[6].Value("speed");
            build.generatorSpeed=selected[7].Value("speedMultiplier"); build.generatorTurn=selected[7].Value("turnMultiplier");
            build.heatGainReduction=-selected[8].Value("heatCorrection"); build.emGainReduction=-selected[9].Value("emCorrection");
            build.heatCapOffset=selected[10].Value("heatCapOffset"); build.emCapOffset=selected[11].Value("emCapOffset");
        }
        public static void ValidateTactic(ShipBuildData build,InventoryData inventory)
        {
            if(!string.IsNullOrEmpty(build.tacticInstanceId) && !inventory.items.Any(i=>
                i.kind==OwnedItemKind.Tactics && i.instanceId==build.tacticInstanceId))
                throw new ArgumentException("装着する戦術個体を所持していません。建造画面で選択し直してください。");
        }
        public static void ValidateWeapons(ShipBuildData build,InventoryData inventory)
        {
            if(!build.Validate(out string error)) throw new ArgumentException(error);
            foreach(int local in build.weaponIDs.Where(i=>i>=0).Distinct())
            {
                var definition=MvpWeaponCatalog.Get(local);
                int required=build.weaponIDs.Select((id,i)=>id==local ? build.weaponCounts[i] : 0).Sum();
                int owned=inventory.items.Where(i=>i.kind==OwnedItemKind.Weapon && i.family==(int)definition.Family && i.catalogId==definition.CatalogId).Sum(i=>i.quantity);
                if(required>owned) throw new ArgumentException(definition.Name+"の所持数が不足しています。");
            }
        }
    }
}
