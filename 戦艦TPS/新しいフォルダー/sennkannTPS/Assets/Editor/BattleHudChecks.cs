using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using Script;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BattleHudChecks
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    static int phase, nextFrame;
    static double deadline;
    static MainBattle battle;
    static string output;
    static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Hidden).Invoke(target, args);
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); }
    static void Near(double a, double b, string label) => Check(Math.Abs(a-b)<.001, label + $" {a} != {b}");
    public static void RunInPlayMode()
    {
        if (PlayerSettings.productName != "AYBSPhase16Validation") throw new Exception("Isolated project required");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("BattleHudChecks.Pending", true);
        Install(); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Install()
    {
        EditorApplication.update -= Tick;
        if (SessionState.GetBool("BattleHudChecks.Pending", false))
        { deadline = EditorApplication.timeSinceStartup + 180; EditorApplication.update += Tick; }
    }
    static void Tick()
    {
        EditorApplication.isPaused = false; Application.runInBackground = true; EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup > deadline) { Finish(1); return; }
        if (!Application.isPlaying || Time.frameCount < 5 || Time.frameCount < nextFrame) return;
        try
        {
            if (phase == 0)
            {
                var camera = new GameObject("Camera").AddComponent<Camera>(); camera.tag = "MainCamera"; camera.orthographic = true;
                battle = new GameObject("HUD check").AddComponent<MainBattle>(); battle.AutoReturn = false;
                battle.Initialize(AssetDatabase.LoadAssetAtPath<StageData>("Assets/Data/Stages/P4.asset"), new ShipBuildData(),
                    new InventoryStore(Path.Combine(Application.temporaryCachePath, "hud-" + Guid.NewGuid() + ".json")));
                foreach (var component in battle.GetComponentsInChildren<MonoBehaviour>()) if (component is BattleshipInstance instance)
                    typeof(BattleshipInstance).GetField("stationaryTestTarget", Hidden).SetValue(instance, true);
                else if (component != battle) component.enabled = false;
                Near(battle.BattleTimeScale, 1, "initial speed");
                foreach (int speed in new[] { 2, 4, 8, 8 })
                { Call(battle, "ChangeBattleTimeScale", 1); Near(Time.timeScale, speed, "speed up without wrap"); }
                foreach (int speed in new[] { 4, 2, 1, 1 })
                { Call(battle, "ChangeBattleTimeScale", -1); Near(Time.timeScale, speed, "slow down without wrap"); }
                Call(battle, "ChangeBattleTimeScale", 1);
                Call(battle, "ResetBattleTimeScale");
                Near(Time.timeScale, 1, "restore normal speed");
                Debug.Log("BATTLE_HUD_TIMESCALE_PASS");
                var ship = battle.Player;
                var messages = new List<string>(); ship.StatusOccurred += messages.Add;
                typeof(BattleshipInstance).GetField("IgnitionRoll", Hidden).SetValue(ship, (Func<float>)(() => 1));
                Call(ship, "AccumulateImpact", 150d, 150d);
                Check(messages.Count == 2, "one event each on activation");
                Near(ship.FireRecoverySeconds, 30, "extinguish time");
                Near(ship.ExpectedFireDamage, ship.CoreHealthLimit * .21, "14 fire ticks");
                Call(ship, "TickStatus", 1d);
                double forecast = ship.ExpectedFireDamage, before = ship.CoreHealth;
                Call(ship, "TickStatus", 40d);
                Near(before - ship.CoreHealth, forecast, "forecast matches actual remaining fire damage");
                Check(!ship.FireActive && !ship.EmpActive && messages.Count == 2, "recovery without duplicate events");
                Call(ship, "AccumulateImpact", 150d, 150d);
                Check(messages.Count == 4, "repeat activation logged");
                Call(ship, "ApplyIgnition", ship.CorePosition, 0d);
                Check(messages.Count == 5 && messages[4] == "引火発生", "ignition event");
                typeof(BattleshipInstance).GetField("coreHealth", Hidden).SetValue(ship, ship.CoreHealthLimit * .1);
                Check(ship.CoreHealth < ship.ExpectedFireDamage, "sinking warning condition");
                output = Path.GetFullPath("../../ValidationWork/BattleHud"); Directory.CreateDirectory(output);
                Debug.Log("BATTLE_HUD_FORECAST_EVENTS_PASS");
                phase++; nextFrame = Time.frameCount + 15;
            }
            else if (phase == 1)
            {
                foreach (var pair in new[] {
                    (owner: (object)battle, field: "ammoDropdownHits"),
                    (owner: (object)battle.Player.GetComponent<ShipFireControl>(), field: "dropdownHits") })
                {
                    var hits = pair.owner.GetType().GetField(pair.field, Hidden).GetValue(pair.owner);
                    var bounds = (List<Rect>)hits.GetType().GetField("buttons", Hidden).GetValue(hits);
                    var viewport = (Rect)hits.GetType().GetField("viewport", Hidden).GetValue(hits);
                    var contains = hits.GetType().GetMethod("Contains");
                    Check(bounds.Count > 0, "dropdown bounds captured");
                    Check((bool)contains.Invoke(hits, new object[] { bounds[0].center }), "visible dropdown blocks fire");
                    Check(!(bool)contains.Invoke(hits, new object[] { new Vector2(20, 20) }), "status HUD allows fire");
                    Check(!(bool)contains.Invoke(hits, new object[] { new Vector2(Screen.width - 20, 20) }), "zoom allows fire");
                    foreach (var bound in bounds)
                        if (!viewport.Contains(bound.center))
                            Check(!(bool)contains.Invoke(hits, new object[] { bound.center }), "clipped dropdown allows fire");
                }
                Debug.Log("BATTLE_HUD_DROPDOWN_HIT_PASS");
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "hud-status.png"));
                phase++; nextFrame = Time.frameCount + 15;
            }
            else
            {
                Debug.Log("BATTLE_HUD_PLAYMODE_PASS"); Finish(0);
            }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    { SessionState.SetBool("BattleHudChecks.Pending", false); EditorApplication.update -= Tick; EditorApplication.Exit(code); }
}
