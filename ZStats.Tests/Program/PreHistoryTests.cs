using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class PreHistoryTests
{
    const string PreHistory = "Pre History";
    const string ExceptionHeader = "An exception occurred during execution! Please report this issue to the developer:";
    const string InferenceConfig = "InferPreHistory={0}\nPreHistoryField=Pre History\n[Stats]\nenabled=1\nTemplate=[total];[prehistory]\n";

    static void InferenceFiles(Scenario s)
    {
        s.Server.Fields.Add(PreHistory);
        s.File(1, numberPlays: 2, history: "45000;45010");
        s.File(2, numberPlays: 5, imported: 1678492800, history: "45005");
        s.File(3, numberPlays: 3, imported: 0, history: "45020");
        s.File(4, numberPlays: 2, imported: Plays.Epoch(new DateTime(2023, 6, 1)), history: "45100");
        s.File(5, numberPlays: 5, imported: 1678492800, history: "45005").Set(PreHistory, "44999;44998;44997;44996");
        s.File(6, numberPlays: 1, history: "45001;45002");
    }

    public sealed class InferenceRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            InferenceFiles(s);
            s.Config(Scenario.Base + string.Format(InferenceConfig, 1));
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Inference : IClassFixture<InferenceRun>
    {
        private readonly Scenario scenario;

        public Inference(InferenceRun run) => scenario = run.Scenario;

        [Fact]
        public void Reports_no_pre_history_when_the_play_count_matches_the_history()
        {
            Assert.Equal("2;0", scenario.Server.Written(1, "Play Stats"));
        }

        [Fact]
        public void Counts_inferred_plays_in_the_total()
        {
            Assert.Equal("5;4", scenario.Server.Written(2, "Play Stats"));
        }

        [Fact]
        public void Spreads_inferred_plays_evenly_from_the_import_date_to_the_earliest_history_date()
        {
            Assert.Equal("44999;44998;44997;44996", scenario.Server.Written(2, PreHistory));
        }

        [Fact]
        public void Treats_an_import_date_before_2000_as_the_start_of_2000()
        {
            Assert.Equal("40763;36526", scenario.Server.Written(3, PreHistory));
        }

        [Fact]
        public void Starts_one_year_before_the_earliest_history_when_the_import_is_later()
        {
            Assert.Equal("44635", scenario.Server.Written(4, PreHistory));
        }

        [Fact]
        public void Does_not_write_a_pre_history_value_that_is_already_correct()
        {
            Assert.Null(scenario.Server.Written(5, PreHistory));
        }

        [Fact]
        public void Does_not_write_an_empty_pre_history_over_an_empty_field()
        {
            Assert.Null(scenario.Server.Written(1, PreHistory));
        }

        [Fact]
        public void Never_reports_a_negative_pre_history()
        {
            Assert.Equal("2;0", scenario.Server.Written(6, "Play Stats"));
        }

        [Fact]
        public void Summarises_the_pre_history_updates()
        {
            Assert.Contains("Updating Pre-History field [Pre History]", scenario.Result.Lines);
            Assert.Contains("  Updated 3 files, 3 unchanged, 0 errors", scenario.Result.Lines);
        }

        [Fact]
        public void Writes_pre_history_after_all_stats()
        {
            var writes = scenario.Server.Sent("File/SetInfo").ToList();
            var firstPre = writes.FindIndex(r => r.Query["Field"] == PreHistory);
            var lastStats = writes.FindLastIndex(r => r.Query["Field"] == "Play Stats");

            Assert.True(firstPre >= 0);
            Assert.True(firstPre > lastStats);
        }
    }

    public sealed class NoInferenceRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            InferenceFiles(s);
            s.Config(Scenario.Base + string.Format(InferenceConfig, 0));
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class NoInference : IClassFixture<NoInferenceRun>
    {
        private readonly Scenario scenario;

        public NoInference(NoInferenceRun run) => scenario = run.Scenario;

        [Fact]
        public void Leaves_inferred_plays_out_of_the_total_when_inference_is_off()
        {
            Assert.Equal("1;4", scenario.Server.Written(2, "Play Stats"));
        }

        [Fact]
        public void Writes_no_pre_history_when_inference_is_off()
        {
            Assert.DoesNotContain(scenario.Server.Sent("File/SetInfo"), r => r.Query["Field"] == PreHistory);
        }
    }

    [Fact]
    public void Writes_inferred_timestamps_in_the_configured_format()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Fields.Add(PreHistory);
            s.File(1, numberPlays: 1, history: "2023-03-15 00:00");
            s.File(2, numberPlays: 5, imported: 1678492800, history: "2023-03-20 00:00");
            s.Config(Scenario.Base + "InferPreHistory=1\nPreHistoryField=Pre History\nHistoryFormat=yyyy-MM-dd HH:mm\n[Stats]\nenabled=1\nTemplate=[total]\n");
        });

        Assert.Equal("2023-03-14 00:00;2023-03-13 00:00;2023-03-12 00:00;2023-03-11 00:00", scenario.Server.Written(2, PreHistory));
    }

    [Fact]
    public void Joins_inferred_timestamps_with_the_configured_history_separator()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Fields.Add(PreHistory);
            s.File(1, numberPlays: 1, history: "45000");
            s.File(2, numberPlays: 5, imported: 1678492800, history: "45005");
            s.Config(Scenario.Base + "InferPreHistory=1\nPreHistoryField=Pre History\nHistorySeparator=|\n[Stats]\nenabled=1\nTemplate=[total]\n");
        });

        Assert.Equal("44999|44998|44997|44996", scenario.Server.Written(2, PreHistory));
    }

    [Fact]
    public void An_unparseable_entry_with_inference_and_pending_pre_history_ends_in_the_unhandled_exception_message()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 1, history: "abc");
            s.File(2, numberPlays: 3, history: "45000");
            s.Config(Scenario.Base + "InferPreHistory=1\n[Stats]\nenabled=1\nTemplate=[total]\n");
        });

        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf(ExceptionHeader);

        Assert.True(at >= 0);
        Assert.StartsWith("System.ArgumentOutOfRangeException:", lines[at + 1]);
    }
}
