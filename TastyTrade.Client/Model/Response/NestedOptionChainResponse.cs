using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TastyTrade.Client.Model.Response;

/// <summary>
/// Response of <c>GET /option-chains/{symbol}/nested</c>: one item per option ROOT of the underlying (e.g. SPX, SPXW and
/// SPXO for SPX; MSTY and the adjusted MSTY1 for MSTY), each with its contract terms, its <see cref="NestedOptionChainItem.Deliverables"/>
/// and its expirations / strikes. Numeric fields arrive as strings on the wire; deserialize with
/// <see cref="Helper.TastyJson.Default"/> (AllowReadingFromString).
/// </summary>
public class NestedOptionChainResponse
{
    /// <summary>Gets or sets the data.</summary>
    [JsonPropertyName("data")]
    public NestedOptionChainResponseData Data { get; set; }

    /// <summary>Gets or sets the context.</summary>
    [JsonPropertyName("context")]
    public string Context { get; set; }
}

/// <summary>Represents the nested option chain response data.</summary>
public class NestedOptionChainResponseData
{
    /// <summary>One item per option root.</summary>
    [JsonPropertyName("items")]
    public List<NestedOptionChainItem> Items { get; set; }
}

/// <summary>One option root of the underlying with its terms, deliverables and expirations.</summary>
public class NestedOptionChainItem
{
    /// <summary>Gets or sets the underlying symbol (e.g. SPX, MSTY).</summary>
    [JsonPropertyName("underlying-symbol")]
    public string UnderlyingSymbol { get; set; }

    /// <summary>Gets or sets the root symbol (e.g. SPXW, MSTY1).</summary>
    [JsonPropertyName("root-symbol")]
    public string RootSymbol { get; set; }

    /// <summary>"Standard", or an adjustment code such as "1" for an adjusted root.</summary>
    [JsonPropertyName("option-chain-type")]
    public string OptionChainType { get; set; }

    /// <summary>The premium multiplier: dollars per 1.00 of option price. NOT the deliverable.</summary>
    [JsonPropertyName("shares-per-contract")]
    public int SharesPerContract { get; set; }

    /// <summary>Gets or sets the tick sizes.</summary>
    [JsonPropertyName("tick-sizes")]
    public List<NestedOptionChainTickSize> TickSizes { get; set; }

    /// <summary>What one contract of this root delivers (e.g. 20 shares of MSTY for MSTY1; cash for SPX roots).</summary>
    [JsonPropertyName("deliverables")]
    public List<OptionChainDeliverable> Deliverables { get; set; }

    /// <summary>Gets or sets the expirations.</summary>
    [JsonPropertyName("expirations")]
    public List<NestedOptionChainExpiration> Expirations { get; set; }
}

/// <summary>One deliverable of an option root.</summary>
public class OptionChainDeliverable
{
    /// <summary>Gets or sets the id.</summary>
    [JsonPropertyName("id")]
    public long Id { get; set; }

    /// <summary>The amount delivered per contract (e.g. 20.0 shares; 0.0 for SPX cash).</summary>
    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    /// <summary>"Shares" or "Cash" (or another kind the broker reports).</summary>
    [JsonPropertyName("deliverable-type")]
    public string DeliverableType { get; set; }

    /// <summary>Gets or sets the description (e.g. "20 shares of MSTY").</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; }

    /// <summary>Gets or sets the instrument type of the delivered security (e.g. "Equity"); absent for cash.</summary>
    [JsonPropertyName("instrument-type")]
    public string InstrumentType { get; set; }

    /// <summary>Gets or sets the percent.</summary>
    [JsonPropertyName("percent")]
    public decimal? Percent { get; set; }

    /// <summary>Gets or sets the root symbol this deliverable belongs to.</summary>
    [JsonPropertyName("root-symbol")]
    public string RootSymbol { get; set; }

    /// <summary>The delivered security's symbol (e.g. MSTY); absent for cash.</summary>
    [JsonPropertyName("symbol")]
    public string Symbol { get; set; }
}

/// <summary>A tick-size band of an option root.</summary>
public class NestedOptionChainTickSize
{
    /// <summary>Price threshold below which <see cref="Value"/> applies; null for the last band.</summary>
    [JsonPropertyName("threshold")]
    public decimal? Threshold { get; set; }

    /// <summary>Gets or sets the tick value.</summary>
    [JsonPropertyName("value")]
    public decimal Value { get; set; }
}

/// <summary>One expiration of an option root.</summary>
public class NestedOptionChainExpiration
{
    /// <summary>Gets or sets the expiration type (Regular, Weekly, ...).</summary>
    [JsonPropertyName("expiration-type")]
    public string ExpirationType { get; set; }

    /// <summary>Gets or sets the expiration date (yyyy-MM-dd).</summary>
    [JsonPropertyName("expiration-date")]
    public string ExpirationDate { get; set; }

    /// <summary>Gets or sets the days to expiration.</summary>
    [JsonPropertyName("days-to-expiration")]
    public int DaysToExpiration { get; set; }

    /// <summary>Gets or sets the settlement type (AM / PM).</summary>
    [JsonPropertyName("settlement-type")]
    public string SettlementType { get; set; }

    /// <summary>Gets or sets the strikes.</summary>
    [JsonPropertyName("strikes")]
    public List<NestedOptionChainStrike> Strikes { get; set; }
}

/// <summary>One strike of an expiration: the call and put OCC symbols and streamer symbols.</summary>
public class NestedOptionChainStrike
{
    /// <summary>Gets or sets the strike price.</summary>
    [JsonPropertyName("strike-price")]
    public decimal StrikePrice { get; set; }

    /// <summary>Gets or sets the call OCC symbol.</summary>
    [JsonPropertyName("call")]
    public string Call { get; set; }

    /// <summary>Gets or sets the call streamer symbol.</summary>
    [JsonPropertyName("call-streamer-symbol")]
    public string CallStreamerSymbol { get; set; }

    /// <summary>Gets or sets the put OCC symbol.</summary>
    [JsonPropertyName("put")]
    public string Put { get; set; }

    /// <summary>Gets or sets the put streamer symbol.</summary>
    [JsonPropertyName("put-streamer-symbol")]
    public string PutStreamerSymbol { get; set; }
}
