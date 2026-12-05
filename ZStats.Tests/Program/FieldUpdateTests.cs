using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class FieldUpdateTests
{
    static string SatSun() => Plays.History(new DateTime(2021, 1, 2, 10, 0, 0), new DateTime(2021, 1, 3, 10, 0, 0));

    static string Section(string template) => $"[Stats]\nenabled=1\nTemplate={template}\n";

    public sealed class UpdateRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: SatSun()).Set("Play Stats", "2");
            s.File(2, history: SatSun());
            s.File(3, name: "a\"b\\c é", history: SatSun());
            s.File(4, history: SatSun());
            s.Server.FailSetInfoFor.Add(3);
            s.Server.NoChangesFor.Add(4);
            s.Config(Scenario.Base + Section("[total]"));
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Update : IClassFixture<UpdateRun>
    {
        private readonly Scenario scenario;

        public Update(UpdateRun run) => scenario = run.Scenario;

        [Fact]
        public void Does_not_write_a_field_that_already_holds_the_value()
        {
            Assert.Null(scenario.Server.Written(1, "Play Stats"));
        }

        [Fact]
        public void Writes_a_changed_field_with_the_formatted_flag()
        {
            var request = scenario.Server.Sent("File/SetInfo").Single(r => r.Query["File"] == "2");

            Assert.Equal("1", request.Query["Formatted"]);
            Assert.Equal("2", request.Query["Value"]);
        }

        [Fact]
        public void Prints_a_failed_update_with_key_and_name()
        {
            Assert.Contains("  FAILED to set field [Play Stats] on file 3:a\"b\\c é", scenario.Result.Lines);
        }

        [Fact]
        public void Carries_on_after_a_failed_update()
        {
            Assert.Contains(scenario.Server.Sent("File/SetInfo"), r => r.Query["File"] == "4");
        }

        [Fact]
        public void Counts_updated_unchanged_and_failed_files()
        {
            Assert.Contains("  Updated 2 files, 1 unchanged, 1 errors", scenario.Result.Lines);
        }
    }

    [Fact]
    public void Append_writes_the_old_value_followed_by_the_new_one()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: SatSun()).Set("Play Stats", "old:");
            s.Config(Scenario.Base + "[Stats]\nenabled=1\nappend=1\nTemplate=[total]\n");
        });

        Assert.Equal("old:2", scenario.Server.Written(1, "Play Stats"));
    }

    public sealed class SectionsRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "B Stats", "A Stats", "Album" });
            s.File(1, history: SatSun()).Set("Album", "q");
            s.File(2, history: SatSun()).Set("Album", "q");
            s.Config(Scenario.Base
                + "[Stats]\nenabled=1\nUpdateField=B Stats\nTemplate=[total]\n"
                + "[Stats]\nenabled=0\nUpdateField=X Stats\n"
                + "[Stats]\nenabled=1\nUpdateField=A Stats\nGroupByField=Album\nTemplate=[total]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Sections : IClassFixture<SectionsRun>
    {
        private readonly Scenario scenario;

        public Sections(SectionsRun run) => scenario = run.Scenario;

        [Fact]
        public void Runs_sections_in_config_order()
        {
            var fields = scenario.Server.Sent("File/SetInfo").Select(r => r.Query["Field"]).ToList();

            Assert.Equal(new[] { "B Stats", "B Stats", "A Stats", "A Stats" }, fields);
        }

        [Fact]
        public void Prints_a_header_for_each_section_naming_the_grouping()
        {
            Assert.Contains("Updating statistics field [B Stats]", scenario.Result.Lines);
            Assert.Contains("Updating statistics field [A Stats], grouped by [Album]", scenario.Result.Lines);
        }

        [Fact]
        public void Skips_a_disabled_section()
        {
            var secondSearch = scenario.Server.Sent("Files/Search")[1];

            Assert.DoesNotContain(scenario.Server.Sent("File/SetInfo"), r => r.Query["Field"] == "X Stats");
            Assert.DoesNotContain("X Stats", secondSearch.Query["Fields"]);
        }
    }

    [Fact]
    public void Writes_no_stats_when_stats_are_off()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: SatSun());
            s.Config(Scenario.Base + "UpdateStats=0\nUpdatePlaylists=1\n" + Section("[total]") + "[Playlists]\nTop = [total]\n");
        });

        Assert.Empty(scenario.Server.Sent("File/SetInfo"));
        Assert.Single(scenario.Server.Sent("Playlist/AddFiles"));
    }

    [Fact]
    public void Prints_a_progress_update_for_every_ninth_file()
    {
        using var scenario = Scenario.Execute(s =>
        {
            for (var key = 1; key <= 10; key++)
                s.File(key, history: SatSun());
            s.Config(Scenario.Base + Section("[total]"));
        });

        var updates = scenario.Result.Lines.Where(l => l.StartsWith("  updating file")).ToList();

        Assert.Contains("  updating file 1 of 10", scenario.Result.Lines);
        Assert.Contains("  updating file 10 of 10", scenario.Result.Lines);
        Assert.Equal(2, updates.Count);
    }
}
