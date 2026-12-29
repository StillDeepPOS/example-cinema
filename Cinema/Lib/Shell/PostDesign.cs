using Avalonia.Media;
using Avalonia.Styling;
using StillDeep.Examples.Cinema.Shell.Views;

namespace StillDeep.Examples.Cinema.Shell;

/// <summary>
/// A post tab: its key (the French label, which <see cref="MainShell"/> looks for to open a sale, a customer or an invoice),
/// its label in the post's language, its icon (Theme/Icons.axaml), the type of its screen (its access rule is declared there)
/// and its factory.
/// </summary>
public sealed record PosTab(string Key, string Label, string Icon, Type View, Func<PosView> Create);

/// <summary>
/// The tabs of the posts of the cinema, each with its screen: a post keeps some, in its order (<see cref="PostDesign.Tabs"/>).
/// </summary>
public sealed class ShowTabs(PosContext context)
{
    /// <summary>Kind of the items sold at the concession.</summary>
    public const string Snacks = "restaurant";

    public PosContext Context { get; } = context;

    private string L(string french, string english) => Context.Lang.L(french, english);

    /// <summary>Box office: today's films first, the concession's items within reach.</summary>
    public PosTab BoxOffice => Sale(L("Billetterie", "Box office"), "billet", new SaleOffer(ProgrammeOrder.ByDay, Snacks));

    /// <summary>Concession: its items first; it sells tickets too.</summary>
    public PosTab Concession => Sale(L("Casse-croûte", "Concession"), "popcorn", new SaleOffer(ProgrammeOrder.ByDay, Snacks, ItemsFirst: true));

    /// <summary>Check of the tickets at the door of the halls.</summary>
    public PosTab TicketCheck => new("Contrôle", L("Contrôle", "Check"), "scan", typeof(TicketCheckView), () => new TicketCheckView(Context));

    /// <summary>Today's showings: hour, hall, tickets sold.</summary>
    public PosTab Showings => new("Séances", L("Séances", "Showings"), "horloge", typeof(ShowingsView), () => new ShowingsView(Context));

    private PosTab Sale(string label, string icon, SaleOffer offer) => new(SaleKey, label, icon, typeof(SaleView), () => new SaleView(Context, offer));

    /// <summary>Customers: account, cards, files, history.</summary>
    public PosTab Customers => new(CustomersKey, L("Clients", "Customers"), "clients", typeof(CustomersView), () => new CustomersView(Context));

    public PosTab Invoices => new(InvoicesKey, L("Factures", "Invoices"), "facture", typeof(HistoryView), () => new HistoryView(Context));

    public PosTab Devices => new("Matériel", L("Matériel", "Devices"), "imprimante", typeof(DevicesView), () => new DevicesView(Context));

    internal const string SaleKey = "Vente";
    internal const string CustomersKey = "Clients";
    internal const string InvoicesKey = "Factures";
}

/// <summary>
/// What makes a post its own: its name, its tabs and its colours. Each post is a small host project
/// (<c>Cinema/BoxOffice</c>, <c>Cinema/Usher</c>…) that gives its own to <see cref="ShowApp.Run"/>;
/// yours adds its own screens the same way, without changing this project.
/// </summary>
public sealed record PostDesign
{
    /// <summary>The post's name, in the screen's language: window title, sign-in, header.</summary>
    public required Func<Lang, string> Title { get; init; }

    /// <summary>Employee proposed at the first sign-in of a demo post; another one can be picked in the list.</summary>
    public string? DemoEmployee { get; init; }

    /// <summary>Primary colour of the post's palette, which Fluent's own controls take (checked boxes, selection, calendar).</summary>
    public Color Accent { get; init; } = Color.Parse("#FF1B2F86");

    /// <summary>The store's name in the header, the start and the sign-in; without it, the one the server gives (the demo's).</summary>
    public string? StoreName { get; init; }

    /// <summary>
    /// The store's logo (<c>avares://…/logo.png</c>, transparent background) in place of the example's mark: drawn at the
    /// mark's height, as wide as it needs. The height is the palette's: <c>HeaderLogoSize</c> (36) in the header,
    /// <c>GateLogoSize</c> (64) at sign-in. A logo drawn differently in light and dark, or over a coloured header, is an
    /// image resource <c>PostLogo</c> in <see cref="Palette"/> and <see cref="Header"/> instead of a file here.
    /// </summary>
    public Uri? Logo { get; init; }

    /// <summary>The logo already spells the store's name: the header, the startup and the sign-in show the post's name beside it.</summary>
    public bool LogoSaysName { get; init; }

    /// <summary>
    /// The post's tabs, chosen among those of the example (<see cref="ShowTabs"/>) and your own. The first one the employee may
    /// open shows at sign-in. Keep a sale tab (<see cref="ShowTabs.BoxOffice"/>) on a post that takes payment: cards and
    /// invoices are paid there.
    /// </summary>
    public required Func<ShowTabs, IReadOnlyList<PosTab>> Tabs { get; init; }

    /// <summary>
    /// A post without an employee (the kiosk) opens this window in place of the sign-in and the tabs; it takes the service
    /// shift of the post itself.
    /// </summary>
    public Func<PosContext, Avalonia.Controls.Window>? Window { get; init; }

    /// <summary>
    /// A post held in the hand: it opens in a phone-shaped window. Its screens are the same; under 760 px wide, they show one
    /// pane at a time or stack them (<see cref="PosView"/>).
    /// </summary>
    public bool Handheld { get; init; }

    /// <summary>Light or dark until the employee chooses (Devices): the system's by default.</summary>
    public ThemeVariant DefaultTheme { get; init; } = ThemeVariant.Default;

    /// <summary>
    /// Resource dictionary (<c>avares://…/Palette.axaml</c>, keys of Theme/Palette.axaml, light and dark) laid over the
    /// example's; a key it does not name keeps the example's value.
    /// </summary>
    public Uri? Palette { get; init; }

    /// <summary>Same keys as <see cref="Palette"/>, for the header alone: a band in the store's colour, its text and its buttons on it.</summary>
    public Uri? Header { get; init; }
}
