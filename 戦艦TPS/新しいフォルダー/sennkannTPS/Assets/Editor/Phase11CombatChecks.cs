using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEngine;

// Controlled firing comparison followed by untouched AI duels. Does not alter catalogue or saves.
public static class Phase11CombatChecks
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags StaticHidden = BindingFlags.Static | BindingFlags.NonPublic;
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Hidden).Invoke(o,args);
    static object Weapon(BattleshipSection s) => typeof(BattleshipSection).GetProperty("ConstructionWeapon",Hidden).GetValue(s);
    static void Check(bool b,string message) { if(!b) throw new Exception(message); }
    static string N(double n) => n.ToString("0.###",CultureInfo.InvariantCulture);
    static readonly List<string> report = new List<string>();
    static DuelSandbox duel;
    static int trial;
    static bool matrixDone;
    static float wallStart;
    static int fires, ignitions, fireTicks;
    static readonly HashSet<BattleshipInstance> burning = new HashSet<BattleshipInstance>();
    static string Output => Path.GetFullPath("../Phase11CombatResults.md");
    public static void RunInPlayMode()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        SessionState.SetBool("Phase11Combat.Pending",true); Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update -= Tick;
        if(SessionState.GetBool("Phase11Combat.Pending",false)) EditorApplication.update += Tick;
    }
    static void Finish(int code)
    {
        File.WriteAllLines(Output,report);
        SessionState.SetBool("Phase11Combat.Pending",false); EditorApplication.update -= Tick;
        EditorApplication.Exit(code);
    }
    static void Tick()
    {
        EditorApplication.isPaused=false; Application.runInBackground=true; EditorApplication.QueuePlayerLoopUpdate();
        if(!Application.isPlaying || Time.frameCount<3) return;
        try
        {
            if(!matrixDone)
            {
                Matrix(); matrixDone=true; StartDuel(); return;
            }
            foreach(var ship in new[]{duel.PlayerShip,duel.EnemyShip})
                if(ship.FireActive && burning.Add(ship))
                {
                    fires++; report.Add($"- trial {trial}, t={N(duel.Elapsed)}: {ship.name} 火災発動、熱量={N(ship.HeatAccumulation)}");
                }
            Check(Time.realtimeSinceStartup-wallStart<240,"natural duel wall timeout");
            if(duel.Result==DuelResult.Running && duel.Elapsed<180) return;
            report.Add($"- trial {trial}: {duel.Result}, {N(duel.Elapsed)}秒、コアHP={N(duel.PlayerShip.CoreHealth)}/{N(duel.EnemyShip.CoreHealth)}、残存砲塔={duel.PlayerShip.LivingTurretCount}/{duel.EnemyShip.LivingTurretCount}");
            if(++trial<3) { StartDuel(); return; }
            report.Add($"\n火災発動艦数={fires}、生存中の火災tick={fireTicks}、引火成功抽選={ignitions}。");
            Check(fires>0 && fireTicks>0 && ignitions>0,"natural fire and ignition observed");
            Debug.Log($"PHASE11_COMBAT_PASS: 114 firing conditions; natural fire={fires}, ticks={fireTicks}, ignitions={ignitions}; {Output}");
            Finish(0);
        }
        catch(Exception e) { report.Add("\nFAILED: "+e); Debug.LogException(e); Finish(1); }
    }
    static void StartDuel()
    {
        if(duel==null) duel=new GameObject("Phase11 natural duels").AddComponent<DuelSandbox>();
        var a=DuelSandbox.TestDesign(); a.referenceSections=18; a.weaponCounts=new[]{0,16,0,0,0,0,0};
        a.coreHPSettingID=10; a.seed=trial;
        var b=a.Snapshot(); b.seed=trial+10;
        Check(duel.Configure(a,b,AIType.BS,AIType.BS,out string error),error);
        UnityEngine.Random.InitState(1100+trial);
        duel.Restart(true); burning.Clear();
        foreach(var ship in new[]{duel.PlayerShip,duel.EnemyShip}) ObserveIgnition(ship);
        Time.timeScale=1; Time.captureDeltaTime=1f/30; wallStart=Time.realtimeSinceStartup;
    }
    static int PowderCount(BattleshipInstance ship) => ship.GetComponentsInChildren<BattleshipSection>()
        .Count(s=>s.IsAttached && s.CurrentHealth>0 && s.Role==BattleshipSectionRole.Turret && s.CannonMode==CannonMode.Powder &&
            Weapon(s)!=null && new[]{0,1,3}.Contains(((MvpWeaponDefinition)Weapon(s).GetType().GetField("Definition").GetValue(Weapon(s))).LocalId));
    static void ObserveIgnition(BattleshipInstance ship)
    {
        var field=typeof(BattleshipInstance).GetField("IgnitionRoll",Hidden);
        var original=(Func<float>)field.GetValue(ship); int index=0,count=0;
        field.SetValue(ship,(Func<float>)(()=>
        {
            if(index==0) { count=PowderCount(ship); fireTicks++; }
            float value=original(); // Observe the original random sample, never force success or add samples.
            bool magazine=index==count; float threshold=magazine?count*.005f:.02f;
            if(value<threshold)
            {
                ignitions++; report.Add($"- trial {trial}, t={N(duel.Elapsed)}: {ship.name} {(magazine?"弾薬庫":"即席弾")}引火、乱数={N(value)}、閾値={N(threshold)}");
            }
            if(++index>count) index=0;
            return value;
        }));
    }
    static void Matrix()
    {
        report.Add("# 工程11 射撃経路比較・自然戦闘記録");
        report.Add("\n比較試験：カタログ初期値で建造した砲塔から実際のFire経路で1発発射。標的は静止艦の装甲区画1枚（HP200、厚さ25、正面100U四方の試験コライダー）。他区画のコライダーは無効化し、装甲種とバリア有無だけを比較。発射点は標的の左1000U、照準は区画中心、各条件で乱数1100を再設定。飛翔は最大6秒、ビームは全照射時間。プラズマの散乱は既定値を維持。勝率や艦全体の優劣を表す試験ではない。");
        report.Add("\nバリアは既存初期値（進入時10%、退出時軽減なし、各弾種倍率1の仮値）。回避・命中係数は既存値を使用。熱量/EMは時間減衰前の付与量。装甲厚は最後の直撃判定値で、爆風のみの損傷では0になる場合がある。");
        CombatHitChecks.Run();
        report.Add("\n1000Uの90条件に加え、プラズマの着弾効果を250Uの24条件で補足する。バリア基準区画24の試験は内側から発射。追加の基準区画1の試験だけ半径を150Uに制限し外側から発射する（検証用設定であり既定値の変更ではない）。単発の散乱結果を命中率として扱わない。\n");
        report.Add("\n|兵装ID|弾種|距離U|バリア基準区画|装甲|バリア|装甲損傷|熱量|EM|最終実効厚|\n|---|---|---:|---:|---|---|---:|---:|---:|---:|");
        var mat=new Material(Shader.Find("Battleship/TilingTest"));
        var oldRandom=UnityEngine.Random.state;
        try
        {
            foreach(int id in new[]{1,2,4,5})
            foreach(BattleshipProjectile.Affect affect in Enum.GetValues(typeof(BattleshipProjectile.Affect)))
            {
                bool energy=(int)affect>=6;
                if(id==1 && energy || id==2 && affect!=BattleshipProjectile.Affect.HE || id>=4 && !energy) continue;
                foreach(ArmorMode mode in Enum.GetValues(typeof(ArmorMode)))
                foreach(bool barrier in new[]{false,true}) Row(mat,id,affect,mode,barrier);
            }
            foreach(int id in new[]{4,5})
            foreach(ArmorMode mode in Enum.GetValues(typeof(ArmorMode)))
            foreach(bool barrier in new[]{false,true})
            foreach(int reference in new[]{24,1}) Row(mat,id,BattleshipProjectile.Affect.Plasma,mode,barrier,250,reference);
        }
        finally { UnityEngine.Random.state=oldRandom; UnityEngine.Object.DestroyImmediate(mat); }
        report.Add("\n## 自然戦闘\n大口径装薬砲16区画＋装甲2区画、コアHP50000（既存建造選択値）、AP、双方BS。建造seedは0/10、1/11、2/12、Unity乱数seedは1100～1102。兵装威力・装填・属性・引火確率は変更せず、初期熱量も付与しない。抽選ラッパーは元の乱数をそのまま返す。各試行は決着または180秒で記録。高耐久・多砲塔の状態異常観測用条件であり標準艦の代表値ではない。\n");
        File.WriteAllLines(Output,report);
        Debug.Log("PHASE11_MATRIX_PASS: 114 controlled firing conditions");
    }
    static void Row(Material mat,int id,BattleshipProjectile.Affect affect,ArmorMode mode,bool barrier,float distance=1000,int reference=24)
    {
        UnityEngine.Random.InitState(1100);
        var data=DuelSandbox.TestDesign(); data.weaponCounts=new int[7]; data.weaponCounts[id]=4;
        var source=ShipBuilder.Build(data,mat,new Vector2(-1000,0),0,true,false,true);
        var targetData=DuelSandbox.TestDesign(); targetData.armor[0].hpSettingID=4;
        var target=ShipBuilder.Build(targetData,mat,Vector2.zero,0,false,false,true);
        var shots=new GameObject("Matrix shots");
        try
        {
            var armor=target.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Armor);
            foreach(var part in target.GetComponentsInChildren<BattleshipSection>()) part.GetComponent<Collider2D>().enabled=part==armor;
            armor.transform.localPosition=Vector3.zero; armor.transform.localRotation=Quaternion.identity;
            armor.GetComponent<PolygonCollider2D>().SetPath(0,new[]{new Vector2(-50,-50),new Vector2(50,-50),new Vector2(50,50),new Vector2(-50,50)});
            armor.Mode=mode; armor.ArmorThickness=25; target.barrierEnabled=barrier; target.barrierReferenceSections=reference;
            var mount=source.GetComponentsInChildren<BattleshipSection>().First(s=>s.Role==BattleshipSectionRole.Turret);
            source.transform.position+=(Vector3)(armor.WorldCenter-Vector2.right*distance-mount.FiringPosition);
            if(distance<1000) Check((Vector2.Distance(mount.FiringPosition,target.CorePosition)>target.BarrierRadius)==(reference==1),"plasma start inside/outside barrier");
            var weapon=Weapon(mount);
            if(id>=4) typeof(MvpWeaponCatalog).GetMethod("ApplyBeamAmmo",StaticHidden).Invoke(null,new[]{weapon,(object)affect});
            else weapon.GetType().GetField("Affect").SetValue(weapon,affect);
            Physics2D.SyncTransforms();
            typeof(BattleshipProjectile).GetMethod("Fire",StaticHidden).Invoke(null,new object[]{mount,weapon,Vector2.right,(Vector2?)armor.WorldCenter,shots.transform});
            var shot=shots.transform.GetChild(0).gameObject;
            var beam=shot.GetComponent<ProtectionTestProjectile>(); var bullet=shot.GetComponent<BattleshipProjectile>();
            for(int step=0;step<300;step++)
            {
                if(beam!=null) Call(beam,"SimulateStep",.02f);
                else Call(bullet,"Advance",.02f);
            }
            double damage=armor.MaximumHealth-armor.CurrentHealth;
            Check(!double.IsNaN(damage) && damage>=0 && damage<=armor.MaximumHealth,"valid damage");
            report.Add($"|{id}|{affect}|{N(distance)}|{reference}|{mode}|{barrier}|{N(damage)}|{N(target.HeatAccumulation)}|{N(target.EmAccumulation)}|{N(armor.LastEffectiveArmor)}|");
            if(affect!=BattleshipProjectile.Affect.Plasma)
            {
                double expected=id==2?200:50;
                if(affect==BattleshipProjectile.Affect.HEAT) expected=mode==ArmorMode.ERA?100:150;
                if(affect==BattleshipProjectile.Affect.HESH) expected=75;
                if(id>=4) expected=affect==BattleshipProjectile.Affect.Electron?0:id==4?200:affect==BattleshipProjectile.Affect.Photon?20:40;
                if(id>=4 && barrier) expected*=.9;
                Check(Math.Abs(damage-expected)<.01,$"matrix damage: {id}/{affect}/{mode}/{barrier}: {damage} != {expected}");
            }
            // Barrier refraction can turn a near plasma hit into a miss; do not require a hit there.
            else if(distance<1000 && reference==24) Check(damage>0,"near plasma actually hit");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(shots); UnityEngine.Object.DestroyImmediate(source.gameObject); UnityEngine.Object.DestroyImmediate(target.gameObject);
            foreach(var effect in UnityEngine.Object.FindObjectsByType<ExplosionEffect>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(effect.gameObject);
        }
    }
}
