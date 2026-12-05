using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZStats.Tests.Unit;

public class RenamedUtf8StreamTests : InProcessTest
{
    static readonly Regex P = new Regex("\"x\":", RegexOptions.IgnoreCase);
    const string R = "\"History\":";

    static byte[] ReadAll(Stream stream, int bufferSize)
    {
        var result = new MemoryStream();
        var buffer = new byte[bufferSize];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            result.Write(buffer, 0, read);
        return result.ToArray();
    }

    static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    [Fact]
    public void Replaces_a_match_at_the_start()
    {
        using var stream = new RenamedUtf8Stream("\"x\":1", P, R);
        Assert.Equal("\"History\":1", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Yields_the_text_unchanged_when_nothing_matches()
    {
        using var stream = new RenamedUtf8Stream("{\"a\": 1}", P, R);
        Assert.Equal("{\"a\": 1}", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Replaces_a_match_at_the_end()
    {
        using var stream = new RenamedUtf8Stream("1\"x\":", P, R);
        Assert.Equal("1\"History\":", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Replaces_adjacent_matches()
    {
        using var stream = new RenamedUtf8Stream("\"x\":\"x\":", P, R);
        Assert.Equal("\"History\":\"History\":", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Replaces_matches_in_any_letter_case()
    {
        using var stream = new RenamedUtf8Stream("\"X\":1,\"x\":2", P, R);
        Assert.Equal("\"History\":1,\"History\":2", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Gives_the_same_bytes_when_read_one_byte_at_a_time()
    {
        using var stream = new RenamedUtf8Stream("é\"x\":€😀", P, R);
        Assert.Equal(Encoding.UTF8.GetBytes("é\"History\":€😀"), ReadAll(stream, 1));
    }

    [Fact]
    public void Carries_a_surrogate_pair_across_its_internal_chunk_boundary()
    {
        string text = new string('a', 4095) + "😀b";
        using var stream = new RenamedUtf8Stream(text, P, R);
        Assert.Equal(Encoding.UTF8.GetBytes(text), ReadAll(stream, 4096));
    }

    [Fact]
    public void Replaces_a_match_after_a_text_span_longer_than_one_internal_chunk()
    {
        string text = new string('a', 5000) + "\"x\":1";
        using var stream = new RenamedUtf8Stream(text, P, R);
        Assert.Equal(new string('a', 5000) + "\"History\":1", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Handles_a_pattern_that_can_match_the_empty_string()
    {
        using var stream = new RenamedUtf8Stream("abc", new Regex("x*"), "-");
        Assert.Equal("-a-b-c-", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Yields_nothing_for_empty_text()
    {
        using var stream = new RenamedUtf8Stream("", P, R);
        Assert.Equal(0, stream.Read(new byte[4096], 0, 4096));
    }

    [Fact]
    public void Fails_when_the_output_would_start_with_a_byte_order_mark_character()
    {
        using var stream = new RenamedUtf8Stream("\xFEFF[]", P, R);
        Assert.Throws<InvalidDataException>(() => stream.Read(new byte[4096], 0, 4096));
    }

    [Fact]
    public void Does_not_fail_when_a_match_replaces_a_leading_byte_order_mark_character()
    {
        using var stream = new RenamedUtf8Stream("\xFEFF1]", new Regex("\xFEFF"), "[");
        Assert.Equal("[1]", Text(ReadAll(stream, 4096)));
    }

    [Fact]
    public void Fails_for_text_ending_in_an_unpaired_surrogate()
    {
        using var stream = new RenamedUtf8Stream("a\uD800", P, R);
        Assert.Throws<EncoderFallbackException>(() => ReadAll(stream, 4096));
    }

    [Fact]
    public void Fails_for_an_unpaired_surrogate_that_is_alone_in_its_chunk()
    {
        using var stream = new RenamedUtf8Stream(new string('a', 4096) + "\uD800", P, R);
        Assert.Throws<EncoderFallbackException>(() => ReadAll(stream, 4096));
    }

    [Fact]
    public void Fails_when_a_replacement_lands_between_the_halves_of_a_surrogate_pair()
    {
        using var stream = new RenamedUtf8Stream("😀", new Regex("(?=[\uDC00-\uDFFF])"), "-");
        Assert.Throws<EncoderFallbackException>(() => ReadAll(stream, 4096));
    }

    [Fact]
    public void Reports_that_it_can_only_be_read()
    {
        using var stream = new RenamedUtf8Stream("a", P, R);
        Assert.True(stream.CanRead);
        Assert.False(stream.CanSeek);
        Assert.False(stream.CanWrite);
    }

    [Fact]
    public void Parses_to_the_same_files_as_replacing_the_string_first()
    {
        string text = "[{\"Key\": 1,\"Play History\": \"45000\"},{\"Key\": 2,\"PLAY history\": \"45001;45002\"}]";
        var pattern = new Regex("\"Play History\":", RegexOptions.IgnoreCase);
        using var stream = new RenamedUtf8Stream(text, pattern, R);
        var files = JsonSerializer.Deserialize<MCFile[]>(stream, MCFileConverter.Options)!;
        Assert.Equal(2, files.Length);
        Assert.Equal("45000", files[0].History);
        Assert.Equal("45001;45002", files[1].History);
    }
}
