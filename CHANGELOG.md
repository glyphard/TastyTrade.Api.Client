# Changelog

All notable changes to **TastyTrade.Api.Client** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.11] - 2026-12-17

### Added

- **`GetNestedOptionChains(symbol)`** -- `GET /option-chains/{symbol}/nested` with a new
  `NestedOptionChainResponse` DTO: one item per option root (`root-symbol`, `option-chain-type`,
  `shares-per-contract`, `tick-sizes`, `expirations[].strikes[]`) and, new to this client, each root's
  `deliverables[]` (`OptionChainDeliverable`: `deliverable-type`, `amount`, `symbol`, `percent`,
  `instrument-type`, `description`). The flat chain has no deliverables, and an adjusted root's premium
  multiplier (`shares-per-contract`) is not what it delivers: e.g. MSTY1 is 100 shares-per-contract but
  delivers 20 MSTY shares; SPX/SPXW/SPXO deliver cash. Verified against a live read-only pull 2026-12-17.

## [1.0.10] - 2026-10-12

### Fixed

- **`GetOrder` / `GetLiveOrders` / `GetOrders` no longer throw on numeric order-id pointers.**
  TastyTrade sends `replacing-order-id` / `replaces-order-id` as **bare numbers** (order ids, like
  `id`), but `OrderItem` typed them as `string`, so deserialization threw `InvalidOperationException:
  Cannot get the value of a token type 'Number' as a string` on `$.data.replacing-order-id` for any
  repriced/replaced order (observed live from 2026-10-05). Both are now typed `long?`. Verified
  against the real TastyTrade API 2026-10-12. This is the only DTO carrying those fields, so both the
  single-order and list paths are covered. (The sibling numeric fields — `size`, leg/fill
  `quantity`/`remaining-quantity`, `updated-at` — were already correctly numeric as of 1.0.9.)

## [1.0.9] - 2026-08-01

### Fixed

- **Typed order reads no longer throw on `updated-at`.** `GetOrder` / `GetLiveOrders` /
  `CancelOrder` (and any `GetOrders` call that returns items) threw
  `JsonException: The JSON value could not be converted to System.String. Path: $.data.updated-at`
  because `OrderItem.UpdatedAt` was typed `string` while the wire sends `updated-at` as an
  **epoch-millisecond number**. It is now `long?`. Note the order payload uses **three** distinct
  encodings and each is now typed accordingly: `updated-at` is a number; `received-at` /
  `cancelled-at` / `terminal-at` / `live-at` / `in-flight-at` are ISO-8601 strings; `price` / `value`
  are quoted decimal strings.
- **Order count/size fields are now numeric.** `OrderItem.Size`, `OrderLeg.Quantity` /
  `RemainingQuantity`, `OrderFill.Quantity`, and `PriceComponent.Quantity` changed from `string` to
  `decimal?` (fractional-safe for crypto), and a `leg-count` field (`OrderItem.LegCount`, `int?`) was
  added. With the global `AllowReadingFromString` policy these still accept a quoted wire value
  (**breaking**: these properties changed type from `string`).

### Changed

- Assembly identity now carries the real version: `Version` / `FileVersion` /
  `InformationalVersion` are set to `1.0.9`, so runtime reflection reports `1.0.9` instead of the
  default `1.0.0.0` seen in 1.0.8.

### Notes

- A separately reported "`GetOrders` with a `start-date`/`end-date` returns `data: null`" symptom
  traces to the same `updated-at` deserialization throw surfacing once the endpoint returns order
  items — the response shape (`{ data: { items: [...] }, pagination }`) and the `start-date`/`end-date`
  query parameters are correct. It should read normally now; re-verify against the live API.

## [1.0.8] - 2026-08-01

### Fixed

- **Systemic kebab-case deserialization bug.** REST response models silently dropped every
  multi-word wire field (e.g. `prev-close`, `day-high-price`, `instrument-type`, `updated-at`)
  because `MarketDataItem`/`Instrument`/`InstrumentKey` carried explicit **camelCase**
  `[JsonPropertyName]` attributes (`prevClose`, `dayHighPrice`, …) that never matched
  TastyTrade's kebab-case wire keys. Single-word keys survived only because their camelCase form
  happened to equal the wire key. All affected properties now populate correctly.
