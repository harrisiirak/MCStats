using System.Text.Json;

namespace ZStats.Tests.Unit;

public class MCFileConverterTests : InProcessTest
{
    static MCFile Default(string json) => JsonSerializer.Deserialize<MCFile[]>(json)![0];
    static MCFile Converted(string json) => JsonSerializer.Deserialize<MCFile[]>(json, MCFileConverter.Options)![0];

    sealed class OneByteStream : Stream
    {
        readonly MemoryStream inner;
        public OneByteStream(byte[] bytes) => inner = new MemoryStream(bytes);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, Math.Min(count, 1));
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public void Reads_a_numeric_extra_field_as_its_raw_text()
    {
        string json = "[{\"Key\":1,\"n\":12.50}]";
        Assert.Equal("12.50", Converted(json).getProperty("n"));
        Assert.Equal("12.50", Default(json).getProperty("n"));
    }

    [Fact]
    public void Binds_the_six_known_properties()
    {
        string json = "[{\"Key\":7,\"Name\":\"n\",\"Date Imported\":5000000000,\"Number Plays\":3,\"History\":\"h\",\"PreHistory\":\"p\"}]";
        foreach (var file in new[] { Converted(json), Default(json) })
        {
            Assert.Equal(7, file.Key);
            Assert.Equal("n", file.Name);
            Assert.Equal(5000000000L, file.Imported);
            Assert.Equal(3, file.NumberPlays);
            Assert.Equal("h", file.History);
            Assert.Equal("p", file.PreHistory);
            Assert.Null(file.ExtensionData);
        }
    }

    [Fact]
    public void Treats_a_lower_case_key_as_an_extra_field()
    {
        string json = "[{\"key\":7}]";
        Assert.Equal(0, Converted(json).Key);
        Assert.Equal("7", Converted(json).getProperty("key"));
        Assert.Equal(0, Default(json).Key);
        Assert.Equal("7", Default(json).getProperty("key"));
    }

    [Fact]
    public void Binds_a_property_name_written_with_an_escape()
    {
        string json = "[{\"Ke\\u0079\":7}]";
        Assert.Equal(7, Converted(json).Key);
        Assert.Equal(7, Default(json).Key);
    }

    [Fact]
    public void Takes_the_last_value_of_a_repeated_known_property()
    {
        string json = "[{\"Key\":1,\"Key\":2}]";
        Assert.Equal(2, Converted(json).Key);
        Assert.Equal(2, Default(json).Key);
    }

    [Fact]
    public void Keeps_the_first_spelling_and_the_last_value_of_a_repeated_extra_field()
    {
        string json = "[{\"album\":\"a\",\"Album\":\"b\"}]";
        Assert.Equal("b", Converted(json).getProperty("Album"));
        Assert.Equal("album", Assert.Single(Converted(json).ExtensionData.Keys));
        Assert.Equal("b", Default(json).getProperty("Album"));
        Assert.Equal("album", Assert.Single(Default(json).ExtensionData.Keys));
    }

    [Fact]
    public void Reads_a_string_extra_field_unescaped()
    {
        string json = "[{\"s\":\"xA\\n\"}]";
        Assert.Equal("xA\n", Converted(json).getProperty("s"));
        Assert.Equal("xA\n", Default(json).getProperty("s"));
    }

    [Fact]
    public void Reads_true_as_the_text_True()
    {
        string json = "[{\"t\":true}]";
        Assert.Equal("True", Converted(json).getProperty("t"));
        Assert.Equal("True", Default(json).getProperty("t"));
    }

    [Fact]
    public void Reads_false_as_the_text_False()
    {
        string json = "[{\"f\":false}]";
        Assert.Equal("False", Converted(json).getProperty("f"));
        Assert.Equal("False", Default(json).getProperty("f"));
    }

    [Fact]
    public void Reads_null_as_an_empty_string_and_stores_a_null_reference()
    {
        string json = "[{\"z\":null}]";
        Assert.Equal("", Converted(json).getProperty("z"));
        Assert.Null(Converted(json).ExtensionData["z"]);
        Assert.Equal("", Default(json).getProperty("z"));
        Assert.Null(Default(json).ExtensionData["z"]);
    }

