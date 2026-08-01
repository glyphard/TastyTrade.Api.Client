using System.Text.Json;
using System.Text.Json.Serialization;

namespace TastyTrade.Client.Model.Helper
{
    /// <summary>
    /// Centralised <see cref="JsonSerializerOptions"/> for deserializing TastyTrade REST responses.
    /// </summary>
    /// <remarks>
    /// TastyTrade's wire format uses <c>kebab-case</c> keys (e.g. <c>prev-close</c>, <c>instrument-type</c>)
    /// and frequently encodes numbers as JSON strings (e.g. <c>"744.6"</c>). These options apply a global
    /// kebab-case naming policy so response-model properties map to their wire keys without needing an
    /// explicit per-property <c>[JsonPropertyName]</c>, tolerate reading numbers from strings, and match
    /// property names case-insensitively. Explicit <c>[JsonPropertyName]</c> / <c>[JsonConverter]</c>
    /// attributes on a model still take precedence over the policy, so models that already carry correct
    /// kebab attributes are unaffected.
    /// </remarks>
    public static class TastyJson
    {
        /// <summary>
        /// The shared, cached options instance used for all REST response deserialization.
        /// </summary>
        public static readonly JsonSerializerOptions Default = CreateDefault();

        /// <summary>
        /// Creates a fresh options instance configured with the TastyTrade wire conventions. Use this
        /// (rather than mutating <see cref="Default"/>, which becomes read-only after first use) when a
        /// call site needs to add an additional converter.
        /// </summary>
        public static JsonSerializerOptions CreateDefault()
        {
            return new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.KebabCaseLower,
                PropertyNameCaseInsensitive = true,
                NumberHandling = JsonNumberHandling.AllowReadingFromString,
            };
        }
    }
}
