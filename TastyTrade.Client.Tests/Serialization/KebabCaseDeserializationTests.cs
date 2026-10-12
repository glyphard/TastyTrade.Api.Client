using System;
using System.Collections.Generic;
using System.Text.Json;
using TastyTrade.Client.Model.Helper;
using TastyTrade.Client.Model.Response;

namespace TastyTrade.Client.Tests.Serialization
{
    /// <summary>
    /// Regression tests for the kebab-case wire-key deserialization bug: response models were dropping
    /// every multi-word field because explicit camelCase [JsonPropertyName] attributes never matched
    /// TastyTrade's kebab-case wire keys. The fix applies a global KebabCaseLower naming policy (plus
    /// AllowReadingFromString) via <see cref="TastyJson.Default"/> and removes the wrong attributes.
    /// </summary>
    public class KebabCaseDeserializationTests
    {
        // Captured live from GET {baseUrl}/market-data/by-type?equity=SPY
        private const string MarketDataBody = """
        {"data":{"items":[{
          "ask":"744.6","ask-size":"40.0","beta":"1.010282718","bid":"744.11","bid-size":"40.0",
          "close":"747.03","close-price-type":"Final","day-high-price":"748.895","day-low-price":"737.68",
          "dividend-amount":"1.903516","dividend-frequency":"4.0","instrument-type":"Equity",
          "is-trading-halted":false,"last":"747.03","mark":"744.6","mid":"744.355","open":"744.68",
          "prev-close":"741.69","prev-close-date":"2026-07-30","summary-date":"2026-07-31","symbol":"SPY",
          "updated-at":"2026-08-01T00:00:01.069Z","volume":"62445899.13312",
          "year-high-price":"760.4","year-low-price":"619.29"
        }]},"pagination":null}
        """;

        [Test]
        public void MarketDataItem_MultiWordKebabKeys_Populate()
        {
            var response = JsonSerializer.Deserialize<MarketDataResponse>(MarketDataBody, TastyJson.Default);

            Assert.That(response, Is.Not.Null);
            Assert.That(response.Data, Is.Not.Null);
            Assert.That(response.Data.Items, Has.Count.EqualTo(1));

            var item = response.Data.Items[0];

            Assert.Multiple(() =>
            {
                // The fields that previously dropped (multi-word wire keys).
                Assert.That(item.PrevClose, Is.EqualTo(741.69m), "prev-close");
                Assert.That(item.DayHighPrice, Is.EqualTo(748.895m), "day-high-price");
                Assert.That(item.DayLowPrice, Is.EqualTo(737.68m), "day-low-price");
                Assert.That(item.YearHighPrice, Is.EqualTo(760.4m), "year-high-price");
                Assert.That(item.YearLowPrice, Is.EqualTo(619.29m), "year-low-price");
                Assert.That(item.InstrumentType, Is.EqualTo("Equity"), "instrument-type");
                Assert.That(item.ClosePriceType, Is.EqualTo("Final"), "close-price-type");
                Assert.That(item.PrevCloseDate, Is.EqualTo("2026-07-30"), "prev-close-date");
                Assert.That(item.SummaryDate, Is.EqualTo("2026-07-31"), "summary-date");
                Assert.That(item.DividendAmount, Is.EqualTo(1.903516m), "dividend-amount");
                Assert.That(item.DividendFrequency, Is.EqualTo(4), "dividend-frequency");
                Assert.That(item.IsTradingHalted, Is.False, "is-trading-halted");
                Assert.That(
                    item.UpdatedAt.UtcDateTime,
                    Is.EqualTo(new DateTime(2026, 8, 1, 0, 0, 1, 69, DateTimeKind.Utc)),
                    "updated-at");
                Assert.That(item.UpdatedAt, Is.Not.EqualTo(default(DateTimeOffset)), "updated-at not default");

                // Single-word keys must still work (regression guard).
                Assert.That(item.Open, Is.EqualTo(744.68m), "open");
                Assert.That(item.Mark, Is.EqualTo(744.6m), "mark");
                Assert.That(item.Bid, Is.EqualTo(744.11m), "bid");
                Assert.That(item.Ask, Is.EqualTo(744.6m), "ask");
                Assert.That(item.Symbol, Is.EqualTo("SPY"), "symbol");
                Assert.That(item.Volume, Is.EqualTo(62445899L), "volume (truncated from fractional string)");
            });
        }

        // A second multi-word response model: an order, with price/value sent as strings and
        // size/quantity sent as bare numbers (both previously threw or dropped).
        private const string OrderBody = """
        {"data":{
          "id":12345,"account-number":"5WT00001","underlying-symbol":"SPY","underlying-instrument-type":"Equity",
          "status":"Live","order-type":"Limit","time-in-force":"Day",
          "price":"1.50","price-effect":"Debit","value":"150.0","value-effect":"Debit","size":100,
          "legs":[{"instrument-type":"Equity Option","symbol":"SPY   260116C00500000","action":"Buy to Open",
                   "quantity":100,"remaining-quantity":100}]
        },"context":"/accounts/5WT00001/orders/12345"}
        """;

