using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class FieldCheckTests
{
    const string Stats = "[Stats]\nenabled=1\nTemplate=[total]\n";

    static void TwoFiles(Scenario s)
    {
        s.File(1, history: Plays.Days(45000, 1));
        s.File(2, history: Plays.Days(45000, 1));
    }

    public sealed class MissingHistoryFieldRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.Fields.Remove("Play History");
            s.Config(Scenario.Base + Stats);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class MissingHistoryField : IClassFixture<MissingHistoryFieldRun>
    {
        private readonly Scenario scenario;

        public MissingHistoryField(MissingHistoryFieldRun run) => scenario = run.Scenario;

        [Fact]
        public void A_missing_history_field_stops_the_run()
        {
            Assert.Contains("  history field [Play History] does not exist", scenario.Result.Lines);
            Assert.Single(scenario.Server.Sent("Files/Search"));
        }

        [Fact]
        public void A_missing_history_field_still_ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }
    }

    public sealed class CreateFieldRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.Fields.Remove("Play Stats");
            s.Config(Scenario.Base + Stats);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class CreateField : IClassFixture<CreateFieldRun>
    {
        private readonly Scenario scenario;

        public CreateField(CreateFieldRun run) => scenario = run.Scenario;

        [Fact]
        public void A_missing_update_field_is_reported_and_created()
        {
            var lines = scenario.Result.Lines.ToList();
            var missing = lines.IndexOf("  field [Play Stats] does not exist");

            Assert.True(missing >= 0);
            Assert.Equal("  Creating field 'Play Stats'", lines[missing + 1]);
            Assert.Equal("Play Stats", Assert.Single(scenario.Server.Sent("Library/CreateField")).Query["Name"]);
        }

        [Fact]
        public void The_run_continues_after_creating_a_field()
        {
            Assert.Equal(2, scenario.Server.Sent("Files/Search").Count);
        }
    }

    public sealed class CreationOffRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.Fields.Remove("Play Stats");
            s.Config(Scenario.Base + "CreateFields=0\n" + Stats);
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class CreationOff : IClassFixture<CreationOffRun>
    {
        private readonly Scenario scenario;

        public CreationOff(CreationOffRun run) => scenario = run.Scenario;

        [Fact]
        public void A_missing_update_field_stops_the_run_when_creation_is_off()
        {
            Assert.Contains("  field [Play Stats] does not exist", scenario.Result.Lines);
            Assert.Empty(scenario.Server.Sent("Library/CreateField"));
            Assert.Single(scenario.Server.Sent("Files/Search"));
        }

        [Fact]
        public void A_missing_update_field_with_creation_off_still_ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }
    }

    [Fact]
    public void A_failed_field_creation_stops_the_run()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.Fields.Remove("Play Stats");
            s.Server.FailCreateField = true;
            s.Config(Scenario.Base + Stats);
        });

        Assert.Single(scenario.Server.Sent("Library/CreateField"));
        Assert.Single(scenario.Server.Sent("Files/Search"));
    }

    public sealed class MissingGroupingFieldRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nGroupByField=Album\nTemplate=[total]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class MissingGroupingField : IClassFixture<MissingGroupingFieldRun>
    {
        private readonly Scenario scenario;

        public MissingGroupingField(MissingGroupingFieldRun run) => scenario = run.Scenario;

        [Fact]
        public void A_missing_grouping_field_stops_the_run_even_when_creation_is_on()
        {
            Assert.Contains("  grouping field [Album] does not exist", scenario.Result.Lines);
            Assert.Empty(scenario.Server.Sent("Library/CreateField"));
            Assert.Single(scenario.Server.Sent("Files/Search"));
        }

        [Fact]
        public void A_missing_grouping_field_still_ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }
    }

    [Fact]
    public void A_missing_pre_history_field_is_created()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Config(Scenario.Base + "InferPreHistory=1\nPreHistoryField=Pre History\n" + Stats);
        });

        Assert.Contains("  pre-history field [Pre History] does not exist", scenario.Result.Lines);
        Assert.Equal("Pre History", Assert.Single(scenario.Server.Sent("Library/CreateField")).Query["Name"]);
    }

    [Fact]
    public void A_missing_pre_history_field_stops_the_run_even_when_inference_is_off()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Config(Scenario.Base + "PreHistoryField=Pre History\nCreateFields=0\n" + Stats);
        });

        Assert.Contains("  pre-history field [Pre History] does not exist", scenario.Result.Lines);
        Assert.Single(scenario.Server.Sent("Files/Search"));
    }

    [Fact]
    public void Field_names_are_matched_without_regard_to_case()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.Fields.Remove("Play History");
            s.Server.Fields.Remove("Play Stats");
            s.Server.Fields.AddRange(new[] { "PLAY HISTORY", "play stats" });
            s.Config(Scenario.Base + Stats);
        });

        Assert.Empty(scenario.Server.Sent("Library/CreateField"));
        Assert.Equal(2, scenario.Server.Sent("Files/Search").Count);
    }

    [Fact]
    public void A_failing_field_list_is_reported()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.FieldsStatus = 500;
            s.Config(Scenario.Base + Stats);
        });

        Assert.Contains("  Failed to get list of Fields!", scenario.Result.Lines);
        Assert.Single(scenario.Server.Sent("Files/Search"));
    }
}