    [Fact]
    public void Reads_an_object_as_its_raw_text()
    {
        string json = "[{\"o\":{\"a\": 1}}]";
        Assert.Equal("{\"a\": 1}", Converted(json).getProperty("o"));
        Assert.Equal("{\"a\": 1}", Default(json).getProperty("o"));
    }

    [Fact]
    public void Reads_an_array_as_its_raw_text()
    {
        string json = "[{\"arr\":[1, 2]}]";
        Assert.Equal("[1, 2]", Converted(json).getProperty("arr"));
        Assert.Equal("[1, 2]", Default(json).getProperty("arr"));
    }

    [Fact]
    public void Ignores_a_property_named_HistoryCount()
    {
        string json = "[{\"HistoryCount\":\"5\"}]";
        Assert.Equal("", Converted(json).getProperty("HistoryCount"));
        Assert.Null(Converted(json).ExtensionData);
        Assert.Equal("", Default(json).getProperty("HistoryCount"));
        Assert.Null(Default(json).ExtensionData);
    }

    [Fact]
    public void Ignores_a_property_named_PreHistoryCount()
    {
        string json = "[{\"PreHistoryCount\":{\"a\":[1]}}]";
        Assert.Null(Converted(json).ExtensionData);
        Assert.Null(Default(json).ExtensionData);
    }

    [Fact]
    public void Ignores_a_property_named_HistoryStart()
    {
        string json = "[{\"HistoryStart\":1}]";
        Assert.Null(Converted(json).ExtensionData);
        Assert.Null(Default(json).ExtensionData);
    }

    [Fact]
    public void Keeps_a_lower_case_historycount_as_an_extra_field()
    {
        string json = "[{\"historycount\":\"5\"}]";
        Assert.Equal("5", Converted(json).getProperty("historycount"));
        Assert.Equal("5", Default(json).getProperty("historycount"));
    }

    [Fact]
    public void Allows_a_null_name()
    {
        string json = "[{\"Key\":1,\"Name\":null}]";
        Assert.Null(Converted(json).Name);
        Assert.Null(Default(json).Name);
    }

    [Fact]
    public void Reads_an_absent_field_as_an_empty_string()
    {
        string json = "[{\"Key\":1}]";
        Assert.Equal("", Converted(json).getProperty("missing"));
        Assert.Equal("", Default(json).getProperty("missing"));
    }

