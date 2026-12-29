using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using StillDeep.Examples.Cinema.Common;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>
/// The contract in one page language: a client that asks for names in that language (<c>x-display-locale</c>) and the post's
/// refusal texts.
/// </summary>
internal sealed class PageContract(CallInvoker link, CultureInfo culture) : IDisposable
{
    public CultureInfo Culture { get; } = culture;

    /// <summary>Client of the post, with the service shift held.</summary>
    public IntelligenceClient Client { get; } = new(link) { DisplayLocale = culture.Name };

    /// <summary>Texts of the post's refusal codes; empty until the table is read.</summary>
    public RefusalTexts Refusals { get; } = new();

    /// <summary>The link belongs to the post.</summary>
    public void Dispose() => Client.Dispose();
}

/// <summary>
/// The public contract on the direct link of the website's post: the service session followed (its shift goes with each
/// call), the link to the server, the store's time zone, and the contract of each language. Pages are rendered without a
/// circuit: the state is read when a page asks for it.
/// </summary>
internal sealed class SiteContract : IAsyncDisposable
{
    private readonly Action<Exception> _fault;
    private readonly ScreenFormat _format = new();
    private IDisposable? _follow;
    private SessionFeed? _session;
    private EventFeed? _register;
    private SessionState _state = new();
    private volatile HostLinkState _link;
    private volatile bool _zoned;
    private long _offsetMs;

    private SiteContract(CallInvoker link, Action<Exception> fault)
    {
        _fault = fault;
        French = new PageContract(link, SiteLanguage.French);
        English = new PageContract(link, SiteLanguage.English);
    }

    public PageContract French { get; }

    public PageContract English { get; }

    /// <summary>The contract of the page being rendered, in its language.</summary>
    public PageContract Page => SiteLanguage.IsEnglish ? English : French;

    /// <summary>Latest state of the service session; empty before the first read.</summary>
    public SessionState State => Volatile.Read(ref _state);

    /// <summary>Post linked to the server (slow or uncertain link included).</summary>
    public bool IsLinked => LinkWords.Connected(_link);

    /// <summary>The store's time zone is read: until then an hour would be shown in UTC.</summary>
    public bool KnowsTime => _zoned;

    /// <summary>Selling is possible: post linked, its time zone read, and within its opening hours.</summary>
    public bool IsOpen => IsLinked && KnowsTime && State.Opening is not { Open: false };

    /// <summary>The store's wall time of an instant, by the engine's rules, never the machine's.</summary>
    public DateTime Wall(Timestamp instant) => _format.Wall(instant);

    /// <summary>The current instant (UTC) at the post's clock: this machine's, corrected by the offset the post measured.</summary>
    public DateTime UtcNow(TimeProvider machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        return machine.GetUtcNow().UtcDateTime.AddMilliseconds(Volatile.Read(ref _offsetMs));
    }

    /// <summary>
    /// Opens the post's contract. A read that fails keeps its default value and goes to <paramref name="fault"/>; it is done
    /// again when the link is back.
    /// </summary>
    public static async Task<SiteContract> OpenAsync(CallInvoker link, Action<Exception> fault, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(fault);
        SiteContract contract = new(link, fault);
        contract._session = SessionFeed.Start(contract.French.Client, new SessionFeedOptions { Fault = fault });
        contract._follow = contract._session.Listen(contract.FollowAsync);
        contract._register = EventFeed.Start(contract.French.Client, new SubscribeRequest { Kinds = { EventKindFilter.Register } }, contract.OnRegisterAsync,
            new EventFeedOptions { Fault = fault, Resumed = () => contract.ReadAsync(CancellationToken.None) });
        await contract.ReadAsync(ct);
        return contract;
    }

    /// <summary>
    /// The session takes the post's service shift: the post then rolls it over and reopens it by itself. Post closed, the
    /// session holds the service account without a shift, and the shift opened at opening time joins it.
    /// </summary>
    public async Task<SessionState> OpenServiceSessionAsync(CancellationToken ct)
    {
        SessionState state = await French.Client.Session.OpenServiceSessionAsync(new SessionOpenServiceRequest(), cancellationToken: ct);
        await FollowAsync(state);
        return state;
    }

    private Task FollowAsync(SessionState state)
    {
        if (state.Revision < State.Revision) return Task.CompletedTask;
        Volatile.Write(ref _state, state);
        French.Client.ShiftId = English.Client.ShiftId = state.Shift is { ShiftId.Length: > 0 } held ? held.ShiftId : null;
        return Task.CompletedTask;
    }

    private async Task OnRegisterAsync(Event received)
    {
        switch (received.PayloadCase)
        {
            case Event.PayloadOneofCase.RegisterLinkChanged:
                _link = LinkWords.StateOf(received.RegisterLinkChanged.State, _link);
                if (IsLinked && !_zoned) await TryAsync(() => ReadZoneAsync(CancellationToken.None));
                break;
            case Event.PayloadOneofCase.RegisterClockChanged:
                await TryAsync(() => ReadClockAsync(CancellationToken.None));
                await TryAsync(() => ReadZoneAsync(CancellationToken.None));
                break;
        }
    }

    /// <summary>The link, and what could not be read yet: refusal texts, time zone.</summary>
    private async Task ReadAsync(CancellationToken ct)
    {
        await TryAsync(async () => _link = (await French.Client.Sync.GetSyncStatusAsync(new GetSyncStatusRequest(), cancellationToken: ct)).Link);
        foreach (PageContract page in new[] { French, English })
        {
            if (page.Refusals.Locale.Length == 0) await TryAsync(() => page.Refusals.LoadAsync(page.Client, page.Culture.Name, ct));
        }
        await TryAsync(() => ReadClockAsync(ct));
        if (!_zoned) await TryAsync(() => ReadZoneAsync(ct));
    }

    private async Task ReadClockAsync(CancellationToken ct)
    {
        SessionClock clock = await French.Client.SessionClock.GetClockAsync(new SessionClockRequest(), cancellationToken: ct);
        Volatile.Write(ref _offsetMs, clock.MachineOffsetKnown ? clock.MachineOffsetMs : 0);
    }

    private async Task ReadZoneAsync(CancellationToken ct) => _zoned = await _format.UseAsync(French.Client, ct);

    private async Task TryAsync(Func<Task> read)
    {
        try
        {
            await read();
        }
        catch (RpcException ex)
        {
            _fault(ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _follow?.Dispose();
        if (_register is { } register) await register.DisposeAsync();
        if (_session is { } session) await session.DisposeAsync();
        French.Dispose();
        English.Dispose();
    }
}
