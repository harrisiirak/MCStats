using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class TurkishCultureTests
{
    const string Culture = "tr_TR.UTF-8";
    const string ExceptionHeader = "An exception occurred during execution! Please report this issue to the developer:";
    const string LowerBase = "[jriver]\nmcserver={server}\nmcuser=user\nmcpass=pass\nupdateplaylists=0\nrunexpressions=0\ninferprehistory=0\n";

    static string Played() => Plays.History(new DateTime(2021, 1, 4, 10, 0, 0));

    static void AlbumFiles(Scenario s, string template)
    {
        s.Server.Fields.AddRange(new[] { "Album", "Album Stats" });
        s.File(1, history: Played()).Set("Album", "IRAK");
        s.File(2, history: Played()).Set("Album", "IRAK");
        s.File(3, history: Played()).Set("Album", "abba");
        s.File(4, history: Played()).Set("Album", "abba");
        s.Config(LowerBase + $"[stats]\nenabled=1\nupdatefield=Album Stats\ngroupbyfield=Album\ntemplate={template}\n");
    }

    public sealed class TurkishGroupRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(Culture, s => AlbumFiles(s, "[total]"));

        public void Dispose() => Scenario.Dispose();
    }

    public class TurkishGroup : IClassFixture<TurkishGroupRun>
    {
        private readonly Scenario scenario;

        public TurkishGroup(TurkishGroupRun run) => scenario = run.Scenario;

        [Fact]
        public void A_grouping_value_with_a_capital_I_finds_no_members_and_writes_zero()
        {
            Assert.Equal("0", scenario.Server.Written(1, "Album Stats"));
            Assert.Equal("0", scenario.Server.Written(2, "Album Stats"));
        }

        [Fact]
        public void A_grouping_value_without_a_capital_I_groups_normally()
        {
            Assert.Equal("2", scenario.Server.Written(3, "Album Stats"));
        }
    }

    [Fact]
    public void A_list_token_for_a_group_without_members_ends_in_the_unhandled_exception_message()
    {
        using var scenario = Scenario.Execute(Culture, s => AlbumFiles(s, "[perWeekday]"));

        var lines = scenario.Result.Lines.ToList();
        var at = lines.IndexOf(ExceptionHeader);

        Assert.True(at >= 0);
        Assert.StartsWith("System.ArgumentOutOfRangeException:", lines[at + 1]);
        Assert.Empty(scenario.Server.Sent("File/SetInfo"));
    }

    [Fact]
    public void The_key_InferPreHistory_is_rejected_as_an_unknown_option()
    {
        using var scenario = Scenario.Execute(Culture, s => s.Config("[JRiver]\nInferPreHistory=0\n"));

        Assert.Contains("  Line 2: invalid option 'InferPreHistory'", scenario.Result.Lines);
        Assert.Empty(scenario.Server.Requests);
    }
}
