# Changelog

All notable changes to **TastyTrade.Api.Client** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
