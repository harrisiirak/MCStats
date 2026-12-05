using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class HistoryFieldNameTests
{
    const string Stats = "[Stats]\nenabled=1\nTemplate=[total]\n";

    [Fact]
    public void A_history_field_name_with_parentheses_is_never_found()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Play History (old)");
            s.File(1).Set("Play History (old)", Plays.Days(45000, 1));
            s.Config(Scenario.Base + "HistoryField=Play History (old)\n" + Stats);
        });

        Assert.Contains("ERROR: Looks like there's no play History recorded in the [Play History (old)] field.", scenario.Result.Lines);
        Assert.Empty(scenario.Server.Sent("File/SetInfo"));
    }

    [Fact]
    public void A_history_field_name_is_applied_as_a_regular_expression()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.Server.Fields.Add("Play.History");
            s.File(1);
            s.Server.SetSearchBody(1, """[{"Key": 1,"Name": "t","Date Imported": 1600000000,"Number Plays": 0,"Play_History": "45000;45001"}]""");
            s.Config(Scenario.Base + "HistoryField=Play.History\n" + Stats);
        });

        Assert.Equal("2", scenario.Server.Written(1, "Play Stats"));
    }
}
