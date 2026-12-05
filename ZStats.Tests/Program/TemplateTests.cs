using ZStats.Tests.Support;

namespace ZStats.Tests.Program;

public class TemplateTests
{
    static string SatSun() => Plays.History(new DateTime(2021, 1, 2, 10, 0, 0), new DateTime(2021, 1, 3, 10, 0, 0));

    static string Section(string field, string template)
        => $"[Stats]\nenabled=1\nUpdateField={field}\nTemplate={template}\n";

    public sealed class TemplateRun : IDisposable
    {
        public Scenario Scenario { get; } = Scenario.Execute(s =>
        {
            s.File(1, history: SatSun());
            s.Server.Fields.AddRange(new[] { "T1", "T2", "T3" });
            s.Config(Scenario.Base
                + Section("T1", "plays: [TOTAL] of [total] ([Total])!")
                + Section("T2", "[total];[today+1]")
                + Section("T3", "a&b é [total]"));
        });

        public void Dispose() => Scenario.Dispose();
    }

    public class Template : IClassFixture<TemplateRun>
    {
        private readonly Scenario scenario;

        public Template(TemplateRun run) => scenario = run.Scenario;

        [Fact]
        public void Keeps_text_around_tokens_and_replaces_every_spelling_of_a_token()
        {
            Assert.Equal("plays: 2 of 2 (2)!", scenario.Server.Written(1, "T1"));
        }

        [Fact]
        public void Leaves_a_token_with_a_plus_offset_as_literal_text()
        {
            Assert.Equal("2;[today+1]", scenario.Server.Written(1, "T2"));
        }

        [Fact]
        public void Sends_a_value_with_reserved_and_non_ASCII_characters_intact()
        {
            var request = scenario.Server.Sent("File/SetInfo").Single(r => r.Query["Field"] == "T3");

            Assert.Equal("a&b é 2", scenario.Server.Written(1, "T3"));
            Assert.Contains("Value=a%26b%20%C3%A9%202", request.RawQuery);
        }
    }

    [Fact]
    public void Joins_list_values_with_the_series_separator()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: SatSun());
            s.Config(Scenario.Base + "SeriesSeparator=|\n" + Section("Play Stats", "[perWeekday]"));
        });

        Assert.Equal("1|0|0|0|0|0|1", scenario.Server.Written(1, "Play Stats"));
    }

    [Fact]
    public void A_dollar_separator_before_a_zero_inserts_the_token_text()
    {
        using var scenario = Scenario.Execute(s =>
        {
            s.File(1, history: SatSun());
            s.Config(Scenario.Base + "SeriesSeparator=$\n" + Section("Play Stats", "[perWeekday]"));
        });

        Assert.Equal("1[perWeekday][perWeekday][perWeekday][perWeekday][perWeekday]$1", scenario.Server.Written(1, "Play Stats"));
    }
}
