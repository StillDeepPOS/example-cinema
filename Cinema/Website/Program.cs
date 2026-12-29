using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StillDeep.Examples.Cinema.Website.Components;
using StillDeep.Examples.Cinema.Website.Site;

// Ticketing website: programme, seats, order and payment through the website's own post. No database, no connection string:
// everything goes through Server.Service. Pages are rendered on the server, in English or French (SiteLanguage).
CultureInfo.DefaultThreadCurrentCulture = SiteLanguage.English;
CultureInfo.DefaultThreadCurrentUICulture = SiteLanguage.English;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = 32 * 1024;
});
SiteOptions site = builder.Configuration.GetSection(SiteOptions.Section).Get<SiteOptions>() ?? new SiteOptions();
builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ShowPost>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ShowPost>());
builder.Services.AddSingleton<Programme>();
builder.Services.AddSingleton<Orders>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Orders>());
builder.Services.AddRazorComponents();
builder.Services.AddHealthChecks().AddCheck<PostHealthCheck>("post");
builder.Services.AddRateLimiter(limiter =>
{
    // Forms only: a script does not open orders without end. Pages read are not counted.
    limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => HttpMethods.IsPost(http.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(Visitor.Address(http), _ => new FixedWindowRateLimiterOptions { PermitLimit = site.FormsPerMinute, Window = TimeSpan.FromMinutes(1) })
        : RateLimitPartition.GetNoLimiter(string.Empty));
    limiter.OnRejected = async (rejected, ct) =>
    {
        rejected.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        rejected.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await rejected.HttpContext.Response.WriteAsync(Messages.Explain("too_many_requests"), ct).ConfigureAwait(false);
    };
});

WebApplication app = builder.Build();
if (site.PathBase is { Length: > 1 } pathBase)
{
    // Behind a relay on this machine (loopback, the only one trusted): the visitor's scheme and address.
    app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor });
    app.UsePathBase(pathBase.TrimEnd('/'));
    app.UseRouting();
}
app.Use(async (context, next) =>
{
    // When the response starts, even after an error: the error handler clears the headers already set.
    context.Response.OnStarting(() =>
    {
        SecurityHeaders.Apply(context.Response.Headers);
        return Task.CompletedTask;
    });
    await SiteLanguage.ApplyAsync(context, () => next(context)).ConfigureAwait(false);
});
app.UseRateLimiter();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.MapStaticAssets();
app.UseAntiforgery();
app.MapHealthChecks("/healthz");
app.MapGet("/poster/{eventId}", async (string eventId, Programme programme, HttpContext http, CancellationToken ct) =>
{
    if (await programme.PosterAsync(eventId, ct).ConfigureAwait(false) is not { } poster) return Results.NoContent();
    http.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.File(poster.Bytes, poster.ContentType);
});
// The order's token is the only key: it is random, and forgotten two hours after the purchase.
app.MapGet("/tickets/{token:guid}", async (Guid token, Orders orders, HttpContext http, CancellationToken ct) =>
{
    if (await orders.TicketsAsync(token, ct).ConfigureAwait(false) is not { } tickets) return Results.NotFound();
    http.Response.Headers.CacheControl = "private, no-store";
    return Results.File(tickets, "application/pdf", orders.Find(token)?.InvoiceNumber + ".pdf");
});
app.MapRazorComponents<App>();
await app.RunAsync().ConfigureAwait(false);

/// <summary>Security headers of every response: pages without a script, nothing from elsewhere.</summary>
internal static class SecurityHeaders
{
    public static void Apply(IHeaderDictionary headers)
    {
        headers.ContentSecurityPolicy = "default-src 'none'; img-src 'self'; style-src 'self'; font-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'self'";
        headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=(), payment=()";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "same-origin";
    }
}

/// <summary>Healthy: post connected and within its hours; degraded otherwise (no sale possible).</summary>
internal sealed class PostHealthCheck(ShowPost post) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => Task.FromResult(post.IsOpen
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Degraded(post.Contract is null ? "The post has not started." : "Post closed or server unreachable."));
}
