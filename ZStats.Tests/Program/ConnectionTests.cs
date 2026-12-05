using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class ConnectionTests
{
    private const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    [Fact]
    public void Says_it_could_not_connect_when_nothing_listens()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Config(Base);
            s.Server.Dispose();
        });

        Assert.Contains($"Could not connect to MCWS at http://127.0.0.1:{scenario.Server.Port}/MCWS/v1/", scenario.Result.Lines);
        Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
    }

    [Fact]
    public void Reports_the_status_code_when_the_server_answers_with_an_error()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Config(Base);
            s.Server.AliveStatus = 500;
        });

        Assert.Contains($"Connection to http://127.0.0.1:{scenario.Server.Port}/MCWS/v1/ failed with status code 500", scenario.Result.Lines);
    }
}

public sealed class OldVersionRun : IDisposable
{
    private const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    public Scenario Scenario { get; } = Scenario.Execute(s =>
    {
        s.Config(Base);
        s.Server.ProgramVersion = "28.0.92";
    });

    public void Dispose() => Scenario.Dispose();
}

public class OldVersionTests : IClassFixture<OldVersionRun>
{
    private readonly Scenario scenario;

    public OldVersionTests(OldVersionRun run) => scenario = run.Scenario;

    [Fact]
    public void Asks_for_an_upgrade_below_version_28_0_93()
    {
        Assert.Contains("This application requires MC 28.0.93 or above. Please upgrade.", scenario.Result.Lines);
    }

    [Fact]
    public void Stops_after_the_version_check()
    {
        Assert.Equal(new[] { "Alive" }, scenario.Server.Requests.Select(r => r.Path));
    }
}

public sealed class WrongPasswordRun : IDisposable
{
    private const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    public Scenario Scenario { get; } = Scenario.Execute(s =>
    {
        s.Config(Base);
        s.Server.AuthStatus = 401;
    });

    public void Dispose() => Scenario.Dispose();
}

public class WrongPasswordTests : IClassFixture<WrongPasswordRun>
{
    private readonly Scenario scenario;

    public WrongPasswordTests(WrongPasswordRun run) => scenario = run.Scenario;

    [Fact]
    public void Prints_the_invalid_credentials_line()
    {
        Assert.Contains("Invalid MCWS credentials - please check username and password", scenario.Result.Lines);
    }

    [Fact]
    public void Also_prints_the_generic_authentication_failure_line()
    {
        Assert.Contains("Authentication failed with error 401", scenario.Result.Lines);
    }

    [Fact]
    public void Stops_after_the_failed_login()
    {
        Assert.Equal(new[] { "Alive", "Authenticate" }, scenario.Server.Requests.Select(r => r.Path));
    }

    [Fact]
    public void Ends_with_the_completion_line_and_exit_code_zero()
    {
        Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
        Assert.Equal(0, scenario.Result.ExitCode);
    }
}

public sealed class ReadOnlyRun : IDisposable
{
    private const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    public Scenario Scenario { get; } = Scenario.Execute(s =>
    {
        s.Config(Base);
        s.Server.ReadOnly = true;
    });

    public void Dispose() => Scenario.Dispose();
}

public class ReadOnlyTests : IClassFixture<ReadOnlyRun>
{
    private readonly Scenario scenario;

    public ReadOnlyTests(ReadOnlyRun run) => scenario = run.Scenario;

    [Fact]
    public void Prints_the_read_only_line()
    {
        Assert.Contains("Authenticated in Read-Only mode - please check username and password", scenario.Result.Lines);
    }

    [Fact]
    public void Prints_no_generic_failure_line_for_a_read_only_login()
    {
        Assert.DoesNotContain(scenario.Result.Lines, l => l.StartsWith("Authentication failed"));
    }
}
