using System;
using System.Collections.Generic;

namespace Script
{
    public enum RewardBattleEnd { Victory, Retreat, Sunk, Neutralized, EscortLost, Interrupted }

    // Pending rewards are deliberately memory-only. Persistence belongs to the commit callback.
    public sealed class BattleRewardSession<T>
    {
        private readonly string battleId;
        private readonly RewardRandom random;
        private readonly HashSet<string> defeated = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<T> pending = new List<T>();
        private bool finishing, finished;
        private RewardBattleEnd? ending;
        public IReadOnlyList<T> Pending => pending.AsReadOnly();
        public bool Finished => finished;

        public BattleRewardSession(string battleId, RewardRandom random)
        {
            if (string.IsNullOrWhiteSpace(battleId)) throw new ArgumentException("戦闘IDが必要です。");
            this.battleId = battleId;
            this.random = random ?? throw new ArgumentNullException(nameof(random));
        }

        // Call on core destruction, never on turret neutralization. Factories select from the victim's equipment.
        public bool OnEnemyDefeated(string enemyId, bool coreDestroyed, Func<T> weapon, Func<T> equipment)
        {
            if (finished || finishing || ending.HasValue || !coreDestroyed) return false;
            if (string.IsNullOrWhiteSpace(enemyId)) throw new ArgumentException("敵個体IDが必要です。");
            if (weapon == null || equipment == null) throw new ArgumentNullException("報酬抽選処理");
            if (defeated.Contains(enemyId)) return false;
            bool drops = random.Chance(.05);
            if (drops)
            {
                T item = random.Chance(.5) ? weapon() : equipment();
                if (item == null) throw new InvalidOperationException("抽選対象に報酬がありません。");
                pending.Add(item);
            }
            defeated.Add(enemyId);
            return drops;
        }

        // The repository must atomically persist battleId with the awarded items for reload-safe deduplication.
        // A failed commit retains the same pending result; retry does not roll again.
        public bool Finish(RewardBattleEnd reason, bool stageCleared, bool enemyNeutralizationVictory,
            Func<T> tactics, Func<string, IReadOnlyList<T>, bool> commit)
        {
            if (finished) return true;
            if (finishing) return false;
            if (!Enum.IsDefined(typeof(RewardBattleEnd), reason)) throw new ArgumentOutOfRangeException(nameof(reason));
            if (ending.HasValue && ending.Value != reason) throw new InvalidOperationException("確定中の戦闘結果は変更できません。");
            if (reason != RewardBattleEnd.Victory && reason != RewardBattleEnd.Retreat)
            {
                pending.Clear(); ending = reason; finished = true; return true;
            }
            if (commit == null) throw new ArgumentNullException(nameof(commit));
            finishing = true;
            try
            {
                if (!ending.HasValue)
                {
                    if (reason == RewardBattleEnd.Victory && stageCleared && !enemyNeutralizationVictory)
                    {
                        if (tactics == null) throw new ArgumentNullException(nameof(tactics));
                        if (random.Chance(.01))
                        {
                            T item = tactics();
                            if (item == null) throw new InvalidOperationException("戦術抽選結果がありません。");
                            pending.Add(item);
                        }
                    }
                    ending = reason;
                }
                if (!commit(battleId, pending.AsReadOnly())) return false;
                finished = true; pending.Clear(); return true;
            }
            finally { finishing = false; }
        }
    }
}
