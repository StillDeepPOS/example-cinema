using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Common;

/// <summary>The payment methods of the cinema, by the screen that takes the payment.</summary>
public static class ShowPayments
{
    /// <summary>
    /// Card paid on the ticketing website (<c>card_web</c> of the demo data): the customer types it online. A counter has
    /// no terminal tied to the website and does not offer it.
    /// </summary>
    public const string WebCardCode = "card_web";

    /// <summary>
    /// Methods a counter offers: those the post gives a button (<c>offered_at_checkout</c>: no integrated terminal, no
    /// stored-value card, which pays through its own code), without the website's card.
    /// </summary>
    public static IReadOnlyList<PaymentMethodInfo> AtCounter(IEnumerable<PaymentMethodInfo> methods)
    {
        ArgumentNullException.ThrowIfNull(methods);
        return [.. methods.Where(m => m.OfferedAtCheckout && m.Code != WebCardCode)];
    }

    /// <summary>Methods the kiosk offers: the credit and debit cards of the counter. Nobody is there to take cash.</summary>
    public static IReadOnlyList<PaymentMethodInfo> AtKiosk(IEnumerable<PaymentMethodInfo> methods)
        => [.. AtCounter(methods).Where(m => m.Category is "credit_card" or "debit_card")];
}
