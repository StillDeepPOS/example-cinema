using SimpleCinema.Core;

namespace SimpleCinema.Kiosk;

internal static class Program
{
    /// <summary>
    /// The kiosk of the lobby: the customer buys tickets alone. Settings (label, printer, demo post) are in pos.json next to the
    /// executable. <c>--lang en</c> shows the screen in English.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        Lang.Use(args);
        ApplicationConfiguration.Initialize();
        Application.Run(new KioskWindow());
    }
}
