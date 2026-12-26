using System.Net;
using System.Net.Security;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Tests.Catalog;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string TestPassword = "Synthetic!7-Only";

    private static CookieAuthenticationOptions TicketOptions(WebApplication app) =>
        app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(EditorialAuthentication.Scheme);

    private static AuthenticationTicket ReadTicket(WebApplication app, CookieContainer jar) =>
        TicketOptions(app).TicketDataFormat.Unprotect(jar.GetCookies(new Uri(app.Urls.Single()))[AuthCookie]!.Value)!;

    private static X509Certificate2 LoopbackCertificate(string? temporaryPath = null)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], true));
        using var temporary = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        var pfx = temporary.Export(X509ContentType.Pkcs12);
        if (temporaryPath != null)
            File.WriteAllBytes(temporaryPath, pfx);
        return X509CertificateLoader.LoadPkcs12(pfx, null);
    }

    private static HttpClient HttpsClient(WebApplication app, X509Certificate2 certificate, CookieContainer cookies) =>
        HttpsClient(new Uri(app.Urls.Single()), certificate, cookies);

    private static HttpClient HttpsClient(Uri origin, X509Certificate2 certificate, CookieContainer cookies)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            CustomTrustStore = { certificate }
        };
        return new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            CookieContainer = cookies,
            SslOptions = new SslClientAuthenticationOptions { CertificateChainPolicy = policy }
        })
        { BaseAddress = origin };
    }

    private async Task<WebApplication> StartAuthentication(X509Certificate2 certificate, bool initialize = true,
        Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor? interceptor = null,
        string? trustedProxy = null, TimeProvider? windowClock = null, Action<WebApplication>? testRoutes = null,
        Func<TimeProvider>? operationClock = null)
    {
        var storage = Storage();
        if (initialize)
            EditorialDataProtection.Initialize(storage);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing",
            ContentRootPath = host.Environment.ContentRootPath
        });
        var dbPath = Path.Combine(temp.FullName, "synthetic.db");
        builder.Configuration["Storage:DatabasePath"] = dbPath;
        if (trustedProxy != null)
            builder.Configuration["Authentication:TrustedProxies:0"] = trustedProxy;
        builder.WebHost.ConfigureKestrel(server => server.ConfigureHttpsDefaults(tls => tls.ServerCertificate = certificate));
        builder.Logging.ClearProviders();
        builder.Services.AddEditorialDataProtection(storage);
        builder.Services.AddDbContext<BakedWithLoveDbContext>(options =>
        {
            SqliteStorage.Configure(options, dbPath);
            if (interceptor != null)
                options.AddInterceptors(interceptor);
        });
        builder.Services.AddEditorialIdentity();
        builder.Services.AddSingleton(TimeProvider.System);
        if (operationClock == null)
            builder.Services.AddScoped<OperationJournal>();
        else
            builder.Services.AddScoped(sp => ActivatorUtilities.CreateInstance<OperationJournal>(sp, operationClock()));
        builder.Services.AddEditorialAuthentication(builder.Configuration);
        if (windowClock != null)
            builder.Services.AddSingleton(_ => new LoginWindows(windowClock));
        builder.Services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme,
            options => options.TimeProvider = ticketClock);
        var app = builder.Build();
        app.UseEditorialAuthentication();
        app.MapHealthEndpoints();
        app.MapPublicMenu();
        app.MapEditorialAuthentication();
        app.MapDraftLifecycle();
        app.MapOperationRecovery();
        app.MapAvailability();
        testRoutes?.Invoke(app);
        foreach (var permission in new[] { EditorialIdentity.Edit, EditorialIdentity.Publish, EditorialIdentity.Availability })
            app.MapGet("/api/admin/probe/" + permission, () => Results.NoContent()).RequireAuthorization(permission);
        if (initialize)
            await SeedSyntheticIdentity(app.Services);
        app.Urls.Add("https://127.0.0.1:0");
        await app.StartAsync();
        app.Services.GetRequiredService<KeyRingAvailability>().Refresh();
        return app;
    }

    [Fact]
    public async Task PublicMenuIgnoresValidAdministrativeTicket()
    {
        using var certificate = LoopbackCertificate();
        var observer = new MenuBarrier();
        await using var app = await StartAuthentication(certificate, interceptor: observer);
        await using var scope = app.Services.CreateAsyncScope();
        await MenuData.Seed(scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>());
        var cookies = new CookieContainer();
        using var client = HttpsClient(app, certificate, cookies);
        using var login = await Submit(client, await RequestToken(client));
        await CheckSession(login);
        Assert.NotNull(cookies.GetCookies(client.BaseAddress!)[AuthCookie]);
        observer.Queries.Clear();
        using var response = await client.GetAsync("/api/menu");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Contains(observer.Queries, sql => sql.Contains("SiteState"));
        Assert.DoesNotContain(observer.Queries, sql => sql.Contains("AspNet") || sql.Contains("AdministrativeSessions"));
    }

    private static async Task SeedSyntheticIdentity(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var name in new[] { "synthetic", "inactive", "locked" })
        {
            var user = new ApplicationUser
            {
                Id = name + "-id",
                UserName = name,
                IsActive = name != "inactive",
                LockoutEnd = name == "locked" ? DateTimeOffset.UtcNow.AddHours(1) : null
            };
            Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
            if (name == "synthetic")
                Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, "edit"))).Succeeded);
        }
    }
}
