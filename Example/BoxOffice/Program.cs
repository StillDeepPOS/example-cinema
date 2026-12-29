using SimpleCinema.Core;
using SimpleCinema.Forms;

namespace SimpleCinema.BoxOffice;

internal static class Program
{
    /// <summary>
    /// The box office: showings, seats and tickets. Settings (label, printer, demo post) are in pos.json next to the executable.
    /// <c>--lang en</c> shows the screens in English.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        Lang.Use(args);
        ApplicationConfiguration.Initialize();
        Application.Run(new PostWindow(Lang.T("Billetterie", "Box office"), post => new WorkView(post,
            WorkTab.Of(Lang.T("Films", "Films"), () => new ShowsView(post)))));
    }
}
