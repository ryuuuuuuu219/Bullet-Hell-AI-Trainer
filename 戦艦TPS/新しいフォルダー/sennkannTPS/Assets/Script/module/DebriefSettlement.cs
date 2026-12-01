
using System;

namespace Script
{
    public sealed class DebriefSettlement
    {
        private readonly Action[] steps;
        private int completedSteps;
        private bool executing;

        public int CompletedSteps => completedSteps;
        public int TotalSteps => steps.Length;
        public bool Completed => completedSteps == steps.Length;

        public DebriefSettlement(params Action[] steps)
        {
            this.steps = steps
                ?? throw new ArgumentNullException(nameof(steps));
        }

        public void Apply()
        {
            if (Completed) return;

            if (executing)
                throw new InvalidOperationException(
                    "結果確定処理が実行中です。");

            executing = true;

            try
            {
                while (completedSteps < steps.Length)
                {
                    steps[completedSteps].Invoke();
                    completedSteps++;
                }
            }
            finally
            {
                executing = false;
            }
        }
    }
}
