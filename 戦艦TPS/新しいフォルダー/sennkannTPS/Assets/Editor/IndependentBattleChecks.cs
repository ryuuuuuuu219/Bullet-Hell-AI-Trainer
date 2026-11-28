using System;
using System.Linq;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class IndependentBattleChecks
{
    static int phase, frame, deliveries;
    static GameObject root, inactive;
    static SystemController clock;
    static Scene caller;
    static IndependentBattle battle;
    static BattleResultData received;
    static double frozen;
    static StellarSystem.StellarSystemMap map;
    static string mapState;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static void RunInPlayMode()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/StellarSystem.unity", OpenSceneMode.Single);
        SessionState.SetBool("IndependentChecks", true);
        Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update -= Tick;
        if (SessionState.GetBool("IndependentChecks", false)) EditorApplication.update += Tick;
    }
    static void Sink(BattleshipInstance ship)
    {
        var core = ship.GetComponentsInChildren<BattleshipSection>().First(s => s.Role == BattleshipSectionRole.Core);
        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(ship, new object[] { core, 100000d });
    }
    static void Tick()
    {
        EditorApplication.isPaused = false; Application.runInBackground = true; EditorApplication.QueuePlayerLoopUpdate();
        if (!Application.isPlaying || Time.frameCount < 5) return;
        try
        {
            if (phase == 0)
            {
                caller = SceneManager.GetActiveScene();
                map = UnityEngine.Object.FindFirstObjectByType<StellarSystem.StellarSystemMap>();
                Check(map != null, "real map loaded");
                mapState = JsonUtility.ToJson(map.CaptureViewState());
                root = new GameObject("caller state"); root.transform.position = new Vector3(123456, 456789, 0);
                clock = root.AddComponent<SystemController>(); clock.currentTime = 42; clock.SortieTime = 12;
                clock.ScheduleStop(1000000);
                inactive = new GameObject("previously inactive"); inactive.SetActive(false);
                Check(!BattleTransition.TryStart(new BattleStartData(), null, out _) && root.activeSelf, "invalid data leaves caller intact");
                phase = 1;
            }
            if (phase == 1 || phase == 4 || phase == 7)
            {
                if (SceneManager.sceneCount != 1) return;
                clock.isPaused = phase == 4;
                Time.timeScale = .75f; frozen = clock.currentTime;
                var data = new BattleStartData { encounterId = "case" + phase,
                    player = DuelSandbox.TestDesign(), enemy = DuelSandbox.TestDesign(), automaticPlacement = false,
                    playerPosition = new Vector2(-3100,400), enemyPosition = new Vector2(2900,-300), playerHeading = 30 };
                Check(BattleTransition.TryStart(data, result => { deliveries++; received = result; }, out string error), error);
                battle = BattleTransition.Active;
                data.encounterId = "mutated";
                Check(!root.activeSelf && clock.isPaused && !inactive.activeSelf, "caller suspended");
                Check(SceneManager.GetActiveScene() != caller && Time.timeScale == 1, "independent scene and timescale");
                Check((Vector2)battle.Duel.PlayerShip.transform.position == new Vector2(-3100,400), "explicit battle coordinates");
                Check(Mathf.Abs(Mathf.DeltaAngle(battle.Duel.PlayerShip.transform.eulerAngles.z, -60)) < .01f, "explicit heading");
                Check(!BattleTransition.TryStart(data, null, out _), "duplicate start blocked");
                frame = Time.frameCount; phase++; return;
            }
            if (phase == 2 || phase == 5 || phase == 8)
            {
                if (Time.frameCount < frame + 5) return;
                Check(clock.currentTime == frozen && clock.SortieTime == 12, "map clock frozen");
                if (phase == 2) Sink(battle.Duel.EnemyShip);
                if (phase == 5)
                    foreach (var turret in battle.Duel.PlayerShip.GetComponentsInChildren<BattleshipSection>()
                        .Where(s => s.Role == BattleshipSectionRole.Turret && s.IsAttached).ToArray())
                        typeof(BattleshipInstance).GetMethod("ReceiveSingleSectionHit", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(battle.Duel.PlayerShip, new object[] { turret, 100000d });
                if (phase == 8) battle.CancelTest();
                else { battle.CaptureResult(); battle.ReturnToCaller(); }
                battle.ReturnToCaller(); battle.CancelTest();
                Check(deliveries == (phase + 1) / 3, "one delivery per battle");
                Check(received.outcome == (phase == 2 ? BattleOutcome.Victory : phase == 5 ? BattleOutcome.Defeat : BattleOutcome.Cancelled), "correct outcome");
                Check(received.encounterId == "case" + (phase - 1), "start snapshot retained");
                if (phase == 5) Check(received.player.neutralized && received.player.livingTurrets == 0 && received.player.coreHP > 0,
                    "neutralized defeat preserves remaining core HP in returned result");
                Check(root.activeSelf && !inactive.activeSelf && clock.isPaused == (phase == 5), "caller activation and pause restored");
                Check(root.transform.position.x == 123456 && SceneManager.GetActiveScene() == caller && Time.timeScale == .75f, "caller position scene timescale restored");
                Check(map.gameObject.activeInHierarchy && JsonUtility.ToJson(map.CaptureViewState()) == mapState, "map view and selection preserved");
                Check((double?)typeof(SystemController).GetField("scheduledStopTime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(clock) == 1000000, "scheduled stop preserved");
                Check(received.player.sectionIds.Length == received.player.sectionHP.Length && received.player.sectionIds.Length > 0, "damage snapshot complete");
                var copy = battle.Result; copy.player.sectionHP[0] = -999;
                Check(battle.Result.player.sectionHP[0] != -999, "result snapshot isolated");
                phase++; return;
            }
            if (phase == 3 || phase == 6 || phase == 9)
            {
                if (SceneManager.sceneCount != 1) return;
                Check(battle == null && received.player.sectionIds.Length > 0, "scene unloaded, result survives");
                if (phase == 9) { Debug.Log("INDEPENDENT_BATTLE_PLAYMODE_PASS: invalid input, placement, pause/restore, victory, defeat, cancel, snapshot isolation, once-only delivery, unload/reentry"); Finish(0); }
                else phase++;
            }
        }
        catch (Exception ex) { Debug.LogException(ex); Finish(1); }
    }
    static void Finish(int code)
    {
        SessionState.SetBool("IndependentChecks", false); EditorApplication.update -= Tick;
        Time.timeScale = 1; EditorApplication.Exit(code);
    }
}
