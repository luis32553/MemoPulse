using MemoPulse.Data;
using MemoPulse.Models;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse.Services;

public class ProfileService
{
    private readonly AppDbContext _db;

    public ProfileService(AppDbContext db) => _db = db;

    public Task<string?> GetNameAsync() =>
        _db.UserProfiles.OrderBy(p => p.Id).Select(p => p.Name).FirstOrDefaultAsync();

    public async Task SaveNameAsync(string name)
    {
        var profile = await _db.UserProfiles.OrderBy(p => p.Id).FirstOrDefaultAsync();
        if (profile is null)
            _db.UserProfiles.Add(new UserProfile { Name = name.Trim() });
        else
            profile.Name = name.Trim();

        await _db.SaveChangesAsync();
    }
}
