using System.Globalization;
using Grpc.Core;
using Microsoft.Extensions.Options;
using StillDeep.Examples.Cinema.Common;
using StillDeep.Pos.Lib;
using StillDeep.Shared.Hosting;
using SessionState = StillDeep.Intelligence.Contracts.V1.SessionState;
using ShiftStatus = StillDeep.Intelligence.Contracts.V1.ShiftStatus;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>
/// The website's post (<c>web_storefront</c>), linked in process: a post application (<see cref="PosApplication"/>) started
/// in the background, and the contract served on it (<see cref="Contract"/>), whose session holds the service shift. The
/// post rolls that shift over every day, closes it at closing time and opens it again. Nobody signs in: the shift belongs to
/// the post's default employee.
/// </summary>
internal sealed partial class ShowPost(IOptions<SiteOptions> options, ILogger<ShowPost> log) : ResilientBackgroundService
{
    private static readonly TimeSpan[] Backoff = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];
    private static readonly TimeSpan SessionRetry = TimeSpan.FromSeconds(5);

    private PosApplication? _app;
    private SiteContract? _contract;

    /// <summary>The contract of the website's post; null until the post has started.</summary>
    public SiteContract? Contract => Volatile.Read(ref _contract);

    /// <summary>Selling is possible: post linked to the server and within its opening hours.</summary>
    public bool IsOpen => Contract is { IsOpen: true };

    protected override ILogger LoopLogger => log;

    protected override async Task RunAsync(CancellationToken stoppingToken)
    {
        // Loop resumed after a failure: the post already started stays, it is not opened again.
        PosApplication? app = Volatile.Read(ref _app);
        for (int attempt = 0; app is null && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                PosSettings post = Settings(options.Value);
                app = await PosApplication.StartAsync(post, ct: stoppingToken).ConfigureAwait(false);
                Volatile.Write(ref _app, app);
                LogStarted(log, post.ServerAddress);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                TimeSpan delay = Backoff[Math.Min(attempt, Backoff.Length - 1)];
                LogStartFailed(log, ex, (int)delay.TotalSeconds);
                await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
            }
        }
        if (app is null) return;
        if (Contract is null)
        {
            CallInvoker link = (await app.Host.StartContractAsync(stoppingToken).ConfigureAwait(false)).Invoker;
            await OpenContractAsync(link, stoppingToken).ConfigureAwait(false);
        }
        while (!stoppingToken.IsCancellationRequested && Contract is { } contract
            && !await OpenServiceSessionAsync(contract, stoppingToken).ConfigureAwait(false))
        {
            await Task.Delay(SessionRetry, stoppingToken).ConfigureAwait(false);
        }
        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Settings of the post: its <c>pos.json</c>, like the other applications of this repository; a hosted website names its
    /// post and its server in the <c>Ticketing</c> section instead.
    /// </summary>
    private static PosSettings Settings(SiteOptions site)
    {
        PosSettings post = site.PostId == Guid.Empty
            ? PosApplication.LoadSettings()
            : new()
            {
                PostId = site.PostId.ToString("D", CultureInfo.InvariantCulture),
                ServerAddress = site.ServerAddress,
                ServerCertificateSha512 = site.ServerCertificateSha512 ?? string.Empty,
                SqlitePath = site.SqlitePath ?? string.Empty,
                DevExtensions = ExampleExtensions.Dev,
            };
        post.PostLabel = site.Name;
        post.PrintReceipts = false;
        post.AutoFinalize = false;
        post.HostedPost = true;
        return post;
    }

    /// <summary>The contract on the post's link: it serves the pages, the orders and the refusal texts.</summary>
    internal async Task OpenContractAsync(CallInvoker link, CancellationToken ct)
    {
        SiteContract contract = await SiteContract.OpenAsync(link, ex => LogContractFault(log, ex.Message), ct).ConfigureAwait(false);
        Volatile.Write(ref _contract, contract);
    }

    /// <summary>The session takes the post's service shift, once. False when the server has not answered yet.</summary>
    private async Task<bool> OpenServiceSessionAsync(SiteContract contract, CancellationToken ct)
    {
        try
        {
            SessionState state = await contract.OpenServiceSessionAsync(ct).ConfigureAwait(false);
            LogShift(log, state.Shift is { Status: ShiftStatus.Open });
            return true;
        }
        catch (RpcException ex) when (!ct.IsCancellationRequested)
        {
            LogShiftDeferred(log, ex.Status.Detail);
            return false;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        if (Interlocked.Exchange(ref _contract, null) is { } contract) await contract.DisposeAsync().ConfigureAwait(false);
        if (Interlocked.Exchange(ref _app, null) is { } app) await app.DisposeAsync().ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The website's post started on {Server}.")]
    private static partial void LogStarted(ILogger logger, string server);

    [LoggerMessage(Level = LogLevel.Error, Message = "The website's post did not start, trying again in {Seconds} s.")]
    private static partial void LogStartFailed(ILogger logger, Exception exception, int seconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Service shift of the website: open = {Open}.")]
    private static partial void LogShift(ILogger logger, bool open);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Service shift of the website not taken yet ({Reason}): trying again in 5 s.")]
    private static partial void LogShiftDeferred(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Website: a contract read failed ({Reason}).")]
    private static partial void LogContractFault(ILogger logger, string reason);
}
