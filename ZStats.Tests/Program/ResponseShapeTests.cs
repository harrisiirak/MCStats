using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class ResponseShapeTests
{
    static string H(int n) => Plays.Days(45000, n);

    // One backslash character, so file 13 spells its key and name with JSON unicode escapes.
    const char Slash = (char)92;

    static readonly string Body =$$"""
        [
        {"Key": 1,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"PLAY history": "{{H(1)}}","Album": 12.50},
        {"Key": 2,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(2)}}","Album": "12.50"},
        {"Key": 3,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(3)}}","Album": true},
        {"Key": 4,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(4)}}","Album": "TRUE"},
        {"Key": 5,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(5)}}","Album": null},
        {"Key": 6,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(6)}}"},
        {"Key": 7,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(7)}}","Album": ""},
        {"Key": 8,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Album": {"a": 1},"Play History": "{{H(8)}}"},
        {"Key": 9,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(9)}}","Album": "{\"a\": 1}"},
        {"Key": 10,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(10)}}","album": "X","Album": "Zed"},
        {"Key": 11,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(11)}}","Album": "zed"},
        {"Key": 12,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(12)}}","Album": "solo","HistoryCount": "x","PreHistoryCount": "x","HistoryStart": "y","Unrequested": "zzz"},
        {"Ke{{Slash}}u0079": 13,"Nam{{Slash}}u0065": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(13)}}","Album": "esc"},
        {"Key": 1000,"Key": 14,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(14)}}","Album": "dup"},
        {"key": 15,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play History": "{{H(15)}}","Album": "low"},
        {"Key": 16,"Name": "t","Date Imported": 1600000000,"Number Plays": 0},
        {"Key": 17,"Name": "t","Date Imported": 1600000000,"number plays": 5,"Play History": "{{H(1)}}","Album": "lcplays"},
        {"Key": 18,"Name": "t","Date Imported": 1600000000,"Number Plays": 3,"Play History": "{{H(1)}}","Album": "plays"},
        {"Key": 19,"Name": "t","date imported": 1700000000,"Number Plays": 0,"Album": "lcimport"},
        {"Key": 20,"name": "lc","Date Imported": 1600000000,"Number Plays": 0,"Album": "lcname"}
        ]
        """;

    public sealed class ShapesRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "Album", "Album Stats", "HistoryCount", "HC Stats", "PreHistoryCount", "PHC Stats", "HistoryStart", "HS Stats" });
            for (var k = 1; k <= 20; k++)
                s.File(k, history: H(k));
            s.Server.FailSetInfoFor.Add(20);
            s.Server.SetSearchBody(1, Body);
            s.Config(Scenario.Base
                + "UpdatePlaylists=1\n"
                + "[Playlists]\nUnplayed = [unplayed],100\nPre = [prehistory],100\n"
                + "[Stats]\nenabled=1\nTemplate=[total]\n"
                + "[Stats]\nenabled=1\nUpdateField=Album Stats\nGroupByField=Album\nTemplate=[total]\n"
                + "[Stats]\nenabled=1\nUpdateField=HC Stats\nGroupByField=HistoryCount\nTemplate=[total]\n"
                + "[Stats]\nenabled=1\nUpdateField=PHC Stats\nGroupByField=PreHistoryCount\nTemplate=[total]\n"
                + "[Stats]\nenabled=1\nUpdateField=HS Stats\nGroupByField=HistoryStart\nTemplate=[total]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Shapes : IClassFixture<ShapesRun>
    {
        private readonly Scenario scenario;

        public Shapes(ShapesRun run) => scenario = run.Scenario;

        string? W(int key, string field) => scenario.Server.Written(key, field);

        string Keys(string playlist)
        {
            var id = scenario.Server.Playlists.Single(p => p.Path == playlist).Id.ToString();
            return scenario.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == id).Query["Keys"];
        }

        [Fact]
        public void Finds_the_history_field_whatever_its_letter_case()
        {
            Assert.Equal("1", W(1, "Play Stats"));
        }

        [Fact]
        public void Groups_a_numeric_value_by_its_raw_text()
        {
            Assert.Equal("3", W(1, "Album Stats"));
            Assert.Equal("3", W(2, "Album Stats"));
        }

        [Fact]
        public void Groups_a_JSON_true_as_the_text_True()
        {
            Assert.Equal("7", W(3, "Album Stats"));
            Assert.Equal("7", W(4, "Album Stats"));
        }

        [Fact]
        public void Groups_null_a_missing_field_and_an_empty_string_together()
        {
            Assert.Equal("18", W(5, "Album Stats"));
            Assert.Equal("18", W(6, "Album Stats"));
            Assert.Equal("18", W(7, "Album Stats"));
            Assert.Equal("18", W(16, "Album Stats"));
        }

        [Fact]
        public void Groups_a_JSON_object_by_its_raw_text()
        {
            Assert.Equal("17", W(8, "Album Stats"));
            Assert.Equal("17", W(9, "Album Stats"));
        }

        [Fact]
        public void Takes_the_last_value_of_a_field_repeated_in_another_letter_case()
        {
            Assert.Equal("21", W(10, "Album Stats"));
            Assert.Equal("21", W(11, "Album Stats"));
        }

        [Fact]
        public void Ignores_a_field_named_HistoryCount()
        {
            // Files 1 to 15 without 16, 19 and 20 share one group: 1+...+15 = 120, plus one play each for files 17 and 18.
            Assert.Equal("122", W(12, "HC Stats"));
            Assert.Equal(W(1, "HC Stats"), W(12, "HC Stats"));
        }

        [Fact]
        public void Ignores_a_field_named_PreHistoryCount()
        {
            Assert.Equal("122", W(12, "PHC Stats"));
            Assert.Equal(W(1, "PHC Stats"), W(12, "PHC Stats"));
        }

        [Fact]
        public void Ignores_a_field_named_HistoryStart()
        {
            Assert.Equal("122", W(12, "HS Stats"));
            Assert.Equal(W(1, "HS Stats"), W(12, "HS Stats"));
        }

        [Fact]
        public void Leaves_the_pre_history_count_at_zero_for_a_lower_case_number_plays_property()
        {
            Assert.Equal("18", Keys("Pre"));
        }

        [Fact]
        public void Leaves_the_import_date_at_zero_for_a_lower_case_date_imported_property()
        {
            Assert.Equal("16,20,19", Keys("Unplayed"));
        }

        [Fact]
        public void Leaves_the_name_empty_for_a_lower_case_name_property()
        {
            Assert.Contains("  FAILED to set field [Play Stats] on file 20:", scenario.Result.Lines);
        }

        [Fact]
        public void Ignores_a_field_that_was_not_requested()
        {
            Assert.Equal("12", W(12, "Album Stats"));
        }

        [Fact]
        public void Binds_a_property_name_written_with_a_JSON_escape()
        {
            Assert.Equal("13", W(13, "Play Stats"));
        }

        [Fact]
        public void Takes_the_last_value_of_a_repeated_key()
        {
            Assert.Equal("14", W(14, "Play Stats"));
            Assert.DoesNotContain(scenario.Server.Sent("File/SetInfo"), r => r.Query["File"] == "1000");
        }

        [Fact]
        public void Leaves_the_key_at_zero_for_a_lower_case_key_property()
        {
            var request = Assert.Single(scenario.Server.Sent("File/SetInfo"),
                r => r.Query["File"] == "0" && r.Query["Field"] == "Play Stats");

            Assert.Equal("15", request.Query["Value"]);
        }

        [Fact]
        public void Reads_every_field_as_empty_for_a_file_with_no_extra_fields()
        {
            Assert.Equal("0", W(16, "Play Stats"));
        }
    }
}
