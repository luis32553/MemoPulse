using System.Text.Json;
using MemoPulse.ViewModels;

namespace MemoPulse.Services;

public class GeocodingService
{
    private readonly HttpClient _http;

    public GeocodingService(IHttpClientFactory httpFactory)
    {
        _http = httpFactory.CreateClient();
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("MemoPulse/1.0");
    }

    public async Task<List<GeoResult>> SearchAsync(string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return new();
        var url = $"https://nominatim.openstreetmap.org/search?format=jsonv2&limit=8&countrycodes=ph&q={Uri.EscapeDataString(query)}";
        using var response = await _http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode) return new();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var results = new List<GeoResult>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (!item.TryGetProperty("lat", out var lat) ||
                !item.TryGetProperty("lon", out var lon) ||
                !double.TryParse(lat.GetString(), out var latitude) ||
                !double.TryParse(lon.GetString(), out var longitude))
                continue;
            var name = item.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
            var display = item.TryGetProperty("display_name", out var displayElement) ? displayElement.GetString() : null;
            results.Add(new GeoResult(
                string.IsNullOrWhiteSpace(name) ? display?.Split(',')[0] ?? "Place" : name,
                display ?? "",
                latitude,
                longitude,
                GuessCategory(display ?? "", name ?? "")));
        }
        return results;
    }

    public static string GuessCategory(string address, string name)
    {
        var text = (name + " " + address).ToLowerInvariant();
        if (text.Contains("market") || text.Contains("grocery") || text.Contains("supermarket")) return "Grocery";
        if (text.Contains("gym") || text.Contains("fitness")) return "Gym";
        if (text.Contains("home")) return "Home";
        if (text.Contains("office") || text.Contains("work")) return "Work";
        return "Other";
    }
}
