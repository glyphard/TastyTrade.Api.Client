using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TastyTrade.Client.Model.Helper
{
    /// <summary>
    /// Deserializes a property into a <see cref="List{T}"/> whether the wire sends a JSON array, a single
    /// JSON object, or <c>null</c>. TastyTrade returns some collection-shaped fields (e.g. transaction
    /// <c>lots</c>) inconsistently as either a bare object or an array; typing the property as a single
    /// object throws a <see cref="JsonException"/> when an array arrives and aborts the whole read. This
    /// keeps such fields tolerant.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    public sealed class SingleOrArrayListJsonConverter<T> : JsonConverter<List<T>>
    {
        /// <summary>
        /// Executes the read operation.
        /// </summary>
        public override List<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
                return null;

            if (reader.TokenType == JsonTokenType.StartArray)
            {
                var list = new List<T>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    list.Add(JsonSerializer.Deserialize<T>(ref reader, options));
                }
                return list;
            }

            // Single object (or scalar) -> wrap in a one-element list.
            return new List<T> { JsonSerializer.Deserialize<T>(ref reader, options) };
        }

        /// <summary>
        /// Executes the write operation.
        /// </summary>
        public override void Write(Utf8JsonWriter writer, List<T> value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
                return;
            }

            writer.WriteStartArray();
            foreach (var item in value)
            {
                JsonSerializer.Serialize(writer, item, options);
            }
            writer.WriteEndArray();
        }
    }
}
