using System;
using System.Globalization;

namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>
    /// The fifteen-level prize ladder ("money tree") and the fixed facts that hang off it.
    /// Level 1 is the bottom of the tree (¥100) and level 15 is the top (¥1,000,000).
    /// </summary>
    public static class MoneyTree
    {
        /// <summary>Number of levels on the tree, which is also the number of questions in a game.</summary>
        public const int LevelCount = 15;

        /// <summary>The level that secures the guaranteed amount (¥1,000).</summary>
        public const int SafeHavenLevel = 5;

        /// <summary>The guaranteed amount once the safe haven has been reached, and the consolation
        /// prize for missing the final question.</summary>
        public const int SafeHavenPrize = 1000;

        /// <summary>The Second Chance is offered before Question 15 only while this level (¥20,000, the first
        /// amount of Level 3) is still on the tree.</summary>
        public const int SecondChanceMinimumTopLevel = 11;

        /// <summary>What Question 15 is worth when the Second Chance is taken.</summary>
        public const int SecondChancePrize = 1000000;

        /// <summary>What Question 15 is worth when the Second Chance is taken while ¥1,000,000 is still in play.</summary>
        public const int SecondChanceDoubledPrize = 2000000;

        private static readonly int[] Values =
        {
            100, 200, 300, 500, 1000,
            1500, 2500, 4000, 6000, 10000,
            20000, 50000, 100000, 250000, 1000000
        };

        /// <summary>Prize value of a level (1 to 15) in yen.</summary>
        public static int ValueOf(int level)
        {
            if (level < 1 || level > LevelCount)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, "Money tree levels run from 1 to 15.");
            }

            return Values[level - 1];
        }

        /// <summary>Formats an amount the way the show displays it, for example "¥1,000,000".</summary>
        public static string Format(int yen)
        {
            return "¥" + yen.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>Formatted prize value of a level (1 to 15).</summary>
        public static string FormatLevel(int level)
        {
            return Format(ValueOf(level));
        }
    }
}