        [Test]
        public void OrderItem_StringPricesAndNumericSizes_Deserialize()
        {
            OrderResponse response = null;
            Assert.DoesNotThrow(() =>
                response = JsonSerializer.Deserialize<OrderResponse>(OrderBody, TastyJson.Default));

            Assert.That(response, Is.Not.Null);
            var order = response.Data;
            Assert.That(order, Is.Not.Null);

            Assert.Multiple(() =>
            {
                Assert.That(order.Price, Is.EqualTo(1.50m), "price (string -> decimal)");
                Assert.That(order.Value, Is.EqualTo(150.0m), "value (string -> decimal)");
                Assert.That(order.Size, Is.EqualTo(100m), "size (number -> decimal)");
                Assert.That(order.UnderlyingSymbol, Is.EqualTo("SPY"), "underlying-symbol");
                Assert.That(order.UnderlyingInstrumentType, Is.EqualTo("Equity"), "underlying-instrument-type");
                Assert.That(order.Legs, Has.Count.EqualTo(1));
                Assert.That(order.Legs[0].Quantity, Is.EqualTo(100m), "leg quantity (number -> decimal)");
                Assert.That(order.Legs[0].RemainingQuantity, Is.EqualTo(100m), "leg remaining-quantity");
            });
        }

        // Regression (1.0.10): the order-id POINTERS replaces-order-id / replacing-order-id arrive as
        // BARE NUMBERS (order ids, like `id`). They were typed string, so GetOrder/GetOrders threw
        // "Cannot get the value of a token type 'Number' as a string" on $.data.replacing-order-id for
        // every repriced/replaced order (live from 2026-10-05). Now long?. Verified against the real
        // TastyTrade API 2026-10-12.
        private const string OrderWithNumericReplaceIds = """
        {"data":{
          "id":67890,"account-number":"5WT00001","underlying-symbol":"SPY","status":"Live",
          "order-type":"Limit","time-in-force":"Day","price":"1.20","price-effect":"Debit","size":1,
          "replaces-order-id":67889,"replacing-order-id":67891,"updated-at":1791819204864,
          "legs":[{"instrument-type":"Equity Option","symbol":"SPY   261014C00778000","action":"Buy to Open",
                   "quantity":1,"remaining-quantity":1}]
        },"context":"/accounts/5WT00001/orders/67890"}
        """;

        [Test]
        public void OrderItem_NumericReplaceOrderIds_DeserializeAsLong()
        {
            OrderResponse response = null;
            Assert.DoesNotThrow(() =>
                response = JsonSerializer.Deserialize<OrderResponse>(OrderWithNumericReplaceIds, TastyJson.Default));

            Assert.That(response?.Data, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(response.Data.ReplacesOrderId, Is.EqualTo(67889L), "replaces-order-id (bare number -> long)");
                Assert.That(response.Data.ReplacingOrderId, Is.EqualTo(67891L), "replacing-order-id (bare number -> long)");
                Assert.That(response.Data.UpdatedAt, Is.EqualTo(1791819204864L), "updated-at (epoch ms -> long)");
                Assert.That(response.Data.Id, Is.EqualTo(67890L), "id still parses");
            });
        }

        // Transactions ledger: the wire can send "lots" as an array; typing it as a single object threw
        // a JsonException that aborted the whole pull.
        private const string TransactionsWithArrayLots = """
        [{"id":1,"transaction-type":"Trade","symbol":"SPY","price":"744.6","value":"744.6","quantity":"1.0",
          "lots":[
            {"id":"lot-a","quantity":"0.5","price":"744.6","quantity-direction":"Long","transaction-id":999},
            {"id":"lot-b","quantity":"0.5","price":"744.6","quantity-direction":"Long","transaction-id":1000}
          ]}]
        """;

        private const string TransactionsWithObjectLots = """
        [{"id":2,"transaction-type":"Trade","symbol":"SPY",
          "lots":{"id":"lot-c","quantity":"1.0","price":"744.6","quantity-direction":"Long","transaction-id":1001}}]
        """;

        [Test]
        public void TransactionsLots_AsArray_DoesNotThrowAndPopulates()
        {
            List<TransactionsResponseDataItem> items = null;
            Assert.DoesNotThrow(() =>
                items = JsonSerializer.Deserialize<List<TransactionsResponseDataItem>>(
                    TransactionsWithArrayLots, TastyJson.Default));

            Assert.That(items, Has.Count.EqualTo(1));
            var lots = items[0].Lots;
            Assert.That(lots, Is.Not.Null);
            Assert.That(lots, Has.Count.EqualTo(2));
            Assert.Multiple(() =>
            {
                Assert.That(lots[0].Id, Is.EqualTo("lot-a"));
                Assert.That(lots[0].Price, Is.EqualTo(744.6m));
                Assert.That(lots[0].TransactionId, Is.EqualTo(999L));
                Assert.That(lots[1].TransactionId, Is.EqualTo(1000L));
            });
        }

        [Test]
        public void TransactionsLots_AsSingleObject_NormalisesToList()
        {
            List<TransactionsResponseDataItem> items = null;
            Assert.DoesNotThrow(() =>
                items = JsonSerializer.Deserialize<List<TransactionsResponseDataItem>>(
                    TransactionsWithObjectLots, TastyJson.Default));

            Assert.That(items, Has.Count.EqualTo(1));
            var lots = items[0].Lots;
            Assert.That(lots, Is.Not.Null);
            Assert.That(lots, Has.Count.EqualTo(1));
            Assert.That(lots[0].Id, Is.EqualTo("lot-c"));
        }
    }
}
