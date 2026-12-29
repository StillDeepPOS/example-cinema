using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>Showing of a ticket line, the same in the cart, at the payment and on an invoice.</summary>
internal static class ShowingText
{
    /// <summary>Time, hall and seats as the engine composed them, each on its line; empty on any other line.</summary>
    public static string Of(TicketingLineAdmission? ticket, PostScreen screen, Lang lang)
    {
        if (ticket is null) return string.Empty;
        string seats = string.Join(", ", ticket.Seats.Select(s => s.Label));
        return $"\n{screen.Format.DateTimeLabel(ticket.StartsAt)} · {ticket.VenueName}"
            + (seats.Length == 0 ? string.Empty : ticket.Seats.Count == 1 ? lang.L("\nSiège ", "\nSeat ") + seats : lang.L("\nSièges ", "\nSeats ") + seats);
    }
}
