using System;
using System.Collections.Generic;

namespace ZStats
{
    public sealed class StatsLayout
    {
        public readonly Token[] tokens;
        public readonly Dictionary<string, int> valueIndex = new Dictionary<string, int>();
        public readonly Dictionary<string, int> yearIndex = new Dictionary<string, int>();

        public StatsLayout(List<Token> uniqueTokens)
        {
            tokens = uniqueTokens.ToArray();
            int years = 0;
            for (int i = 0; i < tokens.Length; i++)
            {
                valueIndex[tokens[i].text] = i;
                if (tokens[i].type == TokenType.PerYear)
                    yearIndex[tokens[i].text] = years++;
            }
        }
    }

    // Instances are shared between files (all unplayed files with no pre-history share one), so the arrays must never be written after Statistics computes them.
    public sealed class FileStats
    {
        public readonly StatsLayout layout;
        public readonly int[] values;       // one per token; 0 for PerYear, PerMonth and PerWeekday tokens
        public readonly int[] weekday;      // 7 values, Sunday first, repeated once per PerWeekday token
        public readonly int[] monthly;      // 12 values, January first, repeated once per PerMonth token
        public readonly int[][] yearly;     // one array per PerYear token

        public FileStats(StatsLayout layout, int[] values, int[] weekday, int[] monthly, int[][] yearly)
        {
            this.layout = layout;
            this.values = values;
            this.weekday = weekday;
            this.monthly = monthly;
            this.yearly = yearly;
        }

        public int Value(string token) => layout.valueIndex.TryGetValue(token, out int i) ? values[i] : 0;

        public int[] Years(string token) => layout.yearIndex.TryGetValue(token, out int i) ? yearly[i] : Array.Empty<int>();
    }
}
