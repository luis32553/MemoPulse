using MemoPulse.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main.test;

/// <summary>Creates isolated in-memory SQLite databases and controller contexts for tests.</summary>
internal static class TestDbFactory
{
    public static (AppDbContext Db, SqliteConnection Connection) CreateSqliteDb()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .Options;

        var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw(
            "CREATE TABLE IF NOT EXISTS UserProfiles (" +
            "Id INTEGER NOT NULL CONSTRAINT PK_UserProfiles PRIMARY KEY AUTOINCREMENT, " +
            "Name TEXT NOT NULL)");
        return (db, conn);
    }

    public static T AttachHttpContext<T>(T controller) where T : Controller
    {
        var httpContext = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider());
        return controller;
    }

    private sealed class InMemoryTempDataProvider : ITempDataProvider
    {
        private readonly Dictionary<string, object?> _data = new();
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>(_data);
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
        {
            _data.Clear();
            foreach (var kvp in values) _data[kvp.Key] = kvp.Value;
        }
    }
}
