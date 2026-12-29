using SimpleCinema.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimpleCinema.Forms;

/// <summary>
/// The items of a kind (<see cref="Catalog.Concession"/>), by category or by search, added to the
/// cart with a double-click.
/// </summary>
[RequiresPermission("sales.create_cart")]
public sealed class CatalogView : UserControl
{
    private readonly StillDeepPost _post;
    private readonly string _kind;
    private readonly ComboBox _categories = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, DisplayMember = nameof(Category.DisplayName) };
    private readonly TextBox _search = new() { Width = 220 };
    private readonly ListView _products = Ui.List((Lang.T("Article", "Item"), 320), ("SKU", 120), (Lang.T("Prix", "Price"), 110));
    private int _searches;

    public CatalogView(StillDeepPost post, string kind)
    {
        _post = post;
        _kind = kind;
        Dock = DockStyle.Fill;
        FlowLayoutPanel bottom = Ui.Row(Ui.Button(Lang.T("Ajouter au panier", "Add to cart"), OnAdd));
        bottom.Dock = DockStyle.Bottom;
        Controls.Add(_products);
        Controls.Add(Ui.Row(_categories, _search, Ui.Button(Lang.T("Chercher", "Search"), OnSearch)));
        Controls.Add(bottom);
        _products.DoubleClick += OnAdd;
        _search.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) OnSearch(s, e);
        };
    }

    /// <summary>Everything first; the categories offered are those of the items found.</summary>
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<Product> all = await _post.Catalog.ProductsAsync(_kind);
            _categories.DataSource = new List<Category>([new Category { DisplayName = Lang.T("Toutes", "All") }, .. await _post.Catalog.CategoriesAsync(all)]);
            Show(all);
        });
        _categories.SelectedIndexChanged += OnSearch;
    }

    private async void OnSearch(object? sender, EventArgs e)
    {
        int asked = ++_searches;
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<Product> found = await _post.Catalog.ProductsAsync(_kind, (_categories.SelectedItem as Category)?.CategoryId ?? string.Empty, _search.Text.Trim());
            if (asked == _searches) Show(found); // a newer search was asked meanwhile
        });
    }

    private void Show(IReadOnlyList<Product> products)
    {
        _products.BeginUpdate();
        _products.Items.Clear();
        foreach (Product product in products)
        {
            _products.Items.Add(new ListViewItem([product.DisplayName, product.Sku, _post.Catalog.PriceText(product)]) { Tag = product });
        }
        _products.EndUpdate();
    }

    private async void OnAdd(object? sender, EventArgs e)
    {
        if (Ui.Selected<Product>(_products) is not { } product) return;
        Money? price = null;
        if (product.PricingKind == PricingKind.Variable)
        {
            // Open price: the employee types it, the register checks it.
            string? typed = TextDialog.Ask(this, Lang.T($"Prix de « {product.DisplayName} »", $"Price of \"{product.DisplayName}\""), string.Empty);
            if (typed is null) return;
            if (!_post.Format.TryParseNumber(typed, out decimal amount) || amount <= 0)
            {
                Ui.Error(Lang.T($"« {typed} » n'est pas un montant valide.", $"\"{typed}\" is not a valid amount."));
                return;
            }
            price = new Money { Cents = ScreenFormat.ToCents(amount) };
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Sale.AddProductAsync(product.ProductId, price));
    }
}
