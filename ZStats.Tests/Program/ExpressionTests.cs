using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class ExpressionTests
{
    const string On = Scenario.Base + "RunExpressions=1\n[Stats]\nenabled=1\nTemplate=[total]\n";

    static void TwoFiles(Scenario s)
    {
        s.File(1, history: Plays.Days(45000, 1));
        s.File(2, history: Plays.Days(45000, 1));
    }

    public sealed class ExpressionsRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Config(On + "[RunBefore]\nsetfield(a,1)\nsecond line\n[RunAfter]\nafter\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Expressions : IClassFixture<ExpressionsRun>
    {
        private readonly Scenario scenario;

        public Expressions(ExpressionsRun run) => scenario = run.Scenario;

        [Fact]
        public void Sends_the_before_expression_once_per_file_with_its_lines_intact()
        {
            var e = scenario.Server.Sent("File/GetFilledTemplate");

            Assert.Equal("1", e[0].Query["File"]);
            Assert.Equal("setfield(a,1)\r\nsecond line", e[0].Query["Expression"]);
            Assert.Equal("2", e[1].Query["File"]);
            Assert.Equal("setfield(a,1)\r\nsecond line", e[1].Query["Expression"]);
        }

        [Fact]
        public void Sends_the_before_expression_ahead_of_the_field_check()
        {
            var requests = scenario.Server.Requests.ToList();
            var e = scenario.Server.Sent("File/GetFilledTemplate");

            Assert.True(requests.IndexOf(e[1]) < requests.FindIndex(r => r.Path == "Library/Fields"));
        }

        [Fact]
        public void Sends_the_after_expression_once_per_file_after_all_updates()
        {
            var requests = scenario.Server.Requests.ToList();
            var e = scenario.Server.Sent("File/GetFilledTemplate");
            var lastUpdate = requests.FindLastIndex(r => r.Path == "File/SetInfo");

            Assert.True(lastUpdate >= 0);
            Assert.Equal(4, e.Count);
            Assert.Equal("after", e[2].Query["Expression"]);
            Assert.Equal("after", e[3].Query["Expression"]);
            Assert.True(requests.IndexOf(e[2]) > lastUpdate);
            Assert.True(requests.IndexOf(e[3]) > lastUpdate);
        }

        [Fact]
        public void Announces_and_summarises_each_expression_pass()
        {
            var lines = scenario.Result.Lines;

            Assert.Contains("Executing [RunBefore] expression", lines);
            Assert.Contains("  file 1 of 2", lines);
            Assert.Contains("  2 files processed, 0 errors", lines);
            Assert.Contains("Executing [RunAfter] expression", lines);
        }
    }

    [Fact]
    public void A_failing_expression_is_counted_and_does_not_stop_the_run()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.FailExpressionFor = new HashSet<int> { 1 };
            s.Config(On + "[RunBefore]\nx\n");
        });

        Assert.Contains("  1 files processed, 1 errors", scenario.Result.Lines);
        Assert.NotEmpty(scenario.Server.Sent("File/SetInfo"));
    }

    [Fact]
    public void Sends_no_expression_when_expressions_are_off()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Config(Scenario.Base + "RunExpressions=0\n[Stats]\nenabled=1\nTemplate=[total]\n[RunBefore]\nx\n[RunAfter]\ny\n");
        });

        Assert.Empty(scenario.Server.Sent("File/GetFilledTemplate"));
    }

    [Fact]
    public void Does_not_run_the_after_expression_when_an_earlier_step_stopped_the_run()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.Fields.Remove("Play History");
            s.Config(On + "[RunBefore]\nb\n[RunAfter]\na\n");
        });

        var e = scenario.Server.Sent("File/GetFilledTemplate");

        Assert.Equal(2, e.Count);
        Assert.All(e, r => Assert.Equal("b", r.Query["Expression"]));
    }

    [Fact]
    public void Runs_only_the_first_search_and_the_expressions_when_stats_and_playlists_are_off()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Config(Scenario.Base + "UpdateStats=0\nUpdatePlaylists=0\nRunExpressions=1\n[Stats]\nenabled=1\nTemplate=[total]\n[RunBefore]\nb\n[RunAfter]\na\n");
        });

        Assert.Equal(
            new[] { "Alive", "Authenticate", "Files/Search", "File/GetFilledTemplate", "File/GetFilledTemplate", "File/GetFilledTemplate", "File/GetFilledTemplate" },
            scenario.Server.Requests.Select(r => r.Path));
        Assert.Equal(
            new[] { "b", "b", "a", "a" },
            scenario.Server.Sent("File/GetFilledTemplate").Select(r => r.Query["Expression"]));
    }
}
