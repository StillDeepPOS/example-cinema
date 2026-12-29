using StillDeep.Intelligence.Contracts.V1;

namespace SimpleCinema.Core;

/// <summary>A showing on sale, with its film.</summary>
public sealed record ShowTime(ScheduledEvent Show, EventSchedule Showing);

/// <summary>
/// The programme, the seats and the tickets.
/// <para>
/// The engine leaves out the showings this post no longer sells, prices each ticket and holds the seats of the sale: no date is
/// compared and no price is added up here.
/// </para>
/// </summary>
public sealed class Shows(StillDeepPost post)
{
    /// <summary>Every showing this post sells, soonest first (<c>SchedulingService.ListEvents</c>, then <c>GetSchedules</c>).</summary>
    public async Task<IReadOnlyList<ShowTime>> OnSaleAsync()
    {
        ListEventsResponse shows = await post.Client.Scheduling.ListEventsAsync(new ListEventsRequest { StatusFilter = "published", Locale = Lang.Culture.Name });
        List<ShowTime> found = [];
        foreach (ScheduledEvent show in shows.Items)
        {
            GetSchedulesResponse showings = await post.Client.Scheduling.GetSchedulesAsync(new GetSchedulesRequest { EventId = show.EventId, Locale = Lang.Culture.Name });
            found.AddRange(showings.Items.Select(showing => new ShowTime(show, showing)));
        }
        return [.. found.OrderBy(s => s.Showing.StartsAt)];
    }

    /// <summary>The prices of a showing: those of the section, or of the hall when it has none.</summary>
    public static IReadOnlyList<TicketingShowingPrice> Prices(EventSchedule showing, TicketingShowingSection? section)
    {
        ArgumentNullException.ThrowIfNull(showing);
        return section?.Prices ?? showing.Prices;
    }

    /// <summary>
    /// Seats of a numbered section, row by row (<c>SchedulingService.GetSeatMap</c>), each with its state: free, held by a sale of
    /// this post, held elsewhere or sold.
    /// </summary>
    public async Task<IReadOnlyList<IGrouping<string, Seat>>> SeatsAsync(string scheduleId, string sectionId)
    {
        GetSeatMapRequest request = new() { ScheduleId = scheduleId, SectionId = sectionId, CartId = post.Sale.Current?.CartId ?? string.Empty };
        GetSeatMapResponse seats = await post.Client.Scheduling.GetSeatMapAsync(request);
        return [.. seats.Items.OrderBy(s => s.RowLabel.Length).ThenBy(s => s.RowLabel, StringComparer.Ordinal)
            .ThenBy(s => s.SeatNumber.Length).ThenBy(s => s.SeatNumber, StringComparer.Ordinal).GroupBy(s => s.RowLabel)];
    }

    /// <summary>
    /// The tickets go into the sale (<c>SalesService.AddTickets</c>, one call per price): the engine prices them and holds the seats.
    /// </summary>
    /// <param name="tickets">How many tickets at each price, by <c>tier_id</c>.</param>
    /// <param name="seats">One seat per ticket in a numbered section; none otherwise.</param>
    public async Task AddTicketsAsync(EventSchedule showing, string sectionId, IReadOnlyDictionary<string, int> tickets, IReadOnlyList<string> seats)
    {
        foreach (TicketingAddTicketsRequest request in Requests(showing, sectionId, tickets, seats))
        {
            bool added = await post.Sale.ChangeAsync((cartId, answers) =>
            {
                request.CartId = cartId;
                request.Answers.Clear();
                request.Answers.Add(answers);
                return post.Client.Sales.AddTicketsAsync(request).ResponseAsync;
            }, create: true);
            if (!added) return;
        }
    }

    /// <summary>One request per price, the seats shared out in the order they were chosen; the engine checks that they match.</summary>
    internal static IEnumerable<TicketingAddTicketsRequest> Requests(EventSchedule showing, string sectionId, IReadOnlyDictionary<string, int> tickets, IReadOnlyList<string> seats)
    {
        int seated = 0;
        foreach ((string tierId, int quantity) in tickets.Where(t => t.Value > 0))
        {
            TicketingAddTicketsRequest request = new()
            {
                EventId = showing.EventId,
                ScheduleId = showing.ScheduleId,
                StartsAt = showing.StartsAt,
                SectionId = sectionId,
                TierId = tierId,
                Quantity = quantity,
                SeatIds = { seats.Skip(seated).Take(quantity) },
            };
            seated += request.SeatIds.Count;
            yield return request;
        }
    }
}