    [Fact]
    public void Rejects_a_key_given_as_a_string()
    {
        string json = "[{\"Key\":\"7\"}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_a_key_given_as_a_fraction()
    {
        string json = "[{\"Key\":7.0}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_a_null_key()
    {
        string json = "[{\"Key\":null}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_a_play_count_too_large_for_an_int()
    {
        string json = "[{\"Number Plays\":3000000000}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_an_import_date_given_as_a_string()
    {
        string json = "[{\"Date Imported\":\"1\"}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_a_name_given_as_a_number()
    {
        string json = "[{\"Name\":5}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_an_unpaired_surrogate_escape_in_the_name()
    {
        string json = "[{\"Name\":\"a\\uD800b\"}]";
        Assert.ThrowsAny<Exception>(() => Converted(json));
        Assert.ThrowsAny<Exception>(() => Default(json));
    }

    [Fact]
    public void Rejects_an_array_element_that_is_not_an_object()
    {
        string json = "[5]";
        Assert.ThrowsAny<Exception>(() => JsonSerializer.Deserialize<MCFile[]>(json, MCFileConverter.Options));
        Assert.ThrowsAny<Exception>(() => JsonSerializer.Deserialize<MCFile[]>(json));
    }

    [Fact]
    public void Accepts_an_unpaired_surrogate_escape_in_an_extra_field_until_it_is_read()
    {
        string json = "[{\"Album\":\"a\\uD800b\"}]";
        var converted = Converted(json);
        Assert.Throws<InvalidOperationException>(() => converted.getProperty("Album"));
        var plain = Default(json);
        Assert.Throws<InvalidOperationException>(() => plain.getProperty("Album"));
    }

    [Fact]
    public void Replaces_an_invalid_utf8_byte_in_an_extra_field_name_with_the_replacement_character()
    {
        byte[] bytes = { (byte)'[', (byte)'{', (byte)'"', (byte)'a', 0xFF, (byte)'b', (byte)'"', (byte)':', (byte)'1', (byte)'}', (byte)']' };
        var converted = JsonSerializer.Deserialize<MCFile[]>(new MemoryStream(bytes), MCFileConverter.Options)![0];
        var plain = JsonSerializer.Deserialize<MCFile[]>(new MemoryStream(bytes))![0];
        Assert.Equal("a�b", Assert.Single(converted.ExtensionData.Keys));
        Assert.Equal("a�b", Assert.Single(plain.ExtensionData.Keys));
    }

    [Fact]
    public void Treats_an_unpaired_surrogate_escape_in_an_extra_field_name_like_default_binding()
    {
        string json = "[{\"a\\uD800b\":1}]";
        AssertBadSurrogateFailure(() => Default(json));
        AssertBadSurrogateFailure(() => Converted(json));
    }

    static void AssertBadSurrogateFailure(Func<MCFile> read)
    {
        var failure = Assert.Throws<JsonException>(read);
        Assert.IsType<InvalidOperationException>(failure.InnerException);
    }

    [Fact]
    public void Treats_an_escaped_extra_field_name_with_an_invalid_utf8_byte_like_default_binding()
    {
        byte[] bytes = WithName("A\\u0041", 0xFF, "b");
        Assert.Equal("AA�b", Assert.Single(ConvertedBytes(bytes).ExtensionData.Keys));
        Assert.Equal("AA�b", Assert.Single(DefaultBytes(bytes).ExtensionData.Keys));
    }

    [Fact]
    public void Replaces_a_truncated_sequence_after_an_escape_in_an_extra_field_name()
    {
        byte[] bytes = WithName("x\\n", 0xC3);
        Assert.Equal("x\n�", Assert.Single(ConvertedBytes(bytes).ExtensionData.Keys));
        Assert.Equal("x\n�", Assert.Single(DefaultBytes(bytes).ExtensionData.Keys));
    }

    [Fact]
    public void Replaces_an_encoded_surrogate_after_an_escape_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\u0041", 0xED, 0xA0, 0x80);
        Assert.Equal("aA���", Assert.Single(ConvertedBytes(bytes).ExtensionData.Keys));
        Assert.Equal("aA���", Assert.Single(DefaultBytes(bytes).ExtensionData.Keys));
    }

    [Fact]
    public void Decodes_an_escaped_surrogate_pair_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\uD83D\\uDE00b");
        Assert.Equal("a😀b", Assert.Single(ConvertedBytes(bytes).ExtensionData.Keys));
        Assert.Equal("a😀b", Assert.Single(DefaultBytes(bytes).ExtensionData.Keys));
    }

    [Fact]
    public void Decodes_the_simple_escapes_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\/\\\"\\\\\\b\\f\\r\\tz");
        Assert.Equal("a/\"\\\b\f\r\tz", Assert.Single(ConvertedBytes(bytes).ExtensionData.Keys));
        Assert.Equal("a/\"\\\b\f\r\tz", Assert.Single(DefaultBytes(bytes).ExtensionData.Keys));
    }

    [Fact]
    public void Keeps_an_escaped_nul_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\u0000b");
        Assert.Equal("a\0b", Assert.Single(ConvertedBytes(bytes).ExtensionData.Keys));
        Assert.Equal("a\0b", Assert.Single(DefaultBytes(bytes).ExtensionData.Keys));
    }

    [Fact]
    public void Rejects_an_escaped_low_surrogate_before_a_high_one_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\uDE00\\uD83Db");
        AssertBadSurrogateFailure(() => ConvertedBytes(bytes));
        AssertBadSurrogateFailure(() => DefaultBytes(bytes));
    }

