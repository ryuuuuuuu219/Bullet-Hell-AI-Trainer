using System;
using System.Collections.Generic;
using Script;
using UnityEditor;
using UnityEngine;

public static class RewardRandomChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void RunBatch()
    {
        try { Run(); Debug.Log("REWARD_RANDOM_PASS"); EditorApplication.Exit(0); }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
    public static void Run()
    {
        SessionChecks();
        Check(RewardRandom.Format(.12349) == "0.1234", "positive truncation");
        Check(RewardRandom.Format(-.12349) == "-0.1234", "negative truncation");
        Check(RewardRandom.Format(1) == "1.0000", "four decimals");
        var sequence = new Queue<double>(new[] { .049999, .05, .009999, .01 });
        var boundary = new RewardRandom(() => sequence.Dequeue());
        Check(boundary.Chance(.05) && !boundary.Chance(.05), "sinking 5% boundary");
        Check(boundary.Chance(.01) && !boundary.Chance(.01), "tactics 1% boundary");
        foreach (int invalid in new[] { 0, 10001 })
        {
            bool rejected = false;
            try { RewardRandom.DifficultyScale(invalid); } catch (ArgumentOutOfRangeException) { rejected = true; }
            Check(rejected, "difficulty bounds");
        }
        var random = new RewardRandom(new System.Random(12));
        int clamped = 0;
        for (int i = 0; i < 50000; i++)
        {
            double positive = random.Equipment(1, .65, 10000);
            double negative = random.Equipment(0, -.2475, 10000);
            double capacity = random.Equipment(0, 10, 10000, true);
            Check(positive >= 1 && positive <= 3.6, "positive folded clamp");
            Check(negative >= -.99 && negative <= 0, "negative folded clamp");
            Check(capacity >= 0 && capacity <= 40 && capacity == Math.Truncate(capacity), "integer capacity");
            if (positive == 3.6) clamped++;
        }
        Check(clamped > 4000 && clamped < 6500, "difficulty 10000 retains probability mass at cap");
        Check(RewardRandom.Format(.249975 * 4) == "0.9999", "sigma must not be rounded before clamp");
    }
    static void SessionChecks()
    {
        int rolls = 0, writes = 0;
        var session = new BattleRewardSession<string>("test", new RewardRandom(() => { rolls++; return 0; }));
        Check(!session.OnEnemyDefeated("enemy", false, () => "weapon", () => "equipment"), "neutralization is not sinking");
        Check(rolls == 0, "neutralization does not roll");
        Check(session.OnEnemyDefeated("enemy", true, () => "weapon", () => "equipment"), "sinking drop");
        Check(!session.OnEnemyDefeated("enemy", true, () => "weapon", () => "equipment"), "duplicate notification");
        Check(session.Pending.Count == 1 && rolls == 2, "one item per successful roll");
        Check(!session.Finish(RewardBattleEnd.Victory, true, false, () => "tactics", (id, items) => false), "failed save");
        Check(rolls == 3 && session.Pending.Count == 2, "pending includes stage reward");
        Check(session.Finish(RewardBattleEnd.Victory, true, false, () => "unexpected", (id, items) => {
            Check(id == "test" && items.Count == 2 && items[1] == "tactics", "commit payload"); writes++; return true;
        }), "retry commit");
        session.Finish(RewardBattleEnd.Victory, true, false, () => "unexpected", (id, items) => { writes++; return true; });
        Check(rolls == 3 && writes == 1, "retry neither rerolls nor duplicates successful commit");
        foreach (RewardBattleEnd reason in Enum.GetValues(typeof(RewardBattleEnd)))
        {
            int calls = 0;
            var other = new BattleRewardSession<string>("other", new RewardRandom(() => 0));
            other.OnEnemyDefeated("enemy", true, () => "weapon", () => "equipment");
            other.Finish(reason, false, false, () => { throw new Exception("no tactics outside clear"); },
                (id, items) => { Check(items.Count == 1, "retained drop"); calls++; return true; });
            Check(calls == ((reason == RewardBattleEnd.Victory || reason == RewardBattleEnd.Retreat) ? 1 : 0), "end disposition");
            Check(other.Finished && other.Pending.Count == 0, "closed session");
        }
        var neutral = new BattleRewardSession<string>("neutral", new RewardRandom(() => { throw new Exception("neutral victory must not roll"); }));
        neutral.Finish(RewardBattleEnd.Victory, true, true, () => "tactics", (id, items) => items.Count == 0);
    }
}
