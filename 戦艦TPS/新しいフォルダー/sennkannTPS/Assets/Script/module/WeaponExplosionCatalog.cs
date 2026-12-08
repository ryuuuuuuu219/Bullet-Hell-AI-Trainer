using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace Script
{
    // Import only explosion radii. Other CSV performance columns deliberately remain unused.
    public static class WeaponExplosionCatalog
    {
        static Dictionary<int,double> radii;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()=>radii=null;
        public static double Get(int legacyLocalId)
        {
            if(radii==null)
            {
                var asset=Resources.Load<TextAsset>("WeaponCatalog");
                if(asset==null)throw new InvalidOperationException("WeaponCatalog.csv is missing from Resources");
                radii=Parse(asset.text);
            }
            if(!radii.TryGetValue(legacyLocalId,out double radius))throw new InvalidOperationException("Missing explosion radius for LocalId "+legacyLocalId);
            return radius;
        }
        public static Dictionary<int,double> Parse(string csv)
        {
            var rows=Rows(csv.TrimStart('\ufeff'));var header=rows[0].ConvertAll(value=>value.Trim());
            int id=header.IndexOf("LegacyLocalId"),radius=header.IndexOf("ExplosionRadius");
            if(id<0||radius<0)throw new FormatException("Missing explosion radius headers");
            var result=new Dictionary<int,double>();
            for(int i=1;i<rows.Count;i++)
            {
                var row=rows[i];if(row.Count==1&&string.IsNullOrWhiteSpace(row[0]))continue;
                if(row.Count!=header.Count)throw new FormatException("CSV column count at row "+(i+1));
                if(string.IsNullOrWhiteSpace(row[id]))continue; // Unimplemented weapons, including NA rows.
                if(!int.TryParse(row[id].Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int key)||key<0 ||
                    !double.TryParse(row[radius],NumberStyles.Float,CultureInfo.InvariantCulture,out double value) ||
                    double.IsNaN(value)||double.IsInfinity(value)||value<0||value>float.MaxValue||result.ContainsKey(key))
                    throw new FormatException("Invalid/duplicate explosion radius at row "+(i+1));
                result.Add(key,value);
            }
            return result;
        }
        static List<List<string>> Rows(string csv)
        {
            var rows=new List<List<string>>();var row=new List<string>();var field=new StringBuilder();bool quoted=false;
            for(int i=0;i<csv.Length;i++)
            {
                char c=csv[i];
                if(c=='"')
                {
                    if(quoted&&i+1<csv.Length&&csv[i+1]=='"'){field.Append('"');i++;}
                    else quoted=!quoted;
                }
                else if(!quoted&&(c==','||c=='\n'||c=='\r'))
                {
                    row.Add(field.ToString());field.Clear();
                    if(c!=','){rows.Add(row);row=new List<string>();if(c=='\r'&&i+1<csv.Length&&csv[i+1]=='\n')i++;}
                }
                else field.Append(c);
            }
            if(quoted)throw new FormatException("Unclosed CSV quote");
            if(field.Length>0||row.Count>0){row.Add(field.ToString());rows.Add(row);}
            if(rows.Count==0)throw new FormatException("Empty CSV");return rows;
        }
    }
}
