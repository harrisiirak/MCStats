using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class GroupedStatsTests
{
    static string At(int month, int day) => Plays.History(new DateTime(2021, month, day, 10, 0, 0));

    public sealed class GroupedRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.Server.Fields.AddRange(new[] { "Album", "Artist", "Album Stats", "Artist Stats" });
            s.File(1, history: Plays.History(new DateTime(2021, 1, 2, 10, 0, 0), new DateTime(2021, 1, 3, 10, 0, 0)))
                .Set("Album", "Abba");
            s.Server.Files[0].Set("Artist", "X");
            s.File(2, history: At(1, 4)).Set("Album", "ABBA");
            s.Server.Files[1].Set("Artist", "Y");
            s.File(3, history: At(2, 1)).Set("Album", "Other");
            s.Server.Files[2].Set("Artist", "X");
            s.File(4, history: At(1, 5)).Set("Artist", "Y");
            s.File(5).Set("Artist", "Y");
            s.File(6, history: At(1, 6)).Set("Album", "Caf" + (char)0x00E9);
            s.Server.Files[5].Set("Artist", "Z");
            s.File(7, history: At(1, 7)).Set("Album", "Cafe" + (char)0x0301);
            s.Server.Files[6].Set("Artist", "Z");
            s.File(8, history: At(1, 8)).Set("Album", (char)0x00C4 + "RGER");
            s.Server.Files[7].Set("Artist", "W");
            s.File(9, history: At(1, 9)).Set("Album", (char)0x00E4 + "rger");
            s.Server.Files[8].Set("Artist", "W");
            s.Config(Scenario.Base
                + "[Stats]\nenabled=1\nUpdateField=Album Stats\nGroupByField=Album\nTemplate=[total];[perWeekday]\n"
                + "[Stats]\nenabled=1\nUpdateField=Artist Stats\nGroupByField=Artist\nTemplate=[total]\n");
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Grouped : IClassFixture<GroupedRun>
    {
        private readonly Scenario scenario;

        public Grouped(GroupedRun run) => scenario = run.Scenario;

        [Fact]
        public void Gives_every_file_of_a_group_the_group_sums()
        {
            Assert.Equal("3;1,1,0,0,0,0,1", scenario.Server.Written(1, "Album Stats"));
            Assert.Equal("3;1,1,0,0,0,0,1", scenario.Server.Written(2, "Album Stats"));
        }

        [Fact]
        public void Groups_without_regard_to_letter_case()
        {
            Assert.StartsWith("3;", scenario.Server.Written(2, "Album Stats"));
        }

        [Fact]
        public void Sums_list_tokens_position_by_position()
        {
            Assert.EndsWith(";1,1,0,0,0,0,1", scenario.Server.Written(1, "Album Stats"));
        }

        [Fact]
        public void Keeps_a_group_of_one_to_itself()
        {
            Assert.Equal("1;0,1,0,0,0,0,0", scenario.Server.Written(3, "Album Stats"));
        }

        [Fact]
        public void Puts_files_without_the_grouping_field_in_one_group()
        {
            Assert.Equal("1;0,0,1,0,0,0,0", scenario.Server.Written(4, "Album Stats"));
            Assert.Equal("1;0,0,1,0,0,0,0", scenario.Server.Written(5, "Album Stats"));
        }

        [Fact]
        public void Treats_composed_and_decomposed_accents_as_the_same_group()
        {
            Assert.Equal("2;0,0,0,1,1,0,0", scenario.Server.Written(6, "Album Stats"));
            Assert.Equal("2;0,0,0,1,1,0,0", scenario.Server.Written(7, "Album Stats"));
        }

        [Fact]
        public void Groups_non_ASCII_letters_without_regard_to_case()
        {
            Assert.Equal("2;0,0,0,0,0,1,1", scenario.Server.Written(8, "Album Stats"));
            Assert.Equal("2;0,0,0,0,0,1,1", scenario.Server.Written(9, "Album Stats"));
        }

        [Fact]
        public void Handles_a_second_grouping_field_in_the_same_run()
        {
            Assert.Equal("3", scenario.Server.Written(1, "Artist Stats"));
            Assert.Equal("2", scenario.Server.Written(2, "Artist Stats"));
            Assert.Equal("2", scenario.Server.Written(6, "Artist Stats"));
        }
    }
}