    [Fact]
    public void Rejects_an_escaped_high_surrogate_followed_by_a_raw_encoded_low_surrogate_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\uD83D", 0xED, 0xB0, 0x80);
        AssertBadSurrogateFailure(() => ConvertedBytes(bytes));
        AssertBadSurrogateFailure(() => DefaultBytes(bytes));
    }

    [Fact]
    public void Rejects_a_raw_encoded_high_surrogate_followed_by_an_escaped_low_surrogate_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a", 0xED, 0xA0, 0xBD, "\\uDE00");
        AssertBadSurrogateFailure(() => ConvertedBytes(bytes));
        AssertBadSurrogateFailure(() => DefaultBytes(bytes));
    }

    [Fact]
    public void Rejects_an_escaped_high_surrogate_followed_by_another_escape_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\uD83D\\nb");
        AssertBadSurrogateFailure(() => ConvertedBytes(bytes));
        AssertBadSurrogateFailure(() => DefaultBytes(bytes));
    }

    [Fact]
    public void Rejects_an_escaped_high_surrogate_at_the_end_of_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\uD83D");
        AssertBadSurrogateFailure(() => ConvertedBytes(bytes));
        AssertBadSurrogateFailure(() => DefaultBytes(bytes));
    }

    [Fact]
    public void Rejects_an_escaped_high_surrogate_followed_by_a_non_low_escape_in_an_extra_field_name()
    {
        byte[] bytes = WithName("a\\uD83D\\u0041");
        AssertBadSurrogateFailure(() => ConvertedBytes(bytes));
        AssertBadSurrogateFailure(() => DefaultBytes(bytes));
    }

    static byte[] WithName(params object[] parts)
    {
        var bytes = new List<byte>(System.Text.Encoding.ASCII.GetBytes("[{\""));
        foreach (var part in parts)
        {
            if (part is string text) bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(text));
            else bytes.Add((byte)(int)part);
        }
        bytes.AddRange(System.Text.Encoding.ASCII.GetBytes("\":1}]"));
        return bytes.ToArray();
    }

    static MCFile ConvertedBytes(byte[] bytes) => JsonSerializer.Deserialize<MCFile[]>(new MemoryStream(bytes), MCFileConverter.Options)![0];
    static MCFile DefaultBytes(byte[] bytes) => JsonSerializer.Deserialize<MCFile[]>(new MemoryStream(bytes))![0];

    [Fact]
    public void Keeps_a_null_array_element_as_null()
    {
        var files = JsonSerializer.Deserialize<MCFile[]>("[null,{\"Key\":2}]", MCFileConverter.Options);
        Assert.NotNull(files);
        Assert.Equal(2, files.Length);
        Assert.Null(files[0]);
    }

    [Fact]
    public void Returns_null_for_a_document_of_null()
    {
        Assert.Null(JsonSerializer.Deserialize<MCFile[]>("null", MCFileConverter.Options));
    }

    [Fact]
    public void Reads_the_same_values_when_fed_one_byte_at_a_time()
    {
        string json = "[{\"Key\":1,\"Name\":\"first\",\"n\":12.50,\"s\":\"x\"}," +
                      "{\"Key\":2,\"Name\":\"second\",\"t\":true,\"o\":{\"a\": 1},\"HistoryCount\":3}," +
                      "{\"Key\":3,\"Name\":\"third\",\"n\":123456789012345678901234567890,\"z\":null}]";
        var expected = JsonSerializer.Deserialize<MCFile[]>(json, MCFileConverter.Options)!;
        var actual = JsonSerializer.Deserialize<MCFile[]>(new OneByteStream(System.Text.Encoding.UTF8.GetBytes(json)), MCFileConverter.Options)!;

        Assert.Equal(3, actual.Length);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(expected[i].Key, actual[i].Key);
            Assert.Equal(expected[i].Name, actual[i].Name);
            foreach (var field in new[] { "n", "s", "t", "o", "z", "HistoryCount" })
                Assert.Equal(expected[i].getProperty(field), actual[i].getProperty(field));
        }
        Assert.Equal("12.50", actual[0].getProperty("n"));
        Assert.Equal("123456789012345678901234567890", actual[2].getProperty("n"));
        Assert.Equal("True", actual[1].getProperty("t"));
        Assert.Equal("{\"a\": 1}", actual[1].getProperty("o"));
        Assert.Equal("", actual[1].getProperty("HistoryCount"));
    }
}
