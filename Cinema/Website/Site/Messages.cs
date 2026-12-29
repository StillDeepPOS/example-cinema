using static StillDeep.Examples.Cinema.Website.Site.SiteLanguage;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>Refusals in the visitor's words: the website's own first, then the post's text for its code.</summary>
internal static class Messages
{
    public static string Explain(string? code, string? said = null) => code switch
    {
        "store_closed" or "shift_closed" or "service_shift_unavailable" or "service_shift_reopening" => T(
            "La billetterie en ligne est momentanément fermée. Réessayez dans un instant.",
            "Online ticketing is closed right now. Try again in a moment."),
        "post_closed" => T(
            "La billetterie en ligne est fermée en dehors de ses heures d'ouverture.",
            "Online ticketing is closed outside its opening hours."),
        "showing_closed" => T(
            "Cette séance n'est plus en vente en ligne.",
            "This showing is no longer sold online."),
        "ticket_count" => T($"Choisissez de 1 à {Orders.MaxTickets} billets.", $"Choose 1 to {Orders.MaxTickets} tickets."),
        "seats_mismatch" => T("Choisissez un siège par billet.", "Choose one seat per ticket."),
        "order_unknown" => T("Cette commande est introuvable. Recommencez à partir du programme.", "This order cannot be found. Start again from the programme."),
        "order_expired" => T(
            "Le délai pour payer est écoulé : vos places ont été libérées. Choisissez-les de nouveau.",
            "The time to pay is up: your seats were released. Choose them again."),
        "orders_per_address" => T(
            "Trop de commandes non payées viennent de votre réseau. Payez ou annulez l'une d'elles, ou attendez quelques minutes.",
            "Too many unpaid orders come from your network. Pay or cancel one of them, or wait a few minutes."),
        "sale_unconfirmed" => T(
            "Nous vérifions votre paiement. Réessayez dans un instant : il ne sera jamais pris deux fois.",
            "We are checking your payment. Try again in a moment: it is never taken twice."),
        "too_many_requests" => T("Trop de demandes en peu de temps. Attendez une minute.", "Too many requests in a short time. Wait a minute."),
        "card_holder_invalid" => T("Entrez le nom inscrit sur la carte.", "Enter the name shown on the card."),
        "card_number_invalid" => T("Le numéro de carte n'est pas valide.", "The card number is not valid."),
        "card_expiry_invalid" => T("Entrez la date d'expiration au format MM/AA.", "Enter the expiry date as MM/YY."),
        "card_expired_payment" => T("Cette carte est expirée.", "This card has expired."),
        "card_code_invalid_payment" => T("Entrez les 3 ou 4 chiffres du code de sécurité.", "Enter the 3 or 4 digits of the security code."),
        "payment_method_missing" => T("Le paiement par carte n'est pas activé pour la billetterie en ligne.", "Card payment is not enabled for online ticketing."),
        _ => said ?? T("La commande n'a pas pu être traitée. Réessayez.", "The order could not be processed. Try again."),
    };
}
