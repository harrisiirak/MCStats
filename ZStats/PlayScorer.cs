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
        readonly double[] sums;             // per token index: weighted plays for favourites, plays net of the older period for rising, matching plays for onthisday and hours
        readonly int[] recordedMatches;     // indexes of the onthisday and hours tokens
        readonly bool collectDays;          // a peakday or activedays token exists
        readonly List<int> days = new List<int>();  // day number of every recorded play of the added files, sorted on demand

        readonly bool usesPlayTime;         // a playtime token exists
        double playSeconds;                  // plays times duration, rounded per added file

        long count;
        bool daysSorted = true;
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
            var rec = new List<int>();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].playlistOnly) Active = true;
                if (tokens[i].type == TokenType.OnThisDay || tokens[i].type == TokenType.Hours) rec.Add(i);
                else if (tokens[i].type == TokenType.PeakDay || tokens[i].type == TokenType.ActiveDays) collectDays = true;
                else if (tokens[i].type == TokenType.PlayTime) usesPlayTime = true;
                if (tokens[i].type == TokenType.Favourites)
                {
                    fav.Add(i);
                    halfLifeDays[i] = (now - tokens[i].start).TotalDays;
                }
                else if (tokens[i].type == TokenType.Rising) ris.Add(i);
            }
            favourites = fav.ToArray();
            rising = ris.ToArray();
            recordedMatches = rec.ToArray();
            Reset();
        }

        public void Reset()
        {
            count = 0;
            playSeconds = 0;
            earliest = DateTime.MaxValue;
            latest = DateTime.MinValue;
            incomplete = false;
            days.Clear();
            daysSorted = true;
            Array.Clear(sums, 0, sums.Length);
        }

        public void Add(MCFile file)
        {
            if (file.NumberPlays > file.RecordedCount) incomplete = true;
            var played = file.played;
            count += played.Count;
            if (usesPlayTime) playSeconds += Math.Round(played.Count * file.Duration(), MidpointRounding.AwayFromZero);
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
            if (recordedMatches.Length > 0 || collectDays)
            {
                for (int r = 0; r < file.RecordedCount; r++)
                {
                    DateTime p = played[r];
                    foreach (int i in recordedMatches)
                        if (tokens[i].type == TokenType.Hours ? InHours(p.Hour, tokens[i]) : OnThisDay(p, tokens[i].values[0])) sums[i]++;
                    if (collectDays) days.Add((int)(p.Ticks / TimeSpan.TicksPerDay));
                }
                if (collectDays) daysSorted = false;
            }
        }

        static bool InHours(int hour, Token token)
        {
            int from = token.values[0], to = token.values[1];
            return from < to ? hour >= from && hour < to : hour >= from || hour < to;
        }

        // The play lies within N days of this date in one of the earlier years.
        // Checking only the anniversaries next to the play's year is enough because N is at most 30.
        bool OnThisDay(DateTime p, int n)
        {
            int around = now.Year - p.Year;
            for (int k = Math.Max(1, around - 1); k <= around + 1 && k < now.Year - 1; k++)
            {
                DateTime anniversary = now.Date.AddYears(-k);
                if (p >= anniversary.AddDays(-n) && p < anniversary.AddDays(n + 1)) return true;
            }
            return false;
        }

        int PeakDay()
        {
            SortDays();
            int best = 0, run = 0;
            for (int i = 0; i < days.Count; i++)
            {
                run = i > 0 && days[i] == days[i - 1] ? run + 1 : 1;
                if (run > best) best = run;
            }
            return best;
        }

        int ActiveDays()
        {
            SortDays();
            int distinct = 0;
            for (int i = 0; i < days.Count; i++)
                if (i == 0 || days[i] != days[i - 1]) distinct++;
            return distinct;
        }

        void SortDays()
        {
            if (daysSorted) return;
            days.Sort();
            daysSorted = true;
        }

        public int Value(int index)
        {
            var token = tokens[index];
            switch (token.type)
            {
                case TokenType.Favourites:
                    return Clamp(Math.Round(1000 * sums[index], MidpointRounding.AwayFromZero));
                case TokenType.Forgotten:
                    return count > 0 && latest < token.start ? Clamp(count) : 0;
                case TokenType.Discovered:
                    return count > 0 && !incomplete && earliest >= token.start ? Clamp(count) : 0;
                case TokenType.Rising:
                case TokenType.OnThisDay:
                case TokenType.Hours:
                    return Clamp(sums[index]);
                case TokenType.PeakDay:
                    return PeakDay();
                case TokenType.ActiveDays:
                    return ActiveDays();
                case TokenType.PlayTime:
                    return Clamp(playSeconds);
                default:
                    return 0;
            }
        }

        static int Clamp(double v) => v >= int.MaxValue ? int.MaxValue : v <= int.MinValue ? int.MinValue : (int)v;
    }
}
