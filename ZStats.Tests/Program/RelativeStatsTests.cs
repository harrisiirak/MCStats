using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class RelativeStatsTests
{
    static string Section(string field, string template)
        => $"[Stats]\nenabled=1\nUpdateField={field}\nTemplate={template}\n";

    public sealed class RelativeRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var n = s.Now;
            s.File(1, history: Plays.History(Plays.EarlierToday(n), Plays.Yesterday(n), Plays.Yesterday(n).AddMinutes(1), n.AddDays(-3)));
            s.File(2, history: Plays.History(Plays.EarlierThisWeek(n), Plays.LastWeek(n), Plays.LastWeek(n).AddMinutes(1), n.AddDays(-20)));
            s.File(3, history: Plays.History(Plays.EarlierThisMonth(n), Plays.LastMonth(n), Plays.LastMonth(n).AddMinutes(1), n.AddDays(-70)));
            s.File(4, history: Plays.History(Plays.EarlierThisYear(n), Plays.LastYear(n), Plays.LastYear(n).AddMinutes(1), n.AddDays(-800)));
            s.File(5, history: Plays.History(n.AddHours(-2), n.AddHours(-30), n.AddDays(-3)));
            s.File(6, history: Plays.History(new[] { Plays.EarlierToday(n) }
                .Concat(Enumerable.Range(1, 13).Select(d => n.Date.AddDays(-d).AddHours(12))).ToArray()));
            s.File(7, history: Plays.History(n.AddDays(-10), n.AddDays(-15), n.AddDays(-60), n.AddMonths(-12).AddMinutes(30)));
            var templates = new[]
            {
                "[today];[today-1]", "[week];[week-1]", "[month];[month-1]", "[year];[year-1]",
                "[now-1d,1d];[now-1w,1w]", "[week]", "[now-1m,1m];[now-12m]",
            };
            var config = Scenario.Base + "WeekStart=sunday\n";
            for (var i = 0; i < templates.Length; i++)
            {
                s.Server.Fields.Add($"R{i + 1}");
                config += Section($"R{i + 1}", templates[i]);
            }
            s.Config(config);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Relative : IClassFixture<RelativeRun>
    {
        private readonly Scenario scenario;

        public Relative(RelativeRun run) => scenario = run.Scenario;

        [Fact]
        public void Counts_plays_today_and_yesterday()
        {
            Assert.Equal("1;2", scenario.Server.Written(1, "R1"));
        }

        [Fact]
        public void Counts_plays_this_week_and_last_week()
        {
            Assert.Equal("1;2", scenario.Server.Written(2, "R2"));
        }

        [Fact]
        public void Counts_plays_this_month_and_last_month()
        {
            Assert.Equal("1;2", scenario.Server.Written(3, "R3"));
        }

        [Fact]
        public void Counts_plays_this_year_and_last_year()
        {
            Assert.Equal("1;2", scenario.Server.Written(4, "R4"));
        }

        [Fact]
        public void Counts_plays_in_the_last_day_and_the_last_week()
        {
            Assert.Equal("1;3", scenario.Server.Written(5, "R5"));
        }

        [Fact]
        public void Starts_the_week_on_monday_whatever_WeekStart_says()
        {
            var n = scenario.Now;
            Assert.Equal((((int)n.DayOfWeek + 6) % 7 + 1).ToString(), scenario.Server.Written(6, "R6"));
        }

        [Fact]
        public void Counts_plays_in_the_month_window_and_in_the_hour_a_year_ago()
        {
            Assert.Equal("2;1", scenario.Server.Written(7, "R7"));
        }
    }

    public sealed class RecencyRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var n = s.Now;
            s.File(1, history: Plays.History(n.AddDays(-10)));
            s.File(2, history: Plays.History(n.AddDays(-60)));
            s.File(3, history: Plays.History(n.AddDays(-400), Plays.Yesterday(n)));
            s.File(4);
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nTemplate=[recent];[unpopular];[unplayed]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Recency : IClassFixture<RecencyRun>
    {
        private readonly Scenario scenario;

        public Recency(RecencyRun run) => scenario = run.Scenario;

        [Fact]
        public void A_file_first_played_within_a_month_is_recent()
        {
            Assert.Equal("1;0;0", scenario.Server.Written(1, "Play Stats"));
        }

        [Fact]
        public void A_file_first_played_two_months_ago_is_neither_recent_nor_unpopular()
        {
            Assert.Equal("0;0;0", scenario.Server.Written(2, "Play Stats"));
        }

        [Fact]
        public void A_file_first_played_over_a_year_ago_is_unpopular_even_if_played_yesterday()
        {
            Assert.Equal("0;1;0", scenario.Server.Written(3, "Play Stats"));
        }

        [Fact]
        public void A_file_never_played_is_unpopular_and_unplayed()
        {
            Assert.Equal("0;1;1", scenario.Server.Written(4, "Play Stats"));
        }
    }
}
