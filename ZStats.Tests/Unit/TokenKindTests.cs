namespace ZStats.Tests.Unit;

public class TokenKindTests : InProcessTest
{
    static readonly DateTime Now = new DateTime(2024, 5, 15, 14, 30, 0);

    [Fact]
    public void Lists_years_for_a_year_token()
    {
        var token = Token.Parse("[year=2020,2021]", Now, 1);
        Assert.Equal(TokenType.Year, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 2020, 2021 }, token.values);
    }

    [Fact]
    public void Lists_month_numbers()
    {
        var token = Token.Parse("[month=1,2]", Now, 1);
        Assert.Equal(TokenType.Month, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 1, 2 }, token.values);
    }

    [Fact]
    public void Maps_month_names_to_numbers()
    {
        var token = Token.Parse("[month=Jan,Feb]", Now, 1);
        Assert.Equal(TokenType.Month, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 1, 2 }, token.values);
    }

    [Fact]
    public void Maps_weekday_names_with_sunday_as_zero()
    {
        var token = Token.Parse("[weekday=Sat,Sun]", Now, 1);
        Assert.Equal(TokenType.Weekday, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 6, 0 }, token.values);
    }

    [Fact]
    public void Accepts_a_lower_case_weekday_name()
    {
        var token = Token.Parse("[weekday=mon]", Now, 1);
        Assert.Equal(TokenType.Weekday, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 1 }, token.values);
    }

    [Fact]
    public void Weekends_means_sunday_and_saturday()
    {
        var token = Token.Parse("[weekends]", Now, 1);
        Assert.Equal(TokenType.Weekday, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 0, 6 }, token.values);
    }

    [Fact]
    public void Weekend_is_the_same_as_weekends()
    {
        var token = Token.Parse("[weekend]", Now, 1);
        Assert.Equal(TokenType.Weekday, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 0, 6 }, token.values);
    }

    [Fact]
    public void PerYear_without_a_start_has_no_values()
    {
        var token = Token.Parse("[perYear]", Now, 1);
        Assert.Equal(TokenType.PerYear, token.type);
        Assert.False(token.invalid);
        Assert.Null(token.values);
    }

    [Fact]
    public void PerYear_keeps_its_start_year()
    {
        var token = Token.Parse("[perYear,2020]", Now, 1);
        Assert.Equal(TokenType.PerYear, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new List<int> { 2020 }, token.values);
    }

    [Fact]
    public void Recognises_perMonth()
    {
        var token = Token.Parse("[perMonth]", Now, 1);
        Assert.Equal(TokenType.PerMonth, token.type);
        Assert.False(token.invalid);
    }

    [Fact]
    public void Recognises_perWeekday()
    {
        var token = Token.Parse("[perWeekday]", Now, 1);
        Assert.Equal(TokenType.PerWeekday, token.type);
        Assert.False(token.invalid);
    }

    [Fact]
    public void Recognises_recent()
    {
        var token = Token.Parse("[recent]", Now, 1);
        Assert.Equal(TokenType.Recent, token.type);
        Assert.False(token.invalid);
    }

    [Fact]
    public void Recognises_unpopular()
    {
        var token = Token.Parse("[unpopular]", Now, 1);
        Assert.Equal(TokenType.Unpopular, token.type);
        Assert.False(token.invalid);
    }

    [Fact]
    public void Recognises_unplayed()
    {
        var token = Token.Parse("[unplayed]", Now, 1);
        Assert.Equal(TokenType.Unplayed, token.type);
        Assert.False(token.invalid);
    }

    [Fact]
    public void Recognises_preHistory()
    {
        var token = Token.Parse("[preHistory]", Now, 1);
        Assert.Equal(TokenType.PreHistory, token.type);
        Assert.False(token.invalid);
    }

    [Fact]
    public void Lower_cases_the_text_and_keeps_inner_spaces()
    {
        var token = Token.Parse("[Per Month]", Now, 1);
        Assert.Equal("per month", token.text);
        Assert.Equal(TokenType.PerMonth, token.type);
    }

    [Fact]
    public void Rejects_a_value_on_a_token_other_than_perYear()
    {
        Assert.True(Token.Parse("[perMonth,3]", Now, 1).invalid);
    }

    [Fact]
    public void Rejects_a_year_before_2000()
    {
        Assert.True(Token.Parse("[year=1999]", Now, 1).invalid);
    }

    [Fact]
    public void Rejects_a_month_above_12()
    {
        Assert.True(Token.Parse("[month=13]", Now, 1).invalid);
    }

    [Fact]
    public void Rejects_unknown_text()
    {
        Assert.True(Token.Parse("[bogus]", Now, 1).invalid);
    }

    [Fact]
    public void Rejects_an_empty_token()
    {
        Assert.True(Token.Parse("[]", Now, 1).invalid);
    }

    [Fact]
    public void Throws_for_a_full_weekday_name()
    {
        Assert.Throws<ArgumentException>(() => Token.Parse("[weekday=sunday]", Now, 1));
    }

    [Fact]
    public void ParseAll_returns_one_token_per_bracketed_item_in_order()
    {
        var tokens = Token.ParseAll("a [total] b [bogus] [today]", Now, 1);
        Assert.Equal(3, tokens.Count);
        Assert.Equal("total", tokens[0].text);
        Assert.Equal("bogus", tokens[1].text);
        Assert.Equal("today", tokens[2].text);
        Assert.False(tokens[0].invalid);
        Assert.True(tokens[1].invalid);
        Assert.False(tokens[2].invalid);
    }
}
