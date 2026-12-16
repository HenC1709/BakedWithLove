using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<BakedWithLoveDbContext>(options =>
    SqliteStorage.Configure(options, builder.Configuration["Storage:DatabasePath"]));
builder.Services.AddEditorialIdentity();
var app = builder.Build();

app.MapHealthEndpoints();
app.Run();
