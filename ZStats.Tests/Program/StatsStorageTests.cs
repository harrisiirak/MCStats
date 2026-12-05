using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class StatsStorageTests
{
    const string Base = "[JRiver]\nMCserver={server}\nMCuser=user\nMCpass=pass\nUpdatePlaylists=0\nRunExpressions=0\nInferPreHistory=0\n";

    static string Section(string template) => $"[Stats]\nenabled=1\nTemplate={template}\n";

    static string? W(Scenario scenario, int key) => scenario.Server.Written(key, "Play Stats");

    [Fact]
    public void A_file_with_no_plays_but_missing_plays_reports_them_as_pre_history()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 3);
            s.File(2);
            s.File(3, history: Plays.Days(45000, 1));
            s.Config(Base + Section("[total];[prehistory];[unplayed]"));
        });

        Assert.Equal("0;3;1", W(scenario, 1));
        Assert.Equal("0;0;1", W(scenario, 2));
    }

    [Fact]
    public void A_play_in_year_1_counts_in_its_month_but_in_no_listed_year()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, numberPlays: 1, history: "-693593");
            s.Config(Base + Section("[perYear,2020];[perMonth]"));
        });
        var tail = string.Concat(Enumerable.Repeat(",0", scenario.Now.Year - 2020));

        Assert.Equal("0" + tail + ";1,0,0,0,0,0,0,0,0,0,0,0", W(scenario, 1));
    }

    [Fact]
    public void A_year_token_and_a_per_year_playlist_for_the_same_year_agree()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: Plays.History(new DateTime(2022, 3, 1, 10, 0, 0), new DateTime(2022, 3, 2, 10, 0, 0)));
            s.File(2, history: Plays.History(new DateTime(2022, 4, 1, 10, 0, 0)));
            s.Config(Base.Replace("UpdatePlaylists=0", "UpdatePlaylists=1") + Section("[year=2022]") + "[Playlists]\nP = [perYear,2022],10\n");
        });
        var id = scenario.Server.Playlists.Single(p => p.Path == "P (2022)").Id.ToString();

        Assert.Equal("2", W(scenario, 1));
        Assert.Equal("1,2", scenario.Server.Sent("Playlist/AddFiles").Single(r => r.Query["Playlist"] == id).Query["Keys"]);
    }
}
