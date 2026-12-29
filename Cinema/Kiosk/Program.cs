using Avalonia.Styling;
using StillDeep.Examples.Cinema.Shell;

namespace StillDeep.Examples.Cinema.Kiosk;

/// <summary>Self-service kiosk of the lobby: no employee, no tabs, one window (<see cref="KioskWindow"/>).</summary>
public static class Program
{
    /// <summary>Name and window of this post.</summary>
    public static PostDesign Design { get; } = new()
    {
        StoreName = "StillDeep Cinema",
        Title = lang => lang.L("Borne", "Kiosk"),
        DefaultTheme = ThemeVariant.Dark,
        Tabs = _ => [],
        Window = context => new KioskWindow(context),
    };

    // STA, like every Avalonia program: on Windows, the clipboard, drag and drop and the system printer
    // (StillDeep.Pos.Devices.Windows) require it from the UI thread; elsewhere the attribute changes nothing.
    [STAThread]
    public static int Main(string[] args) => ShowApp.Run(args, Design);
}
