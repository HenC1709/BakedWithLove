using BakedWithLove.Api.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<BakedWithLoveDbContext>(options =>
    SqliteStorage.Configure(options, builder.Configuration["Storage:DatabasePath"]));
var app = builder.Build();

app.MapGet("/api/health", CheckHealth);
app.Run();

/// <summary>Confirma que el proceso responde sin consultar servicios externos.</summary>
static IResult CheckHealth() => Results.Ok(new { status = "ok" });
