using System;
using System.Collections.Generic;

namespace ZStats
{
    // Values of the playlist-only tokens for one track, or for several tracks taken as one.
    public sealed class PlayScorer
    {
        readonly Token[] tokens;
        readonly DateTime now;
        readonly int[] favourites;          // indexes of the favourites tokens
        readonly int[] rising;              // indexes of the rising tokens
        readonly double[] halfLifeDays;     // per token index, for favourites tokens
        readonly double[] sums;             // per token index: weighted plays for favourites, plays net of the older period for rising

        int count;
        DateTime earliest, latest;
        bool incomplete;                    // a file has more plays than its history holds

        public bool Active { get; }

        public PlayScorer(Token[] tokens, DateTime now)
        {
            this.tokens = tokens;
            this.now = now;
            halfLifeDays = new double[tokens.Length];
            sums = new double[tokens.Length];
            var fav = new List<int>();
            var ris = new List<int>();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].playlistOnly) Active = true;
                if (tokens[i].type == TokenType.Favourites)
                {
                    fav.Add(i);
                    halfLifeDays[i] = (now - tokens[i].start).TotalDays;
                }
                else if (tokens[i].type == TokenType.Rising) ris.Add(i);
            }
            favourites = fav.ToArray();
            rising = ris.ToArray();
            Reset();
        }

        public void Reset()
        {
            count = 0;
            earliest = DateTime.MaxValue;
            latest = DateTime.MinValue;
            incomplete = false;
            Array.Clear(sums, 0, sums.Length);
        }

        public void Add(MCFile file)
        {
            if (file.NumberPlays > file.RecordedCount) incomplete = true;
            var played = file.played;
            count += played.Count;
            foreach (DateTime p in played)
            {
                if (p < earliest) earliest = p;
                if (p > latest) latest = p;
                foreach (int i in favourites)
                {
                    double age = p > now ? 0 : (now - p).TotalDays;
                    sums[i] += Math.Pow(0.5, age / halfLifeDays[i]);
                }
                foreach (int i in rising)
                {
                    if (p >= now) continue;
                    if (p >= tokens[i].end) sums[i]++;
                    else if (p >= tokens[i].start) sums[i]--;
                }
            }
        }

        public int Value(int index)
        {
            var token = tokens[index];
            switch (token.type)
            {
                case TokenType.Favourites:
                    return Clamp(Math.Round(1000 * sums[index], MidpointRounding.AwayFromZero));
                case TokenType.Forgotten:
                    return count > 0 && latest < token.start ? count : 0;
                case TokenType.Discovered:
                    return count > 0 && !incomplete && earliest >= token.start ? count : 0;
                case TokenType.Rising:
                    return (int)sums[index];
                default:
                    return 0;
            }
        }

        static int Clamp(double v) => v >= int.MaxValue ? int.MaxValue : (int)v;
    }
}
