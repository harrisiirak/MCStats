using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ZStats
{

    public class Statistics
    {
        Config config;
        public List<Token> uniqueTokens = new List<Token>();
        public int totalPlays = 0;
        public int startYear;       // first year seen in PlayHistory
        PlayScorer scorer;
        StatsLayout layout;

        public Statistics(Config config)
        {
            this.config = config;
        }

        public bool Compute(List<MCFile> files)
        {
            Console.WriteLine($"  Computing statistics");

            // parse History values
            foreach (var file in files)
                file.Process(config.historyFormat, config.midnightOffset);

            // infer pre-History timestamps
            if (Program.config.inferPreHistory)
            {
                DateTime historyStart = files.Min(f => f.HistoryStart);
                foreach (var file in files)
                    file.GeneratePreHistory(historyStart);
            }

            // find earliest History date/year, expand [perYear] playlists
            totalPlays = files.Sum(f => f.played.Count);
            startYear = files.Min(f => f.startYear);
            if (startYear < 2000) startYear = 2000;

            if (config.updatePlaylists)
                config.expandPlaylistYears(startYear);

            // calculate file stats
            layout = new StatsLayout(config.uniqueTokens);
            scorer = new PlayScorer(layout.tokens, config.Now);
            ComputeAll(files);

            // populate playlists with top files
            if (config.updatePlaylists)
            { 
                Console.WriteLine($"  Preparing playlists");
                List<MCFile> sortedFiles = files.OrderByDescending(f => f.LastPlayed).ToList();
                foreach (var playlist in config.playlists)
                    PopulatePlaylist(playlist, files, sortedFiles);
            }

            return true;
        }

        private void ComputeAll(List<MCFile> files)
        {
            Token[] tokens = layout.tokens;
            int T = tokens.Length;
            DateTime recentCut = config.Now.AddMonths(-1), unpopularCut = config.Now.AddYears(-1);
            int nowYear = config.Now.Year;

            var rangeIdx = new List<int>(); var perYearIdx = new List<int>();
            int[][] distinct = new int[T][];
            int perWeekdayTokens = 0, perMonthTokens = 0;
            for (int i = 0; i < T; i++)
                switch (tokens[i].type)
                {
                    case TokenType.Range: rangeIdx.Add(i); break;
                    case TokenType.Weekday: case TokenType.Month: case TokenType.Year: distinct[i] = tokens[i].values.Distinct().ToArray(); break;
                    case TokenType.PerYear: perYearIdx.Add(i); break;
                    case TokenType.PerWeekday: perWeekdayTokens++; break;
                    case TokenType.PerMonth: perMonthTokens++; break;
                }
            DateTime[] rangeStart = rangeIdx.Select(i => tokens[i].start).ToArray();
            DateTime[] rangeEnd = rangeIdx.Select(i => tokens[i].end).ToArray();

            int[] yearHist = new int[10000], monthHist = new int[13], weekdayHist = new int[7], rangeCounts = new int[rangeIdx.Count];
            var touchedYears = new List<int>();

            FileStats Build(MCFile file)
            {
                int[] values = new int[T];
                int r = 0;
                for (int i = 0; i < T; i++)
                {
                    int v = 0;
                    switch (tokens[i].type)
                    {
                        case TokenType.Range: v = rangeCounts[r++]; break;
                        case TokenType.Weekday: foreach (int d in distinct[i]) if (d >= 0 && d < 7) v += weekdayHist[d]; break;
                        case TokenType.Month: foreach (int m in distinct[i]) if (m >= 1 && m <= 12) v += monthHist[m]; break;
                        case TokenType.Year: foreach (int y in distinct[i]) if (y >= 1 && y < 10000) v += yearHist[y]; break;
                        case TokenType.Unplayed: v = file.LastPlayed == DateTime.MinValue ? 1 : 0; break;
                        case TokenType.PreHistory: v = file.PreHistoryCount; break;
                        case TokenType.Recent: v = file.LastPlayed < recentCut ? 0 : 1; break;
                        case TokenType.Unpopular: v = file.LastPlayed < unpopularCut ? 1 : 0; break;
                    }
                    if (tokens[i].playlistOnly) v = file.played.Count > 0 ? scorer.Value(i) : 0;
                    values[i] = v;
                }
                int[] weekday = new int[7 * perWeekdayTokens];
                for (int k = 0; k < weekday.Length; k++) weekday[k] = weekdayHist[k % 7];
                int[] monthly = new int[12 * perMonthTokens];
                for (int k = 0; k < monthly.Length; k++) monthly[k] = monthHist[1 + k % 12];
                int[][] yearly = new int[perYearIdx.Count][];
                for (int k = 0; k < yearly.Length; k++)
                {
                    var vals = tokens[perYearIdx[k]].values;
                    int year1 = vals != null && vals.Count > 0 ? vals[0] : startYear;
                    int[] counts = new int[Math.Max(0, nowYear - year1 + 1)];
                    for (int j = 0; j < counts.Length; j++) { int y = year1 + j; if (y >= 1 && y < 10000) counts[j] = yearHist[y]; }
                    yearly[k] = counts;
                }
                return new FileStats(layout, values, weekday, monthly, yearly);
            }

            FileStats unplayed = null;
            foreach (var file in files)
            {
                var played = file.played;
                if (played.Count == 0)
                {
                    file.LastPlayed = DateTime.MinValue;
                    // Shared on purpose: every unplayed file with no pre-history gets the same FileStats instance.
                    if (file.PreHistoryCount == 0) { file.Stats = unplayed ??= Build(file); continue; }
                    file.Stats = Build(file);
                    continue;
                }
                DateTime earliest = DateTime.MaxValue;
                foreach (DateTime p in played)
                {
                    if (p < earliest) earliest = p;
                    int y = p.Year;
                    if (yearHist[y]++ == 0) touchedYears.Add(y);
                    monthHist[p.Month]++;
                    weekdayHist[(int)p.DayOfWeek]++;
                    for (int r = 0; r < rangeStart.Length; r++)
                        if (p >= rangeStart[r] && p < rangeEnd[r]) rangeCounts[r]++;
                }
                file.LastPlayed = earliest;
                if (scorer.Active) { scorer.Reset(); scorer.Add(file); }
                file.Stats = Build(file);
                foreach (int y in touchedYears) yearHist[y] = 0;
                touchedYears.Clear();
                Array.Clear(monthHist, 0, monthHist.Length);
                Array.Clear(weekdayHist, 0, weekdayHist.Length);
                Array.Clear(rangeCounts, 0, rangeCounts.Length);
            }
        }

        // The files of one group value; members are in tie order, scores hold the playlist-only token values by slot.
        private sealed class Group
        {
            public readonly List<MCFile> members = new List<MCFile>();
            public DateTime earliest = DateTime.MinValue;
            public int[] scores;
        }

        // The groups of one group field, in the order their first file was read, and the slot of each stored token in their scores.
        private sealed class FieldGroups
        {
            public readonly List<Group> groups = new List<Group>();
            public readonly Dictionary<int, int> slotOfToken = new Dictionary<int, int>();
        }

        // Prepared once per group field.
        private readonly Dictionary<string, FieldGroups> groupsByField = new Dictionary<string, FieldGroups>(StringComparer.OrdinalIgnoreCase);

        private FieldGroups GroupsOf(string field, List<MCFile> files, List<MCFile> sortedFiles)
        {
            if (groupsByField.TryGetValue(field, out var prepared)) return prepared;

            prepared = new FieldGroups();
            var groups = prepared.groups;
            var scored = new List<int>();
            foreach (var p in config.playlists)
                if (p.groupField != null && p.sortToken.playlistOnly && string.Equals(p.groupField, field, StringComparison.OrdinalIgnoreCase)
                    && layout.valueIndex.TryGetValue(p.sortToken.text, out int index) && !scored.Contains(index))
                    scored.Add(index);

            for (int k = 0; k < scored.Count; k++) prepared.slotOfToken[scored[k]] = k;

            var byValue = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                string value = file.getProperty(field);
                if (value.Length == 0 || byValue.ContainsKey(value)) continue;
                var group = new Group();
                byValue[value] = group;
                groups.Add(group);
            }
            foreach (var file in sortedFiles)
            {
                string value = file.getProperty(field);
                if (value.Length > 0) byValue[value].members.Add(file);
            }

            foreach (var group in groups)
            {
                foreach (var file in group.members)
                    if (file.LastPlayed != DateTime.MinValue && (group.earliest == DateTime.MinValue || file.LastPlayed < group.earliest))
                        group.earliest = file.LastPlayed;
                if (scored.Count == 0) continue;
                group.scores = new int[scored.Count];
                scorer.Reset();
                foreach (var file in group.members) scorer.Add(file);
                for (int k = 0; k < scored.Count; k++)
                    group.scores[k] = scorer.Value(scored[k]);
            }

            groupsByField[field] = prepared;
            return prepared;
        }

        private int Score(FieldGroups field, Group group, Token token)
        {
            if (token.playlistOnly) return group.scores[field.slotOfToken[layout.valueIndex[token.text]]];
            long sum = 0;
            foreach (var file in group.members) sum += file.StatsValue(token.text);
            return sum >= int.MaxValue ? int.MaxValue : (int)sum;
        }

        private void PopulateGroupedPlaylist(MCPlaylist playlist, List<MCFile> files, List<MCFile> sortedFiles)
        {
            var token = playlist.sortToken;
            var field = GroupsOf(playlist.groupField, files, sortedFiles);
            var ranked = field.groups
                .Select(g => (group: g, score: Score(field, g, token)))
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score)
                .ThenByDescending(x => x.group.earliest)
                .Select(x => x.group);
            if (playlist.max > 0) ranked = ranked.Take(playlist.max);

            playlist.files = ranked.SelectMany(g => g.members.OrderByDescending(f => f.StatsValue(token.text))).ToList();
        }

        private bool PopulatePlaylist(MCPlaylist playlist, List<MCFile> files, List<MCFile> sortedFiles)
        {
            if (playlist.groupField != null)
            {
                PopulateGroupedPlaylist(playlist, files, sortedFiles);
                return true;
            }
            return PopulatePlaylist(playlist, sortedFiles);
        }

        private bool PopulatePlaylist(MCPlaylist playlist, List<MCFile> files)
        {
            IEnumerable<MCFile> ordered;
            switch (playlist.sortToken.type)
            {
                case TokenType.Unplayed:
                    ordered = files.Where(f => f.LastPlayed == DateTime.MinValue).OrderByDescending(f => f.Imported);
                    break;
                case TokenType.Recent:
                    ordered = files.Where(f => f.LastPlayed != DateTime.MinValue).OrderByDescending(f => f.LastPlayed);
                    break;
                case TokenType.Unpopular:
                    ordered = files.Where(f => f.LastPlayed != DateTime.MinValue).OrderBy(f => f.LastPlayed);
                    break;
                case TokenType.PreHistory:
                    ordered = files.Where(f => f.PreHistoryCount > 0).OrderByDescending(f => f.PreHistoryCount);
                    break;
                default:
                    ordered = files.Where(f => f.StatsValue(playlist.sortToken.text) > 0).OrderByDescending(f => f.StatsValue(playlist.sortToken.text));
                    break;
            }

            playlist.files = (playlist.max > 0 ? ordered.Take(playlist.max) : ordered).ToList();

            return true;
        }
    }
}
