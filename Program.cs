using Microsoft.EntityFrameworkCore;
using OkeyPrime.Api.Data;
using OkeyPrime.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Controllers
builder.Services.AddControllers();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ✅ SignalR (detaylı hata aç)
builder.Services.AddSignalR(o =>
{
    o.EnableDetailedErrors = true;
});

// ✅ CORS (Unity için güvenli debug)
// Prod’da domain’e göre daraltırız.
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(p =>
        p.AllowAnyHeader()
         .AllowAnyMethod()
         .SetIsOriginAllowed(_ => true) // localhost + farklı portlar
         .AllowCredentials());
});

// PostgreSQL
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

// ✅ CORS middleware (MapHub'dan önce)
app.UseCors();

// ✅ DB migrate + seed
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // varsa migrationları uygula
    await db.Database.MigrateAsync();

    // 3 adet system oda seed
    await RoomSeeder.SeedSystemRooms(scope.ServiceProvider);
}

// ✅ Swagger (debug için her ortamda açıyorum)
// İstersen tekrar IsDevelopment içine alırız.
app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();
app.MapHub<GameHub>("/hubs/game");

app.Run();
