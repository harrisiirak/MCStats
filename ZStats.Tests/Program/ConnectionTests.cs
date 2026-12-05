using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class ConnectionTests
{
    public sealed class NothingListensRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Config(Scenario.Base);
            s.Server.Dispose();
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class NothingListens : IClassFixture<NothingListensRun>
    {
        private readonly Scenario scenario;

        public NothingListens(NothingListensRun run) => scenario = run.Scenario;

        [Fact]
        public void Says_it_could_not_connect_when_nothing_listens()
        {
            Assert.Contains($"Could not connect to MCWS at http://127.0.0.1:{scenario.Server.Port}/MCWS/v1/", scenario.Result.Lines);
        }

        [Fact]
        public void Ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }
    }

    public sealed class ServerErrorRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Config(Scenario.Base);
            s.Server.AliveStatus = 500;
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class ServerError : IClassFixture<ServerErrorRun>
    {
        private readonly Scenario scenario;

        public ServerError(ServerErrorRun run) => scenario = run.Scenario;

        [Fact]
        public void Reports_the_status_code_when_the_server_answers_with_an_error()
        {
            Assert.Contains($"Connection to http://127.0.0.1:{scenario.Server.Port}/MCWS/v1/ failed with status code 500", scenario.Result.Lines);
        }

        [Fact]
        public void Ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }
    }

    public sealed class OldVersionRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Config(Scenario.Base);
            s.Server.ProgramVersion = "28.0.92";
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class OldVersion : IClassFixture<OldVersionRun>
    {
        private readonly Scenario scenario;

        public OldVersion(OldVersionRun run) => scenario = run.Scenario;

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

        [Fact]
        public void Ends_with_the_completion_line_and_exit_code_zero()
        {
            Assert.StartsWith("Finished in ", scenario.Result.Lines[^1]);
            Assert.Equal(0, scenario.Result.ExitCode);
        }
    }

    public sealed class WrongPasswordRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Config(Scenario.Base);
            s.Server.AuthStatus = 401;
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class WrongPassword : IClassFixture<WrongPasswordRun>
    {
        private readonly Scenario scenario;

        public WrongPassword(WrongPasswordRun run) => scenario = run.Scenario;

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
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Config(Scenario.Base);
            s.Server.ReadOnly = true;
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class ReadOnly : IClassFixture<ReadOnlyRun>
    {
        private readonly Scenario scenario;

        public ReadOnly(ReadOnlyRun run) => scenario = run.Scenario;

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

        [Fact]
        public void Stops_after_the_read_only_login()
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
}
