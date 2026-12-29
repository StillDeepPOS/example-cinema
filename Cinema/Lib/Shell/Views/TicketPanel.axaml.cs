using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>How a box office opens its programme.</summary>
public enum ProgrammeOrder
{
    /// <summary>Cinema: a day, then its films with their showings. Most tickets are for the next hours.</summary>
    ByDay,

    /// <summary>Theater: a show, then its dates. A ticket is chosen for the show, often weeks ahead.</summary>
    ByShow,
}

/// <summary>
/// Tickets pane of the sale (<see cref="SaleView"/>): the programme, then the hall of the chosen showing
/// (<see cref="HallPanel"/>). What is on sale and what is left are the engine's.
/// </summary>
[RequiresPermission("sales.create_cart")]
public partial class TicketPanel : PosView
{
    /// <summary>Every call this panel makes to the POS core (TicketPanel.Core.cs).</summary>
    private readonly TicketCore _core;

    private readonly ProgrammeOrder _order;
    private readonly Action<string, bool> _notice;
    private readonly HallPanel _hall;

    /// <summary>What is left of each showing moves with the other registers: read again while the programme is on screen.</summary>
    private readonly DispatcherTimer _again = new() { Interval = TimeSpan.FromSeconds(60) };

    private IReadOnlyList<ProgrammeItem> _programme = [];
    private DateTime? _day;
    private string? _showId;
    private bool _active;
    private bool _reading;

    /// <param name="notice">Tells a refusal (true) or an information (false).</param>
    /// <param name="add">Label of the button that puts the tickets in the cart, when the screen has its own.</param>
    public TicketPanel(PosContext context, ProgrammeOrder order, Action<string, bool> notice, string? add = null) : base(context)
    {
        _core = new TicketCore(Screen, Cart);
        _order = order;
        _notice = notice;
        InitializeComponent();
        _hall = new HallPanel(context, order == ProgrammeOrder.ByDay ? L("ÉCRAN", "SCREEN") : L("SCÈNE", "STAGE"), add ?? L("Ajouter au panier", "Add to cart"), notice);
        _hall.Left += CloseHall;
        _hall.Added += film => Added?.Invoke(film);
        HallHost.Content = _hall;
        _again.Tick += async (_, _) => await ReadProgrammeAsync(quiet: true);
    }

    /// <summary>Every counted ticket of the film is in the cart.</summary>
    public event Action<ScheduledEvent>? Added;

    /// <summary>The pane is on screen: its programme is read again, the seats of the open showing are followed.</summary>
    public async Task ActivateAsync()
    {
        if (_active) return;
        _active = true;
        _again.Start();
        _hall.Activate();
        await ReadProgrammeAsync(quiet: false);
    }

    /// <summary>Checkout or another tab: the seats chosen without a ticket are given back.</summary>
    public void Deactivate()
    {
        if (!_active) return;
        _active = false;
        _again.Stop();
        _hall.Deactivate();
    }

    /// <summary>Poster of the film or the show a ticket admits to, for its line in the cart.</summary>
    public string? PosterOf(string productId) => _programme.FirstOrDefault(p => p.Event.ProductId == productId)?.Event.ImageUrl;

    // ---- Programme --------------------------------------------------------------------------------------------------------

    private async Task ReadProgrammeAsync(bool quiet)
    {
        if (_reading) return;
        _reading = true;
        if (_programme.Count == 0) Tell(L("Lecture du programme…", "Reading the programme…"));
        try
        {
            _programme = await _core.ProgrammeAsync(Lang.Culture.Name);
            Tell(_programme.Count == 0 ? L("Aucune séance en vente à ce poste.", "No showing is on sale at this register.") : null);
            ShowProgramme();
        }
        catch (RpcException ex)
        {
            if (_programme.Count == 0) Tell(Screen.Explain(ex));
            else if (!quiet) _notice(Screen.Explain(ex), true);
        }
        finally
        {
            _reading = false;
        }
    }

    private void Tell(string? status)
    {
        Status.Text = status;
        Status.IsVisible = status is not null;
    }

    private void ShowProgramme()
    {
        if (_order == ProgrammeOrder.ByDay) ShowDays();
        else ShowShows();
    }

    private DateTime DayOf(EventSchedule showing) => Screen.Format.Wall(showing.StartsAt).Date;

    /// <summary>The days that have a showing on sale, then the films of the chosen one.</summary>
    private void ShowDays()
    {
        List<DateTime> days = [.. _programme.SelectMany(p => p.Showings).Select(DayOf).Distinct().Order()];
        if (_day is not { } chosen || !days.Contains(chosen)) _day = days.Count > 0 ? days[0] : null;
        DaysScroll.IsVisible = days.Count > 0;
        Days.Children.Clear();
        foreach (DateTime day in days)
        {
            ToggleButton chip = new() { Classes = { "chip" }, Content = ShowWords.Day(Screen, Lang, day), IsChecked = day == _day };
            chip.Click += (_, _) =>
            {
                _day = day;
                ShowDays();
            };
            Days.Children.Add(chip);
        }
        Shows.IsVisible = false;
        Films.Children.Clear();
        foreach (ProgrammeItem item in _programme)
        {
            List<EventSchedule> today = [.. item.Showings.Where(s => DayOf(s) == _day)];
            if (today.Count > 0) Films.Children.Add(FilmCard(item, today));
        }
    }

