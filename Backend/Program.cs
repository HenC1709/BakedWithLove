using BakedWithLove.Api.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<BakedWithLoveDbContext>(options =>
    SqliteStorage.Configure(options, builder.Configuration["Storage:DatabasePath"]));
var app = builder.Build();

app.MapHealthEndpoints();
app.Run();
