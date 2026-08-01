using System.Collections.Generic;
using System.Text.Json;
using TastyTrade.Client.Model.Helper;
using TastyTrade.Client.Model.Response;

namespace TastyTrade.Client.Tests.Serialization
{
    /// <summary>
    /// Regression tests for the typed order model against real 1.0.8-era wire fixtures. The order payload
    /// uses three distinct encodings — `updated-at` is an epoch-ms <b>number</b>, other timestamps are
    /// ISO-8601 strings, and `price`/`value` are quoted decimal strings — and the previous string-typed
    /// `UpdatedAt` threw `JsonException` on `$.data.updated-at`.
    /// </summary>
    public class OrderDeserializationTests
    {
        // GET /accounts/{acct}/orders/{id} — `data` is a single cancelled order object.
        private const string CancelledOrderBody = """
        {"data":{"id":489974607,"account-number":"5WTEST00","cancellable":false,
        "cancelled-at":"2026-08-01T19:48:54.471+00:00","editable":false,"edited":false,
        "global-request-id":"0086ffe25238d575e83f300f349a0b21","leg-count":1,"order-type":"Limit",
        "price":"1.0","price-effect":"Debit","received-at":"2026-08-01T19:48:54.125+00:00","size":1,
        "status":"Cancelled","terminal-at":"2026-08-01T19:48:54.470+00:00","time-in-force":"Day",
        "underlying-instrument-type":"Equity","underlying-symbol":"F","updated-at":1785613734477,
        "legs":[{"action":"Buy to Open","instrument-type":"Equity","quantity":1,"remaining-quantity":1,
        "symbol":"F","fills":[]}]},"context":"/accounts/5WTEST00/orders/489974607"}
        """;

        // GET /accounts/{acct}/orders/live — `data.items[]` with a rejected order.
        private const string LiveOrdersBody = """
        {"data":{"items":[{"id":489974616,"account-number":"5WTEST00","cancellable":false,
        "editable":false,"edited":false,"global-request-id":"1f201b8ec413bc230ed4cbb370b59e11",
        "leg-count":1,"order-type":"Limit","price":"1.0","price-effect":"Debit",
        "received-at":"2026-08-01T19:55:49.503+00:00","reject-reason":"Cash balance cannot exceed 15 times net liq.",
        "size":9000000,"status":"Rejected","terminal-at":"2026-08-01T19:55:49.502+00:00","time-in-force":"Day",
        "underlying-instrument-type":"Equity","underlying-symbol":"F","updated-at":1785614149503,
        "legs":[{"action":"Buy to Open","instrument-type":"Equity","quantity":9000000,
        "remaining-quantity":9000000,"symbol":"F","fills":[]}]}]},
        "context":"/accounts/5WTEST00/orders/live",
        "pagination":{"per-page":100,"page-offset":0,"item-offset":0,"total-items":2,"total-pages":1,
        "current-item-count":2,"previous-link":null,"next-link":null,"paging-link-template":null}}
        """;

        [Test]
        public void OrderResponse_CancelledOrder_SingleObject_Deserializes()
        {
            OrderResponse response = null;
            Assert.DoesNotThrow(() =>
                response = JsonSerializer.Deserialize<OrderResponse>(CancelledOrderBody, TastyJson.Default));

            Assert.That(response, Is.Not.Null);
            var order = response.Data;
            Assert.That(order, Is.Not.Null);

            Assert.Multiple(() =>
            {
                Assert.That(order.Status, Is.EqualTo("Cancelled"));
                Assert.That(order.Price, Is.EqualTo(1.0m), "price (quoted string -> decimal)");
                Assert.That(order.Size, Is.EqualTo(1m), "size (number -> decimal)");
                Assert.That(order.LegCount, Is.EqualTo(1), "leg-count");
                Assert.That(order.UpdatedAt, Is.EqualTo(1785613734477L), "updated-at (epoch ms number)");
                Assert.That(order.CancelledAt, Is.EqualTo("2026-08-01T19:48:54.471+00:00"), "cancelled-at (ISO string)");
                Assert.That(order.UnderlyingSymbol, Is.EqualTo("F"));
                Assert.That(order.Legs, Has.Count.EqualTo(1));
                Assert.That(order.Legs[0].Quantity, Is.EqualTo(1m));
                Assert.That(order.Legs[0].RemainingQuantity, Is.EqualTo(1m));
                Assert.That(order.Legs[0].Fills, Is.Not.Null.And.Empty);
            });
        }

        [Test]
        public void OrdersResponse_RejectedOrder_ItemsArray_Deserializes()
        {
            OrdersResponse response = null;
            Assert.DoesNotThrow(() =>
                response = JsonSerializer.Deserialize<OrdersResponse>(LiveOrdersBody, TastyJson.Default));

            Assert.That(response, Is.Not.Null);
            Assert.That(response.Data, Is.Not.Null);
            Assert.That(response.Data.Items, Has.Count.EqualTo(1));

            var order = response.Data.Items[0];
            Assert.Multiple(() =>
            {
                Assert.That(order.Status, Is.EqualTo("Rejected"));
                Assert.That(order.RejectReason, Is.EqualTo("Cash balance cannot exceed 15 times net liq."));
                Assert.That(order.Price, Is.EqualTo(1.0m));
                Assert.That(order.Size, Is.EqualTo(9000000m), "size (large number)");
                Assert.That(order.UpdatedAt, Is.EqualTo(1785614149503L), "updated-at (epoch ms number)");
                Assert.That(order.Legs, Has.Count.EqualTo(1));
                Assert.That(order.Legs[0].Quantity, Is.EqualTo(9000000m));
                Assert.That(order.Legs[0].RemainingQuantity, Is.EqualTo(9000000m));
            });
        }
    }
}
