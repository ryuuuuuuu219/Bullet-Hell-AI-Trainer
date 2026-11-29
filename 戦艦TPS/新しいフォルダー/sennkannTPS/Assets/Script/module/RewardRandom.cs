using System;
using System.Globalization;

namespace Script
{
    // Random source is injected so probability boundaries can be tested without changing production odds.
    public sealed class RewardRandom
    {
        private readonly Func<double> next;
        public RewardRandom(Func<double> next) { this.next = next ?? throw new ArgumentNullException(nameof(next)); }
        public RewardRandom(Random random) : this(random.NextDouble) { }
        public double Unit()
        {
            double value = next();
            if (double.IsNaN(value) || value < 0 || value >= 1) throw new ArgumentException("乱数は0以上1未満が必要です。");
            return value;
        }
        public bool Chance(double probability) => Unit() < probability;
        public double Uniform(double minimum, double maximum) => minimum + (maximum - minimum) * Unit();
        public double Normal() => Math.Sqrt(-2 * Math.Log(1 - Unit())) * Math.Cos(2 * Math.PI * Unit());
        public static double DifficultyScale(int difficulty)
        {
            if (difficulty < 1 || difficulty > 10000) throw new ArgumentOutOfRangeException(nameof(difficulty));
            return Math.Pow(1 + .00021 * difficulty, .8);
        }
        public double Equipment(double mean, double signedSigma, int difficulty, bool integer = false)
        {
            double scale = DifficultyScale(difficulty);
            double distance = Math.Min(Math.Abs(signedSigma) * 4, Math.Abs(Normal()) * Math.Abs(signedSigma) * scale);
            double value = mean + Math.Sign(signedSigma) * distance;
            return integer ? Math.Truncate(value) : value;
        }
        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentException("性能値が不正です。");
            decimal number = decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
            number = decimal.Truncate(number * 10000m) / 10000m;
            return number.ToString("0.0000", CultureInfo.InvariantCulture);
        }
        public static string Format(float value) => Format(double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
    }
}
