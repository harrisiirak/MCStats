using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class FixedDateStatsTests
{
    const string Months = "4,1,0,0,0,1,0,0,0,0,0,2";

    static string Section(string field, string template)
        => $"[Stats]\nenabled=1\nUpdateField={field}\nTemplate={template}\n";

    static string FixedHistory() => Plays.History(
        new DateTime(2020, 12, 25, 10, 0, 0),
        new DateTime(2021, 1, 2, 10, 0, 0),
        new DateTime(2021, 1, 3, 10, 0, 0),
        new DateTime(2021, 2, 10, 10, 0, 0),
        new DateTime(2021, 12, 31, 23, 0, 0),
        new DateTime(2022, 6, 15, 10, 0, 0),
        new DateTime(2024, 1, 1, 9, 0, 0),
        new DateTime(2024, 1, 1, 21, 0, 0));

    public sealed class FixedRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 8, history: FixedHistory());
            s.File(2);
            var templates = new[]
            {
                "[total]", "[year=2021]", "[year=2021,2022]", "[month=Dec]", "[month=1,2]", "[month=1,1]",
                "[weekday=Sat,Sun]", "[weekends]", "[date=2024-01-01]", "[date=2024-01-01 08:00,12h]",
                "[perMonth]", "[perWeekday]", "[perYear,2020]", "[perYear]", $"x[perYear,{s.Now.Year + 1}]y",
            };
            var config = Scenario.Base;
            for (var i = 0; i < templates.Length; i++)
            {
                s.Server.Fields.Add($"S{i + 1}");
                config += Section($"S{i + 1}", templates[i]);
            }
            s.Config(config);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Fixed : IClassFixture<FixedRun>
    {
        private readonly Scenario scenario;

        public Fixed(FixedRun run) => scenario = run.Scenario;

        [Fact]
        public void Counts_every_play_for_total()
        {
            Assert.Equal("8", scenario.Server.Written(1, "S1"));
        }

        [Fact]
        public void Counts_plays_in_a_named_year()
        {
            Assert.Equal("4", scenario.Server.Written(1, "S2"));
        }

        [Fact]
        public void Counts_plays_in_several_named_years()
        {
            Assert.Equal("5", scenario.Server.Written(1, "S3"));
        }

        [Fact]
        public void Counts_plays_in_a_named_month_of_any_year()
        {
            Assert.Equal("2", scenario.Server.Written(1, "S4"));
        }

        [Fact]
        public void Counts_plays_in_several_numbered_months()
        {
            Assert.Equal("5", scenario.Server.Written(1, "S5"));
        }

        [Fact]
        public void Counts_a_month_listed_twice_once()
        {
            Assert.Equal("4", scenario.Server.Written(1, "S6"));
        }

        [Fact]
        public void Counts_plays_on_named_weekdays()
        {
            Assert.Equal("2", scenario.Server.Written(1, "S7"));
        }

        [Fact]
        public void Counts_weekend_plays()
        {
            Assert.Equal("2", scenario.Server.Written(1, "S8"));
        }

        [Fact]
        public void Counts_plays_on_a_date()
        {
            Assert.Equal("2", scenario.Server.Written(1, "S9"));
        }

        [Fact]
        public void Counts_plays_in_a_dated_window()
        {
            Assert.Equal("1", scenario.Server.Written(1, "S10"));
        }

        [Fact]
        public void Lists_plays_per_month_from_january()
        {
            Assert.Equal(Months, scenario.Server.Written(1, "S11"));
        }

        [Fact]
        public void Lists_plays_per_weekday_from_sunday()
        {
            Assert.Equal("1,2,0,2,0,2,1", scenario.Server.Written(1, "S12"));
        }

        [Fact]
        public void Lists_plays_per_year_from_the_given_year_to_this_year()
        {
            var tail = string.Concat(Enumerable.Repeat(",0", scenario.Now.Year - 2024));
            Assert.Equal("1,4,1,0,2" + tail, scenario.Server.Written(1, "S13"));
        }

        [Fact]
        public void Lists_plays_per_year_from_the_earliest_year_in_the_library()
        {
            var tail = string.Concat(Enumerable.Repeat(",0", scenario.Now.Year - 2024));
            Assert.Equal("1,4,1,0,2" + tail, scenario.Server.Written(1, "S14"));
        }

        [Fact]
        public void Lists_nothing_for_a_start_year_in_the_future()
        {
            Assert.Equal("xy", scenario.Server.Written(1, "S15"));
        }

        [Fact]
        public void Writes_zero_for_a_file_without_plays()
        {
            Assert.Equal("0", scenario.Server.Written(2, "S1"));
        }
    }

    [Fact]
    public void Doubles_the_month_list_when_the_token_appears_in_two_spellings()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 8, history: FixedHistory());
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nTemplate=[perMonth];[per month]\n");
        });

        Assert.Equal($"{Months},{Months};{Months},{Months}", scenario.Server.Written(1, "Play Stats"));
    }

    [Fact]
    public void PerYear_starts_at_2000_when_history_is_older()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(new DateTime(1998, 6, 1, 10, 0, 0), new DateTime(2001, 6, 1, 10, 0, 0)));
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nTemplate=[perYear]\n");
        });

        var entries = scenario.Server.Written(1, "Play Stats")!.Split(',');

        Assert.Equal(scenario.Now.Year - 2000 + 1, entries.Length);
        Assert.Equal(new[] { "0", "1", "0" }, entries.Take(3));
    }

    public sealed class MinimumDateRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 1, history: "-693593");
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nTemplate=[total];[unplayed]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class MinimumDate : IClassFixture<MinimumDateRun>
    {
        private readonly Scenario scenario;

        public MinimumDate(MinimumDateRun run) => scenario = run.Scenario;

        [Fact]
        public void A_play_dated_0001_01_01_counts_as_a_play_and_as_unplayed()
        {
            Assert.Equal("1;1", scenario.Server.Written(1, "Play Stats"));
        }
    }
}
