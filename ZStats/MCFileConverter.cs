using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZStats
{
    // Reads MCFile with the same results as default binding, but keeps extra string and number values as strings instead of JsonElements.
    public sealed class MCFileConverter : JsonConverter<MCFile>
    {
        public static readonly JsonSerializerOptions Options = CreateOptions(new MCFileConverter());

        // a new converter with its own pool: equal field names and values read through the returned options share one instance; use the result for one read on one thread, it keeps every distinct value until dropped
        public static JsonSerializerOptions CreateOptions() => CreateOptions(new MCFileConverter(new Dictionary<string, string>(StringComparer.Ordinal)));

        static JsonSerializerOptions CreateOptions(MCFileConverter converter)
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(converter);
            return options;
        }

        readonly Dictionary<string, string> pool;       // null: no sharing

        public MCFileConverter() { }

        MCFileConverter(Dictionary<string, string> pool) => this.pool = pool;

        string Pooled(string text)
        {
            if (pool == null) return text;
            if (pool.TryGetValue(text, out string shared)) return shared;
            pool.Add(text, text);
            return text;
        }

        public override MCFile Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException();

            var file = new MCFile();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                    return file;

                if (reader.ValueTextEquals("Key"))
                    file.Key = ReadInt32(ref reader);
                else if (reader.ValueTextEquals("Name"))
                    file.Name = ReadString(ref reader);
                else if (reader.ValueTextEquals("Date Imported"))
                    file.Imported = ReadInt64(ref reader);
                else if (reader.ValueTextEquals("Number Plays"))
                    file.NumberPlays = ReadInt32(ref reader);
                else if (reader.ValueTextEquals("History"))
                    file.History = ReadString(ref reader);
                else if (reader.ValueTextEquals("PreHistory"))
                    file.PreHistory = ReadString(ref reader);
                else if (reader.ValueTextEquals("HistoryCount") || reader.ValueTextEquals("PreHistoryCount") || reader.ValueTextEquals("HistoryStart"))
                {
                    reader.Read();
                    if (!reader.TrySkip())
                        throw new JsonException();
                }
                else
                {
                    string name = Pooled(ReadPropertyName(ref reader));
                    reader.Read();
                    object value = ReadExtraValue(ref reader);
                    file.ExtensionData ??= new CaseInsensitiveDictionary<object>();
                    file.ExtensionData[name] = value;
                }
            }
            throw new JsonException();
        }

        // default binding unescapes a property name without validating its bytes, then decodes it with a replacing decoder:
        // invalid UTF-8 becomes U+FFFD, and only a bad surrogate escape fails
        static string ReadPropertyName(ref Utf8JsonReader reader)
        {
            byte[] raw = reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan.ToArray();
            if (!reader.ValueIsEscaped)
                return Encoding.UTF8.GetString(raw);

            var bytes = new List<byte>(raw.Length);
            Span<byte> encoded = stackalloc byte[4];
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] != (byte)'\\')
                {
                    bytes.Add(raw[i]);
                    continue;
                }
                switch (raw[++i])
                {
                    case (byte)'b': bytes.Add(8); break;
                    case (byte)'f': bytes.Add(12); break;
                    case (byte)'n': bytes.Add(10); break;
                    case (byte)'r': bytes.Add(13); break;
                    case (byte)'t': bytes.Add(9); break;
                    case (byte)'u':
                        int unit = ParseHex4(raw, i + 1);
                        i += 4;
                        int codePoint = unit;
                        if (unit >= 0xDC00 && unit <= 0xDFFF)
                            throw BadSurrogate(ref reader);
                        if (unit >= 0xD800 && unit <= 0xDBFF)
                        {
                            if (i + 2 >= raw.Length)
                                throw BadSurrogate(ref reader);
                            if (raw[i + 1] != (byte)'\\' || raw[i + 2] != (byte)'u')
                                throw BadSurrogate(ref reader);
                            int low = ParseHex4(raw, i + 3);
                            if (low < 0xDC00 || low > 0xDFFF)
                                throw BadSurrogate(ref reader);
                            i += 6;
                            codePoint = 0x10000 + ((unit - 0xD800) << 10) + (low - 0xDC00);
                        }
                        int count = new Rune(codePoint).EncodeToUtf8(encoded);
                        for (int j = 0; j < count; j++)
                            bytes.Add(encoded[j]);
                        break;
                    default: bytes.Add(raw[i]); break;       // \" \\ \/
                }
            }
            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        // the reader's own GetString raises the exception default binding raises for a bad surrogate escape, which the serializer wraps in a JsonException
        static Exception BadSurrogate(ref Utf8JsonReader reader)
        {
            reader.GetString();
            return new InvalidOperationException();     // fallback in case GetString accepts the name
        }

        // the tokenizer has already checked that every \u escape is followed by four hex digits
        static int ParseHex4(byte[] raw, int start)
        {
            int value = 0;
            for (int i = start; i < start + 4; i++)
            {
                int digit = Convert.ToInt32(((char)raw[i]).ToString(), 16);
                value = value * 16 + digit;
            }
            return value;
        }

        static int ReadInt32(ref Utf8JsonReader reader)
        {
            reader.Read();
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out int value))
                throw new JsonException();
            return value;
        }

        static long ReadInt64(ref Utf8JsonReader reader)
        {
            reader.Read();
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out long value))
                throw new JsonException();
            return value;
        }

        static string ReadString(ref Utf8JsonReader reader)
        {
            reader.Read();
            if (reader.TokenType == JsonTokenType.Null) return null;
            if (reader.TokenType != JsonTokenType.String)
                throw new JsonException();
            return reader.GetString();
        }

        object ReadExtraValue(ref Utf8JsonReader reader)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    try
                    {
                        return Pooled(reader.GetString());
                    }
                    catch (InvalidOperationException)
                    {
                        return JsonElement.ParseValue(ref reader);
                    }
                case JsonTokenType.Number:
                    return Pooled(reader.HasValueSequence
                        ? Encoding.UTF8.GetString(reader.ValueSequence.ToArray())
                        : Encoding.UTF8.GetString(reader.ValueSpan));
                case JsonTokenType.Null:
                    return null;
                default:
                    return JsonElement.ParseValue(ref reader);
            }
        }

        public override void Write(Utf8JsonWriter writer, MCFile value, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
