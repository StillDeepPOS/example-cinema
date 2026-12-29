using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell;

/// <summary>An item's detail asked before it is added (weight of bulk candy, open price). The amount stays the engine's.</summary>
public static class ItemDetails
{
    /// <summary>Add to send, without cart or answers (set by <c>SaleCart.ChangeAsync</c>); null if the dialog is closed.</summary>
    public static async Task<AddItemRequest?> AskAsync(PosContext context, Product product)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(product);
        if (await context.ShowDialogAsync<ItemOptionsDialog.Details>(new ItemOptionsDialog(context, product)) is not { } details) return null;
        AddItemRequest add = new()
        {
            ProductId = product.ProductId,
            Quantity = SaleUnits.Of(details.Quantity),
            Note = details.Note ?? string.Empty,
        };
        if (details.UnitPriceCents is { } price) add.UnitPriceOverride = new Money { Cents = price };
        return add;
    }
}
