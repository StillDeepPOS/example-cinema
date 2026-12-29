using Grpc.Core;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>A film or a show of the programme, with its showings still on sale.</summary>
public sealed record ProgrammeItem(ScheduledEvent Event, IReadOnlyList<EventSchedule> Showings);

/// <summary>
/// Every call the ticket panel (<see cref="TicketPanel"/>) makes to the POS core: programme, seats of a hall, tickets. No
/// display code here. The engine leaves out of the programme what this post no longer sells; the screen never compares a
/// showing with the time.
/// </summary>
public sealed class TicketCore(PostScreen screen, SaleCart cart)
{
    /// <summary>Films or shows the post sells, each with its showings still on sale (before <paramref name="until"/>, when given), in the language of the screen.</summary>
    public async Task<IReadOnlyList<ProgrammeItem>> ProgrammeAsync(string locale, Timestamp? until = null)
    {
        ListEventsResponse events = await screen.Client.Scheduling.ListEventsAsync(new ListEventsRequest { StatusFilter = "published", Locale = locale });
        IReadOnlyList<EventSchedule>[] showings = await Task.WhenAll(events.Items.Select(e => ShowingsAsync(e.EventId, locale, until)));
        return [.. events.Items.Select((e, i) => new ProgrammeItem(e, showings[i])).Where(p => p.Showings.Count > 0)];
    }

    /// <summary>
    /// The showings of one film still on sale, before <paramref name="until"/> when it is given. No <c>from</c>: asked with one,
    /// the engine also returns showings that are over.
    /// </summary>
    public async Task<IReadOnlyList<EventSchedule>> ShowingsAsync(string eventId, string locale, Timestamp? until = null)
    {
        GetSchedulesResponse read = await screen.Client.Scheduling.GetSchedulesAsync(new GetSchedulesRequest { EventId = eventId, Locale = locale, To = until });
        return [.. read.Items.OrderBy(s => s.StartsAt)];
    }

    /// <summary>Follows the seats of a showing until <paramref name="ct"/> stops it: all of them first, then each change.</summary>
    public async Task WatchSeatsAsync(TicketingWatchSeatMapRequest request, Action<TicketingSeatMapUpdate> received, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(received);
        using AsyncServerStreamingCall<TicketingSeatMapUpdate> call = screen.Client.Scheduling.WatchSeatMap(request, cancellationToken: ct);
        while (await call.ResponseStream.MoveNext(ct)) received(call.ResponseStream.Current);
    }

    /// <summary>What the counted tickets cost before taxes, as the engine computes it.</summary>
    public async Task<Money> PreviewAsync(EventSchedule showing, string sectionId, IReadOnlyDictionary<string, int> counts)
    {
        ArgumentNullException.ThrowIfNull(showing);
        TicketingPreviewTicketsRequest request = new() { EventId = showing.EventId, ScheduleId = showing.ScheduleId, StartsAt = showing.StartsAt, SectionId = sectionId };
        request.Tickets.AddRange(counts.Select(c => new TicketingTicketCount { TierId = c.Key, Quantity = c.Value }));
        return (await screen.Client.Scheduling.PreviewTicketsAsync(request)).Subtotal;
    }

    /// <summary>Tickets of one tier, with their seats, into the cart; the cart is created when needed.</summary>
    public Task<CartResponse?> AddTicketsAsync(EventSchedule showing, string sectionId, TicketLot lot)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.AddTicketsAsync(new TicketingAddTicketsRequest
        {
            CartId = cartId,
            EventId = showing.EventId,
            ScheduleId = showing.ScheduleId,
            StartsAt = showing.StartsAt,
            TierId = lot.TierId,
            Quantity = lot.Count,
            SectionId = sectionId,
            SeatIds = { lot.Seats },
            Answers = { answers },
        }).ResponseAsync, create: true);
}
