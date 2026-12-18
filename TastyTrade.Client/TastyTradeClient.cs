using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection.Metadata.Ecma335;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using TastyTrade.Client.Model;
using TastyTrade.Client.Model.Helper;
using TastyTrade.Client.Model.Request;
using TastyTrade.Client.Model.Response;

namespace TastyTrade.Client;

/// <summary>
/// Represents the tasty trade client.
/// </summary>
public class TastyTradeClient
{
    private AuthenticationResponse _authenticationResponse;
    private string _userAgent;
    private string _baseUrl;

    private string _accessToken;
    private string _refreshToken;
    private string _clientId;
    private string _clientSecret;
    private DateTime _tokenLastRefreshed;
    private TimeSpan _refreshTokenLifetimeMax;
    private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);

    /// <summary>
    /// Gets authentication response.
    /// </summary>
    public AuthenticationResponse GetAuthenticationResponse() { return _authenticationResponse; }

    /// <summary>
    /// Authenticates using OAuth2 flow with client credentials and refresh token.
    /// Stores the access token for subsequent API calls.
    /// </summary>
    /// <param name="credentials">Authorization credentials containing OAuth2 parameters</param>
    /// <param name="refreshTokenLifetimeMax">Maximum time before proactively refreshing the token (default 17 minutes)</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    public async Task AuthenticateOAuth(TastyOAuthCredentials credentials, TimeSpan? refreshTokenLifetimeMax = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(credentials.ClientId)) throw new ArgumentException("clientId is required", nameof(credentials.ClientId));
        if (string.IsNullOrWhiteSpace(credentials.ClientSecret)) throw new ArgumentException("clientSecret is required", nameof(credentials.ClientSecret));
        if (string.IsNullOrWhiteSpace(credentials.RefreshToken)) throw new ArgumentException("refreshToken is required", nameof(credentials.RefreshToken));

        _userAgent = credentials.UserAgent;
        _baseUrl = credentials.ApiBaseUrl;
        _clientId = credentials.ClientId;
        _clientSecret = credentials.ClientSecret;
        _refreshToken = credentials.RefreshToken;
        _refreshTokenLifetimeMax = refreshTokenLifetimeMax ?? TimeSpan.FromMinutes(17);

        // Obtain access token via OAuth2
        _accessToken = await GetAccessTokenAsync(cancellationToken);
        _tokenLastRefreshed = DateTime.UtcNow;
    }
    /// <summary>
    /// Executes the authenticate operation.
    /// </summary>
    public async Task Authenticate(TastyOAuthCredentials credentials, TimeSpan? refreshTokenLifetimeMax = null, CancellationToken cancellationToken = default)
    {
        await AuthenticateOAuth(credentials, refreshTokenLifetimeMax, cancellationToken);
    }
        /// <summary>
        /// Legacy session-based authentication (deprecated - use AuthenticateOAuth for new implementations)
        /// </summary>
        [Obsolete("Use AuthenticateOAuth for OAuth2-based authentication", true)]
    public async Task Authenticate(AuthorizationCredentials credentials, CancellationToken cancellationToken = default)
    {
        _userAgent = credentials.UserAgent;
        _baseUrl = credentials.ApiBaseUrl;

        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(credentials.UserAgent);
        using var content = new StringContent(JsonSerializer.Serialize(credentials));
        content.Headers.ContentType = new MediaTypeHeaderValue(Constants.ContentType);
        var response = await client.PostAsync($"{_baseUrl}/sessions", content, cancellationToken);
        var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
        _authenticationResponse = JsonSerializer.Deserialize<AuthenticationResponse>(responseJson, TastyJson.Default);
    }

    /// <summary>
    /// Obtains an OAuth2 access token using the refresh token grant type.
    /// </summary>
    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent ?? "TastyTradeClient/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));

        var formData = new Dictionary<string, string>
        {
            { "grant_type", "refresh_token" },
            { "refresh_token", _refreshToken },
            { "client_id", _clientId },
            { "client_secret", _clientSecret }
        };

        using var content = new FormUrlEncodedContent(formData);
        var response = await client.PostAsync($"{_baseUrl}/oauth/token", content, cancellationToken);
        var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"OAuth token request failed: {response.StatusCode} - {responseJson}");
        }

        using var doc = JsonDocument.Parse(responseJson);
        if (doc.RootElement.TryGetProperty("access_token", out var token))
            return token.GetString() ?? throw new InvalidOperationException("access_token was null");

        if (doc.RootElement.TryGetProperty("data", out var data) &&
            data.TryGetProperty("access_token", out var nestedToken))
            return nestedToken.GetString() ?? throw new InvalidOperationException("data.access_token was null");

        throw new InvalidOperationException($"OAuth response did not include access_token: {responseJson}");
    }

    /// <summary>
    /// Refreshes the OAuth2 access token if needed. Can be called manually or automatically when a 401 is detected.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    public async Task RefreshAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_clientId) || string.IsNullOrWhiteSpace(_clientSecret) || string.IsNullOrWhiteSpace(_refreshToken))
        {
            throw new InvalidOperationException("OAuth credentials not configured. Use AuthenticateOAuth first.");
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            _accessToken = await GetAccessTokenAsync(cancellationToken);
            _tokenLastRefreshed = DateTime.UtcNow;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    /// <summary>
    /// Checks if the access token needs to be refreshed based on the configured lifetime.
    /// </summary>
    private bool ShouldRefreshToken()
    {
        if (string.IsNullOrWhiteSpace(_accessToken))
            return false;

        var timeSinceRefresh = DateTime.UtcNow - _tokenLastRefreshed;
        return timeSinceRefresh >= _refreshTokenLifetimeMax;
    }

    /// <summary>
    /// Proactively refreshes the token if it's approaching expiration.
    /// </summary>
    private async Task EnsureTokenFreshAsync(CancellationToken cancellationToken = default)
    {
        if (ShouldRefreshToken())
        {
            await RefreshAccessTokenAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Gets customer.
    /// </summary>
    public async Task<CustomerResponse> GetCustomer(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/customers/me", cancellationToken);
        return JsonSerializer.Deserialize<CustomerResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets api quote tokens.
    /// </summary>
    public async Task<ApiQuoteTokenResponse> GetApiQuoteTokens(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/api-quote-tokens", cancellationToken);
        return JsonSerializer.Deserialize<ApiQuoteTokenResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets accounts.
    /// </summary>
    public async Task<AccountsResponse> GetAccounts(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/customers/me/accounts", cancellationToken);
        return JsonSerializer.Deserialize<AccountsResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets account.
    /// </summary>
    public async Task<AccountResponse> GetAccount(string accountNumber, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/customers/me/accounts/{accountNumber}", cancellationToken);
        return JsonSerializer.Deserialize<AccountResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets account status.
    /// </summary>
    public async Task<TradingStatusResponse> GetAccountStatus(string accountNumber, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/trading-status", cancellationToken);
        return JsonSerializer.Deserialize<TradingStatusResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets account balance.
    /// </summary>
    public async Task<AccountBalanceResponse> GetAccountBalance(string accountNumber, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/balances", cancellationToken);
        return JsonSerializer.Deserialize<AccountBalanceResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets account balance.
    /// </summary>
    public async Task<AccountBalanceResponse> GetAccountBalance(string accountNumber, string currency, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/balances/{currency}", cancellationToken);
        return JsonSerializer.Deserialize<AccountBalanceResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets account balance snapshot.
    /// </summary>
    public async Task<AccountBalanceResponse> GetAccountBalanceSnapshot(string accountNumber, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/balance-snapshots", cancellationToken);
        return JsonSerializer.Deserialize<AccountBalanceResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets all futures.
    /// </summary>
    public async Task<FutureContractsResponse> GetAllFutures(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/instruments/futures", cancellationToken);
        return JsonSerializer.Deserialize<FutureContractsResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets all future option products.
    /// </summary>
    public async Task<FutureOptionProductsResponse> GetAllFutureOptionProducts(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/instruments/future-option-products", cancellationToken);
        return JsonSerializer.Deserialize<FutureOptionProductsResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets future option product.
    /// </summary>
    public async Task<FutureOptionProductResponse> GetFutureOptionProduct(string exchange, string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/instruments/future-option-products/{exchange}/{symbol}", cancellationToken);
        return JsonSerializer.Deserialize<FutureOptionProductResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets futures contract.
    /// </summary>
    public async Task<FutureContractResponse> GetFuturesContract(string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/instruments/futures/{symbol}", cancellationToken);
        return JsonSerializer.Deserialize<FutureContractResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Executes the search operation.
    /// </summary>
    public async Task<SearchResponse> Search(string symbol, CancellationToken cancellationToken = default)
    {
        //this method seemed to be unavalaible at the time I added it.
        var response = await Get($"{_baseUrl}/symbols/search/{symbol}", cancellationToken);
        return JsonSerializer.Deserialize<SearchResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets option chains.
    /// </summary>
    public async Task<OptionChainResponse> GetOptionChains(string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/option-chains/{symbol}", cancellationToken);
        var chain = JsonSerializer.Deserialize<OptionChainResponse>(response, TastyJson.Default);
        chain.Data.Items = [.. chain.Data.Items.Where(x => x.Active).OrderBy(x => x.StrikePrice)];
        return chain;
    }
    /// <summary>
    /// Gets the NESTED option chain: one item per option root with its terms and <c>deliverables</c> (what one contract
    /// delivers, e.g. 20 shares of MSTY for the adjusted MSTY1 root). The flat <see cref="GetOptionChains"/> has no
    /// deliverables. Items are returned as the broker sends them (no filtering).
    /// </summary>
    public async Task<NestedOptionChainResponse> GetNestedOptionChains(string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/option-chains/{symbol}/nested", cancellationToken);
        return JsonSerializer.Deserialize<NestedOptionChainResponse>(response, TastyJson.Default);
    }
    /// <summary>
    /// Gets future option chains.
    /// </summary>
    public async Task<OptionChainResponse> GetFutureOptionChains(string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/futures-option-chains/{symbol}", cancellationToken);
        var chain = JsonSerializer.Deserialize<OptionChainResponse>(response, TastyJson.Default);
        chain.Data.Items = [.. chain.Data.Items.Where(x => x.Active).OrderBy(x => x.StrikePrice)];
        return chain;
    }

    // Decorator method: keeps original simple call but delegates to the overload that supports date range + pagination.
    /// <summary>
    /// Gets transactions.
    /// </summary>
    public async Task<TransactionsResponse> GetTransactions(string accountNumber, CancellationToken cancellationToken = default)
    {
        var sinceWhen = DateTime.UtcNow.AddMonths(-12);
        var untilWhen = DateTime.UtcNow;
        return await GetTransactions(accountNumber, sinceWhen, untilWhen, cancellationToken);
    }

    // Implementation: fetches all pages using pagination (top-level "pagination" object) and aggregates items.
    /// <summary>
    /// Gets transactions.
    /// </summary>
    public async Task<TransactionsResponse> GetTransactions(string accountNumber, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accountNumber)) throw new ArgumentException("accountNumber is required", nameof(accountNumber));
        var aggregatedItems = new List<TransactionsResponseDataItem>();

        const int perPage = 500;
        int pageOffset = 0;
        int totalPages = 1; // default to 1; will be replaced by pagination data when present

        while (pageOffset < totalPages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var url = $"{_baseUrl}/accounts/{accountNumber}/transactions?per-page={perPage}&start-date={startDate:yyyy-MM-dd}&end-date={endDate:yyyy-MM-dd}&page-offset={pageOffset}";
            var responseText = await Get(url, cancellationToken);
            if (string.IsNullOrWhiteSpace(responseText))
            {
                break;
            }

            using var doc = JsonDocument.Parse(responseText);
            var root = doc.RootElement;

            // Extract data.items if present
            if (root.TryGetProperty("data", out var dataElement) && dataElement.TryGetProperty("items", out var itemsElement) && itemsElement.ValueKind == JsonValueKind.Array)
            {
                // Deserialize page items into the typed list and append
                var pageItems = JsonSerializer.Deserialize<List<TransactionsResponseDataItem>>(itemsElement.GetRawText(), TastyJson.Default);
                if (pageItems != null && pageItems.Count > 0)
                {
                    aggregatedItems.AddRange(pageItems);
                }
            }

            // Read pagination info if present to determine loop termination
            if (root.TryGetProperty("pagination", out var pagination))
            {
                // preferred: use total-pages if available
                if (pagination.TryGetProperty("total-pages", out var totalPagesProp) && totalPagesProp.ValueKind == JsonValueKind.Number)
                {
                    totalPages = totalPagesProp.GetInt32();
                }
                else
                {
                    // fallback: use total-items to compute pages if available
                    if (pagination.TryGetProperty("total-items", out var totalItemsProp) && totalItemsProp.ValueKind == JsonValueKind.Number)
                    {
                        var totalItems = totalItemsProp.GetInt32();
                        totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)perPage));
                    }
                }
            }
            else
            {
                // No pagination present -> single page only
                break;
            }

            pageOffset++;
        }

        return new TransactionsResponse
        {
            Data = new TransactionsResponseData
            {
                Items = aggregatedItems
            }
        };
    }



    /// <summary>
    /// Gets equity.
    /// </summary>
    public async Task<EquityResponse> GetEquity(string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/instruments/equities/{symbol}", cancellationToken);
        return JsonSerializer.Deserialize<EquityResponse>(response, TastyJson.Default);
    }

    // New: retrieve positions for an account
    /// <summary>
    /// Gets positions.
    /// </summary>
    public async Task<PositionsResponse> GetPositions(string accountNumber, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/positions", cancellationToken);
        return JsonSerializer.Deserialize<PositionsResponse>(response, TastyJson.Default);
    }

    // Public Watchlists API
    /// <summary>
    /// Gets all public watch lists.
    /// </summary>
    public async Task<WatchListsResponse> GetAllPublicWatchLists(bool countsOnly = false, CancellationToken cancellationToken = default)
    {
        var url = $"{_baseUrl}/public-watchlists";
        if (countsOnly)
            url += "?counts-only=true";

        var response = await Get(url, cancellationToken);
        return JsonSerializer.Deserialize<WatchListsResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets public watch list.
    /// </summary>
    public async Task<WatchListResponse> GetPublicWatchList(string watchlist_name, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/public-watchlists/{watchlist_name}", cancellationToken);
        return JsonSerializer.Deserialize<WatchListResponse>(response, TastyJson.Default);
    }

    // User Watchlists API
    /// <summary>
    /// Gets all user watch lists.
    /// </summary>
    public async Task<WatchListsResponse> GetAllUserWatchLists(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/watchlists", cancellationToken);
        return JsonSerializer.Deserialize<WatchListsResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets user watch list.
    /// </summary>
    public async Task<WatchListResponse> GetUserWatchList(string watchlist_name, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/watchlists/{watchlist_name}", cancellationToken);
        if (string.IsNullOrWhiteSpace(response))
        {
            return default(WatchListResponse);
        }
        return JsonSerializer.Deserialize<WatchListResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Executes the create user watch list operation.
    /// </summary>
    public async Task<WatchListResponse> CreateUserWatchList(CreateWatchListRequest request, CancellationToken cancellationToken = default)
    {
        return await Post<CreateWatchListRequest, WatchListResponse>($"{_baseUrl}/watchlists", request, cancellationToken);
    }

    /// <summary>
    /// Executes the update user watch list operation.
    /// </summary>
    public async Task<WatchListResponse> UpdateUserWatchList(string watchlist_name, UpdateWatchListRequest request, CancellationToken cancellationToken = default)
    {
        return await Put<UpdateWatchListRequest, WatchListResponse>($"{_baseUrl}/watchlists/{watchlist_name}", request, cancellationToken);
    }

    /// <summary>
    /// Executes the delete user watch list operation.
    /// </summary>
    public async Task<WatchListResponse> DeleteUserWatchList(string watchlist_name, CancellationToken cancellationToken = default)
    {
        var response = await Delete($"{_baseUrl}/watchlists/{watchlist_name}", cancellationToken);
        return JsonSerializer.Deserialize<WatchListResponse>(response, TastyJson.Default);
    }

    // Pairs Watchlists API
    /// <summary>
    /// Gets all pairs watch lists.
    /// </summary>
    public async Task<PairsWatchListsResponse> GetAllPairsWatchLists(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/pairs-watchlists", cancellationToken);
        return JsonSerializer.Deserialize<PairsWatchListsResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets pairs watch list.
    /// </summary>
    public async Task<PairsWatchListResponse> GetPairsWatchList(string pairs_watchlist_name, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/pairs-watchlists/{pairs_watchlist_name}", cancellationToken);
        return JsonSerializer.Deserialize<PairsWatchListResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets market metrics.
    /// </summary>
    public async Task<MarketMetricsInfoResponse> GetMarketMetrics(string[] symbols, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/market-metrics?symbols={string.Join(',', symbols)}", cancellationToken);
        if (string.IsNullOrWhiteSpace(response))
        {
            return default(MarketMetricsInfoResponse);
        }

        var options = TastyJson.CreateDefault();
        options.Converters.Add(new MarketMetricsArrayJsonConverter());
        return JsonSerializer.Deserialize<MarketMetricsInfoResponse>(response, options);
    }

    /// <summary>
    /// Gets historic dividends.
    /// </summary>
    public async Task<DividendInfoResponse> GetHistoricDividends(string symbol, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/market-metrics/historic-corporate-events/dividends/{symbol}", cancellationToken);
        if (string.IsNullOrWhiteSpace(response))
        {
            return default(DividendInfoResponse);
        }

        var options = TastyJson.CreateDefault();
        options.Converters.Add(new DividendInfoArrayJsonConverter());
        return JsonSerializer.Deserialize<DividendInfoResponse>(response, options);
    }

    /// <summary>
    /// Gets historic earnings.
    /// </summary>
    public async Task<EarningsInfoResponse> GetHistoricEarnings(string symbol, DateTime startDate, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var url = $"{_baseUrl}/market-metrics/historic-corporate-events/earnings-reports/{symbol}?start-date={startDate:yyyy-MM-dd}";
        if (endDate.HasValue)
        {
            url += $"&end-date={endDate.Value:yyyy-MM-dd}";
        }

        var response = await Get(url, cancellationToken);
        if (string.IsNullOrWhiteSpace(response))
        {
            return default(EarningsInfoResponse);
        }

        var options = TastyJson.CreateDefault();
        options.Converters.Add(new EarningsInfoArrayJsonConverter());
        return JsonSerializer.Deserialize<EarningsInfoResponse>(response, options);
    }

    /// <summary>
    /// Gets margin requirements public configuration.
    /// </summary>
    public async Task<MarginRequirementsPublicConfigurationResponse> GetMarginRequirementsPublicConfiguration(CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/margin-requirements-public-configuration", cancellationToken);
        if (string.IsNullOrWhiteSpace(response))
        {
            return default(MarginRequirementsPublicConfigurationResponse);
        }
        return JsonSerializer.Deserialize<MarginRequirementsPublicConfigurationResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets market data.
    /// </summary>
    public async Task<MarketDataResponse> GetMarketData(string[] index, string[] equity, string[] equityOption, string[] future, string[] futureOption, string[] cryptocurrency, CancellationToken cancellationToken = default)
    {
        var indexParam = index?.Length > 0 ? string.Join(',', index) : string.Empty;
        var equityParam = equity?.Length > 0 ? string.Join(',', equity) : string.Empty;
        var equityOptionParam = equityOption?.Length > 0 ? string.Join(',', equityOption) : string.Empty;

        var futureParam = future?.Length > 0 ? string.Join(',', future) : string.Empty;
        var futureOptionParam = futureOption?.Length > 0 ? string.Join(',', futureOption) : string.Empty;
        var cryptocurrencyParam = cryptocurrency?.Length > 0 ? string.Join(',', cryptocurrency) : string.Empty;

        var response = await Get($"{_baseUrl}/market-data/by-type?index={indexParam}&equity={equityParam}&equity-option={equityOptionParam}&future={futureParam}&future-option={futureOptionParam}&cryptocurrency={cryptocurrencyParam}", cancellationToken);

        if (string.IsNullOrWhiteSpace(response))
        {
            return default(MarketDataResponse);
        }
        return JsonSerializer.Deserialize<MarketDataResponse>(response, TastyJson.Default);
    }



    private async Task<string> Get(string url, CancellationToken cancellationToken = default)
    {
        await EnsureTokenFreshAsync(cancellationToken);

        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));

        // Use Bearer token authentication if OAuth2 is configured; otherwise fall back to session token
        if (!string.IsNullOrWhiteSpace(_accessToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }
        else if (_authenticationResponse?.Data?.SessionToken != null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(_authenticationResponse.Data.SessionToken);
        }

        var response = await client.GetAsync(url, cancellationToken);

        // Handle 401 Unauthorized - token expired
        if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(_accessToken))
        {
            await RefreshAccessTokenAsync(cancellationToken);

            // Retry the request with the new token
            using var retryClient = new HttpClient();
            retryClient.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
            retryClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));
            retryClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            response = await retryClient.GetAsync(url, cancellationToken);
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private async Task<string> Post(string url, string jsonBody, CancellationToken cancellationToken = default)
    {
        await EnsureTokenFreshAsync(cancellationToken);

        var uri = new Uri(url);
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));

        // Use Bearer token authentication if OAuth2 is configured; otherwise fall back to session token
        if (!string.IsNullOrWhiteSpace(_accessToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }
        else if (_authenticationResponse?.Data?.SessionToken != null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(_authenticationResponse.Data.SessionToken);
        }

        using var content = new StringContent( jsonBody );
        content.Headers.ContentType = new MediaTypeHeaderValue(Constants.ContentType);

        var response = await client.PostAsync(uri, content, cancellationToken);

        // Handle 401 Unauthorized - token expired
        if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(_accessToken))
        {
            await RefreshAccessTokenAsync(cancellationToken);

            // Retry the request with the new token
            using var retryClient = new HttpClient();
            retryClient.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
            retryClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));
            retryClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            using var retryContent = new StringContent(jsonBody);
            retryContent.Headers.ContentType = new MediaTypeHeaderValue(Constants.ContentType);

            response = await retryClient.PostAsync(uri, retryContent, cancellationToken);
        }

        if ((!response.IsSuccessStatusCode) && (response.StatusCode != HttpStatusCode.UnprocessableEntity))
        {
            var errorResponseTextIfAny = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"{uri.PathAndQuery} - {response.StatusCode.ToString()}-{response.ReasonPhrase}", new InvalidOperationException(errorResponseTextIfAny));
        }
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        return responseText;
    }

    private async Task<ResponseType> Post<RequestType, ResponseType>(string url, RequestType requestBodyObject, CancellationToken cancellationToken = default)
        where RequestType : new()
        where ResponseType : new()
    {
        var requestBodyJson = JsonSerializer.Serialize(requestBodyObject);
        var responseJson = await Post(url, requestBodyJson, cancellationToken);

        var responseType = JsonSerializer.Deserialize<ResponseType>(responseJson, TastyJson.Default);

        return responseType;
    }

    private async Task<string> Put(string url, string jsonBody, CancellationToken cancellationToken = default)
    {
        await EnsureTokenFreshAsync(cancellationToken);

        var uri = new Uri(url);
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));

        if (!string.IsNullOrWhiteSpace(_accessToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }
        else if (_authenticationResponse?.Data?.SessionToken != null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(_authenticationResponse.Data.SessionToken);
        }

        using var content = new StringContent(jsonBody);
        content.Headers.ContentType = new MediaTypeHeaderValue(Constants.ContentType);

        var response = await client.PutAsync(uri, content, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(_accessToken))
        {
            await RefreshAccessTokenAsync(cancellationToken);

            using var retryClient = new HttpClient();
            retryClient.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
            retryClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));
            retryClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            using var retryContent = new StringContent(jsonBody);
            retryContent.Headers.ContentType = new MediaTypeHeaderValue(Constants.ContentType);

            response = await retryClient.PutAsync(uri, retryContent, cancellationToken);
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorResponseTextIfAny = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"{uri.PathAndQuery} - {response.StatusCode.ToString()}-{response.ReasonPhrase}", new InvalidOperationException(errorResponseTextIfAny));
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private async Task<ResponseType> Put<RequestType, ResponseType>(string url, RequestType requestBodyObject, CancellationToken cancellationToken = default)
        where RequestType : new()
        where ResponseType : new()
    {
        var requestBodyJson = JsonSerializer.Serialize(requestBodyObject);
        var responseJson = await Put(url, requestBodyJson, cancellationToken);

        var responseType = JsonSerializer.Deserialize<ResponseType>(responseJson, TastyJson.Default);

        return responseType;
    }

    private async Task<string> Delete(string url, CancellationToken cancellationToken = default)
    {
        await EnsureTokenFreshAsync(cancellationToken);

        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));

        if (!string.IsNullOrWhiteSpace(_accessToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }
        else if (_authenticationResponse?.Data?.SessionToken != null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(_authenticationResponse.Data.SessionToken);
        }

        var response = await client.DeleteAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(_accessToken))
        {
            await RefreshAccessTokenAsync(cancellationToken);

            using var retryClient = new HttpClient();
            retryClient.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
            retryClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(Constants.Accept));
            retryClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            response = await retryClient.DeleteAsync(url, cancellationToken);
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }


    /// <summary>
    /// Executes the post order submission operation.
    /// </summary>
    public async Task<PlacedOrderResponse> PostOrderSubmission(string accountNumber, PlaceOrderRequest orderSubmission, CancellationToken cancellationToken = default) {
        var orderSubmissionResponse = await Post<PlaceOrderRequest, PlacedOrderResponse> ($"{_baseUrl}/accounts/{accountNumber}/orders", orderSubmission, cancellationToken);
        return orderSubmissionResponse;
    }

    /// <summary>
    /// Gets orders.
    /// </summary>
    public async Task<OrdersResponse> GetOrders(
        string accountNumber,
        int pageOffset = 0,
        int perPage = 50,
        DateTime? startDate = null,
        DateTime? endDate = null,
        string[] status = null,
        string underlyingSymbol = null,
        string sort = "Desc",
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>
        {
            $"page-offset={pageOffset}",
            $"per-page={perPage}",
            $"sort={sort}"
        };

        if (startDate.HasValue)
            queryParams.Add($"start-date={startDate.Value:yyyy-MM-dd}");

        if (endDate.HasValue)
            queryParams.Add($"end-date={endDate.Value:yyyy-MM-dd}");

        if (status != null && status.Length > 0)
        {
            foreach (var s in status)
                queryParams.Add($"status[]={s}");
        }

        if (!string.IsNullOrWhiteSpace(underlyingSymbol))
            queryParams.Add($"underlying-symbol={underlyingSymbol}");

        var query = string.Join("&", queryParams);
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/orders?{query}", cancellationToken);
        return JsonSerializer.Deserialize<OrdersResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets live orders.
    /// </summary>
    public async Task<OrdersResponse> GetLiveOrders(
        string accountNumber,
        int pageOffset = 0,
        int perPage = 50,
        CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/orders/live?page-offset={pageOffset}&per-page={perPage}", cancellationToken);
        return JsonSerializer.Deserialize<OrdersResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Gets order.
    /// </summary>
    public async Task<OrderResponse> GetOrder(string accountNumber, long orderId, CancellationToken cancellationToken = default)
    {
        var response = await Get($"{_baseUrl}/accounts/{accountNumber}/orders/{orderId}", cancellationToken);
        return JsonSerializer.Deserialize<OrderResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Executes the cancel order operation.
    /// </summary>
    public async Task<OrderResponse> CancelOrder(string accountNumber, long orderId, CancellationToken cancellationToken = default)
    {
        var response = await Delete($"{_baseUrl}/accounts/{accountNumber}/orders/{orderId}", cancellationToken);
        return JsonSerializer.Deserialize<OrderResponse>(response, TastyJson.Default);
    }

    /// <summary>
    /// Executes the replace order operation.
    /// </summary>
    public async Task<OrderResponse> ReplaceOrder(string accountNumber, long orderId, PlaceOrderRequest newOrder, CancellationToken cancellationToken = default)
    {
        return await Put<PlaceOrderRequest, OrderResponse>($"{_baseUrl}/accounts/{accountNumber}/orders/{orderId}", newOrder, cancellationToken);
    }

    /// <summary>
    /// Executes the dry run order operation.
    /// </summary>
    public async Task<PlacedOrderResponse> DryRunOrder(string accountNumber, PlaceOrderRequest orderRequest, CancellationToken cancellationToken = default)
    {
        return await Post<PlaceOrderRequest, PlacedOrderResponse>($"{_baseUrl}/accounts/{accountNumber}/orders/dry-run", orderRequest, cancellationToken);
    }
}
