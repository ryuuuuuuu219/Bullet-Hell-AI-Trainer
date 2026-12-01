using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace StellarSystem
{
    [Serializable] public sealed class CampaignProgressData
    {
        public int version;
        public string[] clearedBases;
        public void Validate()
        {
            string[] allowed={"P1","P2","P4","P5L3","P5L4","P5L5","P6","P6L1","P6L2","P7","PX"};
            if(version!=1 || clearedBases==null || clearedBases.Distinct(StringComparer.Ordinal).Count()!=clearedBases.Length || clearedBases.Any(id=>!allowed.Contains(id)))
                throw new InvalidDataException("Invalid B24 campaign progress/version");
        }
    }
    public sealed class CampaignProgressStore
    {
        static readonly object Gate=new object();
        public static CampaignProgressStore Default=>new CampaignProgressStore(Path.Combine(Application.persistentDataPath,"b24-progress-v1.json"));
        public string PathName{get;}
        public CampaignProgressStore(string path){PathName=Path.GetFullPath(path);}
        public CampaignProgressData Load()
        {
            lock(Gate)
            {
                if(!File.Exists(PathName))return new CampaignProgressData{version=1,clearedBases=Array.Empty<string>()};
                var data=JsonUtility.FromJson<CampaignProgressData>(File.ReadAllText(PathName,Encoding.UTF8));
                if(data==null)throw new InvalidDataException("Empty campaign progress");
                data.Validate();return data;
            }
        }
        public CampaignProgressData MarkCleared(string baseId)
        {
            lock(Gate)
            {
                var data=Load();if(data.clearedBases.Contains(baseId))return data;
                data.clearedBases=data.clearedBases.Append(baseId).OrderBy(id=>id,StringComparer.Ordinal).ToArray();data.Validate();
                Directory.CreateDirectory(Path.GetDirectoryName(PathName));
                string temporary=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    byte[] bytes=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data,true));
                    using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(bytes,0,bytes.Length);file.Flush(true);}
                    if(File.Exists(PathName))File.Replace(temporary,PathName,null);else File.Move(temporary,PathName);
                }
                finally{if(File.Exists(temporary))File.Delete(temporary);}
                return data;
            }
        }
    }
}