    /// <summary>A film of the day: poster, rating and running time, its showings as buttons.</summary>
    private Border FilmCard(ProgrammeItem item, IReadOnlyList<EventSchedule> showings)
    {
        StackPanel body = new() { Spacing = 8 };
        Grid.SetColumn(body, 1);
        body.Children.Add(new TextBlock { Text = item.Event.DisplayName, Classes = { "title" }, FontSize = 18, TextWrapping = TextWrapping.Wrap });
        body.Children.Add(new FilmFacts(item.Event, Lang));
        WrapPanel times = new() { ItemSpacing = 8, LineSpacing = 8 };
        foreach (EventSchedule showing in showings) times.Children.Add(ShowingButton(item.Event, showing, Screen.Format.TimeLabel(showing.StartsAt)));
        body.Children.Add(times);
        return new Border
        {
            Classes = { "film" },
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14, Children = { Poster(item.Event), body } },
        };
    }

    /// <summary>The shows as posters; the chosen one opens on its dates.</summary>
    private void ShowShows()
    {
        DaysScroll.IsVisible = false;
        Films.Children.Clear();
        Shows.Children.Clear();
        ProgrammeItem? chosen = _programme.FirstOrDefault(p => p.Event.EventId == _showId);
        Shows.IsVisible = chosen is null;
        if (chosen is not null)
        {
            Films.Children.Add(ShowDates(chosen));
            return;
        }
        foreach (ProgrammeItem item in _programme.OrderBy(p => p.Showings[0].StartsAt))
        {
            StackPanel text = new() { Margin = new Avalonia.Thickness(12, 10, 12, 12), Spacing = 4 };
            text.Children.Add(new TextBlock { Text = item.Event.DisplayName, FontWeight = FontWeight.Bold, FontSize = 15, TextWrapping = TextWrapping.Wrap, MinHeight = 40 });
            text.Children.Add(new TextBlock { Text = L("Prochaine : ", "Next: ") + When(item.Showings[0]), Classes = { "muted" }, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            Border poster = Poster(item.Event);
            poster.Classes.Add("tall");
            Button tile = new() { Classes = { "tile" }, Content = new StackPanel { Children = { poster, text } } };
            AutomationProperties.SetName(tile, item.Event.DisplayName);
            tile.Click += (_, _) =>
            {
                _showId = item.Event.EventId;
                ShowShows();
            };
            Shows.Children.Add(tile);
        }
    }

    /// <summary>A show and its dates, month by month.</summary>
    private Border ShowDates(ProgrammeItem item)
    {
        StackPanel body = new() { Spacing = 8 };
        Grid.SetColumn(body, 1);
        Button back = new() { Classes = { "action" }, HorizontalAlignment = HorizontalAlignment.Left, Content = new StackPanel { Classes = { "btn" }, Children = { new Icon { Kind = "retour", Size = 16 }, new TextBlock { Text = L("Tous les spectacles", "All shows") } } } };
        back.Click += (_, _) =>
        {
            _showId = null;
            ShowShows();
        };
        body.Children.Add(back);
        body.Children.Add(new TextBlock { Text = item.Event.DisplayName, Classes = { "title" }, FontSize = 20, TextWrapping = TextWrapping.Wrap });
        body.Children.Add(new FilmFacts(item.Event, Lang));
        if (item.Event.Description.Length > 0) body.Children.Add(new TextBlock { Text = item.Event.Description, Classes = { "muted" }, TextWrapping = TextWrapping.Wrap });
        foreach (IGrouping<DateTime, EventSchedule> month in item.Showings.GroupBy(s => new DateTime(DayOf(s).Year, DayOf(s).Month, 1)))
        {
            body.Children.Add(new TextBlock { Text = month.Key.ToString("MMMM yyyy", Lang.Culture), Classes = { "group" } });
            WrapPanel dates = new() { ItemSpacing = 8, LineSpacing = 8 };
            foreach (EventSchedule showing in month) dates.Children.Add(ShowingButton(item.Event, showing, When(showing)));
            body.Children.Add(dates);
        }
        return new Border
        {
            Classes = { "film" },
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14, Children = { Poster(item.Event), body } },
        };
    }

    private string When(EventSchedule showing) => $"{Lang.ShortDay(DayOf(showing))}, {Screen.Format.TimeLabel(showing.StartsAt)}";

    private static Border Poster(ScheduledEvent film)
        => new() { Classes = { "poster" }, Child = new MediaImage { Url = film.ImageUrl, Stretch = Stretch.UniformToFill } };

    /// <summary>A showing: its time, its hall and what is left; closed to the touch when the engine no longer sells it.</summary>
    private Button ShowingButton(ScheduledEvent film, EventSchedule showing, string when)
    {
        string left = ShowWords.Left(Lang, showing);
        Button button = new()
        {
            Classes = { "showing" },
            IsEnabled = showing.Status == "open",
            Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = when, FontWeight = FontWeight.ExtraBold, FontSize = 16 },
                    new TextBlock { Text = showing.RoomLabel, FontSize = 12 },
                    new TextBlock { Text = left, FontSize = 12, Classes = { "muted" } },
                },
            },
        };
        AutomationProperties.SetName(button, $"{film.DisplayName}, {when}, {showing.RoomLabel}, {left}");
        button.Click += (_, _) => Open(film, showing);
        return button;
    }

    // ---- Hall -------------------------------------------------------------------------------------------------------------

    private void Open(ScheduledEvent film, EventSchedule showing)
    {
        ProgrammePane.IsVisible = false;
        HallHost.IsVisible = true;
        _hall.Open(film, showing);
    }

    private async void CloseHall()
    {
        _hall.Close();
        HallHost.IsVisible = false;
        ProgrammePane.IsVisible = true;
        await ReadProgrammeAsync(quiet: true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _again.Stop();
            _hall.Dispose();
        }
        base.Dispose(disposing);
    }
}
