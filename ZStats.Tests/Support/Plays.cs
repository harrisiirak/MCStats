using System.Globalization;

namespace ZStats.Tests.Support;

public static class Plays
{
    static readonly DateTime SerialEpoch = new(1899, 12, 30, 0, 0, 0, DateTimeKind.Utc);

    public static string Serial(DateTime utc)
        => (utc - SerialEpoch).TotalDays.ToString("0.##########", CultureInfo.InvariantCulture);

    public static string History(params DateTime[] utc) => string.Join(";", utc.Select(Serial));

    public static string Days(int first, int count)
        => string.Join(";", Enumerable.Range(first, count).Select(d => d.ToString(CultureInfo.InvariantCulture)));

    public static long Epoch(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();

    public static DateTime EarlierToday(DateTime now) => Half(now.Date, now);

    public static DateTime Yesterday(DateTime now) => now.Date.AddHours(-12);

    public static DateTime EarlierThisWeek(DateTime now) => Half(Monday(now), now);

    public static DateTime LastWeek(DateTime now) => Monday(now).AddDays(-3.5);

    public static DateTime EarlierThisMonth(DateTime now) => Half(new DateTime(now.Year, now.Month, 1), now);

    public static DateTime LastMonth(DateTime now) => new DateTime(now.Year, now.Month, 1).AddHours(-12);

    public static DateTime EarlierThisYear(DateTime now) => Half(new DateTime(now.Year, 1, 1), now);

    public static DateTime LastYear(DateTime now) => new DateTime(now.Year, 1, 1).AddHours(-12);

    static DateTime Monday(DateTime now) => now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));

    static DateTime Half(DateTime start, DateTime now) => start + (now - start) / 2;
}
