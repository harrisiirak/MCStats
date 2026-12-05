using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class StartupTests
{
    [Fact]
    public void An_invalid_config_prints_its_message_and_sends_no_request()
    {
        using var scenario = Scenario.Execute(s => s.Config("[JRiver]\nnonsense\n"));

        Assert.Contains("  Line 2: syntax error", scenario.Result.Lines);
        Assert.Empty(scenario.Server.Requests);
        Assert.DoesNotContain(scenario.Result.Lines, l => l.StartsWith("Finished in"));
        Assert.Equal(0, scenario.Result.ExitCode);
    }
}

public sealed class NumericWeekdayRun : IDisposable
{
    private const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    public Scenario Scenario { get; } = Scenario.Execute(s => s.Config(Base + "[Stats]\nenabled=1\nTemplate=[weekday=1,2]"));

    public void Dispose() => Scenario.Dispose();
}

public class NumericWeekdayTests : IClassFixture<NumericWeekdayRun>
{
    private readonly Scenario scenario;

    public NumericWeekdayTests(NumericWeekdayRun run) => scenario = run.Scenario;

    [Fact]
    public void A_numeric_weekday_token_ends_in_the_unhandled_exception_message()
    {
        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf("An exception occurred during execution! Please report this issue to the developer:");

        Assert.True(at >= 0);
        Assert.StartsWith("System.NullReferenceException:", lines[at + 1]);
    }

    [Fact]
    public void A_run_that_crashed_while_loading_sends_no_request()
    {
        Assert.Empty(scenario.Server.Requests);
    }

    [Fact]
    public void A_run_that_crashed_still_prints_the_completion_line_and_exits_with_zero()
    {
        Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
        Assert.Equal(0, scenario.Result.ExitCode);
    }
}
