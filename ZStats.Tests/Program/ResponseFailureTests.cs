using System.Text;
using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class ResponseFailureTests
{
    const string Stats = "[Stats]\nenabled=1\nTemplate=[total]\n";
    const string Failed = "  Failed to understand MCWS response!";
    const string ExceptionHeader = "An exception occurred during execution! Please report this issue to the developer:";

    static readonly byte[] Bom = { 0xEF, 0xBB, 0xBF, 0xEF, 0xBB, 0xBF };

    static Scenario Run(Action<FakeMcws> setBodies)
        => Scenario.Execute(s =>
        {
            s.File(1, history: Plays.Days(45000, 1));
            s.File(2, history: Plays.Days(45000, 1));
            setBodies(s.Server);
            s.Config(Scenario.Base + Stats);
        });

    static byte[] BomThen(string array) => Bom.Concat(Encoding.UTF8.GetBytes(array)).ToArray();

    static void AssertFailsAfter(Scenario scenario, string reading)
    {
        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf(reading);

        Assert.True(at >= 0);
        Assert.Equal(Failed, lines[at + 1]);
    }

    static void AssertFailsTheSecondRead(Scenario scenario)
    {
        AssertFailsAfter(scenario, "Reading play history");
        Assert.Empty(scenario.Server.Sent("File/SetInfo"));
    }

    static void AssertExceptionBlock(Scenario scenario, string type)
    {
        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf(ExceptionHeader);

        Assert.True(at >= 0);
        Assert.StartsWith(type + ":", lines[at + 1]);
    }

    [Fact]
    public void A_key_given_as_a_string_fails_the_second_read()
    {
        using var scenario = Run(server => server.SetSearchBody(1, """[{"Key": "1","Name": "t","Date Imported": 1,"Number Plays": 0}]"""));

        AssertFailsTheSecondRead(scenario);
    }

    [Fact]
    public void A_key_given_as_a_fraction_fails_the_second_read()
    {
        using var scenario = Run(server => server.SetSearchBody(1, """[{"Key": 1.0,"Name": "t","Date Imported": 1,"Number Plays": 0}]"""));

        AssertFailsTheSecondRead(scenario);
    }

    [Fact]
    public void A_name_given_as_a_number_fails_the_second_read()
    {
        using var scenario = Run(server => server.SetSearchBody(1, """[{"Key": 1,"Name": 5,"Date Imported": 1,"Number Plays": 0}]"""));

        AssertFailsTheSecondRead(scenario);
    }

    [Fact]
    public void An_unpaired_surrogate_escape_in_the_name_fails_the_second_read()
    {
        using var scenario = Run(server => server.SetSearchBody(1, """[{"Key": 1,"Name": "a\uD800b","Date Imported": 1,"Number Plays": 0}]"""));

        AssertFailsTheSecondRead(scenario);
    }

    [Fact]
    public void Text_after_the_closing_bracket_fails_the_second_read()
    {
        using var scenario = Run(server => server.SetSearchBody(1, """[{"Key": 1,"Name": "t","Date Imported": 1,"Number Plays": 0}] x"""));

        AssertFailsTheSecondRead(scenario);
    }

    [Fact]
    public void A_second_response_starting_with_a_byte_order_mark_character_fails()
    {
        using var scenario = Run(server => server.SetSearchBody(1, BomThen("""[{"Key": 1,"Name": "t","Date Imported": 1,"Number Plays": 0}]""")));

        AssertFailsTheSecondRead(scenario);
    }

    [Fact]
    public void A_first_response_starting_with_a_byte_order_mark_character_fails()
    {
        using var scenario = Run(server => server.SetSearchBody(0, BomThen("""[{"Key": 1,"Name": "t","Date Imported": 1,"Number Plays": 0}]""")));

        AssertFailsAfter(scenario, "Reading file list");
    }

    [Fact]
    public void A_key_given_as_a_string_fails_the_first_read()
    {
        using var scenario = Run(server => server.SetSearchBody(0, """[{"Key": "1","Name": "t","Date Imported": 1,"Number Plays": 0}]"""));

        AssertFailsAfter(scenario, "Reading file list");
    }

    public sealed class SurrogateInGroupRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "Album", "Album Stats" });
            s.File(1, history: Plays.Days(45000, 1));
            s.File(2, history: Plays.Days(45000, 1));
            s.Server.SetSearchBody(1, """
                [
                {"Key": 1,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "45000","Album": "ok"},
                {"Key": 2,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "45000","Album": "a\uD800b"}
                ]
                """);
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nUpdateField=Album Stats\nGroupByField=Album\nTemplate=[total]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class SurrogateInGroup : IClassFixture<SurrogateInGroupRun>
    {
        private readonly Scenario scenario;

        public SurrogateInGroup(SurrogateInGroupRun run) => scenario = run.Scenario;

        [Fact]
        public void An_unpaired_surrogate_escape_in_a_grouping_field_is_accepted_at_read_time()
        {
            var lines = scenario.Result.Lines;

            Assert.Equal(2, lines.Count(l => l == "  2 files read"));
            Assert.Contains("Updating statistics field [Album Stats], grouped by [Album]", lines);
        }

        [Fact]
        public void It_raises_an_invalid_operation_exception_when_stats_are_updated()
        {
            AssertExceptionBlock(scenario, "System.InvalidOperationException");
        }

        [Fact]
        public void The_progress_line_for_the_first_file_is_printed_before_the_exception()
        {
            var lines = scenario.Result.Lines.ToList();
            var progress = lines.IndexOf("  updating file 1 of 2");

            Assert.True(progress >= 0);
            Assert.True(progress < lines.IndexOf(ExceptionHeader));
        }

        [Fact]
        public void No_field_is_written_before_the_exception()
        {
            Assert.Empty(scenario.Server.Sent("File/SetInfo"));
        }
    }

    [Fact]
    public void A_null_array_element_raises_an_exception_while_computing()
    {
        using var scenario = Run(server => server.SetSearchBody(1, """[null,{"Key": 2,"Name": "t","Date Imported": 1,"Number Plays": 0}]"""));

        var lines = scenario.Result.Lines.ToList();

        Assert.Contains("  Computing statistics", lines);
        Assert.True(lines.IndexOf("  Computing statistics") < lines.IndexOf(ExceptionHeader));
        AssertExceptionBlock(scenario, "System.NullReferenceException");
    }

    [Fact]
    public void A_body_of_null_raises_an_exception_instead_of_the_parse_message()
    {
        using var scenario = Run(server => server.SetSearchBody(1, "null"));

        AssertExceptionBlock(scenario, "System.NullReferenceException");
        Assert.DoesNotContain(Failed, scenario.Result.Lines);
    }
}
