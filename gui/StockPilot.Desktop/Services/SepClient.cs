using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using StockPilot.Desktop.Models;
namespace StockPilot.Desktop.Services;

public class SepClient
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public SepClient(string baseUrl = "https://stockpilott.runasp.net/")
    {
        _client = new HttpClient
        {
            BaseAddress = new Uri(baseUrl),
            Timeout = TimeSpan.FromSeconds(15)
        };
        _client.DefaultRequestHeaders.Add(
            "X-Api-Key",
            "348thGFubg7345uff84BIBJJG%fjdgndjgu");
    }

    public async Task<(HttpStatusCode Status, User? User, string? Error)> LoginAsync(
        string username, string password)
    {
        try
        {
            var data = new Dictionary<string, string>
            {
                ["username"] = username,
                ["password"] = password
            };

            using var content = new FormUrlEncodedContent(data);
            using var response = await _client.PostAsync("api/User/login", content);

            if (response.IsSuccessStatusCode)
            {
                var user = await response.Content.ReadFromJsonAsync<User>(JsonOptions);
                if (user == null)
                    return (response.StatusCode, null, "Unable to retrieve account information.");
                return (response.StatusCode, user, null);
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return (response.StatusCode, null, "Invalid username or password.");

            var err = await response.Content.ReadAsStringAsync();
            return (response.StatusCode, null,
                string.IsNullOrWhiteSpace(err) ? "Login failed." : err);
        }
        catch (HttpRequestException)
        {
            return (HttpStatusCode.ServiceUnavailable, null, "No connection to the server.");
        }
        catch (TaskCanceledException)
        {
            return (HttpStatusCode.RequestTimeout, null, "Request timed out.");
        }
    }
    
    public async Task<(HttpStatusCode Status, User? User, string? Error)> RegisterAsync(
        string username, string password, string email)
    {
        try
        {
            var data = new Dictionary<string, string>
            {
                ["username"] = username,
                ["password"] = password,
                ["email"] = email
            };

            using var content = new FormUrlEncodedContent(data);
            using var response = await _client.PostAsync("api/User/register", content);
            var result = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                var user = JsonSerializer.Deserialize<User>(result, JsonOptions);
                if (user == null)
                    return (response.StatusCode, null, "User response is empty.");
                return (response.StatusCode, user, null);
            }

            return (response.StatusCode, null,
                string.IsNullOrWhiteSpace(result) ? "Registration failed." : result);
        }
        catch (HttpRequestException)
        {
            return (HttpStatusCode.ServiceUnavailable, null, "No connection to the server.");
        }
        catch (TaskCanceledException)
        {
            return (HttpStatusCode.RequestTimeout, null, "Request timed out.");
        }
    }
    // ------------------------------------------------------------------
    // Read
    // ------------------------------------------------------------------

    public Task<(HttpStatusCode Status, Wallet? Wallet, string? Error)> GetWalletAsync(int userId)
        => SendAsync<Wallet>(() => _client.GetAsync($"api/Wallet/{userId}"));

    public Task<(HttpStatusCode Status, List<Coin>? Coins, string? Error)> GetAllCoinsAsync()
        => SendAsync<List<Coin>>(() => _client.GetAsync("api/Coin/GetAll"));

    public Task<(HttpStatusCode Status, List<Coin>? Coins, string? Error)> GetCreatedCoinsAsync(int userId)
        => SendAsync<List<Coin>>(() => _client.GetAsync($"api/Coin/created-by/{userId}"));

    /// <param name="range">1h, 24h, 7d or 30d</param>
    public Task<(HttpStatusCode Status, List<PricePoint>? Points, string? Error)> GetHistoryAsync(
        int coinId, string range)
        => SendAsync<List<PricePoint>>(() => _client.GetAsync($"api/Coin/{coinId}/history?range={range}"));

    // ------------------------------------------------------------------
    // Trade / create
    // ------------------------------------------------------------------

    public async Task<(HttpStatusCode Status, bool Ok, string? Error)> BuyAsync(
        int userId, int coinId, decimal quantity)
    {
        var q = quantity.ToString(CultureInfo.InvariantCulture);
        var (status, ok, error) = await SendAsync<bool>(
            () => _client.PostAsync($"api/Coin/buy?userId={userId}&coinId={coinId}&quantity={q}", null));
        return (status, ok, error);
    }

    public Task<(HttpStatusCode Status, decimal Revenue, string? Error)> SellAsync(
        int userId, int coinId, decimal quantity)
    {
        var q = quantity.ToString(CultureInfo.InvariantCulture);
        return SendAsync<decimal>(
            () => _client.PostAsync($"api/Coin/sell?userId={userId}&coinId={coinId}&quantity={q}", null));
    }

    public Task<(HttpStatusCode Status, Coin? Coin, string? Error)> CreateCoinAsync(
        int userId, string name, decimal value, string? image)
    {
        var body = new { name, value, image };
        return SendAsync<Coin>(() => _client.PostAsJsonAsync($"api/Coin/create?userId={userId}", body));
    }

    // ------------------------------------------------------------------
    // Shared request helper
    // ------------------------------------------------------------------

    private static async Task<(HttpStatusCode Status, T? Data, string? Error)> SendAsync<T>(
        Func<Task<HttpResponseMessage>> request)
    {
        try
        {
            using var response = await request();

            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
                if (data is null)
                    return (response.StatusCode, default!, "Empty response from server.");
                return (response.StatusCode, data, null);
            }

            var err = (await response.Content.ReadAsStringAsync()).Trim().Trim('"');
            return (response.StatusCode, default!,
                string.IsNullOrWhiteSpace(err) ? $"Request failed ({(int)response.StatusCode})." : err);
        }
        catch (HttpRequestException)
        {
            return (HttpStatusCode.ServiceUnavailable, default!, "No connection to the server.");
        }
        catch (TaskCanceledException)
        {
            return (HttpStatusCode.RequestTimeout, default!, "Request timed out.");
        }
        catch (JsonException)
        {
            return (HttpStatusCode.InternalServerError, default!, "Unexpected response format.");
        }
    }
}
