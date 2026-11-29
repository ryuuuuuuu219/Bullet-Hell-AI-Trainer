using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Script
{
    public enum BattleOutcome { Victory, Defeat, Cancelled, Retreat }

    [Serializable]
    public sealed class BattleStartData
    {
        public string encounterId;
        public ShipBuildData player, enemy;
        public AIType playerAI = AIType.BS, enemyAI = AIType.BS;
        public bool automaticPlayer;
        public BattleRewardRules rewards;
        public bool automaticPlacement = true;
        public Vector2 playerPosition = new Vector2(-1200, 0), enemyPosition = new Vector2(1200, 0);
        public float playerHeading = 0, enemyHeading = 180;

        public BattleStartData Snapshot() => JsonUtility.FromJson<BattleStartData>(JsonUtility.ToJson(this));
        public bool Validate(out string error)
        {
            error = null;
            try { rewards?.Validate(); } catch(Exception ex) { error=ex.Message; return false; }
            if (string.IsNullOrWhiteSpace(encounterId) || player == null || enemy == null)
            { error = "戦闘IDと両艦の建造データが必要です。"; return false; }
            if (!player.TryCreateConstructionSnapshot(out _, out error) || !enemy.TryCreateConstructionSnapshot(out _, out error)) return false;
            if (!Enum.IsDefined(typeof(AIType), playerAI) || !Enum.IsDefined(typeof(AIType), enemyAI) || playerAI == AIType.DF || enemyAI == AIType.DF)
            { error = "試験戦闘には護衛艦を必要としないAIを指定してください。"; return false; }
            foreach (float value in new[] {playerPosition.x, playerPosition.y, enemyPosition.x, enemyPosition.y, playerHeading, enemyHeading})
                if (float.IsNaN(value) || float.IsInfinity(value)) { error = "初期配置が不正です。"; return false; }
            return true;
        }
    }

    [Serializable]
    public sealed class BattleShipResult
    {
        public double coreHP, initialCoreHP;
        public int livingSections;
        public int livingTurrets;
        public bool neutralized;
        public int[] sectionIds;
        public double[] sectionHP;
    }

    [Serializable]
    public sealed class BattleResultData
    {
        public string encounterId;
        public BattleOutcome outcome;
        public float elapsedSeconds;
        public BattleShipResult player, enemy;
        public BattleResultData Snapshot() => JsonUtility.FromJson<BattleResultData>(JsonUtility.ToJson(this));
    }

    // Phase 09: a temporary additive scene, preserving the actual caller objects and map state.
    public static class BattleTransition
    {
        public static IndependentBattle Active { get; private set; }
        public static bool IsBusy => Active != null || returning;
        private static Scene callerScene, battleScene;
        private static GameObject[] callerRoots;
        private static bool[] enabledRoots;
        private static SystemController[] clocks;
        private static bool[] pausedClocks;
        private static float previousTimeScale;
        private static Action<BattleResultData> callback;
        private static bool returning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Active = null; returning = false; callback = null;
            callerScene = default; battleScene = default;
            callerRoots = null; enabledRoots = null; clocks = null; pausedClocks = null;
        }

        public static bool TryStart(BattleStartData data, Action<BattleResultData> onReturn, out string error)
        {
            error = null;
            if (!Application.isPlaying || Active != null || returning || MainBattleTransition.IsBusy)
            { error = "戦闘開始はPlay Mode中、他の試験戦闘がない場合のみ可能です。"; return false; }
            if (data == null) { error = "開始データがありません。"; return false; }
            var snapshot = data.Snapshot();
            if (!snapshot.Validate(out error)) return false;
            callerScene = SceneManager.GetActiveScene();
            callerRoots = callerScene.GetRootGameObjects();
            enabledRoots = callerRoots.Select(root => root.activeSelf).ToArray();
            clocks = callerRoots.SelectMany(root => root.GetComponentsInChildren<SystemController>(true)).ToArray();
            pausedClocks = clocks.Select(clock => clock.isPaused).ToArray();
            previousTimeScale = Time.timeScale;
            callback = onReturn;
            try
            {
                foreach (var clock in clocks) clock.Pause();
                foreach (var root in callerRoots) root.SetActive(false);
                battleScene = SceneManager.CreateScene("IndependentBattle");
                SceneManager.SetActiveScene(battleScene);
                Time.timeScale = 1;
                var camera = new GameObject("Battle camera").AddComponent<Camera>();
                camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 2200;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f,.025f,.04f);
                Active = new GameObject("Independent battle").AddComponent<IndependentBattle>();
                Active.Initialize(snapshot);
                return true;
            }
            catch (Exception ex)
            {
                error = "試験戦闘を開始できません: " + ex.Message;
                RestoreCaller(); Active = null; callback = null;
                if (battleScene.IsValid() && battleScene.isLoaded)
                {
                    returning = true;
                    var cleanup = SceneManager.UnloadSceneAsync(battleScene);
                    if (cleanup != null) cleanup.completed += _ => returning = false;
                    else returning = false;
                }
                Debug.LogException(ex); return false;
            }
        }

        internal static void Return(IndependentBattle battle, BattleResultData result)
        {
            if (returning || Active != battle || result == null) return;
            returning = true;
            var deliver = callback; callback = null;
            foreach (var root in battleScene.GetRootGameObjects()) root.SetActive(false);
            RestoreCaller(); Active = null;
            var unload = SceneManager.UnloadSceneAsync(battleScene);
            if (unload != null) unload.completed += _ => returning = false;
            else returning = false;
            // Deliver exactly once, after restoring the caller; no rewards or persistent mutations here.
            deliver?.Invoke(result.Snapshot());
        }

        private static void RestoreCaller()
        {
            if (callerScene.IsValid() && callerScene.isLoaded) SceneManager.SetActiveScene(callerScene);
            Time.timeScale = previousTimeScale;
            for (int i=0; callerRoots != null && i<callerRoots.Length; i++)
                if (callerRoots[i] != null) callerRoots[i].SetActive(enabledRoots[i]);
            for (int i=0; clocks != null && i<clocks.Length; i++)
                if (clocks[i] != null) { if (pausedClocks[i]) clocks[i].Pause(); else clocks[i].Resume(); }
        }
    }

    [DefaultExecutionOrder(60)]
    public sealed partial class IndependentBattle : MonoBehaviour
    {
        public DuelSandbox Duel { get; private set; }
        public BattleResultData Result => result?.Snapshot();
        private BattleStartData start;
        private BattleResultData result;
        private BattleshipSection[] playerSections, enemySections;
        private int[] playerIds, enemyIds;
        private double playerHP, enemyHP;
        private bool returned;

        internal void Initialize(BattleStartData data)
        {
            start = data;
            InitializeRewards();
            Duel = gameObject.AddComponent<DuelSandbox>(); Duel.SessionControlled = true;
            if (!Duel.Configure(data.player, data.enemy, data.playerAI, data.enemyAI, out string error)) throw new ArgumentException(error);
            Duel.Restart(data.automaticPlayer);
            if (!data.automaticPlacement)
                Duel.ApplyInitialPlacement(data.playerPosition, data.playerHeading, data.enemyPosition, data.enemyHeading);
            playerSections = Duel.PlayerShip.GetComponentsInChildren<BattleshipSection>();
            enemySections = Duel.EnemyShip.GetComponentsInChildren<BattleshipSection>();
            playerIds = playerSections.Select(s => s.SectionId).ToArray(); enemyIds = enemySections.Select(s => s.SectionId).ToArray();
            playerHP = Duel.PlayerShip.CoreHealth; enemyHP = Duel.EnemyShip.CoreHealth;
        }
        private void Update() { CaptureResult(); TickRetreat(); }
        public void CaptureResult()
        {
            if (result != null || Duel == null) return;
            ObserveRewardKill();
            Duel.EvaluateResult();
            if (Duel.Result != DuelResult.Running)
                Capture(Duel.Result == DuelResult.Victory ? BattleOutcome.Victory : BattleOutcome.Defeat);
        }
        private void Capture(BattleOutcome outcome)
        {
            result = new BattleResultData { encounterId=start.encounterId, outcome=outcome, elapsedSeconds=Duel.Elapsed,
                player=State(Duel.PlayerShip,playerSections,playerIds,playerHP), enemy=State(Duel.EnemyShip,enemySections,enemyIds,enemyHP) };
            SettleRewards();
            if(outcome==BattleOutcome.Retreat || outcome==BattleOutcome.Cancelled) Duel.StopForSessionExit();
        }
        private static BattleShipResult State(BattleshipInstance ship, BattleshipSection[] sections, int[] ids, double initial)
            => new BattleShipResult { coreHP=ship == null ? 0 : Math.Max(0,ship.CoreHealth), initialCoreHP=initial,
                livingSections=ship == null ? 0 : ship.LivingSectionCount, sectionIds=(int[])ids.Clone(),
                livingTurrets=ship == null ? 0 : ship.LivingTurretCount, neutralized=ship == null || ship.IsNeutralized,
                sectionHP=sections.Select(s => s != null && s.IsAttached ? s.CurrentHealth : 0d).ToArray() };
        public void ReturnToCaller()
        {
            CaptureResult();
            if (result == null || returned) return;
            if (!SettleRewards()) return;
            returned=true; BattleTransition.Return(this,result);
        }
        public void CancelTest()
        {
            if (returned) return;
            CaptureResult();
            if (result == null) Capture(BattleOutcome.Cancelled);
            ReturnToCaller();
        }
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10,275,420,230),GUI.skin.box);
            GUILayout.Label(start.rewards==null ? "独立戦闘試験 / 工程09（報酬・戦役への影響なし）" : "報酬付き試験出撃 / 工程12（所持品へ反映）");
            DrawRewards();
            if (result != null)
            { if (GUILayout.Button("結果を返してマップへ戻る")) ReturnToCaller(); }
            else if (GUILayout.Button("試験を中断して戻る")) CancelTest();
            GUILayout.EndArea();
        }
    }
}
