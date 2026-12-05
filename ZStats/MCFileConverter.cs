using System;
using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZStats
{
    // Reads MCFile with the same results as default binding, but keeps extra string and number values as strings instead of JsonElements.
    public sealed class MCFileConverter : JsonConverter<MCFile>
    {
        public static readonly JsonSerializerOptions Options = CreateOptions();

        static JsonSerializerOptions CreateOptions()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(new MCFileConverter());
            return options;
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
                    string name = ReadPropertyName(ref reader);
                    reader.Read();
                    object value = ReadExtraValue(ref reader);
                    file.ExtensionData ??= new CaseInsensitiveDictionary<object>();
                    file.ExtensionData[name] = value;
                }
            }
            throw new JsonException();
        }

        // default binding decodes a property name with a replacing decoder, so invalid UTF-8 becomes U+FFFD instead of failing
        static string ReadPropertyName(ref Utf8JsonReader reader)
        {
            if (reader.ValueIsEscaped)
                return reader.GetString();
            return reader.HasValueSequence
                ? Encoding.UTF8.GetString(reader.ValueSequence.ToArray())
                : Encoding.UTF8.GetString(reader.ValueSpan);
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

        static object ReadExtraValue(ref Utf8JsonReader reader)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    try
                    {
                        return reader.GetString();
                    }
                    catch (InvalidOperationException)
                    {
                        return JsonElement.ParseValue(ref reader);
                    }
                case JsonTokenType.Number:
                    return reader.HasValueSequence
                        ? Encoding.UTF8.GetString(reader.ValueSequence.ToArray())
                        : Encoding.UTF8.GetString(reader.ValueSpan);
                case JsonTokenType.Null:
                    return null;
                default:
                    return JsonElement.ParseValue(ref reader);
            }
        }

        public override void Write(Utf8JsonWriter writer, MCFile value, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
