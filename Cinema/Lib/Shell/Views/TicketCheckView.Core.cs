using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>Every call the ticket check (<see cref="TicketCheckView"/>) makes to the POS core.</summary>
public sealed class TicketCheckCore(PostScreen screen)
{
    /// <summary>Checks a ticket and records its entry when the engine admits it (<c>StayAdmissionService.CheckTicket</c>).</summary>
    public async Task<StayTicketCheck> CheckAsync(string code)
        => await screen.Client.StayAdmission.CheckTicketAsync(new StayCheckTicketRequest { Code = code });

    /// <summary>Name of the film or the show of each ticket product: a ticket only carries the product's id.</summary>
    public async Task<IReadOnlyDictionary<string, string>> NamesAsync(string locale)
    {
        ListEventsResponse events = await screen.Client.Scheduling.ListEventsAsync(new ListEventsRequest { StatusFilter = "published", Locale = locale });
        return events.Items.ToDictionary(e => e.ProductId, e => e.DisplayName, StringComparer.Ordinal);
    }
}
