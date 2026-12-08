using System;

namespace Script
{
    // Serialized armor mode numbers remain stable; only their defense semantics change.
    public static class ArmorV3
    {
        public static string Name(ArmorMode mode) => mode == ArmorMode.Basic ? "減算装甲" :
            mode == ArmorMode.ERA ? "乗算装甲" : "指数装甲";
        public static int NormalizeLevel(int level)
        {
            if(level==0)return 1; // Older saves have no level field.
            if(level<1 || level>2)throw new ArgumentOutOfRangeException(nameof(level));
            return level;
        }
        public static double Coefficient(ArmorMode mode,int level)
        {
            level=NormalizeLevel(level);
            switch(mode)
            {
                case ArmorMode.Basic:return level==1?50:100;
                case ArmorMode.ERA:return level==1?.8:.75;
                case ArmorMode.AntiEM:return level==1?.99:.98;
                default:throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
        public static double Apply(double power,ArmorMode mode,int level,
            BattleshipProjectile.Affect affect,bool firstContact,double normalAngleDegrees)
        {
            if(double.IsNaN(power)||double.IsInfinity(power)||power<0)throw new ArgumentOutOfRangeException(nameof(power));
            double value=Coefficient(mode,level);
            if(affect==BattleshipProjectile.Affect.HEAT)
            {
                double factor=Math.Sin(Math.Max(0,Math.Min(90,normalAngleDegrees))*Math.PI/180);
                value=mode==ArmorMode.Basic?value*factor:Math.Pow(value,factor);
            }
            else if(affect==BattleshipProjectile.Affect.HESH)
                value=mode==ArmorMode.Basic?-value:mode==ArmorMode.ERA?1/value:value;
            else if(affect==BattleshipProjectile.Affect.APC || affect==BattleshipProjectile.Affect.Neutron ||
                (affect==BattleshipProjectile.Affect.APCR && firstContact))
                value=mode==ArmorMode.Basic?value/10:Math.Sqrt(value);
            return mode==ArmorMode.Basic?power-value:mode==ArmorMode.ERA?power*value:Math.Pow(power,value);
        }
    }
}
