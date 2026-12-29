using StillDeep.Examples.Cinema.Shell;

namespace StillDeep.Examples.Cinema.Usher;

/// <summary>Ticket check at the door of the halls, held in the hand: tickets, today's showings.</summary>
public static class Program
{
    /// <summary>Name, tabs and colours of this post; every screen comes from the Shell.</summary>
    public static PostDesign Design { get; } = new()
    {
        StoreName = "StillDeep Cinema",
        Title = lang => lang.L("Contrôle", "Ticket check"),
        DemoEmployee = "placier1",
        Tabs = tabs => [tabs.TicketCheck, tabs.Showings],
        Handheld = true,
    };

    // STA, like every Avalonia program: on Windows, the clipboard, drag and drop and the system printer
    // (StillDeep.Pos.Devices.Windows) require it from the UI thread; elsewhere the attribute changes nothing.
    [STAThread]
    public static int Main(string[] args) => ShowApp.Run(args, Design);
}
