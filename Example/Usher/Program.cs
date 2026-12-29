using SimpleCinema.Core;
using SimpleCinema.Forms;

namespace SimpleCinema.Usher;

internal static class Program
{
    /// <summary>
    /// The ticket check at the entrance. Settings (label, printer, demo post) are in pos.json next to the executable.
    /// <c>--lang en</c> shows the screens in English.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        Lang.Use(args);
        ApplicationConfiguration.Initialize();
        Application.Run(new PostWindow(Lang.T("Contrôle des billets", "Ticket check"), post => new CheckView(post)));
    }
}
