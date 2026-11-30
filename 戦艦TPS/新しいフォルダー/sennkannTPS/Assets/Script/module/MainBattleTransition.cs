using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Script
{
    // Main battle owns a temporary scene and restores the exact caller objects.
    public static class MainBattleTransition
    {
        public static MainBattle Active { get; private set; }
        public static bool IsBusy => Active != null || returning;
        private static Scene callerScene, battleScene;
        private static GameObject[] callerRoots;
        private static bool[] enabledRoots;
        private static SystemController[] clocks;
        private static bool[] pausedClocks;
        private static float previousTimeScale;
        private static Action<MainBattleResult> callback;
        private static bool returning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Active = null; returning = false; callback = null;
            callerScene = default; battleScene = default;
            callerRoots = null; enabledRoots = null; clocks = null; pausedClocks = null;
        }

        public static bool TryStart(StageData data, ShipBuildData build, Action<MainBattleResult> onReturn, out string error)
            => TryStartInternal(data,build,onReturn,false,null,out error);

        public static bool TryStartEncounter(StageData data,ShipBuildData build,ShipDamageState damage,
            Action<MainBattleResult> onReturn,out string error)
            => TryStartInternal(data,build,onReturn,true,damage?.Snapshot(),out error);

        private static bool TryStartInternal(StageData data,ShipBuildData build,Action<MainBattleResult> onReturn,
            bool encounter,ShipDamageState damage,out string error)
        {
            error = null;
            if (!Application.isPlaying || Active != null || returning || BattleTransition.IsBusy)
            { error = "戦闘開始はPlay Mode中、他の戦闘がない場合のみ可能です。"; return false; }
            if (data == null) { error = "開始データがありません。"; return false; }
            try { if(encounter) MainBattle.ValidateEncounterStage(data); else MainBattle.ValidateStage(data); } catch(Exception ex) { error=ex.Message; return false; }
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
                battleScene = SceneManager.CreateScene(encounter ? "EncounterBattle" : "MainBattle");
                SceneManager.SetActiveScene(battleScene);
                Time.timeScale = 1;
                var camera = new GameObject("Battle camera").AddComponent<Camera>();
                camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = encounter ? 2200 : 22000;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f,.025f,.04f);
                Active = new GameObject("Independent battle").AddComponent<MainBattle>();
                Active.Initialize(data,build,isEncounter:encounter,playerDamage:damage);
                return true;
            }
            catch (Exception ex)
            {
                error = "主戦闘を開始できません: " + ex.Message;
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

        internal static void Return(MainBattle battle, MainBattleResult result)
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

}
