using MemoPulse.Data;
using MemoPulse.Services;
using Microsoft.EntityFrameworkCore;

namespace MemoPulse_Main
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews();
            builder.Services.AddHttpClient<GeminiSuggestionService>();
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=memopulse.db"));
            builder.Services.AddScoped<ReminderService>();
            builder.Services.AddScoped<AlertService>();
            builder.Services.AddScoped<PatternService>();
            builder.Services.AddScoped<GeocodingService>();
            builder.Services.AddScoped<ProfileService>();

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Database.EnsureCreated();
                db.Database.ExecuteSqlRaw(
                    "CREATE TABLE IF NOT EXISTS UserProfiles (" +
                    "Id INTEGER NOT NULL CONSTRAINT PK_UserProfiles PRIMARY KEY AUTOINCREMENT, " +
                    "Name TEXT NOT NULL)");
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Today/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Today}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }
}
