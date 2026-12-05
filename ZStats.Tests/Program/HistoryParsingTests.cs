using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class HistoryParsingTests
{
    const string Total = "[Stats]\nenabled=1\nTemplate=[total]\n";
    const string TwoDays = "[Stats]\nenabled=1\nTemplate=[date=2023-03-15];[date=2023-03-16]\n";
    const string ExceptionHeader = "An exception occurred during execution! Please report this issue to the developer:";

    public sealed class SerialsRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: "45000;45001;45002");
            s.File(2, history: "45000,5;45001.5");
            s.File(3);
            s.File(4, numberPlays: 2, history: "45000;;45001;");
            s.File(5, numberPlays: 3, history: "45000;abc;45002");
            s.File(6, numberPlays: 2, history: " 45000 ; 45001");
            s.Config(Scenario.Base + Total);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Serials : IClassFixture<SerialsRun>
    {
        private readonly Scenario scenario;

        public Serials(SerialsRun run) => scenario = run.Scenario;

        [Fact]
        public void Counts_day_serials_separated_by_semicolons()
        {
            Assert.Equal("3", scenario.Server.Written(1, "Play Stats"));
        }

        [Fact]
        public void Accepts_a_comma_as_the_decimal_separator()
        {
            Assert.Equal("2", scenario.Server.Written(2, "Play Stats"));
        }

        [Fact]
        public void Counts_nothing_for_a_file_without_history()
        {
            Assert.Equal("0", scenario.Server.Written(3, "Play Stats"));
        }

        [Fact]
        public void Skips_empty_entries()
        {
            Assert.Equal("2", scenario.Server.Written(4, "Play Stats"));
        }

        [Fact]
        public void Reports_an_entry_it_cannot_parse_with_key_and_name()
        {
            Assert.Contains("  ERROR: Failed to parse History entry 'abc' in file 5 (Track 5)", scenario.Result.Lines);
        }

        [Fact]
        public void Keeps_the_entries_before_an_unparseable_one()
        {
            Assert.Equal("1", scenario.Server.Written(5, "Play Stats"));
        }

        [Fact]
        public void Accepts_spaces_around_entries()
        {
            Assert.Equal("2", scenario.Server.Written(6, "Play Stats"));
        }
    }

    [Fact]
    public void MidnightOffset_changes_nothing()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: "45000.02");
            s.Config(Scenario.Base + "MidnightOffset=600\n[Stats]\nenabled=1\nTemplate=[date=2023-03-15]\n");
        });

        Assert.Equal("1", scenario.Server.Written(1, "Play Stats"));
    }

    [Fact]
    public void HistorySeparator_changes_the_separator()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 2, history: "45000|45001");
            s.Config(Scenario.Base + "HistorySeparator=|\n" + Total);
        });

        Assert.Equal("2", scenario.Server.Written(1, "Play Stats"));
    }

    public sealed class GermanRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute("de_DE.UTF-8", s =>
        {
            s.File(1, numberPlays: 2, history: "45000.5;45001,5");
            s.Config(Scenario.Base + TwoDays);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class German : IClassFixture<GermanRun>
    {
        private readonly Scenario scenario;

        public German(GermanRun run) => scenario = run.Scenario;

        [Fact]
        public void Reads_dot_and_comma_decimals_under_a_comma_decimal_culture()
        {
            Assert.Equal("1;1", scenario.Server.Written(1, "Play Stats"));
        }
    }

    [Fact]
    public void Reads_dates_with_the_configured_format()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: "2023-03-15 10:00;2023-03-16 11:30");
            s.Config(Scenario.Base + "HistoryFormat=yyyy-MM-dd HH:mm\n" + TwoDays);
        });

        Assert.Equal("1;1", scenario.Server.Written(1, "Play Stats"));
    }

    [Fact]
    public void Reads_dates_with_the_culture_when_no_format_is_set()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: "3/15/2023 10:00 AM;3/16/2023 11:30 AM");
            s.Config(Scenario.Base + TwoDays);
        });

        Assert.Equal("1;1", scenario.Server.Written(1, "Play Stats"));
    }

    [Fact]
    public void The_first_entry_decides_that_the_value_is_numeric()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: "45000;2023-03-16 10:00");
            s.Config(Scenario.Base + Total);
        });

        Assert.Contains("  ERROR: Failed to parse History entry '2023-03-16 10:00' in file 1 (Track 1)", scenario.Result.Lines);
        Assert.Equal("1", scenario.Server.Written(1, "Play Stats"));
    }

    [Fact]
    public void A_history_of_only_separators_ends_in_the_unhandled_exception_message()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 0, history: ";");
            s.Config(Scenario.Base + Total);
        });

        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf(ExceptionHeader);

        Assert.True(at >= 0);
        Assert.StartsWith("System.IndexOutOfRangeException:", lines[at + 1]);
    }

    public sealed class NoHistoryRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1);
            s.File(2);
            s.Config(Scenario.Base + "RunExpressions=1\nUpdatePlaylists=1\n" + Total + "[Playlists]\nTop = [total]\n[RunBefore]\nb\n[RunAfter]\na\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class NoHistory : IClassFixture<NoHistoryRun>
    {
        private readonly Scenario scenario;

        public NoHistory(NoHistoryRun run) => scenario = run.Scenario;

        [Fact]
        public void Prints_the_no_history_error()
        {
            Assert.Contains("ERROR: Looks like there's no play History recorded in the [Play History] field.", scenario.Result.Lines);
            Assert.Contains("Please make sure your MC is configured to record PlayHistory. Check the yabb forum for details.", scenario.Result.Lines);
        }

        [Fact]
        public void Still_ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }

        [Fact]
        public void Writes_no_stats_without_history()
        {
            Assert.Empty(scenario.Server.Sent("File/SetInfo"));
        }

        [Fact]
        public void Touches_no_playlist_without_history()
        {
            Assert.Empty(scenario.Server.Sent("Playlists/List"));
        }

        [Fact]
        public void Runs_no_after_expression_without_history()
        {
            var expressions = scenario.Server.Sent("File/GetFilledTemplate");

            Assert.Equal(2, expressions.Count);
            Assert.All(expressions, e => Assert.Equal("b", e.Query["Expression"]));
        }
    }
}
