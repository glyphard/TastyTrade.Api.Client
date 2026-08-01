using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using TastyTrade.Client.Model.Helper;

namespace TastyTrade.Client.Model.Response
{
    // Property names are mapped to TastyTrade's kebab-case wire keys by the global
    // JsonNamingPolicy.KebabCaseLower policy (see TastyJson.Default). Do NOT add explicit camelCase
    // [JsonPropertyName] attributes here: an explicit attribute overrides the policy and silently drops
    // every multi-word field (e.g. "prev-close" never matches "prevClose"). [JsonConverter] attributes
    // are orthogonal to naming and are retained for string/number tolerance.

    /// <summary>
    /// Represents the market data response.
    /// </summary>
    public class MarketDataResponse
    {
        /// <summary>
        /// Gets or sets the data.
        /// </summary>
        public MarketData Data { get; set; }

    }
    /// <summary>
    /// Represents the market data.
    /// </summary>
    public class MarketData {
        /// <summary>
        /// Gets or sets the items.
        /// </summary>
        public List<MarketDataItem> Items { get; set; }

    }
    /// <summary>
    /// Represents the market data item.
    /// </summary>
    public class MarketDataItem
        {

            /// <summary>
            /// Gets or sets the last mkt.
            /// </summary>
            [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? LastMkt { get; set; }

        /// <summary>
        /// Gets or sets whether trading is halted (wire key: is-trading-halted).
        /// </summary>
        public bool IsTradingHalted { get; set; }

        /// <summary>
        /// Gets or sets the instrument type.
        /// </summary>
        public string? InstrumentType { get; set; }

        /// <summary>
        /// Gets or sets the low limit price.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? LowLimitPrice { get; set; }

        /// <summary>
        /// Gets or sets the trading halted reason.
        /// </summary>
        public string? TradingHaltedReason { get; set; }

        /// <summary>
        /// Gets or sets the prev close.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? PrevClose { get; set; }

        /// <summary>
        /// Gets or sets the dividend amount.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? DividendAmount { get; set; }

        // epoch/ms or service-defined numeric timestamp
        /// <summary>
        /// Gets or sets the halt end time.
        /// </summary>
        [JsonConverter(typeof(LongOrStringJsonConverter))]
        public long HaltEndTime { get; set; }

        /// <summary>
        /// Gets or sets the instrument.
        /// </summary>
        public Instrument? Instrument { get; set; }

        /// <summary>
        /// Gets or sets the mid.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Mid { get; set; }

        /// <summary>
        /// Gets or sets the year high price.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? YearHighPrice { get; set; }

        /// <summary>
        /// Gets or sets the open.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Open { get; set; }

        /// <summary>
        /// Gets or sets the day high price.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? DayHighPrice { get; set; }

        /// <summary>
        /// Gets or sets the close price type.
        /// </summary>
        public string? ClosePriceType { get; set; }

        /// <summary>
        /// Gets or sets the last ext.
        /// </summary>
        [JsonConverter(typeof(LongOrStringJsonConverter))]
        public long LastExt { get; set; }

        /// <summary>
        /// Gets or sets the dividend frequency.
        /// </summary>
        [JsonConverter(typeof(IntOrStringJsonConverter))]
        public int DividendFrequency { get; set; }

        /// <summary>
        /// Gets or sets the mark.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Mark { get; set; }

        /// <summary>
        /// Gets or sets the updated at.
        /// </summary>
        public DateTimeOffset UpdatedAt { get; set; }

        /// <summary>
        /// Gets or sets the halt start time.
        /// </summary>
        [JsonConverter(typeof(LongOrStringJsonConverter))]
        public long HaltStartTime { get; set; }

        /// <summary>
        /// Gets or sets the high limit price.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? HighLimitPrice { get; set; }

        /// <summary>
        /// Gets or sets the beta.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Beta { get; set; }

        /// <summary>
        /// Gets or sets the day low price.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? DayLowPrice { get; set; }

        /// <summary>
        /// Gets or sets the year low price.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? YearLowPrice { get; set; }

        // kept as string to match "YYYY-MM-DD" payload exactly
        /// <summary>
        /// Gets or sets the prev close date.
        /// </summary>
        public string? PrevCloseDate { get; set; }

        /// <summary>
        /// Gets or sets the summary date.
        /// </summary>
        public string? SummaryDate { get; set; }

        /// <summary>
        /// Gets or sets the last.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Last { get; set; }

        /// <summary>
        /// Gets or sets the symbol.
        /// </summary>
        public string? Symbol { get; set; }

        /// <summary>
        /// Gets or sets the close.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Close { get; set; }

        /// <summary>
        /// Gets or sets the ask.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Ask { get; set; }

        /// <summary>
        /// Gets or sets the ask size.
        /// </summary>
        [JsonConverter(typeof(IntOrStringJsonConverter))]
        public int AskSize { get; set; }

        /// <summary>
        /// Gets or sets the volume.
        /// </summary>
        [JsonConverter(typeof(LongOrStringJsonConverter))]
        public long Volume { get; set; }

        /// <summary>
        /// Gets or sets the last trade time.
        /// </summary>
        [JsonConverter(typeof(LongOrStringJsonConverter))]
        public long LastTradeTime { get; set; }

        /// <summary>
        /// Gets or sets the bid.
        /// </summary>
        [JsonConverter(typeof(DecimalOrStringNullableJsonConverter))]
        public decimal? Bid { get; set; }

        /// <summary>
        /// Gets or sets the prev close price type.
        /// </summary>
        public string? PrevClosePriceType { get; set; }

        /// <summary>
        /// Gets or sets the bid size.
        /// </summary>
        [JsonConverter(typeof(IntOrStringJsonConverter))]
        public int BidSize { get; set; }
    }

    /// <summary>
    /// Represents the instrument.
    /// </summary>
    public class Instrument
    {
        /// <summary>
        /// Gets or sets the symbol.
        /// </summary>
        public string? Symbol { get; set; }

        /// <summary>
        /// Gets or sets the instrument type.
        /// </summary>
        public string? InstrumentType { get; set; }

        /// <summary>
        /// Gets or sets the instrument key.
        /// </summary>
        public InstrumentKey? InstrumentKey { get; set; }

        /// <summary>
        /// Gets or sets the underlying instrument.
        /// </summary>
        public string? UnderlyingInstrument { get; set; }

        /// <summary>
        /// Gets or sets the root symbol.
        /// </summary>
        public string? RootSymbol { get; set; }

        /// <summary>
        /// Gets or sets the exchange.
        /// </summary>
        public string? Exchange { get; set; }
    }

    /// <summary>
    /// Represents the instrument key.
    /// </summary>
    public class InstrumentKey
    {
        /// <summary>
        /// Gets or sets the symbol.
        /// </summary>
        public string? Symbol { get; set; }

        /// <summary>
        /// Gets or sets the instrument type.
        /// </summary>
        public string? InstrumentType { get; set; }
    }
}
