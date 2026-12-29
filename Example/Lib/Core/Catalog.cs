using StillDeep.Intelligence.Contracts.V1;

namespace SimpleCinema.Core;

/// <summary>
/// What a post sells: categories and products, in the screen language, with the price of the moment
/// (<c>Product.PriceNow</c>) computed by the engine.
/// </summary>
public sealed class Catalog(StillDeepPost post)
{
    /// <summary>What the concession sells (<c>Product.product_kind</c>).</summary>
    public const string Concession = "restaurant";

    private const int PageSize = 200;

    /// <summary>Categories that hold at least one of these products, by name (<c>CatalogService.ListCategories</c>).</summary>
    public async Task<IReadOnlyList<Category>> CategoriesAsync(IEnumerable<Product> products)
    {
        HashSet<string> used = [.. products.Select(p => p.CategoryId)];
        return [.. (await post.Client.Catalog.ListCategoriesAsync(new ListCategoriesRequest())).Items.Where(c => used.Contains(c.CategoryId))];
    }

    /// <summary>
    /// Active products of a kind (<see cref="Concession"/>), of a category (all when empty), filtered by
    /// <paramref name="search"/> (name, SKU or barcode) by the engine (<c>CatalogService.SearchProducts</c>).
    /// </summary>
    public async Task<IReadOnlyList<Product>> ProductsAsync(string kind, string categoryId = "", string search = "")
    {
        // Every page: a long category is listed whole (a simple list, no paging on screen).
        List<Product> found = [];
        for (int number = 1; ; number++)
        {
            SearchProductsResponse page = await post.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
            {
                ProductKind = kind,
                CategoryId = categoryId,
                Query = search,
                OnlyActive = true,
                MenuOnly = true,
                Pagination = new Pagination { Page = number, PageSize = PageSize },
            });
            found.AddRange(page.Items);
            if (page.Items.Count == 0 || number >= (page.PageInfo?.TotalPages ?? 1)) return found;
        }
    }

    /// <summary>Price to show for a product: the engine's price of the moment, per sale unit for bulk items.</summary>
    public string PriceText(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (product.PricingKind == PricingKind.Variable) return string.Empty; // open price: typed by the employee, the engine checks it
        string price = post.Format.Money(product.PriceNow ?? product.BasePrice);
        return string.IsNullOrEmpty(product.SaleUnit) ? price : price + " / " + product.SaleUnit;
    }
}
