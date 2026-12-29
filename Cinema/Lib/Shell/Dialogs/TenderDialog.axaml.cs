using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.Cinema.Shell.Dialogs;

/// <summary>Amount received (and a card's authorisation number); null if the dialog is closed without taking payment.</summary>
[RequiresPermission("sales.process_payment")]
public partial class TenderDialog : PosDialog
{
    private readonly Money _due;
    private readonly bool _exactWhenEmpty;

    /// <summary>Amount received (null: the exact balance, left to the engine) and authorisation number (null if not typed).</summary>
    public sealed record Tender(Money? Tendered, string? Reference);

    /// <param name="context">The post.</param>
    /// <param name="method">The method that pays.</param>
    /// <param name="due">Balance shown.</param>
    /// <param name="exactWhenEmpty">
    /// The balance shown does not carry the cash rounding yet: the field opens empty, and left empty it asks the engine for the
    /// exact balance. An amount typed is always sent as typed.
    /// </param>
    public TenderDialog(PosContext context, PaymentMethodInfo method, Money due, bool exactWhenEmpty = false) : base(context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(due);
        _due = due;
        _exactWhenEmpty = exactWhenEmpty;
        InitializeComponent();
        Title = Lang.PaymentMethod(method.Code, method.DisplayName);
        Due.Text = L("Reste dû : ", "Balance due: ") + Screen.Format.Money(due);
        AmountLabel.Text = L("Montant reçu", "Amount received");
        Amount.Text = exactWhenEmpty ? string.Empty : Lang.AmountInput(due.Cents);
        ExactNote.IsVisible = exactWhenEmpty;
        ExactNote.Text = L("Compte juste : laissez vide. La caisse arrondit chaque facture et dit combien elle a encaissé.",
            "Exact change: leave empty. The register rounds each invoice and tells what it took.");
        // For cash, no authorisation number.
        ReferenceLabel.IsVisible = Reference.IsVisible = !method.IsCash;
        ReferenceLabel.Text = L("No d'autorisation (optionnel)", "Authorization no. (optional)");
        FirstField = Amount;
        SetFooter(L("Encaisser", "Take payment"), ConfirmAsync);
    }

    private Task ConfirmAsync()
    {
        if (_exactWhenEmpty && string.IsNullOrWhiteSpace(Amount.Text))
        {
            Close(new Tender(null, null));
        }
        else if (!Lang.TryRead(Amount.Text, L("Montant reçu", "Amount received"), out decimal amount, out string? error))
        {
            Fail(error!, Amount);
        }
        else if (amount <= 0)
        {
            Fail(Screen.Refusals.Of("amount_invalid") ?? string.Empty, Amount);
        }
        else
        {
            Close(new Tender(new Money { Cents = ScreenFormat.ToCents(amount), CurrencyCode = _due.CurrencyCode },
                string.IsNullOrWhiteSpace(Reference.Text) ? null : Reference.Text));
        }
        return Task.CompletedTask;
    }
}
