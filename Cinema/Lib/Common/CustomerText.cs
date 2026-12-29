using System.Globalization;

namespace StillDeep.Examples.Cinema.Common;

/// <summary>Labels of the customer screens, the same on every post.</summary>
public static class CustomerText
{
    /// <summary>
    /// Field that matched the search (<c>Member.matched_on</c> of the contract), in French or in English.
    /// </summary>
    public static string MatchedOn(string? field, CultureInfo? culture = null) => ScreenCulture.IsEnglish(culture) ? MatchedOnEnglish(field) : field switch
    {
        null or "" => string.Empty,
        "name" => "Nom",
        "email" => "Courriel",
        "phone" => "Téléphone",
        "card" => "Carte",
        "address" => "Adresse",
        "member_number" => "Numéro de client",
        "invoice" => "Facture",
        _ => field,
    };

    private static string MatchedOnEnglish(string? field) => field switch
    {
        null or "" => string.Empty,
        "name" => "Name",
        "email" => "Email",
        "phone" => "Phone",
        "card" => "Card",
        "address" => "Address",
        "member_number" => "Customer number",
        "invoice" => "Invoice",
        _ => field,
    };
}
