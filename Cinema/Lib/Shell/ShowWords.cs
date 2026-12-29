using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell;

/// <summary>What every programme says of a showing: its day, and what is left as the engine tells it (<c>EventSchedule.status</c>).</summary>
public static class ShowWords
{
    /// <summary>« Aujourd'hui », « Demain », then the date.</summary>
    public static string Day(PostScreen screen, Lang lang, DateTime day)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return (day - PostDays.Today(screen)).Days switch
        {
            0 => lang.L("Aujourd'hui", "Today"),
            1 => lang.L("Demain", "Tomorrow"),
            _ => lang.ShortDay(day),
        };
    }

    public static string Left(Lang lang, EventSchedule showing)
    {
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(showing);
        return showing.Status switch
        {
            "sold_out" => lang.L("Complet", "Sold out"),
            "cancelled" => lang.L("Annulée", "Cancelled"),
            "closed" => lang.L("Vente fermée", "Sale closed"),
            _ => Places(lang, showing.HasAvailable ? showing.Available : null),
        };
    }

    /// <summary>Places left; null = no limit.</summary>
    public static string Places(Lang lang, int? left)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return left switch
        {
            null => lang.L("Places libres", "Open entry"),
            1 => lang.L("1 place", "1 place left"),
            { } count => string.Create(lang.Culture, $"{count} {lang.L("places", "places left")}"),
        };
    }
}
