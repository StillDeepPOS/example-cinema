namespace StillDeep.Examples.Cinema.Shell;

/// <summary>Technical status as a word readable at the counter, in the screen's language.</summary>
public static class StatusText
{
    public static string Of(string? status, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return status switch
        {
            "sale" => lang.L("Vente", "Sale"),
            "refund" => lang.L("Remboursement", "Refund"),
            "open" => lang.L("Ouvert", "Open"),
            "paused" => lang.L("En pause", "Paused"),
            "closed" => lang.L("Fermé", "Closed"),
            string other => other,
            _ => string.Empty,
        };
    }
}
