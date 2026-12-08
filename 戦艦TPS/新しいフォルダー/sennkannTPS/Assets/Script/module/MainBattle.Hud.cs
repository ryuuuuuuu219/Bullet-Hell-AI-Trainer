using System;
using System.Collections.Generic;
using UnityEngine;

namespace Script
{
    public sealed partial class MainBattle
    {
        Rect StatusRect => new Rect(10, 10, Mathf.Min(380, Screen.width * .32f), Screen.height * .6f - 20);
        Rect RetreatRect => new Rect(Screen.width * .5f - 110, 10, 220, 65);
        Rect LogRect => new Rect(10, Screen.height * .6f, Screen.width * .4f - 20, Screen.height * .4f - 10);
        Rect AimRect => new Rect(AmmoRect.x, TimeScaleRect.yMax + 10, AmmoRect.width, Mathf.Max(1, AmmoRect.y - TimeScaleRect.yMax - 20));
        Rect TimeScaleRect => new Rect(ZoomRect.x, ZoomRect.yMax + 10, ZoomRect.width, 50);
        static readonly int[] BattleTimeScales = { 1, 2, 4, 8 };
        int timeScaleIndex;
        bool ownsTimeScale;
        public int BattleTimeScale => BattleTimeScales[timeScaleIndex];

        void ChangeBattleTimeScale(int direction)
        {
            if (result != null) return;
            timeScaleIndex = Mathf.Clamp(timeScaleIndex + System.Math.Sign(direction), 0, BattleTimeScales.Length - 1);
            Time.timeScale = BattleTimeScale;
            ownsTimeScale = true;
        }

        void ResetBattleTimeScale()
        {
            if (!ownsTimeScale) return;
            Time.timeScale = 1;
            timeScaleIndex = 0;
            ownsTimeScale = false;
        }

        void DrawTimeScale()
        {
            using var appearance = new HudPanelScope(TimeScaleRect);
            GUILayout.BeginArea(TimeScaleRect, GUI.skin.box);
            GUILayout.BeginHorizontal();
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && timeScaleIndex > 0;
            if (GUILayout.Button("−", GUILayout.Width(40))) ChangeBattleTimeScale(-1);
            GUI.enabled = enabled;
            GUILayout.Label($"時間 ×{BattleTimeScale}", GUILayout.ExpandWidth(true));
            GUI.enabled = enabled && timeScaleIndex < BattleTimeScales.Length - 1;
            if (GUILayout.Button("＋", GUILayout.Width(40))) ChangeBattleTimeScale(1);
            GUI.enabled = enabled;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        readonly Queue<string> statusLog = new Queue<string>();
        Vector2 statusScroll, logScroll;

        // Scope each panel separately so hovering one does not reveal the other panels.
        readonly struct HudPanelScope : IDisposable
        {
            readonly Rect rect;
            readonly Color previous;
            readonly float alpha;
            public HudPanelScope(Rect rect, bool fadeWhenIdle = false)
            {
                this.rect = rect;
                previous = GUI.color;
                alpha = !fadeWhenIdle || rect.Contains(Event.current.mousePosition) ? 1f : .2f;
                GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * alpha);
            }
            public void Dispose()
            {
                GUI.color = new Color(1, 1, 1, previous.a * alpha);
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1, rect.width, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 1, rect.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.xMax - 1, rect.y, 1, rect.height), Texture2D.whiteTexture);
                GUI.color = previous;
            }
        }

        void RecordStatus(string message)
        {
            statusLog.Enqueue($"{Time.timeSinceLevelLoad:F1}s　{message}");
            while (statusLog.Count > 100) statusLog.Dequeue();
            logScroll.y = float.MaxValue;
        }

        static void DrawGauge(double value, double maximum, Color color)
        {
            var rect = GUILayoutUtility.GetRect(1, 10, GUILayout.ExpandWidth(true));
            GUI.Box(rect, GUIContent.none);
            var previous = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * previous.a);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01((float)(maximum > 0 ? value / maximum : 0)), rect.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawBattleHud()
        {
            using (new HudPanelScope(StatusRect))
            {
                GUILayout.BeginArea(StatusRect, GUI.skin.box);
                statusScroll = GUILayout.BeginScrollView(statusScroll);
                GUILayout.Label(stage.stageId + " / " + stage.factionName);
                GUILayout.Label($"自艦HP {Player.CoreHealth:F0}/{Player.CoreHealthLimit:F0}");
                DrawGauge(Player.CoreHealth, Player.CoreHealthLimit, Color.green);
                GUILayout.Label($"熱量蓄積値 {Player.HeatAccumulation:F1}/{Player.HeatCapacity:F0}");
                DrawGauge(Player.HeatAccumulation, Player.HeatCapacity, new Color(1, .45f, .1f));
                if (Player.FireActive)
                {
                    GUILayout.Label("→火災発生！");
                    GUILayout.Label($"消火までの見込み時間{Player.FireRecoverySeconds:F1}秒");
                    if (Player.CoreHealth < Player.ExpectedFireDamage)
                        GUILayout.Label("撃沈の見込みあり！撤退を推奨！");
                    GUILayout.Label("見込み：追加被弾・引火を除く");
                }
                GUILayout.Label($"火災状況 {Player.FireSituation:F1}");
                GUILayout.Label(Player.MagazineIgnited ? "弾薬庫引火：発動済み" : $"弾薬庫引火まで {System.Math.Max(0,Player.MagazineThreshold-Player.FireSituation):F1}");
                GUILayout.Label(Player.ImprovisedIgnited ? "即席弾引火：発動済み" : double.IsInfinity(Player.ImprovisedThreshold) ? "即席弾引火：対象なし" : $"即席弾引火まで {System.Math.Max(0,Player.ImprovisedThreshold-Player.FireSituation):F1}");
                GUILayout.Space(6);
                GUILayout.Label($"EM蓄積値 {Player.EmAccumulation:F1}/{Player.EmCapacity:F0}");
                DrawGauge(Player.EmAccumulation, Player.EmCapacity, Color.cyan);
                if (Player.EmpActive)
                {
                    float em = Mathf.Clamp((float)Player.EmAccumulation, 0, 100);
                    GUILayout.Label("→電磁障害！\n損害：");
                    GUILayout.Label($"旋回性能{100 - em:F0}％");
                    GUILayout.Label($"加減速{em * .02f:F1}秒遅延");
                    GUILayout.Label($"レールガン装填速度{100 - em:F0}％");
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }

            using (new HudPanelScope(RetreatRect))
            {
                GUILayout.BeginArea(RetreatRect, GUI.skin.box);
                RetreatHeld = GUILayout.RepeatButton("撤退（長押し10秒）");
                DrawGauge(RetreatSeconds, 10, Color.white);
                GUILayout.EndArea();
            }

            using (new HudPanelScope(LogRect))
            {
                GUILayout.BeginArea(LogRect, GUI.skin.box);
                GUILayout.Label("ログ");
                logScroll = GUILayout.BeginScrollView(logScroll);
                foreach (string line in statusLog) GUILayout.Label(line);
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
        }
    }
}
