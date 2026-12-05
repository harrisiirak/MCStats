using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class FileListTests
{
    const string Stats = "[Stats]\nenabled=1\nTemplate=[total]\n";

    static void TwoFiles(Scenario s)
    {
        s.File(1, history: Plays.Days(45000, 1));
        s.File(2, history: Plays.Days(45000, 1));
    }

    public sealed class SearchFieldsRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "Album", "Album Stats", "Pre History" });
            TwoFiles(s);
            s.Config(Scenario.Base + "MCFilter=[Media Type]=Audio\nInferPreHistory=1\nPreHistoryField=Pre History\n"
                + "[Stats]\nenabled=1\nUpdateField=Play Stats\nGroupByField=key\nTemplate=[total]\n"
                + "[Stats]\nenabled=1\nUpdateField=Album Stats\nGroupByField=Album\nTemplate=[total]\n"
                + "[Stats]\nenabled=0\nUpdateField=X\nGroupByField=Y\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class SearchFields : IClassFixture<SearchFieldsRun>
    {
        private readonly Scenario scenario;

        public SearchFields(SearchFieldsRun run) => scenario = run.Scenario;

        [Fact]
        public void The_first_search_asks_for_key_name_import_date_and_play_count()
        {
            Assert.Equal("key,name,date imported,number plays", scenario.Server.Sent("Files/Search")[0].Query["Fields"]);
        }

        [Fact]
        public void Both_searches_pass_the_filter_and_ask_for_JSON()
        {
            var searches = scenario.Server.Sent("Files/Search");

            Assert.Equal(2, searches.Count);
            Assert.All(searches, search =>
            {
                Assert.Equal("[Media Type]=Audio", search.Query["Query"]);
                Assert.Equal("JSON", search.Query["Action"]);
            });
        }

        [Fact]
        public void The_second_search_adds_grouping_update_history_and_pre_history_fields_once_each()
        {
            Assert.Equal(
                "key,name,date imported,number plays,Album,Play Stats,Album Stats,Play History,Pre History",
                scenario.Server.Sent("Files/Search")[1].Query["Fields"]);
        }
    }

    [Fact]
    public void The_second_search_leaves_out_the_pre_history_field_when_inference_is_off()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Pre History");
            TwoFiles(s);
            s.Config(Scenario.Base + "PreHistoryField=Pre History\n" + Stats);
        });

        Assert.Equal("key,name,date imported,number plays,Play Stats,Play History", scenario.Server.Sent("Files/Search")[1].Query["Fields"]);
    }

    public sealed class EmptyLibraryRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s => s.Config(Scenario.Base + Stats));

        public void Dispose() => Scenario.Dispose();
    }

    public class EmptyLibrary : IClassFixture<EmptyLibraryRun>
    {
        private readonly Scenario scenario;

        public EmptyLibrary(EmptyLibraryRun run) => scenario = run.Scenario;

        [Fact]
        public void Reports_zero_files()
        {
            Assert.Contains("  0 files read", scenario.Result.Lines);
        }

        [Fact]
        public void Never_prints_the_no_files_found_message()
        {
            Assert.DoesNotContain(scenario.Result.Lines, l => l.StartsWith("No files found"));
        }

        [Fact]
        public void Stops_after_the_first_search_when_there_are_no_files()
        {
            Assert.Equal(new[] { "Alive", "Authenticate", "Files/Search" }, scenario.Server.Requests.Select(r => r.Path));
        }
    }

    [Fact]
    public void A_failing_search_stops_the_run_without_a_message()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.SearchStatus = 500;
            s.Config(Scenario.Base + Stats);
        });

        var lines = scenario.Result.Lines;
        var reading = lines.ToList().IndexOf("Reading file list");

        Assert.StartsWith("Finished in ", lines[reading + 1]);
    }

    [Fact]
    public void A_first_response_that_is_not_JSON_is_reported()
    {
        using var scenario = Scenario.Execute(s =>
        {
            TwoFiles(s);
            s.Server.SetSearchBody(0, "not json");
            s.Config(Scenario.Base + Stats);
        });

        var lines = scenario.Result.Lines;
        var reading = lines.ToList().IndexOf("Reading file list");

        Assert.Equal("  Failed to understand MCWS response!", lines[reading + 1]);
        Assert.Equal(new[] { "Alive", "Authenticate", "Files/Search" }, scenario.Server.Requests.Select(r => r.Path));
    }
}
