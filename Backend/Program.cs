using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Authentication;

if (args.Any(RecoveryConsole.IsCommand))
{
    Environment.ExitCode = await RecoveryConsole.RunAsync(args);
    return;
}

if (args.Any(AdministratorProvisioning.IsCommand))
{
    Environment.ExitCode = await AdministratorProvisioning.RunAsync(args);
    return;
}

var builder = WebApplication.CreateBuilder(args);
var protection = ProtectionStorage.Resolve(builder.Configuration, builder.Environment);
if (args.Contains("--provision-data-protection"))
{
    Environment.ExitCode = EditorialDataProtection.ProvisionInteractive(protection);
    return;
}

builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection", LogLevel.None);
builder.Services.AddEditorialDataProtection(protection);
if (protection is null)
    Console.Error.WriteLine("Protección administrativa sin configurar o inaccesible.");
builder.Services.AddDbContext<BakedWithLoveDbContext>(options =>
    SqliteStorage.Configure(options, builder.Configuration["Storage:DatabasePath"]));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddEditorialIdentity();
builder.Services.AddHostedService<AdministrativeSessionCleanup>();
builder.Services.AddScoped<OperationJournal>();
builder.Services.AddHostedService<OperationCleanup>();
builder.Services.AddEditorialAuthentication(builder.Configuration);
var app = builder.Build();

app.UseEditorialAuthentication();
app.MapHealthEndpoints();
app.MapPublicMenu();
app.MapEditorialAuthentication();
app.MapDraftLifecycle();
app.MapOperationRecovery();
app.MapAvailability();
app.Run();
