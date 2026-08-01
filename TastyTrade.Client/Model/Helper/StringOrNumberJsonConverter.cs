using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TastyTrade.Client.Model.Helper
{
    /// <summary>
    /// Reads a JSON value that may be encoded either as a string or as a raw number (or boolean/null)
    /// into a CLR <see cref="string"/>. TastyTrade is inconsistent about whether quantity/size fields
    /// arrive quoted (<c>"1"</c>) or bare (<c>1</c>); this keeps such properties tolerant of both without
    /// changing their public type. Reading a string is the identity case, so applying this converter to a
    /// field that is already always-quoted is harmless.
    /// </summary>
    public sealed class StringOrNumberJsonConverter : JsonConverter<string>
    {
        /// <summary>
        /// Executes the read operation.
        /// </summary>
        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.Null:
                    return null;
                case JsonTokenType.String:
                    return reader.GetString();
                case JsonTokenType.Number:
                    // Preserve the exact numeric text as written on the wire.
                    if (reader.TryGetInt64(out var l))
                        return l.ToString(CultureInfo.InvariantCulture);
                    if (reader.TryGetDecimal(out var d))
                        return d.ToString(CultureInfo.InvariantCulture);
                    return reader.GetDouble().ToString(CultureInfo.InvariantCulture);
                case JsonTokenType.True:
                    return "true";
                case JsonTokenType.False:
                    return "false";
                default:
                    throw new JsonException($"Unable to convert token of type {reader.TokenType} to string.");
            }
        }

        /// <summary>
        /// Executes the write operation.
        /// </summary>
        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            if (value is null)
                writer.WriteNullValue();
            else
                writer.WriteStringValue(value);
        }
    }
}
