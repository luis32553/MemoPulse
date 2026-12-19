using MemoPulse.Services;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.Tests.Services;

public class ProfileServiceTests
{
    [Fact]
    public async Task GetNameAsync_WhenEmpty_ReturnsNull()
    {
        using var scope = new TestDbScope();
        var svc = new ProfileService(scope.Context);

        Assert.Null(await svc.GetNameAsync());
    }

    [Fact]
    public async Task SaveNameAsync_CreatesAndUpdatesSingleTrimmedProfile()
    {
        using var scope = new TestDbScope();
        var svc = new ProfileService(scope.Context);

        await svc.SaveNameAsync("  Alice  ");
        Assert.Equal("Alice", await svc.GetNameAsync());
        Assert.Equal(1, await scope.Context.UserProfiles.CountAsync());

        await svc.SaveNameAsync("  Bob ");
        Assert.Equal("Bob", await svc.GetNameAsync());
        Assert.Equal(1, await scope.Context.UserProfiles.CountAsync());
    }
}
