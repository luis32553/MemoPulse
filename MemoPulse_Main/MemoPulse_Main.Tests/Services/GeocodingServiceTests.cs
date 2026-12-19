using System.Net;
using MemoPulse.Services;
using MemoPulse_Main.Tests.TestHelpers;

namespace MemoPulse_Main.Tests.Services;

public class GeocodingServiceTests
{
    [Fact]
    public async Task SearchAsync_BlankQuery_ReturnsEmptyWithoutHttpCall()
    {
        var called = false;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            called = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var svc = new GeocodingService(new StubHttpClientFactory(handler));

        var results = await svc.SearchAsync("   ", CancellationToken.None);

        Assert.Empty(results);
        Assert.False(called);
    }

    [Fact]
    public async Task SearchAsync_HttpFailure_ReturnsEmptyList()
    {
        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.BadGateway, "[]");
        var svc = new GeocodingService(new StubHttpClientFactory(handler));

        var results = await svc.SearchAsync("Manila", CancellationToken.None);
        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAsync_ParsesValidResultsSkipsInvalidCoordinatesAndGuessesCategory()
    {
        var json = """
        [
          { "lat": "14.5995", "lon": "120.9842", "name": "City Supermarket", "display_name": "City Supermarket, Manila, PH" },
          { "lat": "14.55", "lon": "121.02", "name": "", "display_name": "Anytime Fitness, Makati, PH" },
          { "lat": "bad", "lon": "121.0", "name": "Broken", "display_name": "Broken" },
          { "lon": "121.0", "name": "MissingLat" }
        ]
        """;
        var handler = StubHttpMessageHandler.FromJson(HttpStatusCode.OK, json);
        var svc = new GeocodingService(new StubHttpClientFactory(handler));

        var results = await svc.SearchAsync("Supermarket Manila", CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.Equal("City Supermarket", results[0].Name);
        Assert.Equal("Grocery", results[0].Category);
        Assert.Equal(14.5995, results[0].Lat, 4);
        Assert.Equal(120.9842, results[0].Lng, 4);

        Assert.Equal("Anytime Fitness", results[1].Name);
        Assert.Equal("Gym", results[1].Category);
        Assert.Contains("User-Agent", handler.LastRequest!.Headers.ToString());
    }

    [Theory]
    [InlineData("123 Main", "SM Supermarket", "Grocery")]
    [InlineData("Public Market St", "Corner", "Grocery")]
    [InlineData("4th Ave", "Gold's Gym", "Gym")]
    [InlineData("Fitness Hub", "Studio", "Gym")]
    [InlineData("Subdivision", "Home", "Home")]
    [InlineData("BGC", "Main Office", "Work")]
    [InlineData("Park", "Rizal Park", "Other")]
    public void GuessCategory_ClassifiesKnownKeywords(string address, string name, string expected)
    {
        Assert.Equal(expected, GeocodingService.GuessCategory(address, name));
    }
}
