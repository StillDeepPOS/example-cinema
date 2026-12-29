using Grpc.Core;
using SimpleCinema.Core;
using SimpleCinema.Website.Pages;

// The ticketing website. It is a post like the registers: StillDeep runs inside this process and talks to the server; the
// website has no database of its own. "--lang en" shows it in English.
Lang.Use(args);
StillDeepPost started;
try
{
    started = await StillDeepPost.StartAsync(Lang.Culture);
}
catch (Exception ex) when (ex is not OutOfMemoryException)
{
    await Console.Error.WriteLineAsync(Lang.T("Le site n'a pas démarré : ", "The website did not start: ") + StillDeepPost.ExplainStart(ex));
    return 1;
}
await using StillDeepPost post = started;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(post);
builder.Services.AddRazorComponents();

WebApplication app = builder.Build();

// The website sells under a shift held by the post itself. Until the register opens it (server not ready, setting missing), the
// visitor and this console read the reason.
string? waiting = Lang.T("Le site démarre.", "The website is starting.");
_ = OpenAsync();
app.Use(async (context, next) =>
{
    if (Volatile.Read(ref waiting) is not { } reason)
    {
        await next();
        return;
    }
    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.ContentType = "text/plain; charset=utf-8";
    await context.Response.WriteAsync(reason);
});
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/tickets/{sale}", async (string sale) => await post.Online.PrintAsync(sale) is { } tickets ? Results.File(tickets, "application/pdf", "tickets.pdf") : Results.NotFound());
app.MapRazorComponents<App>();
await app.RunAsync();
return 0;

async Task OpenAsync()
{
    while (waiting is not null)
    {
        try
        {
            await post.OpenServiceAsync();
            Volatile.Write(ref waiting, null);
        }
        catch (RpcException ex)
        {
            Volatile.Write(ref waiting, Lang.T("Le site attend l'ouverture de son quart : ", "The website waits for its shift to open: ") + post.Explain(ex));
            await Console.Error.WriteLineAsync(waiting);
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }
}
