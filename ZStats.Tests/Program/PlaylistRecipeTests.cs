using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class PlaylistRecipeTests
{
    const string Playlists = Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n";

    static string Id(Scenario s, string name) => s.Server.Playlists.Single(p => p.Path == name).Id.ToString();

    static string Keys(Scenario s, string name) => s.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == Id(s, name)).Query["Keys"];

    public sealed class FavouritesRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            s.File(1, history: Plays.History(now.AddDays(-1), now.AddDays(-2)));
            s.File(2, history: Plays.History(now.AddDays(-365), now.AddDays(-366), now.AddDays(-367)));
            s.File(3);
            s.Config(Playlists + "[Playlists]\nFav = [favourites],100\nFav10 = [favourites,10d],100\nAmerican = [favorites],100\nTotal = [total],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Favourites : IClassFixture<FavouritesRun>
    {
        private readonly Scenario scenario;

        public Favourites(FavouritesRun run) => scenario = run.Scenario;

        [Fact]
        public void Two_plays_this_week_outrank_three_plays_a_year_ago()
        {
            Assert.Equal("2,1", Keys(scenario, "Total"));
            Assert.Equal("1,2", Keys(scenario, "Fav"));
        }

        [Fact]
        public void A_short_half_life_drops_year_old_plays_to_zero()
        {
            Assert.Equal("1", Keys(scenario, "Fav10"));
        }

        [Fact]
        public void The_american_spelling_gives_the_same_list()
        {
            Assert.Equal("1,2", Keys(scenario, "American"));
        }
    }

    public sealed class ForgottenRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            s.File(1, history: Plays.History(now.AddMonths(-7), now.AddMonths(-8)));
            s.File(2, history: Plays.History(now.AddMonths(-9), now.AddMonths(-10), now.AddMonths(-11), now.AddDays(-7)));
            s.File(3, history: Plays.History(now.AddMonths(-10), now.AddMonths(-11), now.AddMonths(-12)));
            s.File(4);
            s.File(5, history: Plays.History(now.AddMonths(-5)));
            s.File(6, history: Plays.History(now.AddMonths(-12), now.AddDays(2)));
            s.Config(Playlists + "[Playlists]\nForgotten = [forgotten],100\nForgotten3 = [forgotten,3m],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Forgotten : IClassFixture<ForgottenRun>
    {
        private readonly Scenario scenario;

        public Forgotten(ForgottenRun run) => scenario = run.Scenario;

        [Fact]
        public void Lists_tracks_not_played_for_six_months_by_total_plays()
        {
            Assert.Equal("3,1", Keys(scenario, "Forgotten"));
        }

        [Fact]
        public void A_shorter_period_lists_more_tracks()
        {
            Assert.Equal("3,1,5", Keys(scenario, "Forgotten3"));
        }

        [Fact]
        public void A_play_dated_after_run_time_keeps_a_track_from_being_forgotten()
        {
            Assert.DoesNotContain("6", Keys(scenario, "Forgotten3").Split(','));
        }
    }

    public sealed class DiscoveredRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            var e = Plays.EarlierThisYear(now);
            s.File(1, history: Plays.History(e, e.AddSeconds(30)));
            s.File(2, history: Plays.History(Plays.LastYear(now), e, e.AddSeconds(30)));
            s.File(3, history: Plays.History(e), numberPlays: 5);
            s.File(4, history: Plays.History(e));
            s.File(5, history: Plays.History(e) + ";abc", numberPlays: 10);
            s.Config(Playlists + "[Playlists]\nNew = [discovered],100\nNewYear = [discovered,year],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Discovered : IClassFixture<DiscoveredRun>
    {
        private readonly Scenario scenario;

        public Discovered(DiscoveredRun run) => scenario = run.Scenario;

        [Fact]
        public void Lists_tracks_first_played_this_year_by_plays()
        {
            Assert.Equal("1,4", Keys(scenario, "New"));
        }

        [Fact]
        public void The_year_setting_is_the_default()
        {
            Assert.Equal("1,4", Keys(scenario, "NewYear"));
        }

        [Fact]
        public void Leaves_out_a_track_with_an_earlier_play()
        {
            Assert.DoesNotContain("2", Keys(scenario, "New").Split(','));
        }

        [Fact]
        public void Leaves_out_a_track_with_more_plays_than_its_history_holds()
        {
            Assert.DoesNotContain("3", Keys(scenario, "New").Split(','));
        }

        [Fact]
        public void Leaves_out_a_track_whose_history_stopped_parsing_short_of_its_play_count()
        {
            Assert.DoesNotContain("5", Keys(scenario, "New").Split(','));
        }
    }

    public sealed class RollingDiscoveryRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            s.File(1, history: Plays.History(now.AddDays(-30), now.AddDays(-20)));
            s.File(2, history: Plays.History(now.AddDays(-120), now.AddDays(-10)));
            s.Config(Playlists + "[Playlists]\nNew = [discovered,3m],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class RollingDiscovery : IClassFixture<RollingDiscoveryRun>
    {
        private readonly Scenario scenario;

        public RollingDiscovery(RollingDiscoveryRun run) => scenario = run.Scenario;

        [Fact]
        public void A_rolling_window_lists_tracks_first_played_inside_it()
        {
            Assert.Equal("1", Keys(scenario, "New"));
        }
    }

    public sealed class RisingRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            s.File(1, history: Plays.History(now.AddDays(-5), now.AddDays(-10), now.AddDays(-15), now.AddDays(-45)));
            s.File(2, history: Plays.History(now.AddDays(-6), now.AddDays(-20), now.AddDays(-35), now.AddDays(-50)));
            s.File(3, history: Plays.History(now.AddDays(-3), now.AddDays(-40), now.AddDays(-45), now.AddDays(-52)));
            s.File(4, history: Plays.History(now.AddDays(-2)));
            s.File(5, history: Plays.History(now.AddDays(2)));
            s.Config(Playlists + "[Playlists]\nRising = [rising],100\nRising7 = [rising,1w],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Rising : IClassFixture<RisingRun>
    {
        private readonly Scenario scenario;

        public Rising(RisingRun run) => scenario = run.Scenario;

        [Fact]
        public void Lists_tracks_played_more_in_the_last_30_days_than_in_the_30_before()
        {
            Assert.Equal("1,4", Keys(scenario, "Rising"));
        }

        [Fact]
        public void Leaves_out_equal_and_falling_counts()
        {
            Assert.DoesNotContain("2", Keys(scenario, "Rising").Split(','));
            Assert.DoesNotContain("3", Keys(scenario, "Rising").Split(','));
        }

        [Fact]
        public void A_period_of_one_week_compares_the_last_two_weeks()
        {
            Assert.Equal("4,2,3", Keys(scenario, "Rising7"));
        }

        [Fact]
        public void A_play_dated_after_run_time_is_not_counted()
        {
            Assert.DoesNotContain("5", Keys(scenario, "Rising").Split(','));
        }
    }
}
