namespace ZStats.Tests.Unit;

public class PlaylistTokenParseTests : InProcessTest
{
    static readonly DateTime Now = new DateTime(2024, 5, 15, 14, 30, 0);

    static Token P(string text) => Token.Parse(text, Now, 1);

    [Fact]
    public void Favourites_defaults_to_a_half_life_of_90_days()
    {
        var t = P("[favourites]");
        Assert.False(t.invalid);
        Assert.Equal(TokenType.Favourites, t.type);
        Assert.True(t.playlistOnly);
        Assert.Equal(Now.AddDays(-90), t.start);
    }

    [Fact]
    public void The_american_spelling_is_the_same_kind()
    {
        var t = P("[favorites,2w]");
        Assert.Equal(TokenType.Favourites, t.type);
        Assert.Equal(Now.AddDays(-14), t.start);
    }

    [Fact]
    public void Forgotten_defaults_to_six_months()
    {
        var t = P("[forgotten]");
        Assert.Equal(TokenType.Forgotten, t.type);
        Assert.True(t.playlistOnly);
        Assert.Equal(new DateTime(2023, 11, 15, 14, 30, 0), t.start);
    }

    [Fact]
    public void Forgotten_takes_a_period_in_years()
    {
        Assert.Equal(new DateTime(2023, 5, 15, 14, 30, 0), P("[forgotten,1y]").start);
    }

    [Fact]
    public void A_period_without_a_unit_is_in_days()
    {
        Assert.Equal(Now.AddDays(-45), P("[forgotten,45]").start);
    }

    [Fact]
    public void Spaces_and_capitals_do_not_matter()
    {
        var t = P("[ Forgotten , 6M ]");
        Assert.False(t.invalid);
        Assert.Equal(new DateTime(2023, 11, 15, 14, 30, 0), t.start);
    }

    [Fact]
    public void Discovered_defaults_to_the_start_of_the_year()
    {
        var t = P("[discovered]");
        Assert.Equal(TokenType.Discovered, t.type);
        Assert.True(t.playlistOnly);
        Assert.Equal(new DateTime(2024, 1, 1), t.start);
    }

    [Fact]
    public void Discovered_month_starts_on_the_first_of_the_month()
    {
        Assert.Equal(new DateTime(2024, 5, 1), P("[discovered,month]").start);
    }

    [Fact]
    public void Discovered_week_starts_on_the_configured_first_weekday()
    {
        Assert.Equal(new DateTime(2024, 5, 13), P("[discovered,week]").start);
        Assert.Equal(new DateTime(2024, 5, 12), Token.Parse("[discovered,week]", Now, 0).start);
    }

    [Fact]
    public void Discovered_takes_a_rolling_period()
    {
        Assert.Equal(new DateTime(2024, 2, 15, 14, 30, 0), P("[discovered,3m]").start);
    }

    [Fact]
    public void OnThisDay_defaults_to_three_days_either_side()
    {
        var t = P("[onthisday]");
        Assert.Equal(TokenType.OnThisDay, t.type);
        Assert.True(t.playlistOnly);
        Assert.Equal(new List<int> { 3 }, t.values);
    }

    [Fact]
    public void OnThisDay_accepts_zero_and_a_d_suffix()
    {
        Assert.Equal(new List<int> { 0 }, P("[onthisday,0]").values);
        Assert.Equal(new List<int> { 7 }, P("[onthisday,7d]").values);
        Assert.False(P("[onthisday,30]").invalid);
    }

    [Fact]
    public void Rising_defaults_to_two_windows_of_30_days()
    {
        var t = P("[rising]");
        Assert.Equal(TokenType.Rising, t.type);
        Assert.True(t.playlistOnly);
        Assert.Equal(Now.AddDays(-30), t.end);
        Assert.Equal(Now.AddDays(-60), t.start);
    }

    [Fact]
    public void Rising_doubles_a_period_in_months()
    {
        var t = P("[rising,2m]");
        Assert.Equal(Now.AddMonths(-2), t.end);
        Assert.Equal(Now.AddMonths(-4), t.start);
    }

    [Fact]
    public void Hours_keeps_the_start_and_end_hour()
    {
        var t = P("[hours=22-4]");
        Assert.Equal(TokenType.Hours, t.type);
        Assert.True(t.playlistOnly);
        Assert.Equal(new List<int> { 22, 4 }, t.values);
    }

    [Fact]
    public void Hours_reads_24_as_midnight()
    {
        Assert.Equal(new List<int> { 18, 0 }, P("[hours=18-24]").values);
    }

    [Fact]
    public void PeakDay_ActiveDays_and_PlayTime_take_no_setting()
    {
        Assert.Equal(TokenType.PeakDay, P("[peakday]").type);
        Assert.Equal(TokenType.ActiveDays, P("[activedays]").type);
        Assert.Equal(TokenType.PlayTime, P("[playtime]").type);
        Assert.True(P("[playtime]").playlistOnly);
    }

    [Fact]
    public void Rejects_a_period_of_zero()
    {
        Assert.True(P("[forgotten,0]").invalid);
    }

    [Fact]
    public void Rejects_a_period_above_999()
    {
        Assert.True(P("[forgotten,1000y]").invalid);
    }

    [Fact]
    public void Rejects_an_unknown_discovery_window()
    {
        Assert.True(P("[discovered,decade]").invalid);
    }

    [Fact]
    public void Rejects_more_than_30_days_either_side()
    {
        Assert.True(P("[onthisday,31]").invalid);
    }

    [Fact]
    public void Rejects_an_empty_hour_range()
    {
        Assert.True(P("[hours=5-5]").invalid);
    }

    [Fact]
    public void Rejects_the_whole_day_as_an_hour_range()
    {
        Assert.True(P("[hours=0-24]").invalid);
    }

    [Fact]
    public void Rejects_a_start_hour_of_24()
    {
        Assert.True(P("[hours=24-3]").invalid);
    }

    [Fact]
    public void Rejects_an_end_hour_above_24()
    {
        Assert.True(P("[hours=3-25]").invalid);
    }

    [Fact]
    public void Rejects_a_setting_on_peakday()
    {
        Assert.True(P("[peakday,3]").invalid);
    }

    [Fact]
    public void Rejects_a_setting_on_playtime()
    {
        Assert.True(P("[playtime,1d]").invalid);
    }

    [Fact]
    public void Existing_tokens_still_ignore_a_setting()
    {
        Assert.False(P("[total,3]").invalid);
        Assert.False(P("[weekends,3]").invalid);
    }

    [Fact]
    public void Rejects_a_named_window_on_forgotten()
    {
        Assert.True(Token.Parse("[forgotten,week]", Now, 1).invalid);
    }

    [Fact]
    public void Existing_tokens_are_not_playlist_only()
    {
        Assert.False(P("[total]").playlistOnly);
        Assert.False(P("[recent]").playlistOnly);
    }
}
