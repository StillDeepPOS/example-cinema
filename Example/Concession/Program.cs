using SimpleCinema.Core;
using SimpleCinema.Forms;

namespace SimpleCinema.Concession;

internal static class Program
{
    /// <summary>
    /// The concession: popcorn, drinks and tickets in the same sale. Settings (label, printer, demo post) are in pos.json next to the executable.
    /// <c>--lang en</c> shows the screens in English.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        Lang.Use(args);
        ApplicationConfiguration.Initialize();
        Application.Run(new PostWindow(Lang.T("Casse-croûte", "Concession"), post => new WorkView(post,
            WorkTab.Of(Lang.T("Articles", "Items"), () => new CatalogView(post, Catalog.Concession)),
            WorkTab.Of(Lang.T("Films", "Films"), () => new ShowsView(post)))));
    }
}
