using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class PlayTimeTests
{
    const string Playlists = Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n";

    static DateTime On(int month, int day) => new(2021, month, day, 10, 0, 0);

    static string Id(Scenario s, string name) => s.Server.Playlists.Single(p => p.Path == name).Id.ToString();
    static string Keys(Scenario s, string name) => s.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == Id(s, name)).Query["Keys"];
    static string[] HistoryFields(Scenario s) => s.Server.Sent("Files/Search")[1].Query["Fields"].Split(',');

    public sealed class PlayTimeRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(On(1, 1), On(1, 2))).Set("Duration", "600");
            s.File(2, history: Plays.History(On(2, 1), On(2, 2), On(2, 3), On(2, 4), On(2, 5))).Set("Duration", "100");
            s.File(3, history: Plays.Days(44000, 9));
            s.File(4, history: Plays.History(On(6, 1))).Set("Duration", "2.5");
            s.File(5, history: Plays.History(On(5, 1))).Set("Duration", "3");
            s.File(6, history: Plays.History(On(7, 1))).Set("Duration", "abc");
            s.File(7, history: Plays.History(On(8, 1))).Set("Duration", "-5");
            s.Config(Playlists + "[Playlists]\nHours = [playtime],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Ranking : IClassFixture<PlayTimeRun>
    {
        private readonly Scenario scenario;

        public Ranking(PlayTimeRun run) => scenario = run.Scenario;

        [Fact]
        public void A_long_track_with_fewer_plays_outranks_a_short_one_with_more()
        {
            Assert.Equal("1,2,4,5", Keys(scenario, "Hours"));
        }

        [Fact]
        public void Half_a_second_rounds_up()
        {
            var keys = Keys(scenario, "Hours").Split(',');
            Assert.Contains("4", keys);
            Assert.Contains("5", keys);
            Assert.True(Array.IndexOf(keys, "4") < Array.IndexOf(keys, "5"));
        }

        [Fact]
        public void Leaves_out_files_without_a_usable_duration()
        {
            var keys = Keys(scenario, "Hours").Split(',');
            Assert.DoesNotContain("3", keys);
            Assert.DoesNotContain("6", keys);
            Assert.DoesNotContain("7", keys);
        }

        [Fact]
        public void Requests_Duration_in_the_history_read()
        {
            Assert.Contains("Duration", HistoryFields(scenario));
        }

        [Fact]
        public void Does_not_request_Duration_in_the_first_read()
        {
            Assert.DoesNotContain("Duration", scenario.Server.Sent("Files/Search")[0].Query["Fields"].Split(','));
        }
    }

    public sealed class NoPlayTimeRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(On(1, 1))).Set("Duration", "600");
            s.Config(Playlists + "[Playlists]\nAll = [total],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class WithoutPlayTime : IClassFixture<NoPlayTimeRun>
    {
        private readonly Scenario scenario;

        public WithoutPlayTime(NoPlayTimeRun run) => scenario = run.Scenario;

        [Fact]
        public void Does_not_request_Duration_without_a_playtime_playlist()
        {
            Assert.DoesNotContain("Duration", HistoryFields(scenario));
        }
    }

    public sealed class NumberShapedRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1);
            s.File(2);
            s.Server.SetSearchBody(1, "[{\"Key\":1,\"Name\":\"A\",\"Date Imported\":1600000000,\"Number Plays\":2,\"Play History\":\"44256.5;44257.5\",\"Duration\":600.5},"
                + "{\"Key\":2,\"Name\":\"B\",\"Date Imported\":1600000000,\"Number Plays\":5,\"Play History\":\"44258.5;44259.5;44260.5;44261.5;44262.5\",\"Duration\":100}]");
            s.Config(Playlists + "[Playlists]\nHours = [playtime],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class NumberShaped : IClassFixture<NumberShapedRun>
    {
        private readonly Scenario scenario;

        public NumberShaped(NumberShapedRun run) => scenario = run.Scenario;

        [Fact]
        public void Reads_a_duration_sent_as_a_number()
        {
            Assert.Equal("1,2", Keys(scenario, "Hours"));
        }
    }

    public sealed class CommaCultureRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute("de_DE.UTF-8", s =>
        {
            s.File(1, history: Plays.History(On(1, 1), On(1, 2))).Set("Duration", "1.5");
            s.File(2, history: Plays.History(On(2, 1))).Set("Duration", "10");
            s.Config(Playlists + "[Playlists]\nHours = [playtime],100\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class CommaCulture : IClassFixture<CommaCultureRun>
    {
        private readonly Scenario scenario;

        public CommaCulture(CommaCultureRun run) => scenario = run.Scenario;

        [Fact]
        public void A_decimal_point_means_the_same_under_a_decimal_comma_culture()
        {
            Assert.Equal("2,1", Keys(scenario, "Hours"));
        }
    }
}
