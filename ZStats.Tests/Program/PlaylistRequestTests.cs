using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class PlaylistRequestTests
{
    const string Playlists = Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n";
    const string ExceptionHeader = "An exception occurred during execution! Please report this issue to the developer:";

    static string Play(int minutes) => Plays.History(new DateTime(2021, 1, 1, 0, 0, 0).AddMinutes(minutes));

    static string DefaultPlay => Plays.History(new DateTime(2021, 1, 1, 10, 0, 0));

    static void AssertExceptionBlock(Scenario scenario, string type)
    {
        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf(ExceptionHeader);

        Assert.True(at >= 0);
        Assert.StartsWith(type + ":", lines[at + 1]);
    }

    [Fact]
    public void Adds_files_in_batches_of_100()
    {
        using var scenario = Scenario.Execute(s =>
        {
            for (var k = 1; k <= 250; k++)
                s.File(k, history: Play(k));
            s.Config(Playlists + "[Playlists]\nAll = [total],0\n");
        });

        var keys = scenario.Server.Sent("Playlist/AddFiles").Select(r => r.Query["Keys"]).ToList();

        Assert.Equal(new[] { 100, 100, 50 }, keys.Select(k => k.Split(',').Length));
        Assert.Equal(Enumerable.Range(1, 250).Reverse().Select(k => k.ToString()), string.Join(",", keys).Split(','));
    }

    [Fact]
    public void A_failed_creation_is_reported_and_the_add_is_still_attempted()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.FailCreatePlaylist = true;
            s.File(1, history: Play(0));
            s.Config(Playlists + "[Playlists]\nTop = [total]\n");
        });

        Assert.Contains("    FAILED to create playlist!", scenario.Result.Lines);
        Assert.Equal("0", Assert.Single(scenario.Server.Sent("Playlist/AddFiles")).Query["Playlist"]);
    }

    public sealed class FailedAddRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Playlists.Add(new FakePlaylist { Id = 12, Path = "A" });
            s.Server.Playlists.Add(new FakePlaylist { Id = 13, Path = "B" });
            s.Server.FailAddFilesFor = new HashSet<int> { 12 };
            for (var k = 1; k <= 150; k++)
                s.File(k, history: Play(k));
            s.Config(Playlists + "[Playlists]\nA = [total],0\nB = [total],0\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class FailedAdd : IClassFixture<FailedAddRun>
    {
        private readonly Scenario scenario;

        public FailedAdd(FailedAddRun run) => scenario = run.Scenario;

        [Fact]
        public void A_failed_add_is_reported()
        {
            Assert.Contains("    FAILED to add files to playlist!", scenario.Result.Lines);
        }

        [Fact]
        public void A_failed_add_stops_that_playlist()
        {
            Assert.Single(scenario.Server.Sent("Playlist/AddFiles"), r => r.Query["Playlist"] == "12");
        }

        [Fact]
        public void The_next_playlist_is_still_filled()
        {
            Assert.Equal(2, scenario.Server.Sent("Playlist/AddFiles").Count(r => r.Query["Playlist"] == "13"));
        }
    }

    [Fact]
    public void Two_server_playlists_with_one_name_end_in_the_unhandled_exception_message()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Playlists.Add(new FakePlaylist { Id = 12, Path = "Top" });
            s.Server.Playlists.Add(new FakePlaylist { Id = 13, Path = "TOP" });
            s.File(1, history: DefaultPlay);
            s.Config(Playlists + "[Playlists]\nTop = [total]\n");
        });

        AssertExceptionBlock(scenario, "System.InvalidOperationException");
    }

    [Fact]
    public void A_failing_playlist_list_ends_in_the_unhandled_exception_message()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.PlaylistsListStatus = 500;
            s.File(1, history: DefaultPlay);
            s.Config(Playlists + "[Playlists]\nTop = [total]\n");
        });

        AssertExceptionBlock(scenario, "System.ArgumentNullException");
    }

    [Fact]
    public void An_XML_escaped_server_playlist_name_is_not_matched()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Playlists.Add(new FakePlaylist { Id = 12, Path = "Rock &amp; Roll" });
            s.File(1, history: DefaultPlay);
            s.Config(Playlists + "[Playlists]\nRock & Roll = [total]\n");
        });

        Assert.Contains(scenario.Server.Sent("Playlists/Add"), r => r.Query["Path"] == "Rock & Roll");
        Assert.Empty(scenario.Server.Sent("Playlist/Clear"));
    }

    [Fact]
    public void Says_so_when_no_playlists_are_defined()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: DefaultPlay);
            s.Config(Playlists);
        });

        Assert.Contains("  No playlists defined in config file", scenario.Result.Lines);
        Assert.Empty(scenario.Server.Sent("Playlists/List"));
    }

    public sealed class PlaylistsOffRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: DefaultPlay);
            s.Config(Scenario.Base + "UpdateStats=1\nUpdatePlaylists=0\n[Stats]\nenabled=1\nTemplate=[total]\n[Playlists]\nTop = [total]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class PlaylistsOff : IClassFixture<PlaylistsOffRun>
    {
        private readonly Scenario scenario;

        public PlaylistsOff(PlaylistsOffRun run) => scenario = run.Scenario;

        [Fact]
        public void Sends_no_playlist_request_when_playlists_are_off()
        {
            Assert.DoesNotContain(scenario.Server.Requests, r => r.Path.StartsWith("Playlist"));
        }

        [Fact]
        public void Does_not_prepare_playlists_when_playlists_are_off()
        {
            Assert.DoesNotContain("  Preparing playlists", scenario.Result.Lines);
        }
    }
}
