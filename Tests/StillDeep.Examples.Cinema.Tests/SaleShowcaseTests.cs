using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Examples.Cinema.Shell.Views;
using StillDeep.Examples.Cinema.Shell.Chat;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>Showcase filtered by typing: it comes back whole after an add, even a merged one; a search keeps its filter.</summary>
public sealed class SaleShowcaseTests
{
    private const string Line = "019a0000-0000-7000-8000-0000000f00a1";

    private static Cart CartOf(long milliUnits) => new() { Lines = { new CartLine { LineId = Line, Quantity = new Quantity { MilliUnits = milliUnits } } } };

    [Fact]
    public void RepeatedItemMergedOnItsLineRestoresTheShowcase()
    {
        // The post adds up the repeated item: same number of lines, quantity raised.
        Cart before = CartOf(1000), after = CartOf(2000);
        Assert.Equal(before.Lines.Count, after.Lines.Count);
        ScanResult read = new() { Found = true, Product = new ScanProduct { LineId = Line, Product = new Product { ProductId = "7" } } };
        Assert.True(SaleShowcase.Restores(read, SaleShowcase.Fingerprint(before), SaleShowcase.Fingerprint(after)));
    }

    [Fact]
    public void CartChangedAfterADialogRestoresTheShowcase()
    {
        // Item that asked for a detail (weight, price): the line comes from the dialog, not the read.
        ScanResult read = new() { Found = true, Product = new ScanProduct { NeedsDetails = true, Product = new Product { ProductId = "7" } } };
        Assert.True(SaleShowcase.Restores(read, SaleShowcase.Fingerprint(null), SaleShowcase.Fingerprint(CartOf(1000))));
    }

    [Fact]
    public void NameSearchListingArticlesKeepsTheFilter()
    {
        ScanResult read = new() { Found = false, Matches = { new Product { ProductId = "7" }, new Product { ProductId = "8" } } };
        string cart = SaleShowcase.Fingerprint(CartOf(1000));
        Assert.False(SaleShowcase.Restores(read, cart, cart));
    }

    [Fact]
    public void UnknownCodeLeavesTheCartAndTheShowcase()
    {
        string cart = SaleShowcase.Fingerprint(CartOf(1000));
        Assert.False(SaleShowcase.Restores(new ScanResult { Found = false }, cart, cart));
    }
}
