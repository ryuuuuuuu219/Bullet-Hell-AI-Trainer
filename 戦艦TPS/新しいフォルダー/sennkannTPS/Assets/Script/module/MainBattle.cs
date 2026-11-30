using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Script
{
    [Serializable] public sealed class RetreatShipResult
    { public string formationId,instanceId; public float coreHpRatio; }
    [Serializable] public sealed partial class MainBattleResult
    {
        public string battleId,stageId,reason,rewardSummary;
        public BattleOutcome outcome;
        public bool returnToBase,fullyRecovered=true;
        public RetreatShipResult[] retreatingShips;
        public ShipDamageState playerDamage;
        public MainBattleResult Snapshot()=>JsonUtility.FromJson<MainBattleResult>(JsonUtility.ToJson(this));
    }

    [DefaultExecutionOrder(60)]
    public sealed partial class MainBattle : MonoBehaviour
    {
        public BattleshipInstance Player { get; private set; }
        public ResolvedStageFormation Formation { get; private set; }
        public MainBattleResult Result => result?.Snapshot();
        public float RetreatSeconds { get; private set; }
        public bool RetreatHeld { get; set; }
        public float FadeSeconds=1;
        public bool AutoReturn=true;
        public bool RewardsSettled=>rewards!=null && rewards.Finished;
        StageData stage;
        bool encounter;
        MainBattleResult result;
        GameObject round,bullets;
        Material material;
        InventoryStore store;
        RewardRandom random;
        BattleRewardSession<OwnedItem> rewards;
        readonly Dictionary<string,ShipBuildData> enemyBuilds=new Dictionary<string,ShipBuildData>();
        readonly List<RetreatShipResult> retreating=new List<RetreatShipResult>();
        bool enemiesRetreating,returned;
        float fade;
        string rewardError;
        BattleshipSection[] mounts;
        Camera view;
        public static void ValidateStage(StageData value)
        {
            value.Validate();
            if(value.halfExtent!=30000)
                throw new ArgumentException("主戦闘の領域・惑星設定が不正です。");
        }
        public static void ValidateEncounterStage(StageData value)
        {
            value.Validate();
            if(value.halfExtent!=2500 || !value.playerPosition.Equals(Vector2.zero) || value.playerHeading!=0)
                throw new ArgumentException("道中戦闘は5,000 U領域・原点・右向き開始です。");
        }
        public void Initialize(StageData source,ShipBuildData build,InventoryStore inventory=null,RewardRandom draws=null,
            bool isEncounter=false,ShipDamageState playerDamage=null)
        {
            if(isEncounter) ValidateEncounterStage(source); else ValidateStage(source);
            encounter=isEncounter;
            store=inventory ?? InventoryStore.Default; var owned=store.Load();
            build=build.Snapshot(); InventoryStore.ApplyEquipment(build,owned); InventoryStore.ValidateWeapons(build,owned); InventoryStore.ValidateTactic(build,owned);
            stage=Instantiate(source); stage.formation=Instantiate(source.formation);
            random=draws ?? new RewardRandom(new System.Random());
            battleId=Guid.NewGuid().ToString("N"); rewards=new BattleRewardSession<OwnedItem>(battleId,random);
            material=new Material(Shader.Find("Battleship/TilingTest"));
            round=new GameObject("Main battle round"); round.transform.SetParent(transform);
            bullets=new GameObject("Main battle projectiles"); bullets.transform.SetParent(round.transform);
            Player=ShipBuilder.Build(build,material,stage.playerPosition,stage.playerHeading,true,true); Player.transform.SetParent(round.transform);
            Player.RestoreDamage(playerDamage);
            Formation=StageFormationRuntime.Spawn(stage,Player,material); Formation.Root.transform.SetParent(round.transform);
            for(int i=0;i<stage.formation.ships.Length;i++) enemyBuilds.Add(stage.formation.ships[i].instanceId,
                stage.formation.presets.Single(p=>p.shipType==stage.formation.shipTypes[i]).Resolve());
            foreach(var pair in Formation.Ships)
            {
                var ship=pair.Value; var motor=ship.GetComponent<ShipMovement>();
                motor.planets=(PlanetStageSettings[])stage.planets.Clone(); motor.halfExtent=stage.halfExtent;
                ship.GetComponent<ShipFiringAI>().ProjectileRoot=bullets.transform;
                if(pair.Key!="player") { string id=pair.Key; motor.BoundaryExited+=()=>Leave(id); }
            }
            mounts=Player.GetComponentsInChildren<BattleshipSection>(); view=Camera.main; ApplyAmmo();
            foreach(var mount in mounts) mount.ManualMissileTarget=Formation.VictoryTargets[0].GetComponent<WeaponTarget>();
            for(int i=0;i<stage.planets.Length;i++)
                DrawCircle("Planet "+i,stage.planets[i].center,stage.planets[i].radius,new Color(.3f,.5f,1),
                    (int)Math.Min(16384,Math.Max(128,Math.Ceiling(Math.PI/(2*Math.Asin(Math.Sqrt(.5/Math.Max(1,stage.planets[i].radius))))))));
            var border=new GameObject("Battle boundary").AddComponent<LineRenderer>(); border.transform.SetParent(round.transform); border.sharedMaterial=material;
            border.loop=true; border.positionCount=4; border.widthMultiplier=encounter ? 10 : 100; border.startColor=border.endColor=Color.gray;
            border.SetPositions(new[]{new Vector3(-stage.halfExtent,-stage.halfExtent),new Vector3(stage.halfExtent,-stage.halfExtent),new Vector3(stage.halfExtent,stage.halfExtent),new Vector3(-stage.halfExtent,stage.halfExtent)});
        }
        string battleId;
        void DrawCircle(string title,Vector2 center,float radius,Color color,int count)
        {
            var line=new GameObject(title).AddComponent<LineRenderer>(); line.transform.SetParent(round.transform); line.sharedMaterial=material;
            line.loop=true; line.positionCount=count; line.widthMultiplier=100; line.startColor=line.endColor=color;
            for(int i=0;i<count;i++) { float a=i*Mathf.PI*2/count; line.SetPosition(i,center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius); }
        }
        static bool Present(GameObject target)=>target!=null && target.activeInHierarchy && target.GetComponent<BattleshipInstance>().IsAlive;
        void Leave(string id)
        {
            var ship=Formation.Ships[id];
            if(!ship.IsAlive || retreating.Any(s=>s.instanceId==id)) return;
            retreating.Add(new RetreatShipResult {formationId=Formation.FormationId,instanceId=id,coreHpRatio=(float)(ship.CoreHealth/ship.CoreHealthLimit)});
            ship.gameObject.SetActive(false);
        }
        void ObserveDrops()
        {
            foreach(var pair in enemyBuilds)
            {
                var ship=Formation.Ships[pair.Key]; if(ship!=null && ship.CoreHealth>0) continue;
                var design=pair.Value;
                rewards.OnEnemyDefeated(pair.Key,true,()=> {
                    var weapons=design.weaponIDs.Where((id,i)=>id>=0 && design.weaponCounts[i]>0).Distinct().ToArray();
                    if(weapons.Length==0) throw new InvalidOperationException("撃破敵の兵装候補がありません。");
                    return RewardCatalog.Weapon(weapons[(int)(random.Unit()*weapons.Length)]);
                },()=>RewardCatalog.Equipment((int)(random.Unit()*12),random,stage.difficulty));
            }
        }
        public void Tick(float dt)
        {
            if(stage==null || dt<0 || !StageData.Finite(dt)) return;
            if(result!=null)
            {
                if(!Settle()) return;
                fade+=dt;
                if(AutoReturn && fade>=FadeSeconds) ReturnToMap();
                return;
            }
            ObserveDrops();
            if(Formation.ProtectionTargets.Length>0 && !Formation.ProtectionTargets.Any(Present)) Complete(BattleOutcome.Defeat,"護衛対象全滅");
            else if(Player==null || Player.CoreHealth<=0) Complete(BattleOutcome.Defeat,"沈没");
            else if(Player.IsNeutralized) Complete(BattleOutcome.Defeat,"無力化");
            else if(!Formation.VictoryTargets.Any(Present)) Complete(BattleOutcome.Victory,"攻撃対象クリア");
            if(result!=null) return;
            if(!enemiesRetreating)
            {
                var flags=Formation.Flagships.Where(Present).Select(g=>g.GetComponent<BattleshipInstance>()).ToArray();
                enemiesRetreating=flags.Length<=stage.retreatFlagshipCount && flags.Any(s=>s.CoreHealth<=s.CoreHealthLimit*stage.retreatHpRatio);
                if(enemiesRetreating) foreach(var ship in Formation.Ships.Where(p=>p.Key!="player").Select(p=>p.Value))
                { ship.GetComponent<ShipSteeringAI>().enabled=false; ship.GetComponent<ShipMovement>().exitAtBoundary=true; }
            }
            if(enemiesRetreating) foreach(var ship in Formation.Ships.Where(p=>p.Key!="player" && Present(p.Value.gameObject)).Select(p=>p.Value))
            {
                var motor=ship.GetComponent<ShipMovement>(); motor.SetThrottle(ShipThrottle.AheadFull);
                float desired=Mathf.Atan2(stage.retreatDirection.y,stage.retreatDirection.x)*Mathf.Rad2Deg;
                motor.TurnInput=Mathf.Clamp(Mathf.DeltaAngle(ship.transform.eulerAngles.z+90,desired)/Mathf.Max(.001f,motor.EffectiveMaximumTurnSpeed*Mathf.Max(.001f,dt)),-1,1);
            }
            RetreatSeconds=RetreatHeld ? RetreatSeconds+dt : 0;
            if(RetreatSeconds>=10) Complete(BattleOutcome.Retreat,"プレイヤー撤退");
        }
        void Complete(BattleOutcome outcome,string reason)
        {
            result=new MainBattleResult {battleId=battleId,stageId=stage.stageId,outcome=outcome,reason=reason,
                returnToBase=outcome==BattleOutcome.Defeat || outcome==BattleOutcome.Retreat,retreatingShips=retreating.ToArray(),
                fullyRecovered=!encounter || outcome!=BattleOutcome.Victory,
                playerDamage=encounter && outcome==BattleOutcome.Victory ? Player.CaptureDamage() : null};
            foreach(var component in round.GetComponentsInChildren<MonoBehaviour>()) component.enabled=false;
            bullets.SetActive(false); Settle();
        }
        bool Settle()
        {
            if(rewards.Finished) return true;
            try
            {
                var reason=result.outcome==BattleOutcome.Victory ? RewardBattleEnd.Victory : result.outcome==BattleOutcome.Retreat ? RewardBattleEnd.Retreat :
                    result.reason=="沈没" ? RewardBattleEnd.Sunk : result.reason=="護衛対象全滅" ? RewardBattleEnd.EscortLost : RewardBattleEnd.Neutralized;
                bool ok=rewards.Finish(reason,true,false,()=>new BattleRewardRules {dropweight=stage.dropweight}.RollTactics(random),(id,items)=> {
                    bool saved=store.Commit(id,items); if(saved) result.rewardSummary=items.Count==0 ? "獲得品なし" : string.Join("、",items.Select(RewardCatalog.Name)); return saved; });
                rewardError=ok ? null : "報酬保存に失敗しました。"; return ok;
            }
            catch(Exception ex) { rewardError=ex.Message; return false; }
        }
        public void ReturnToMap() { if(result==null || returned || !Settle()) return; returned=true; MainBattleTransition.Return(this,result); }
        void Update()
        {
            Tick(Time.deltaTime); if(result!=null || mounts==null) return;
            Vector2? aim=null; var mouse=Mouse.current;
            if(mouse!=null && mouse.leftButton.isPressed && view!=null)
            { var p=mouse.position.ReadValue(); if(!new Rect(10,10,400,150).Contains(new Vector2(p.x,Screen.height-p.y)) && !AmmoRect.Contains(new Vector2(p.x,Screen.height-p.y))) aim=(Vector2)view.ScreenToWorldPoint(new Vector3(p.x,p.y,-view.transform.position.z)); }
            foreach(var mount in mounts) if(mount!=null) mount.TickManualWeapon(Time.deltaTime,aim,bullets.transform);
        }
        void LateUpdate()
        {
            if(view==null || Player==null) return;
            view.transform.position=new Vector3(Player.transform.position.x,Player.transform.position.y,-10);
            if(Mouse.current!=null) view.orthographicSize=Mathf.Clamp(view.orthographicSize-Mouse.current.scroll.ReadValue().y*10,encounter ? 250 : 1000,encounter ? 2500 : 30000);
        }
        void OnGUI()
        {
            if(stage==null) return;
            GUILayout.BeginArea(new Rect(10,10,400,150),GUI.skin.box);
            GUILayout.Label(stage.stageId+" 主戦闘 / "+(result?.reason ?? "戦闘中"));
            if(result==null)
            {
                RetreatHeld=GUILayout.RepeatButton("撤退（長押し10秒）");
                var rect=GUILayoutUtility.GetRect(360,12); GUI.Box(rect,""); GUI.DrawTexture(new Rect(rect.x,rect.y,rect.width*Mathf.Clamp01(RetreatSeconds/10),rect.height),Texture2D.whiteTexture);
                GUILayout.Label($"自艦HP {Player.CoreHealth:F0}/{Player.CoreHealthLimit:F0}　残存攻撃対象 {Formation.VictoryTargets.Count(Present)}");
                GUILayout.Label("W/S：速度　A/D：旋回　左クリック：射撃\nホイール：ズーム");
            }
            if(rewardError!=null) { GUILayout.Label(rewardError); if(GUILayout.Button("報酬保存を再試行")) Settle(); }
            GUILayout.EndArea();
            if(result==null) DrawAmmo();
            if(result!=null && RewardsSettled) { var color=GUI.color; GUI.color=new Color(0,0,0,Mathf.Clamp01(fade/Mathf.Max(.01f,FadeSeconds))); GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture); GUI.color=color; }
        }
        void OnDestroy() { if(material!=null) Destroy(material); if(stage!=null) { Destroy(stage.formation); Destroy(stage); } }
    }
}
