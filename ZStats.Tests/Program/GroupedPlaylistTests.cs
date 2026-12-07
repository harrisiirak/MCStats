using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class GroupedPlaylistTests
{
    const string Playlists = Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n";

    static DateTime On(int month, int day, int hour = 10) => new(2021, month, day, hour, 0, 0);

    static string Id(Scenario s, string name) => s.Server.Playlists.Single(p => p.Path == name).Id.ToString();
    static string Keys(Scenario s, string name) => s.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == Id(s, name)).Query["Keys"];
    static string[] HistoryFields(Scenario s) => s.Server.Sent("Files/Search")[1].Query["Fields"].Split(',');

    public sealed class GroupedRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Album");
            void F(int key, string? album, string duration, params DateTime[] plays)
            {
                var file = s.File(key, history: plays.Length == 0 ? null : Plays.History(plays));
                if (album != null) file.Set("Album", album);
                file.Set("Duration", duration);
            }
            F(1, "Blue", "100", On(1, 1), On(1, 2), On(1, 3));
            F(2, "Blue", "200", On(1, 4));
            F(3, "Blue", "100");
            F(4, "Red", "300", On(2, 1), On(2, 2));
            F(5, "Red", "50", On(2, 1, 11), On(2, 2, 11));
            F(6, "Green", "10", On(3, 1));
            F(7, "green", "10", On(3, 2));
            F(8, null, "10", On(4, 1), On(4, 2), On(4, 3), On(4, 4), On(4, 5));
            F(9, "Grey", "10");
            s.Config(Playlists + "[Playlists]\n"
                + "Albums = [total],10,Album\nTop Two = [total],2,Album\nAll = [total],0,Album\nDefault = [total],,Album\n"
                + "Days = [activedays],10,Album\nTrack Days = [activedays],100\nPeak = [peakday],10,Album\nTime = [playtime],10,Album\n"
                + "Year [year] albums = [perYear,2021],1,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Grouped : IClassFixture<GroupedRun>
    {
        private readonly Scenario scenario;

        public Grouped(GroupedRun run) => scenario = run.Scenario;

        [Fact]
        public void Holds_every_track_of_the_top_groups_in_rank_order()
        {
            Assert.Equal("5,4,1,2,3,7,6", Keys(scenario, "Albums"));
        }

        [Fact]
        public void Includes_a_never_played_track_of_a_listed_group()
        {
            Assert.Contains("3", Keys(scenario, "Albums").Split(','));
        }

        [Fact]
        public void The_size_counts_groups()
        {
            Assert.Equal("5,4,1,2,3", Keys(scenario, "Top Two"));
        }

        [Fact]
        public void A_size_of_zero_lists_every_group_with_a_score()
        {
            Assert.Equal("5,4,1,2,3,7,6", Keys(scenario, "All"));
        }

        [Fact]
        public void An_empty_size_means_100_groups()
        {
            Assert.Equal("5,4,1,2,3,7,6", Keys(scenario, "Default"));
        }

        [Fact]
        public void Leaves_out_files_without_a_group_value()
        {
            Assert.DoesNotContain("8", Keys(scenario, "Albums").Split(','));
        }

        [Fact]
        public void Leaves_out_a_group_with_a_score_of_zero()
        {
            Assert.DoesNotContain("9", Keys(scenario, "Albums").Split(','));
        }

        [Fact]
        public void Counts_a_day_once_when_two_tracks_of_the_album_were_played_on_it()
        {
            Assert.Equal("1,2,3,7,6,5,4", Keys(scenario, "Days"));
        }

        [Fact]
        public void The_same_token_still_ranks_single_tracks_in_an_ungrouped_list()
        {
            Assert.Equal("8,1,5,4,7,6,2", Keys(scenario, "Track Days"));
        }

        [Fact]
        public void The_peak_day_of_an_album_adds_up_its_tracks()
        {
            Assert.Equal("5,4,7,6,2,1,3", Keys(scenario, "Peak"));
        }

        [Fact]
        public void Sums_the_listening_time_of_the_tracks()
        {
            Assert.Equal("4,5,1,2,3,7,6", Keys(scenario, "Time"));
        }

        [Fact]
        public void A_grouped_per_year_line_fills_each_year_with_that_years_top_groups()
        {
            Assert.Equal("5,4", Keys(scenario, "Year 2021 albums"));
        }

        [Fact]
        public void Requests_the_group_field_in_the_history_read()
        {
            Assert.Contains("Album", HistoryFields(scenario));
        }
    }

    public sealed class GroupRecipesRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            var e = Plays.EarlierThisYear(now);
            s.Server.Fields.AddRange(new[] { "Album", "Artist" });
            void F(int key, string album, string artist, int? numberPlays, params DateTime[] plays)
            {
                var file = s.File(key, history: Plays.History(plays), numberPlays: numberPlays);
                file.Set("Album", album);
                file.Set("Artist", artist);
            }
            F(1, "Old", "Past", null, now.AddMonths(-8), now.AddMonths(-9));
            F(2, "Old", "Past", null, now.AddMonths(-10));
            F(3, "Mixed", "Past", null, now.AddMonths(-9), now.AddMonths(-10), now.AddMonths(-11), now.AddMonths(-12), now.AddMonths(-13));
            F(4, "Mixed", "Past", null, now.AddDays(-7));
            F(5, "Fresh", "New", null, e, e.AddSeconds(30));
            F(6, "Fresh", "New", null, e);
            F(7, "Again", "Returning", null, e);
            F(8, "Again", "Returning", null, Plays.LastYear(now));
            F(9, "Third", "Hidden", 4, e);
            F(10, "Third", "Hidden", null, e);
            s.Config(Playlists + "[Playlists]\nForgotten albums = [forgotten,6m],10,Album\nNew artists = [discovered,year],10,Artist\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class GroupRecipes : IClassFixture<GroupRecipesRun>
    {
        private readonly Scenario scenario;

        public GroupRecipes(GroupRecipesRun run) => scenario = run.Scenario;

        [Fact]
        public void Lists_an_album_when_none_of_its_tracks_was_played_in_the_period()
        {
            Assert.Equal("1,2", Keys(scenario, "Forgotten albums"));
        }

        [Fact]
        public void Leaves_out_an_album_with_one_recently_played_track()
        {
            Assert.DoesNotContain("3", Keys(scenario, "Forgotten albums").Split(','));
        }

        [Fact]
        public void Lists_an_artist_whose_first_play_is_this_year()
        {
            Assert.Equal("5,6", Keys(scenario, "New artists"));
        }

        [Fact]
        public void Leaves_out_an_artist_with_one_track_played_before_this_year()
        {
            Assert.DoesNotContain("7", Keys(scenario, "New artists").Split(','));
        }

        [Fact]
        public void Leaves_out_an_artist_with_plays_missing_from_one_tracks_history()
        {
            Assert.DoesNotContain("10", Keys(scenario, "New artists").Split(','));
        }
    }

    public sealed class TieRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Album");
            s.File(1, history: Plays.History(On(1, 1))).Set("Album", "A");
            s.File(2, history: Plays.History(On(1, 1))).Set("Album", "B");
            s.File(3, history: Plays.History(On(1, 10))).Set("Album", "A");
            s.File(4, history: Plays.History(On(1, 20))).Set("Album", "B");
            s.Config(Playlists + "[Playlists]\nFirst = [total],1,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Ties : IClassFixture<TieRun>
    {
        private readonly Scenario scenario;

        public Ties(TieRun run) => scenario = run.Scenario;

        [Fact]
        public void Groups_equal_in_score_and_earliest_play_keep_the_order_they_were_read_in()
        {
            Assert.Equal("3,1", Keys(scenario, "First"));
        }
    }

    public sealed class NegativeDurationRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Album");
            var clean = s.File(1, history: Plays.History(On(1, 1)));
            clean.Set("Album", "Clean");
            clean.Set("Duration", "100");
            var mixed = s.File(2, history: Plays.History(On(1, 2)));
            mixed.Set("Album", "Mixed");
            mixed.Set("Duration", "150");
            var negative = s.File(3, history: Plays.History(On(1, 3)));
            negative.Set("Album", "Mixed");
            negative.Set("Duration", "-100");
            s.Config(Playlists + "[Playlists]\nTime = [playtime],10,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class NegativeDuration : IClassFixture<NegativeDurationRun>
    {
        private readonly Scenario scenario;

        public NegativeDuration(NegativeDurationRun run) => scenario = run.Scenario;

        [Fact]
        public void A_negative_duration_does_not_reduce_an_albums_listening_time()
        {
            Assert.Equal("2,3,1", Keys(scenario, "Time"));
        }
    }

    public sealed class PreHistoryGroupRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Album");
            s.File(1, numberPlays: 3).Set("Album", "Ghost");
            s.File(2, history: Plays.History(On(1, 1))).Set("Album", "Real");
            s.Config(Playlists + "[Playlists]\nPre = [preHistory],10,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class PreHistoryGroup : IClassFixture<PreHistoryGroupRun>
    {
        private readonly Scenario scenario;

        public PreHistoryGroup(PreHistoryGroupRun run) => scenario = run.Scenario;

        [Fact]
        public void A_group_known_only_from_its_play_count_can_be_listed()
        {
            Assert.Equal("1", Keys(scenario, "Pre"));
        }
    }

    public sealed class MissingGroupFieldRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(On(1, 1)));
            s.Config(Playlists + "[Playlists]\nAlbums = [total],10,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class MissingGroupField : IClassFixture<MissingGroupFieldRun>
    {
        private readonly Scenario scenario;

        public MissingGroupField(MissingGroupFieldRun run) => scenario = run.Scenario;

        [Fact]
        public void A_missing_group_field_stops_the_run_before_any_playlist_is_written()
        {
            Assert.Contains("  grouping field [Album] does not exist", scenario.Result.Lines);
            Assert.Single(scenario.Server.Sent("Files/Search"));
            Assert.Empty(scenario.Server.Sent("Playlists/Add"));
        }
    }

    public sealed class PlaylistsOffRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(On(1, 1)));
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nTemplate=[total]\n[Playlists]\nAlbums = [total],10,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class PlaylistsOff : IClassFixture<PlaylistsOffRun>
    {
        private readonly Scenario scenario;

        public PlaylistsOff(PlaylistsOffRun run) => scenario = run.Scenario;

        [Fact]
        public void With_playlists_off_the_group_field_is_neither_checked_nor_requested()
        {
            Assert.DoesNotContain(scenario.Result.Lines, l => l.Contains("grouping field"));
            Assert.DoesNotContain("Album", HistoryFields(scenario));
            Assert.Equal("1", scenario.Server.Written(1, "Play Stats"));
        }
    }

    public sealed class SharedFieldRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "Album", "Album Stats" });
            s.File(1, history: Plays.History(On(1, 1))).Set("Album", "Blue");
            s.Config(Scenario.Base + "UpdatePlaylists=1\n[Stats]\nenabled=1\nUpdateField=Album Stats\nGroupByField=Album\nTemplate=[total]\n[Playlists]\nAlbums = [total],10,album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class SharedField : IClassFixture<SharedFieldRun>
    {
        private readonly Scenario scenario;

        public SharedField(SharedFieldRun run) => scenario = run.Scenario;

        [Fact]
        public void A_group_field_the_stats_already_request_is_requested_once()
        {
            Assert.Single(HistoryFields(scenario), f => string.Equals(f, "album", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("1", Keys(scenario, "Albums"));
        }
    }

    public sealed class BigGroupRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Album");
            foreach (var key in Enumerable.Range(1, 150))
                s.File(key, history: Plays.History(On(1, 1))).Set("Album", "Big");
            s.Config(Playlists + "[Playlists]\nAlbums = [total],1,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class BigGroup : IClassFixture<BigGroupRun>
    {
        private readonly Scenario scenario;

        public BigGroup(BigGroupRun run) => scenario = run.Scenario;

        [Fact]
        public void A_group_larger_than_one_batch_is_sent_in_two_requests()
        {
            var sent = scenario.Server.Sent("Playlist/AddFiles").Where(r => r.Query["Playlist"] == Id(scenario, "Albums")).ToList();
            Assert.Equal(2, sent.Count);
            Assert.Equal(100, sent[0].Query["Keys"].Split(',').Length);
            Assert.Equal(50, sent[1].Query["Keys"].Split(',').Length);
        }
    }

    public sealed class TwoFieldsRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "Album", "Artist" });
            // Album One has the higher peak day (3), Album Two the more active days (2); the artists mirror the albums.
            var one = s.File(1, history: Plays.History(On(1, 1), On(1, 1, 11), On(1, 1, 12)));
            one.Set("Album", "One");
            one.Set("Artist", "P");
            var two = s.File(2, history: Plays.History(On(2, 1), On(2, 2)));
            two.Set("Album", "Two");
            two.Set("Artist", "Q");
            var three = s.File(3, history: Plays.History(On(2, 1, 11), On(2, 2, 11)));
            three.Set("Album", "Two");
            three.Set("Artist", "Q");
            s.Config(Playlists + "[Playlists]\nA1 = [peakday],10,Album\nR1 = [activedays],10,Artist\nR2 = [peakday],10,Artist\nA2 = [peakday],10,Album\nA3 = [activedays],10,Album\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class TwoFields : IClassFixture<TwoFieldsRun>
    {
        private readonly Scenario scenario;

        public TwoFields(TwoFieldsRun run) => scenario = run.Scenario;

        [Fact]
        public void An_album_list_ranks_by_its_own_token_when_artist_lists_use_other_tokens()
        {
            Assert.Equal("1,3,2", Keys(scenario, "A1"));
            Assert.Equal("1,3,2", Keys(scenario, "A2"));
        }

        [Fact]
        public void An_artist_list_ranks_by_active_days()
        {
            Assert.Equal("3,2,1", Keys(scenario, "R1"));
        }

        [Fact]
        public void An_artist_list_ranks_by_peak_day_after_an_active_days_list_on_the_same_field()
        {
            Assert.Equal("1,3,2", Keys(scenario, "R2"));
        }

        [Fact]
        public void A_later_album_list_with_another_token_ranks_by_that_token()
        {
            Assert.Equal("3,2,1", Keys(scenario, "A3"));
        }
    }
}
