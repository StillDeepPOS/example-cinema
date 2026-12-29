using StillDeep.Examples.Cinema.Shell;

namespace StillDeep.Examples.Cinema.BoxOffice;

/// <summary>Box office: today's films, seats, tickets, the concession's items, customers and invoices.</summary>
public static class Program
{
    /// <summary>Name, tabs and colours of this post; every screen comes from the Shell.</summary>
    public static PostDesign Design { get; } = new()
    {
        StoreName = "StillDeep Cinema",
        Title = lang => lang.L("Billetterie", "Box office"),
        DemoEmployee = "billet1",
        Tabs = tabs => [tabs.BoxOffice, tabs.Showings, tabs.Customers, tabs.Invoices, tabs.Devices],
    };

    // STA, like every Avalonia program: on Windows, the clipboard, drag and drop and the system printer
    // (StillDeep.Pos.Devices.Windows) require it from the UI thread; elsewhere the attribute changes nothing.
    [STAThread]
    public static int Main(string[] args) => ShowApp.Run(args, Design);
}
