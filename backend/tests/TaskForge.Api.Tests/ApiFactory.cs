using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace TaskForge.Api.Tests;

/// <summary>
/// Her test sınıfına izole bir WebApplicationFactory + geçici SQLite dosya veritabanı sağlar.
/// Seed kapalıdır (SeedOnStartup=false); testler kendi verilerini API üzerinden oluşturur.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"taskforge-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            // NOT: Jwt:Key burada override edilmez — Program.cs anahtarı Build öncesi okur,
            // TokenService ise istek sırasında okur; override yalnızca bir tarafı değiştirip
            // imza uyuşmazlığı (401) yaratırdı. Testler appsettings.json'daki anahtarı kullanır.
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = $"Data Source={_dbPath}",
                ["SeedOnStartup"] = "false",
                // Testler aynı "IP"den çok sayıda kayıt/giriş yapar; deneme sınırı testleri etkilemesin.
                ["RateLimiting:AuthPermitLimit"] = "100000",
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        try
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch
        {
            // Best-effort temizlik
        }
    }
}