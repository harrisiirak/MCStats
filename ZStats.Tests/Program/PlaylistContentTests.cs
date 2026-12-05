using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class PlaylistContentTests
{
    const string Playlists = Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n";

    static DateTime At(int month, int day) => new(2021, month, day, 10, 0, 0);

    static string Keys(Scenario scenario, string name)
    {
        var id = scenario.Server.Playlists.Single(p => p.Path == name).Id.ToString();
        return scenario.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == id).Query["Keys"];
    }

    static List<string> AddedPaths(Scenario scenario) => scenario.Server.Sent("Playlists/Add").Select(r => r.Query["Path"]).ToList();

    public sealed class ContentRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            // File 1 is played first and last: its earliest play (Jan 1) precedes file 2's (Feb 1) but its latest (Jun 1) follows file 2's (Feb 3), so the two orders disagree.
            s.File(1, history: Plays.History(At(1, 1), At(1, 2), At(6, 1)), numberPlays: 3);
            s.File(2, history: Plays.History(At(2, 1), At(2, 2), At(2, 3)), numberPlays: 3);
            s.File(3, history: Plays.History(At(3, 1)), numberPlays: 1);
            s.File(4, imported: 1600000000);
            s.File(5, imported: 1700000000);
            s.File(6, history: Plays.History(At(4, 1), At(4, 2)), numberPlays: 5);
            s.File(7, history: Plays.History(At(5, 1)), numberPlays: 2);
            s.Server.Playlists.Add(new FakePlaylist { Id = 12, Path = @"top\all" });
            s.Config(Playlists
                + "[Playlists]\n"
                + "Top\\All = [total],100\n"
                + "Top\\Two = [total],2\n"
                + "Top\\Unlimited = [total],0\n"
                + "Recent = [recent],100\n"
                + "Unpopular = [unpopular],100\n"
                + "Unplayed = [unplayed],100\n"
                + "Pre = [preHistory],100\n"
                + "Empty = [year=2019],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Content : IClassFixture<ContentRun>
    {
        private readonly Scenario scenario;

        public Content(ContentRun run) => scenario = run.Scenario;

        [Fact]
        public void Orders_by_count_and_breaks_ties_by_earliest_play_newest_first()
        {
            Assert.Equal("2,1,6,7,3", Keys(scenario, @"top\all"));
        }

        [Fact]
        public void Leaves_out_files_with_a_zero_count()
        {
            var keys = Keys(scenario, @"top\all").Split(',');

            Assert.DoesNotContain("4", keys);
            Assert.DoesNotContain("5", keys);
        }

        [Fact]
        public void Cuts_the_list_at_its_size()
        {
            Assert.Equal("2,1", Keys(scenario, @"Top\Two"));
        }

        [Fact]
        public void A_size_of_zero_means_no_limit()
        {
            Assert.Equal("2,1,6,7,3", Keys(scenario, @"Top\Unlimited"));
        }

        [Fact]
        public void Recent_orders_played_files_by_earliest_play_newest_first()
        {
            Assert.Equal("7,6,3,2,1", Keys(scenario, "Recent"));
        }

        [Fact]
        public void Unpopular_orders_played_files_by_earliest_play_oldest_first()
        {
            Assert.Equal("1,2,3,6,7", Keys(scenario, "Unpopular"));
        }

        [Fact]
        public void Unplayed_orders_never_played_files_by_import_date_newest_first()
        {
            Assert.Equal("5,4", Keys(scenario, "Unplayed"));
        }

        [Fact]
        public void PreHistory_orders_by_the_number_of_plays_missing_from_history()
        {
            Assert.Equal("6,7", Keys(scenario, "Pre"));
        }

        [Fact]
        public void A_playlist_without_matching_files_gets_no_files()
        {
            var id = scenario.Server.Playlists.Single(p => p.Path == "Empty").Id.ToString();

            Assert.Contains("Empty", AddedPaths(scenario));
            Assert.DoesNotContain(scenario.Server.Sent("Playlist/AddFiles"), r => r.Query["Playlist"] == id);
        }

        [Fact]
        public void Clears_an_existing_playlist_matched_without_regard_to_case()
        {
            Assert.Contains(scenario.Server.Sent("Playlist/Clear"), r => r.Query["Playlist"] == "12");
            Assert.DoesNotContain(@"Top\All", AddedPaths(scenario));
            Assert.Contains(@"  Updating List: Top\All", scenario.Result.Lines);
        }

        [Fact]
        public void Creates_a_missing_playlist_in_overwrite_mode()
        {
            Assert.Contains(scenario.Server.Sent("Playlists/Add"),
                r => r.Query["Path"] == @"Top\Two" && r.Query["Type"] == "Playlist" && r.Query["CreateMode"] == "Overwrite");
            Assert.Contains(@"  Creating List: Top\Two", scenario.Result.Lines);
        }

        [Fact]
        public void Handles_playlists_in_config_order()
        {
            Assert.Equal(new[] { @"Top\Two", @"Top\Unlimited", "Recent", "Unpopular", "Unplayed", "Pre", "Empty" }, AddedPaths(scenario));
        }
    }

    public sealed class MinimumDatePlaylistRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: "-693593", numberPlays: 1);
            s.File(2, history: Plays.History(At(1, 1)));
            s.Config(Playlists + "[Playlists]\nTotal = [total]\nUnplayed = [unplayed]\nRecent = [recent]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class MinimumDatePlaylist : IClassFixture<MinimumDatePlaylistRun>
    {
        private readonly Scenario scenario;

        public MinimumDatePlaylist(MinimumDatePlaylistRun run) => scenario = run.Scenario;

        [Fact]
        public void A_file_played_on_0001_01_01_is_listed_as_unplayed()
        {
            Assert.Equal("1", Keys(scenario, "Unplayed"));
        }

        [Fact]
        public void It_is_also_listed_by_play_count()
        {
            Assert.Equal("2,1", Keys(scenario, "Total"));
        }

        [Fact]
        public void It_is_not_listed_as_recent()
        {
            Assert.Equal("2", Keys(scenario, "Recent"));
        }
    }

    public sealed class PerYearRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(new DateTime(2022, 3, 1, 10, 0, 0), new DateTime(2022, 3, 2, 10, 0, 0)));
            s.File(2, history: Plays.History(new DateTime(2022, 4, 1, 10, 0, 0)));
            s.Config(Playlists + $"[Playlists]\nYear [year] best = [perYear],10\nPlain = [perYear,{s.Now.Year - 1}],10\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class PerYear : IClassFixture<PerYearRun>
    {
        private readonly Scenario scenario;

        public PerYear(PerYearRun run) => scenario = run.Scenario;

        [Fact]
        public void Expands_a_per_year_playlist_from_the_earliest_year_using_the_year_placeholder()
        {
            var year = scenario.Now.Year;
            var expected = Enumerable.Range(2022, year - 2022 + 1).Select(y => $"Year {y} best").Concat(new[] { $"Plain ({year - 1})", $"Plain ({year})" });

            Assert.Equal(expected, AddedPaths(scenario));
        }

        [Fact]
        public void Expands_a_per_year_playlist_from_its_start_year_with_a_year_suffix()
        {
            var year = scenario.Now.Year;
            var expected = Enumerable.Range(2022, year - 2022 + 1).Select(y => $"Year {y} best").Concat(new[] { $"Plain ({year - 1})", $"Plain ({year})" });

            Assert.Equal(expected, AddedPaths(scenario));
        }

        [Fact]
        public void Fills_each_year_with_that_years_plays()
        {
            Assert.Equal("1,2", Keys(scenario, "Year 2022 best"));
        }
    }
}
