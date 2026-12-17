using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using TaskForge.Api.Data;
using TaskForge.Api.Mcp;
using TaskForge.Api.Middleware;
using TaskForge.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Controllers + JSON (enum'lar string serileşir) ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// ---------- OpenAPI (built-in, .NET 9+) ----------
builder.Services.AddOpenApi();

// ---------- EF Core + SQLite ----------
// Connection string tembel okunur: test altyapısı (WebApplicationFactory) konfigürasyon
// override'larını Build aşamasında uygular; erken okuma override'ı kaçırmamalı.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=taskforge.db")
           // SQLite lower() yalnızca ASCII küçültür; Türkçe vb. harflerle aramayı düzeltir.
           .AddInterceptors(new SqliteUnicodeFunctions()));

// ---------- JWT Authentication ----------
// appsettings.json'daki anahtar herkese açıktır: yalnızca Development/Testing'de kullanılır.
// Üretimde anahtar verilmemişse (ya da bu açık anahtar verilmişse) rastgele bir anahtar üretilip
// Jwt:KeyFile dosyasında saklanır (Docker'da /data/jwt.key → yeniden başlatmada oturumlar düşmez).
var jwtKey = builder.Configuration["Jwt:Key"];
var isDevLike = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
if (string.IsNullOrWhiteSpace(jwtKey) || (!isDevLike && jwtKey == JwtKeyStore.ShippedDevKey))
{
    var keyFile = builder.Configuration["Jwt:KeyFile"]
        ?? Path.Combine(builder.Environment.ContentRootPath, "jwt.key");
    jwtKey = JwtKeyStore.LoadOrCreate(keyFile);
    // TokenService anahtarı istek anında konfigürasyondan okur; aynı anahtarı görmesi gerekir.
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = jwtKey });
}
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "TaskForge";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "TaskForge-Frontend";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        };
    });
builder.Services.AddAuthorization();

// ---------- CORS (frontend dev server) ----------
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];
builder.Services.AddCors(options => options.AddPolicy("frontend", policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

// ---------- Uygulama servisleri ----------
builder.Services.AddScoped<IWorkspaceAccessService, WorkspaceAccessService>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<ITaskOperationsService, TaskOperationsService>();
builder.Services.AddScoped<ITagService, TagService>();
builder.Services.AddScoped<IImportService, ImportService>();

// ---------- Giriş/kayıt deneme sınırı (parola tahmini ve toplu kayda karşı) ----------
// IP başına sabit pencere: varsayılan dakikada 10 istek; aşılırsa 429. Limit istek anında okunur
// (RateLimiting:AuthPermitLimit), böylece test altyapısının sonradan verdiği ayar da geçerli olur.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
    {
        var config = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        var permitLimit = config.GetValue("RateLimiting:AuthPermitLimit", 10);
        return RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
    });
});

var app = builder.Build();

// ---------- Pipeline ----------
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// ---------- API dokümantasyonu + MCP sunucusu ----------
app.MapOpenApi(); // /openapi/v1.json (built-in OpenAPI 3.0 dokümanı)
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "TaskForge API v1");
    o.RoutePrefix = "docs"; // http://localhost:5080/docs
});
app.MapMcpEndpoint(); // POST /mcp (JSON-RPC 2.0, JWT korumalı)

// ---------- Veritabanı: şema + demo seed ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    // Var olan DB'lerde sonradan eklenen kolonları yükseltir (ör. Users.Avatar).
    await SchemaMigrator.EnsureColumnsAsync(db);

    if (builder.Configuration.GetValue("SeedOnStartup", true))
        await DbSeeder.SeedAsync(db);
}

app.Run();

/// <summary>WebApplicationFactory testleri için erişim noktası.</summary>
public partial class Program { }