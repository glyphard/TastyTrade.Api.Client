using System.Linq;
using System.Text.Json;
using TastyTrade.Client.Model.Helper;
using TastyTrade.Client.Model.Response;

namespace TastyTrade.Client.Tests.Serialization
{
    /// <summary>
    /// <c>GET /option-chains/{symbol}/nested</c> (1.0.11). Bodies are trimmed from a live read-only pull of 2026-12-17
    /// (one expiration, one strike per root; values verbatim). They pin the reason this call exists: an adjusted root's
    /// premium multiplier (<c>shares-per-contract</c>) is not its deliverable (MSTY1: 100 vs 20 shares), and an index
    /// root delivers cash.
    /// </summary>
    public class NestedOptionChainDeserializationTests
    {
        private const string MstyNestedBody = """
        {"data":{"items":[
          {"underlying-symbol":"MSTY","root-symbol":"MSTY","option-chain-type":"Standard","shares-per-contract":100,
           "tick-sizes":[{"threshold":"3.0","value":"0.05"},{"value":"0.1"}],
           "deliverables":[{"id":192379,"amount":"100.0","deliverable-type":"Shares","description":"100 shares of MSTY","instrument-type":"Equity","percent":"100","root-symbol":"MSTY","symbol":"MSTY"}],
           "expirations":[{"expiration-type":"Regular","expiration-date":"2027-01-15","days-to-expiration":29,"settlement-type":"PM",
             "strikes":[{"strike-price":"5.0","call":"MSTY  270115C00005000","call-streamer-symbol":".MSTY270115C5","put":"MSTY  270115P00005000","put-streamer-symbol":".MSTY270115P5"}]}]},
          {"underlying-symbol":"MSTY","root-symbol":"MSTY1","option-chain-type":"1","shares-per-contract":100,
           "tick-sizes":[{"threshold":"3.0","value":"0.05"},{"value":"0.1"}],
           "deliverables":[{"id":185712,"amount":"20.0","deliverable-type":"Shares","description":"20 shares of MSTY","instrument-type":"Equity","percent":"100","root-symbol":"MSTY1","symbol":"MSTY"}],
           "expirations":[{"expiration-type":"Regular","expiration-date":"2027-01-15","days-to-expiration":29,"settlement-type":"PM",
             "strikes":[{"strike-price":"5.0","call":"MSTY1 270115C00005000","call-streamer-symbol":".MSTY1270115C5","put":"MSTY1 270115P00005000","put-streamer-symbol":".MSTY1270115P5"}]}]}
        ]},"context":"/option-chains/MSTY/nested"}
        """;

        private const string SpxwNestedBody = """
        {"data":{"items":[
          {"underlying-symbol":"SPX","root-symbol":"SPXW","option-chain-type":"Standard","shares-per-contract":100,
           "tick-sizes":[{"threshold":"3.0","value":"0.05"},{"value":"0.1"}],
           "deliverables":[{"id":98576,"amount":"0.0","deliverable-type":"Cash","description":"0.0 cash","percent":"100","root-symbol":"SPXW"}],
           "expirations":[{"expiration-type":"Weekly","expiration-date":"2026-12-18","days-to-expiration":1,"settlement-type":"PM",
             "strikes":[{"strike-price":"6000.0","call":"SPXW  261218C06000000","call-streamer-symbol":".SPXW261218C6000","put":"SPXW  261218P06000000","put-streamer-symbol":".SPXW261218P6000"}]}]}
        ]}}
        """;

        [Test]
        public void AdjustedRoot_PremiumMultiplierAndDeliverable_AreSeparate()
        {
            var response = JsonSerializer.Deserialize<NestedOptionChainResponse>(MstyNestedBody, TastyJson.Default);

            Assert.That(response.Data.Items, Has.Count.EqualTo(2));
            var adjusted = response.Data.Items.Single(i => i.RootSymbol == "MSTY1");
            Assert.That(adjusted.UnderlyingSymbol, Is.EqualTo("MSTY"));
            Assert.That(adjusted.OptionChainType, Is.EqualTo("1"));
            Assert.That(adjusted.SharesPerContract, Is.EqualTo(100), "premium multiplier");
            var deliverable = adjusted.Deliverables.Single();
            Assert.That(deliverable.DeliverableType, Is.EqualTo("Shares"));
            Assert.That(deliverable.Amount, Is.EqualTo(20.0m), "what one MSTY1 contract delivers");
            Assert.That(deliverable.Symbol, Is.EqualTo("MSTY"));
            Assert.That(deliverable.Percent, Is.EqualTo(100m));
            Assert.That(deliverable.InstrumentType, Is.EqualTo("Equity"));
            Assert.That(deliverable.Id, Is.EqualTo(185712L));

            var exp = adjusted.Expirations.Single();
            Assert.That(exp.ExpirationDate, Is.EqualTo("2027-01-15"));
            Assert.That(exp.SettlementType, Is.EqualTo("PM"));
            Assert.That(exp.DaysToExpiration, Is.EqualTo(29));
            var strike = exp.Strikes.Single();
            Assert.That(strike.StrikePrice, Is.EqualTo(5.0m));
            Assert.That(strike.Put, Is.EqualTo("MSTY1 270115P00005000"));
            Assert.That(strike.PutStreamerSymbol, Is.EqualTo(".MSTY1270115P5"));

            var standard = response.Data.Items.Single(i => i.RootSymbol == "MSTY");
            Assert.That(standard.OptionChainType, Is.EqualTo("Standard"));
            Assert.That(standard.Deliverables.Single().Amount, Is.EqualTo(100.0m));
            Assert.That(response.Context, Is.EqualTo("/option-chains/MSTY/nested"));
        }

        [Test]
        public void IndexRoot_DeliversCash_NoSymbol()
        {
            var response = JsonSerializer.Deserialize<NestedOptionChainResponse>(SpxwNestedBody, TastyJson.Default);

            var root = response.Data.Items.Single();
            Assert.That(root.RootSymbol, Is.EqualTo("SPXW"));
            Assert.That(root.OptionChainType, Is.EqualTo("Standard"), "Standard, yet not 100 shares");
            var deliverable = root.Deliverables.Single();
            Assert.That(deliverable.DeliverableType, Is.EqualTo("Cash"));
            Assert.That(deliverable.Amount, Is.EqualTo(0.0m));
            Assert.That(deliverable.Symbol, Is.Null);
            Assert.That(deliverable.InstrumentType, Is.Null);
        }

        [Test]
        public void TickSizes_LastBandHasNoThreshold()
        {
            var response = JsonSerializer.Deserialize<NestedOptionChainResponse>(SpxwNestedBody, TastyJson.Default);
            var ticks = response.Data.Items.Single().TickSizes;
            Assert.That(ticks, Has.Count.EqualTo(2));
            Assert.That(ticks[0].Threshold, Is.EqualTo(3.0m));
            Assert.That(ticks[0].Value, Is.EqualTo(0.05m));
            Assert.That(ticks[1].Threshold, Is.Null);
            Assert.That(ticks[1].Value, Is.EqualTo(0.1m));
        }
    }
}
