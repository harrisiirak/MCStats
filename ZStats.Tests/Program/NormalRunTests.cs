using System.Text.RegularExpressions;
using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public sealed class NormalRun : IDisposable
{
    public Scenario Scenario { get; } = Scenario.Execute(s =>
    {
        s.File(1, history: Plays.Days(45000, 2));
        s.File(2, history: Plays.Days(45000, 1));
        s.Config(Scenario.Base +"UpdatePlaylists=1\n[Stats]\nenabled=1\nTemplate=[total]\n[Playlists]\nTop = [total],10\n");
    });

    public void Dispose() => Scenario.Dispose();
}

public class NormalRunTests : IClassFixture<NormalRun>
{
    private readonly Scenario scenario;

    public NormalRunTests(NormalRun run) => scenario = run.Scenario;

    [Fact]
    public void Sends_its_requests_in_this_order()
    {
        Assert.Equal(new[]
        {
            "Alive", "Authenticate", "Files/Search", "Library/Fields", "Files/Search",
            "File/SetInfo", "File/SetInfo", "Playlists/List", "Playlists/Add", "Playlist/AddFiles",
        }, scenario.Server.Requests.Select(r => r.Path));
    }

    [Fact]
    public void Prints_these_lines_in_this_order()
    {
        Assert.Equal(new[]
        {
            "ZStats v1.4.0 for JRiver MediaCenter, by Zybex and Harri Siirak <harri@siirak.ee>",
            "Reading config file: zstats.ini",
            $"Connecting to http://127.0.0.1:{scenario.Server.Port}/MCWS/v1/",
            "Connected to JRiver Media Center 33.0.20 on TestServer",
            "Reading file list",
            "  2 files read",
            "Checking fields",
            "Reading play history",
            "  2 files read",
            "Munching data",
            "  Computing statistics",
            "  Preparing playlists",
            "  3 play history records processed",
            "Updating statistics field [Play Stats]",
            "  updating file 1 of 2",
            "  Updated 2 files, 0 unchanged, 0 errors",
            "Updating playlists",
            "  Reading MC Playlists",
            "  Creating List: Top",
        }, scenario.Result.Lines.SkipLast(1));
    }

    [Fact]
    public void Ends_with_the_completion_line()
    {
        Assert.Matches(new Regex(@"^Finished in \d\d:\d\d:\d\d$"), scenario.Result.Lines[^1]);
    }

    [Fact]
    public void Exits_with_code_zero()
    {
        Assert.Equal(0, scenario.Result.ExitCode);
    }

    [Fact]
    public void Writes_a_carriage_return_after_a_progress_update()
    {
        Assert.Contains("  updating file 1 of 2\r", scenario.Result.Output);
    }
}
