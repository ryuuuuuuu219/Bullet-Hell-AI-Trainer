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
        public static bool IsBusy =>
    Active != null ||
    returning ||
    Debrief != null ||
    debriefCleaningUp;
        public static DebriefScene Debrief {get;private set;}
        private static Scene callerScene, battleScene, debriefScene;
        private static GameObject[] callerRoots;
        private static bool[] enabledRoots;
        private static SystemController[] clocks;
        private static bool[] pausedClocks;
        private static float previousTimeScale;
        private static Action<MainBattleResult> callback;
        private static bool returning; 
        private static bool debriefCleaningUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Active = null; Debrief=null; returning = false; callback = null;
            callerScene = default; battleScene = default;
            callerRoots = null; enabledRoots = null; clocks = null; pausedClocks = null; debriefCleaningUp = false;
        }

        public static bool TryStart(StageData data, ShipBuildData build, Action<MainBattleResult> onReturn, out string error,ShipDamageState damage=null,RetreatShipResult[] enemySurvivors=null)
            => TryStartInternal(data,build,onReturn,false,damage?.Snapshot(),out error,enemySurvivors);

        public static bool TryStartEncounter(StageData data,ShipBuildData build,ShipDamageState damage,
            Action<MainBattleResult> onReturn,out string error,RetreatShipResult[] survivors=null)
        {
            if(survivors==null)return TryStartInternal(data,build,onReturn,true,damage?.Snapshot(),out error);
            StageData temporary=null;
            try
            {
                temporary=RetreatFormationRuntime.CreateEncounter(data,survivors);
                return TryStartInternal(temporary,build,onReturn,true,damage?.Snapshot(),out error,survivors);
            }
            catch(Exception ex){error=ex.Message;return false;}
            finally{RetreatFormationRuntime.Release(temporary);}
        }

        private static bool TryStartInternal(StageData data,ShipBuildData build,Action<MainBattleResult> onReturn,
            bool encounter,ShipDamageState damage,out string error,RetreatShipResult[] survivors=null)
        {
            error = null;
            if (!Application.isPlaying || Active != null || returning || Debrief != null || BattleTransition.IsBusy)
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
                Active.Initialize(data,build,isEncounter:encounter,playerDamage:damage,enemySurvivors:survivors);
                return true;
            }
            catch (Exception ex)
            {
                error = "主戦闘を開始できません: " + ex.Message;
                RestoreCaller(restoreClockState: true);
                Active = null; callback = null;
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


        internal static bool TryShowDebrief(
            MainBattle battle,
            MainBattleResult result,
            out string error)
        {
            error = null;

            if (debriefCleaningUp)
            {
                error = "結果シーンの後始末中です。";
                return false;
            }

            if (returning ||
                Debrief != null ||
                Active != battle ||
                result == null)
            {
                error = "結果遷移の状態が一致しません。";
                return false;
            }

            GameObject[] battleRoots = null;
            bool[] battleRootStates = null;

            debriefScene = default;

            try
            {
                // 戦闘シーンの状態を記録
                battleRoots = battleScene.GetRootGameObjects();

                battleRootStates = battleRoots
                    .Select(root => root.activeSelf)
                    .ToArray();

                // 結果シーンを生成
                debriefScene =
                    SceneManager.CreateScene("Debriefing");

                SceneManager.SetActiveScene(debriefScene);

                var camera = new GameObject("Debrief camera")
                    .AddComponent<Camera>();

                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;

                Debrief = new GameObject("Debrief result")
                    .AddComponent<DebriefScene>();

                // 戦闘シーンを非アクティブ化
                foreach (var root in battleRoots)
                    if (root != null)
                        root.SetActive(false);

                // 結果確定処理を開始
                Debrief.Initialize(
                    result,
                    () => callback?.Invoke(result.Snapshot()),
                    ReturnToCaller,
                    () => callerRoots.Where(root=>root!=null)
                        .SelectMany(root=>root.GetComponentsInChildren<StellarSystem.CampaignFleetRegistry>(true))
                        .Select(registry=>registry.LastDebrief)
                        .FirstOrDefault(saved=>saved?.battle?.battleId==result.battleId)
                );

                return true;
            }
            catch (Exception ex)
            {
                error =
                    "結果シーンを開けません: " + ex.Message;

                Debrief = null;

                // 不完全な結果シーンを非アクティブ化
                if (debriefScene.IsValid() &&
                    debriefScene.isLoaded)
                {
                    foreach (var root in
                        debriefScene.GetRootGameObjects())
                    {
                        if (root != null)
                            root.SetActive(false);
                    }
                }

                // 戦闘シーンを復元
                if (battleScene.IsValid() &&
                    battleScene.isLoaded)
                {
                    SceneManager.SetActiveScene(battleScene);
                }

                if (battleRoots != null &&
                    battleRootStates != null)
                {
                    for (int i = 0; i < battleRoots.Length; i++)
                    {
                        if (battleRoots[i] != null)
                        {
                            battleRoots[i].SetActive(
                                battleRootStates[i]);
                        }
                    }
                }

                // 不完全な結果シーンをアンロード
                if (debriefScene.IsValid() &&
                    debriefScene.isLoaded)
                {
                    debriefCleaningUp = true;

                    var cleanup = SceneManager.UnloadSceneAsync(
                        debriefScene);

                    if (cleanup != null)
                    {
                        cleanup.completed += _ =>
                        {
                            debriefScene = default;
                            debriefCleaningUp = false;
                        };
                    }
                    else
                    {
                        debriefCleaningUp = false;
                    }
                }

                Debug.LogException(ex);

                return false;
            }
        }


        public static void ReturnToCaller()
        {
            if(returning || Debrief==null || !Debrief.Ready)return;
            returning=true;callback=null;
            foreach(var root in debriefScene.GetRootGameObjects())root.SetActive(false);
            RestoreCaller(restoreClockState: false); 
            Active =null;Debrief=null;
            int remaining=2;
            Action finished=()=>{if(--remaining==0)returning=false;};
            var battleUnload=SceneManager.UnloadSceneAsync(battleScene);
            if(battleUnload!=null)battleUnload.completed+=_=>finished();else finished();
            var resultUnload=SceneManager.UnloadSceneAsync(debriefScene);
            if(resultUnload!=null)resultUnload.completed+=_=>finished();else finished();
        }


        private static void RestoreCaller(bool restoreClockState)
        {
            if (callerScene.IsValid() && callerScene.isLoaded)
                SceneManager.SetActiveScene(callerScene);

            Time.timeScale = previousTimeScale;

            // 呼出元を有効化する前に時計の状態を確定
            for (int i = 0; clocks != null && i < clocks.Length; i++)
            {
                if (clocks[i] == null) continue;

                if (restoreClockState && !pausedClocks[i])
                    clocks[i].Resume();
                else
                    clocks[i].Pause();
            }

            for (int i = 0; callerRoots != null && i < callerRoots.Length; i++)
            {
                if (callerRoots[i] != null)
                    callerRoots[i].SetActive(enabledRoots[i]);
            }
        }

    }

}