- **`MarketDataItem.TradingHalted` → `IsTradingHalted`.** The property is now named to match the
  `is-trading-halted` wire key (**breaking**: rename any references).
- **`OrderItem` no longer throws on string-encoded prices.** `GetOrder` / `CancelOrder` /
  `GetOrders` previously threw a `JsonException` on `$.data.price` because `price`/`value` are sent
  as JSON strings (`"1.50"`) but were read with default number handling. Numeric fields now read
  from strings. `size` and leg `quantity`/`remaining-quantity` tolerate the wire sending them
  quoted or bare.
- **Transactions ledger `lots` no longer aborts the pull.** `TransactionsResponseDataItemLot`
  arrived as a JSON array but was typed as a single object, throwing a `JsonException` on
  `$[N].lots`. `TransactionsResponseDataItem.Lots` is now a `List<TransactionsResponseDataItemLot>`
  and tolerates array, single-object, or null (**breaking**: type changed from a single object to a
  list).

### Changed

- Introduced a shared `TastyTrade.Client.Model.Helper.TastyJson.Default` `JsonSerializerOptions`
  (global `JsonNamingPolicy.KebabCaseLower` + `PropertyNameCaseInsensitive` +
  `JsonNumberHandling.AllowReadingFromString`) and routed every REST response deserialization
  through it. Response models no longer need per-property `[JsonPropertyName]` for standard
  kebab-case fields; explicit attributes still take precedence where present. Request serialization
  is unchanged.

### Motivation

Downstream consumers had to work around these with raw fetches and tolerant parsing: market-data
fields came back null/default, `GetOrder` threw on the order price, and the transactions ledger pull
aborted whenever a transaction carried lots. Fixing the mapping and number handling at the SDK layer
lets those features be used through the typed API without per-call workarounds.

## [1.0.7] - 2026-06-05

### Added

- **`CancellationToken` support across the public API.** Every facade method on
  `TastyTradeClient` that performs network I/O now accepts an optional trailing
  `CancellationToken cancellationToken = default` parameter — request/response endpoints
  (market data, option chains, instruments, accounts, positions, transactions, watchlists,
  orders) as well as the authentication paths (`AuthenticateOAuth`, `Authenticate`,
  `RefreshAccessTokenAsync`).
- The token is forwarded to the underlying `HttpClient` call **and** to every
  facade-internal `await`: the automatic 401-retry, the `GetTransactions` pagination loop,
  and the OAuth token-refresh semaphore/refresh request. Cancellation therefore tears the
  whole operation down instead of leaving an orphaned in-flight request.
- Per-method unit tests verifying that an already-cancelled token surfaces an
  `OperationCanceledException` (or its derived `TaskCanceledException`) for every facade
  method.

### Changed

- README gains a **Cancellation** section with a usage example.

### Motivation

Before this release, downstream consumers could not honour cancellation on TastyTrade calls
because the facade swallowed the token that the HTTP layer already supported. Combined with a
Polly pessimistic-timeout + bulkhead policy, this could wedge a market-data warm-up loop: the
timeout returned to the caller after 10s but the underlying request kept running, holding its
bulkhead slot until all slots were exhausted by orphans and new calls queued indefinitely.
Threading the token end-to-end closes that failure class.

### Compatibility

- Source-compatible: existing callers that omit the new argument continue to compile and
  behave exactly as before (the parameter defaults to `CancellationToken.None`).
- This is a metadata-level signature change, so callers binding exact 1.0.6 method
  signatures via reflection would need to recompile; normal callers recompiling against
  1.0.7 are unaffected.
- Streaming subscriptions (`StreamingApiBaseUrl` / WebSocket) are intentionally out of scope
  for this release and will be addressed separately.

## [1.0.6]

- Baseline release prior to cancellation support. See git history for earlier changes.
