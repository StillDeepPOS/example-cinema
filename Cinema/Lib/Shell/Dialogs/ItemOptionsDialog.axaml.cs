using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.Cinema.Shell.Dialogs;

/// <summary>Details asked before adding an item: weight, open price, note.</summary>
[SignedInPage]
public partial class ItemOptionsDialog : PosDialog
{
    private readonly Product _product;

    /// <summary>Details entered: quantity, open price typed in cents (null at a fixed price) and note.</summary>
    public sealed record Details(decimal Quantity, long? UnitPriceCents, string? Note);

    public ItemOptionsDialog(PosContext context, Product product) : base(context)
    {
        _product = product;
        InitializeComponent();
        Title = product.DisplayName;
        QuantityLabel.Text = L("Quantité", "Quantity") + " (" + (string.IsNullOrEmpty(product.SaleUnit) ? L("unités", "units") : product.SaleUnit) + ")";
        PriceLabel.Text = L("Prix", "Price");
        NoteLabel.Text = L("Note", "Note");

        QuantityPanel.IsVisible = !product.IsIntegerQuantity;
        PricePanel.IsVisible = product.PricingKind == PricingKind.Variable;
        Quantity.Text = product.MatchedPackQuantity is { MilliUnits: > 0 } pack ? Screen.Format.QuantityInput(ScreenFormat.Units(pack)) : "1";
        Price.Text = Lang.AmountInput(product.BasePrice?.Cents ?? 0);
        FirstField = QuantityPanel.IsVisible ? Quantity : PricePanel.IsVisible ? Price : Note;
        SetFooter(L("Ajouter", "Add"), AddAsync);
    }

    private Task AddAsync()
    {
        decimal quantity;
        if (_product.IsIntegerQuantity)
        {
            quantity = _product.MatchedPackQuantity is { MilliUnits: > 0 } pack ? ScreenFormat.Units(pack) : 1m;
        }
        else
        {
            if (!Lang.TryRead(Quantity.Text, L("Quantité", "Quantity"), out quantity, out string? error, quantity: true)) return Refuse(error!, Quantity);
            if (quantity <= 0) return Refuse(L("La quantité doit être positive.", "The quantity must be positive."), Quantity);
        }

        long? unitPrice = null;
        if (_product.PricingKind == PricingKind.Variable)
        {
            if (!Lang.TryRead(Price.Text, L("Prix", "Price"), out decimal price, out string? error)) return Refuse(error!, Price);
            unitPrice = ScreenFormat.ToCents(price);
        }

        Close(new Details(quantity, unitPrice, string.IsNullOrWhiteSpace(Note.Text) ? null : Note.Text));
        return Task.CompletedTask;
    }

    private Task Refuse(string message, Avalonia.Controls.TextBox? field)
    {
        Fail(message, field);
        return Task.CompletedTask;
    }
}
