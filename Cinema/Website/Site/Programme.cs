using Grpc.Core;
using StillDeep.Examples.Cinema.Common;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>A film or a show, with its showings the website still sells, soonest first.</summary>
internal sealed record ProgrammeItem(ScheduledEvent Event, IReadOnlyList<EventSchedule> Showings);

/// <summary>A picture of the catalogue and its type.</summary>
internal sealed record Poster(byte[] Bytes, string ContentType);

/// <summary>
/// The programme as the post gives it (<c>SchedulingService.ListEvents</c>, <c>GetSchedules</c>), kept 30 s for each
/// language. The engine leaves out what this post no longer sells: the website never compares a showing with the time.
/// </summary>
internal sealed class Programme(ShowPost post, TimeProvider clock) : IDisposable
{
    private static readonly TimeSpan Freshness = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, (DateTimeOffset At, IReadOnlyList<ProgrammeItem> Items)> _kept = new(StringComparer.Ordinal);

    /// <summary>The post's contract once the store's time zone is read: no page shows a showing at a wrong hour.</summary>
    private SiteContract Contract => post.Contract is { KnowsTime: true } contract ? contract : throw new InvalidOperationException("The post has not started.");

    /// <summary>The programme cannot be read: link cut, or post still starting.</summary>
    public static bool Unreachable(Exception exception)
        => exception is RpcException rpc ? Refusal.Of(rpc).LinkDown : exception is InvalidOperationException;

    /// <summary>Everything on sale, in the page's language, in the order of the first showing.</summary>
    public async Task<IReadOnlyList<ProgrammeItem>> ReadAsync(CancellationToken ct)
    {
        PageContract page = Contract.Page;
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            DateTimeOffset now = clock.GetUtcNow();
            if (_kept.TryGetValue(page.Culture.Name, out (DateTimeOffset At, IReadOnlyList<ProgrammeItem> Items) kept) && now - kept.At < Freshness) return kept.Items;
            ListEventsResponse events = await page.Client.Scheduling.ListEventsAsync(
                new ListEventsRequest { StatusFilter = "published", Locale = page.Culture.Name }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
            IReadOnlyList<EventSchedule>[] showings = await Task.WhenAll(events.Items.Select(e => ShowingsAsync(page, e.EventId, ct))).ConfigureAwait(false);
            IReadOnlyList<ProgrammeItem> items = [.. events.Items
                .Select((e, i) => new ProgrammeItem(e, showings[i]))
                .Where(p => p.Showings.Count > 0)
                .OrderBy(p => p.Showings[0].StartsAt)];
            _kept[page.Culture.Name] = (now, items);
            return items;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>A showing read again from the post, with what is left; null when it is no longer sold here.</summary>
    public async Task<(ScheduledEvent Event, EventSchedule Showing)?> ShowingAsync(string scheduleId, CancellationToken ct)
    {
        ProgrammeItem? item = (await ReadAsync(ct).ConfigureAwait(false)).FirstOrDefault(p => p.Showings.Any(s => s.ScheduleId == scheduleId));
        if (item is null) return null;
        IReadOnlyList<EventSchedule> showings = await ShowingsAsync(Contract.Page, item.Event.EventId, ct).ConfigureAwait(false);
        return showings.FirstOrDefault(s => s.ScheduleId == scheduleId) is { } showing ? (item.Event, showing) : null;
    }

    /// <summary>Seats of a numbered section (<c>SchedulingService.GetSeatMap</c>), each with its state.</summary>
    public async Task<IReadOnlyList<Seat>> SeatsAsync(string scheduleId, string sectionId, CancellationToken ct)
        => (await Contract.Page.Client.Scheduling.GetSeatMapAsync(
            new GetSeatMapRequest { ScheduleId = scheduleId, SectionId = sectionId }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false)).Items;

    /// <summary>Poster of a film or show of the programme (<c>CatalogService.GetMedia</c>), never an address the visitor gives.</summary>
    public async Task<Poster?> PosterAsync(string eventId, CancellationToken ct)
    {
        try
        {
            ProgrammeItem? item = (await ReadAsync(ct).ConfigureAwait(false)).FirstOrDefault(p => p.Event.EventId == eventId);
            if (item is not { Event.ImageUrl: { Length: > 0 } url }) return null;
            MediaResponse media = await Contract.Page.Client.Catalog.GetMediaAsync(new GetMediaRequest { Url = url }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
            byte[] bytes = media.Content.ToByteArray();
            return media.Found && TypeOf(bytes) is { } type ? new Poster(bytes, type) : null;
        }
        catch (Exception ex) when (ex is RpcException or InvalidOperationException)
        {
            // The page keeps its drawn poster.
            return null;
        }
    }

    /// <summary>Day and hour of a showing on the store's clock.</summary>
    public DateTime Wall(EventSchedule showing)
    {
        ArgumentNullException.ThrowIfNull(showing);
        return Contract.Wall(showing.StartsAt);
    }

    public DateOnly DayOf(EventSchedule showing) => DateOnly.FromDateTime(Wall(showing));

    /// <summary>The store's current day.</summary>
    public DateOnly Today => DateOnly.FromDateTime(Contract.Wall(Google.Protobuf.WellKnownTypes.Timestamp.FromDateTime(Contract.UtcNow(clock))));

    /// <summary>« Today », « Tomorrow », else the day's name.</summary>
    public string DayLabel(DateOnly day)
        => day == Today ? SiteLanguage.T("Aujourd'hui", "Today")
            : day == Today.AddDays(1) ? SiteLanguage.T("Demain", "Tomorrow")
            : SiteLanguage.Capital(day.ToString("dddd", SiteLanguage.Current));

    private static async Task<IReadOnlyList<EventSchedule>> ShowingsAsync(PageContract page, string eventId, CancellationToken ct)
    {
        GetSchedulesResponse read = await page.Client.Scheduling.GetSchedulesAsync(
            new GetSchedulesRequest { EventId = eventId, Locale = page.Culture.Name }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
        return [.. read.Items.OrderBy(s => s.StartsAt)];
    }

    private static string? TypeOf(byte[] bytes) => bytes switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0xFF, 0xD8, ..] => "image/jpeg",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };

    public void Dispose() => _gate.Dispose();
}
