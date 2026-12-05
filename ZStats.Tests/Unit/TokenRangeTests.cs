namespace ZStats.Tests.Unit;

public class TokenRangeTests : InProcessTest
{
    static readonly DateTime Now = new DateTime(2024, 5, 15, 14, 30, 0);

    [Fact]
    public void Now_without_a_length_covers_one_hour()
    {
        var token = Token.Parse("[now-1d]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.Equal(new DateTime(2024, 5, 14, 14, 30, 0), token.start);
        Assert.Equal(new DateTime(2024, 5, 14, 15, 30, 0), token.end);
    }

    [Fact]
    public void Now_covers_the_hour_from_the_reference_time()
    {
        var token = Token.Parse("[now]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 15, 14, 30, 0), token.start);
        Assert.Equal(new DateTime(2024, 5, 15, 15, 30, 0), token.end);
    }

    [Fact]
    public void Today_covers_the_calendar_day()
    {
        var token = Token.Parse("[today]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 15), token.start);
        Assert.Equal(new DateTime(2024, 5, 16), token.end);
    }

    [Fact]
    public void Week_covers_seven_days_from_the_week_start()
    {
        var token = Token.Parse("[week]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 13), token.start);
        Assert.Equal(new DateTime(2024, 5, 20), token.end);
    }

    [Fact]
    public void Month_covers_the_calendar_month()
    {
        var token = Token.Parse("[month]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 1), token.start);
        Assert.Equal(new DateTime(2024, 6, 1), token.end);
    }

    [Fact]
    public void Year_covers_the_calendar_year()
    {
        var token = Token.Parse("[year]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 1, 1), token.start);
        Assert.Equal(new DateTime(2025, 1, 1), token.end);
    }

    [Fact]
    public void A_negative_offset_moves_today_back_by_days()
    {
        var token = Token.Parse("[today-1]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 14), token.start);
        Assert.Equal(new DateTime(2024, 5, 15), token.end);
    }

    [Fact]
    public void A_negative_offset_moves_week_back_by_weeks()
    {
        var token = Token.Parse("[week-1]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 6), token.start);
        Assert.Equal(new DateTime(2024, 5, 13), token.end);
    }

    [Fact]
    public void A_negative_offset_moves_month_back_by_months()
    {
        var token = Token.Parse("[month-1]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 4, 1), token.start);
        Assert.Equal(new DateTime(2024, 5, 1), token.end);
    }

    [Fact]
    public void A_negative_offset_moves_year_back_by_years()
    {
        var token = Token.Parse("[year-1]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2023, 1, 1), token.start);
        Assert.Equal(new DateTime(2024, 1, 1), token.end);
    }

    [Fact]
    public void A_positive_offset_moves_today_forward()
    {
        var token = Token.Parse("[today+1]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 16), token.start);
        Assert.Equal(new DateTime(2024, 5, 17), token.end);
    }

    [Fact]
    public void An_offset_unit_overrides_the_default_unit()
    {
        var token = Token.Parse("[month-2w]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 4, 17), token.start);
        Assert.Equal(new DateTime(2024, 5, 17), token.end);
    }

    [Fact]
    public void A_length_sets_the_end_of_a_now_range()
    {
        var token = Token.Parse("[now-1d,1d]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 14, 14, 30, 0), token.start);
        Assert.Equal(new DateTime(2024, 5, 15, 14, 30, 0), token.end);
    }

    [Fact]
    public void A_length_sets_the_end_of_a_today_range()
    {
        var token = Token.Parse("[today-7,7d]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 8), token.start);
        Assert.Equal(new DateTime(2024, 5, 15), token.end);
    }

    [Fact]
    public void A_zero_length_leaves_an_empty_range()
    {
        var token = Token.Parse("[today,0d]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 5, 15), token.start);
        Assert.Equal(new DateTime(2024, 5, 15), token.end);
    }

    [Fact]
    public void A_date_token_covers_one_day()
    {
        var token = Token.Parse("[date=2024-01-01]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 1, 1), token.start);
        Assert.Equal(new DateTime(2024, 1, 2), token.end);
    }

    [Fact]
    public void A_date_token_with_a_time_and_length_starts_at_that_minute()
    {
        var token = Token.Parse("[date=2024-01-01 08:00,12h]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(new DateTime(2024, 1, 1, 8, 0, 0), token.start);
        Assert.Equal(new DateTime(2024, 1, 1, 20, 0, 0), token.end);
    }

    [Fact]
    public void Total_covers_all_time()
    {
        var token = Token.Parse("[total]", Now, 1);
        Assert.Equal(TokenType.Range, token.type);
        Assert.False(token.invalid);
        Assert.Equal(DateTime.MinValue, token.start);
        Assert.Equal(DateTime.MaxValue, token.end);
    }

    [Fact]
    public void Week_starts_on_the_weekday_passed_in()
    {
        var token = Token.Parse("[week]", Now, 0);
        Assert.Equal(new DateTime(2024, 5, 12), token.start);
        Assert.Equal(new DateTime(2024, 5, 19), token.end);
    }

    [Fact]
    public void AddOffset_uses_the_default_amount_and_unit_for_empty_text()
    {
        Assert.Equal(new DateTime(2024, 5, 16), Token.AddOffset(new DateTime(2024, 5, 15), "", 1, "d"));
    }

    [Fact]
    public void AddOffset_reads_an_amount_and_unit()
    {
        Assert.Equal(new DateTime(2024, 5, 1), Token.AddOffset(new DateTime(2024, 5, 15), "-2w", 0, "h"));
    }

    [Fact]
    public void AddOffset_uses_the_default_unit_for_a_bare_amount()
    {
        Assert.Equal(new DateTime(2024, 8, 15), Token.AddOffset(new DateTime(2024, 5, 15), ",3", 1, "m"));
    }
}
