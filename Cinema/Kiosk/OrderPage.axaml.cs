using Avalonia.Controls;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.Cinema.Kiosk;

/// <summary>The order before payment: every amount is the cart's, as the engine returned it.</summary>
[PublicPage]
public sealed partial class OrderPage : PosView
{
    /// <param name="film">Film of the tickets: its minimum age is told.</param>
    /// <param name="cards">Cards the kiosk takes.</param>
    public OrderPage(PosContext context, ScheduledEvent film, IReadOnlyList<PaymentMethodInfo> cards) : base(context)
    {
        ArgumentNullException.ThrowIfNull(film);
        ArgumentNullException.ThrowIfNull(cards);
        InitializeComponent();
        Heading.Text = L("Votre commande", "Your order");
        AgeBanner.IsVisible = film.MinimumAge > 0;
        AgeText.Text = L($"Film {film.RatingLabel} : chaque spectateur doit avoir {film.MinimumAge} ans ou plus. Une pièce d'identité peut être demandée à l'entrée.",
            $"Rated {film.RatingLabel}: everyone must be {film.MinimumAge} or over. Photo ID may be asked at the door.");
        Question.Text = cards.Count > 0
            ? L("Comment payez-vous ?", "How would you like to pay?")
            : L("Cette borne ne prend pas de carte. Allez à la billetterie.", "This kiosk takes no card. Go to the box office.");
        foreach (PaymentMethodInfo card in cards)
        {
            Button pay = new() { Classes = { "primary", "big" }, MinHeight = 64, Content = new StackPanel { Classes = { "btn" }, Children = { new Icon { Kind = "carte" }, new TextBlock { Text = card.DisplayName } } } };
            pay.Click += (_, _) => Paying?.Invoke(card);
            Cards.Children.Add(pay);
        }
        ShowCart();
    }

    /// <summary>A card was chosen: the window takes the payment.</summary>
    public event Action<PaymentMethodInfo>? Paying;

    private void ShowCart()
    {
        if (Cart.Current is not { } cart) return;
        foreach (CartLine line in cart.Lines.Where(l => l.ParentLineId.Length == 0))
        {
            StackPanel text = new();
            text.Children.Add(new TextBlock { Text = $"{Screen.Format.QuantityInput(ScreenFormat.Units(line.Quantity))} × {line.DisplayName}", Classes = { "strong" }, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
            if (line.Admission?.Seats is { Count: > 0 } seats)
            {
                text.Children.Add(new TextBlock { Text = (seats.Count == 1 ? L("Siège ", "Seat ") : L("Sièges ", "Seats ")) + string.Join(", ", seats.Select(s => s.Label)), Classes = { "muted" } });
            }
            Lines.Children.Add(Row(text, Screen.Format.Money(line.ShownSubtotal), "strong"));
        }
        Totals.Children.Add(Row(Label(L("Sous-total", "Subtotal")), Screen.Format.Money(cart.Subtotal), "muted"));
        if (cart.DiscountTotal is { Cents: not 0 } discount) Totals.Children.Add(Row(Label(L("Rabais", "Discounts")), "-" + Screen.Format.Money(discount), "muted"));
        Totals.Children.Add(Row(Label(L("Taxes", "Taxes")), Screen.Format.Money(cart.TaxTotal), "muted"));
        Totals.Children.Add(Row(new TextBlock { Text = L("Total", "Total"), Classes = { "h1" } }, Screen.Format.Money(cart.GrandTotal), "h1"));
    }

    private static TextBlock Label(string text) => new() { Text = text, Classes = { "muted" } };

    private static Grid Row(Control label, string amount, string style)
    {
        TextBlock value = new() { Text = amount, Classes = { style } };
        Grid.SetColumn(value, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16, Children = { label, value } };
    }
}
