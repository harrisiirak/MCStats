using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class RecordedPlayTokenTests
{
    const string Playlists = Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n";

    static string Id(Scenario s, string name) => s.Server.Playlists.Single(p => p.Path == name).Id.ToString();
    static string Keys(Scenario s, string name) => s.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == Id(s, name)).Query["Keys"];
    static bool Unfilled(Scenario s, string name) => !s.Server.Sent("Playlist/AddFiles").Any(r => r.Query["Playlist"] == Id(s, name));

    public sealed class OnThisDayRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            DateTime D(int k) => now.Date.AddYears(-k).AddHours(12);
            s.File(1, history: Plays.History(D(1), D(3)));
            s.File(2, history: Plays.History(D(1).AddDays(-11)));
            s.File(3, history: Plays.History(Plays.EarlierToday(now)));
            s.File(4, history: Plays.History(D(2).AddDays(2)));
            s.File(5, history: Plays.History(D(1).AddDays(-3)));
            s.Config(Playlists + "[Playlists]\nOtd = [onthisday],100\nExact = [onthisday,0],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class OnThisDay : IClassFixture<OnThisDayRun>
    {
        private readonly Scenario scenario;

        public OnThisDay(OnThisDayRun run) => scenario = run.Scenario;

        [Fact]
        public void Lists_tracks_played_around_this_date_in_earlier_years()
        {
            Assert.Equal("1,5,4", Keys(scenario, "Otd"));
        }

        [Fact]
        public void Leaves_out_a_play_eleven_days_off()
        {
            Assert.DoesNotContain("2", Keys(scenario, "Otd").Split(','));
        }

        [Fact]
        public void Leaves_out_a_track_played_only_today()
        {
            Assert.DoesNotContain("3", Keys(scenario, "Otd").Split(','));
        }

        [Fact]
        public void Zero_days_either_side_keeps_the_exact_date_only()
        {
            Assert.Equal("1", Keys(scenario, "Exact"));
        }
    }

    public sealed class HoursRun : IDisposable
    {
        static DateTime At(int day, int hour, int minute) => new(2021, 3, day, hour, minute, 0);

        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(At(1, 23, 30), At(2, 3, 59)));
            s.File(2, history: Plays.History(At(5, 4, 0), At(5, 21, 59)));
            s.File(3, history: Plays.History(At(8, 22, 0)));
            s.File(4, history: Plays.History(At(12, 6, 0), At(12, 8, 59)));
            s.File(5, history: Plays.History(At(13, 9, 0), At(13, 5, 59)));
            s.File(6, history: Plays.History(At(10, 23, 0)) + ";abc", numberPlays: 1);
            s.Config(Playlists + "[Playlists]\nNight = [hours=22-4],100\nMorning = [hours=6-9],100\nEvening = [hours=18-24],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Hours : IClassFixture<HoursRun>
    {
        private readonly Scenario scenario;

        public Hours(HoursRun run) => scenario = run.Scenario;

        [Fact]
        public void A_range_past_midnight_counts_2330_and_0359_but_not_0400_or_2159()
        {
            Assert.Equal("1,6,3", Keys(scenario, "Night"));
        }

        [Fact]
        public void A_range_inside_the_day_counts_0600_and_0859_but_not_0900_or_0559()
        {
            Assert.Equal("4", Keys(scenario, "Morning"));
        }

        [Fact]
        public void An_end_hour_of_24_runs_to_midnight()
        {
            Assert.Equal("6,3,2,1", Keys(scenario, "Evening"));
        }

        [Fact]
        public void The_plays_kept_from_a_history_that_stopped_parsing_are_counted()
        {
            Assert.Contains("6", Keys(scenario, "Night").Split(','));
        }
    }

    public sealed class DaysRun : IDisposable
    {
        static DateTime On(int month, int day, int hour, int minute = 0) => new(2021, month, day, hour, minute, 0);

        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(On(3, 1, 10), On(3, 1, 11), On(3, 1, 12)));
            s.File(2, history: Plays.History(On(3, 2, 10), On(3, 3, 10), On(3, 4, 10), On(3, 5, 10)));
            s.File(3, history: Plays.History(On(4, 1, 0), On(4, 1, 1), On(4, 1, 2), On(4, 1, 3), On(4, 1, 4), On(4, 1, 5), On(4, 1, 6), On(4, 1, 7), On(4, 1, 8), On(4, 1, 9)));
            s.File(4, history: Plays.History(On(3, 10, 23, 59), On(3, 11, 0, 1)));
            s.Config(Playlists + "[Playlists]\nBinged = [peakday],100\nSteady = [activedays],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Days : IClassFixture<DaysRun>
    {
        private readonly Scenario scenario;

        public Days(DaysRun run) => scenario = run.Scenario;

        [Fact]
        public void Three_plays_on_one_day_outrank_four_plays_on_four_days()
        {
            Assert.Equal("3,1,4,2", Keys(scenario, "Binged"));
        }

        [Fact]
        public void Four_plays_on_four_days_outrank_ten_plays_on_one_day()
        {
            Assert.Equal("2,4,3,1", Keys(scenario, "Steady"));
        }
    }

    public sealed class InferredRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            var now = s.Now;
            s.File(1, history: Plays.History(now.Date.AddDays(-10).AddHours(10.5)), numberPlays: 400, imported: Plays.Epoch(now.AddYears(-3)));
            s.File(2, history: Plays.History(now.Date.AddDays(-20).AddHours(13), now.Date.AddDays(-21).AddHours(13)));
            s.Config(Playlists + "InferPreHistory=1\n[Playlists]\nOtd = [onthisday],100\nSteady = [activedays],100\nHrs = [hours=12-10],100\nTotal = [total],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Inferred : IClassFixture<InferredRun>
    {
        private readonly Scenario scenario;

        public Inferred(InferredRun run) => scenario = run.Scenario;

        [Fact]
        public void The_fixture_has_inferred_plays()
        {
            Assert.Equal("1,2", Keys(scenario, "Total"));
        }

        [Fact]
        public void OnThisDay_ignores_inferred_plays()
        {
            Assert.True(Unfilled(scenario, "Otd"));
        }

        [Fact]
        public void ActiveDays_ignores_inferred_plays()
        {
            Assert.Equal("2,1", Keys(scenario, "Steady"));
        }

        [Fact]
        public void Hours_ignores_inferred_plays()
        {
            Assert.Equal("2", Keys(scenario, "Hrs"));
        }
    }
}
