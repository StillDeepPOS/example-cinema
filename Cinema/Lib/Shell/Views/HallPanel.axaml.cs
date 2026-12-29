using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Google.Protobuf.Collections;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>
/// Hall of a showing: its seats, its prices, and the button that puts the tickets in the cart. Touching a free seat holds it
/// for the sale (<see cref="SeatChoice"/>); the counted tickets go to the cart with their seats, one call per tier. What is
/// free, the prices and their sum are the engine's.
/// </summary>
[RequiresPermission("sales.create_cart")]
public partial class HallPanel : PosView
{
    private static readonly RepeatedField<TicketingShowingPrice> NoTiers = [];

    /// <summary>A seat stream that was cut is opened again after this delay.</summary>
    private static readonly TimeSpan SeatRetry = TimeSpan.FromSeconds(5);

    /// <summary>Every call this panel makes to the POS core (TicketPanel.Core.cs).</summary>
    private readonly TicketCore _core;

    private readonly string _front;
    private readonly Action<string, bool> _notice;
    private readonly SeatChoice _choice;
    private readonly Dictionary<string, Seat> _seats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);
    private EventSchedule? _showing;
    private ScheduledEvent? _event;
    private TicketingShowingSection? _section;
    private CancellationTokenSource? _watch;
    private bool _adding;

    /// <summary>Preview asked last: an answer overtaken by another choice is not shown.</summary>
    private int _asked;

    /// <param name="front">What the seats look at: « ÉCRAN », « SCÈNE ».</param>
    /// <param name="add">Label of the button that puts the tickets in the cart.</param>
    /// <param name="notice">Tells a refusal (true) or an information (false).</param>
    public HallPanel(PosContext context, string front, string add, Action<string, bool> notice) : base(context)
    {
        _core = new TicketCore(Screen, Cart);
        _choice = new SeatChoice(Cart);
        _front = front;
        _notice = notice;
        InitializeComponent();
        BackText.Text = L("Programme", "Programme");
        AddText.Text = add;
        OpenSeating.Text = L("Placement libre : aucun siège à choisir.", "Open seating: no seat to choose.");
        Plan.SeatTouched += OnSeat;
        PlanScroll.SizeChanged += (_, e) => Plan.FitTo(e.NewSize.Height - Plan.Margin.Top - Plan.Margin.Bottom);
        Cart.Changed += OnCartChanged;
    }

    /// <summary>The way back was touched: the screen closes the hall (<see cref="Close"/>) and shows its programme.</summary>
    public event Action? Left;

    /// <summary>Every counted ticket of the film is in the cart.</summary>
    public event Action<ScheduledEvent>? Added;

    /// <summary>Opens the hall of a showing: nothing chosen yet, its seats followed.</summary>
    public void Open(ScheduledEvent film, EventSchedule showing)
    {
        ArgumentNullException.ThrowIfNull(film);
        ArgumentNullException.ThrowIfNull(showing);
        _event = film;
        _showing = showing;
        _counts.Clear();
        _seats.Clear();
        HallTitle.Text = film.DisplayName;
        HallWhen.Text = $"{Lang.LongDay(Screen.Format.Wall(showing.StartsAt).Date)}, {Screen.Format.TimeLabel(showing.StartsAt)} · {showing.RoomLabel}"
            + (film.MinimumAge > 0 ? L($" · {film.MinimumAge} ans et plus", $" · {film.MinimumAge} and over") : string.Empty);
        _section = showing.Sections.FirstOrDefault(s => !s.SoldOut) ?? showing.Sections.FirstOrDefault();
        bool numbered = showing.Sections.Any(s => s.Assigned);
        Plan.IsVisible = numbered;
        OpenSeating.IsVisible = !numbered;
        ShowPlan();
        ShowSections();
        ShowPrices();
        Follow();
    }

    /// <summary>The hall is left for the programme: the seats chosen without a ticket are given back.</summary>
    public void Close()
    {
        StopWatch();
        _choice.ReleaseAll();
        _showing = null;
        _event = null;
        _section = null;
        _counts.Clear();
    }

    /// <summary>Back on screen: the seats of the open showing are followed again.</summary>
    public void Activate()
    {
        if (_showing is not null) Follow();
    }

    /// <summary>Checkout or another tab: the seats chosen without a ticket are given back, the showing stays open.</summary>
    public void Deactivate()
    {
        StopWatch();
        _choice.ReleaseAll();
        ShowPrices();
    }

    private void OnBack(object? sender, RoutedEventArgs e) => Left?.Invoke();

    /// <summary>Follows the seats of the open showing, for the cart of the sale.</summary>
    private void Follow()
    {
        StopWatch();
        if (_showing is not { } showing) return;
        IReadOnlyList<TicketingWatchSeatMapRequest> requests = _choice.Follow(showing);
        if (requests.Count == 0) return;
        CancellationTokenSource watch = _watch = new CancellationTokenSource();
        foreach (TicketingWatchSeatMapRequest request in requests) _ = FollowAsync(request, watch.Token);
    }

    private void StopWatch()
    {
        _watch?.Cancel();
        _watch?.Dispose();
        _watch = null;
    }

    /// <summary>Seats pushed by the post; a cut stream is opened again, its first failure is told.</summary>
    private async Task FollowAsync(TicketingWatchSeatMapRequest request, CancellationToken ct)
    {
        bool told = false;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _core.WatchSeatsAsync(request, update => Dispatcher.UIThread.Post(() =>
                {
                    if (ct.IsCancellationRequested) return;
                    foreach (Seat seat in update.Items) _seats[seat.SeatId] = seat;
                    ShowPlan();
                }), ct);
            }
            catch (Exception ex) when (ct.IsCancellationRequested && ex is OperationCanceledException or RpcException)
            {
                return;
            }
            catch (RpcException ex)
            {
                if (!told) _notice(Screen.Explain(ex), true);
                told = true;
            }
            try
            {
                await Task.Delay(SeatRetry, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void ShowPlan()
    {
        if (_showing is not { } showing) return;
        Dictionary<string, string> names = showing.Sections.Where(s => s.Assigned).ToDictionary(s => s.SectionId, s => s.Name, StringComparer.Ordinal);
        Plan.Show(_seats.Values, names, _front, Lang);
    }

    /// <summary>Sections of the hall with their lowest price; one alone needs no choice.</summary>
    private void ShowSections()
    {
        Sections.Children.Clear();
        Sections.IsVisible = _showing is { Sections.Count: > 1 };
        if (_showing is not { Sections.Count: > 1 } showing) return;
        foreach (TicketingShowingSection section in showing.Sections)
        {
            string label = section.Name
                + (section.FromPrice is { } lowest ? L(" · dès ", " · from ") + Screen.Format.Money(lowest) : string.Empty)
                + (section.SoldOut ? L(" · complet", " · sold out") : section.HasAvailable ? " · " + ShowWords.Places(Lang, section.Available) : string.Empty);
            ToggleButton chip = new() { Classes = { "chip" }, Content = label, IsChecked = section.SectionId == _section?.SectionId, IsEnabled = !section.SoldOut };
            chip.Click += (_, _) => Choose(section);
            Sections.Children.Add(chip);
        }
    }

    /// <summary>Another section has its own prices: the choice starts again.</summary>
    private void Choose(TicketingShowingSection section)
    {
        if (section.SectionId != _section?.SectionId)
        {
            _choice.ReleaseAll();
            _counts.Clear();
            _section = section;
        }
        ShowSections();
        ShowPrices();
    }

    private async void OnSeat(Seat seat)
    {
        if (_showing is not { } showing || _adding) return;
        if (seat.Status == SeatStatus.HeldByCart && !_choice.Contains(seat.SeatId))
        {
            _notice(L($"Le siège {seat.Code} est déjà au panier.", $"Seat {seat.Code} is already in the cart."), false);
            return;
        }
        if (seat.SectionId != _section?.SectionId && showing.Sections.FirstOrDefault(s => s.SectionId == seat.SectionId) is { } other) Choose(other);
        try
        {
            if (await _choice.TouchAsync(showing.ScheduleId, seat) is { Length: > 0 } warning) _notice(warning, true);
        }
        catch (RpcException ex)
        {
            _notice(Refusal.Of(ex).Code == "seat_taken"
                ? L($"Le siège {seat.Code} vient d'être pris.", $"Seat {seat.Code} was just taken.")
                : Screen.Explain(ex), true);
        }
        if (_choice.MustFollowAgain) Follow();
        ShowPrices();
    }

    // ---- Prices -----------------------------------------------------------------------------------------------------------

    private bool Seated => _section is { Assigned: true };

    private int Tickets => _counts.Values.Sum();

    private void ShowPrices()
    {
        Tiers.Children.Clear();
        if (_showing is not { } showing) return;
        foreach (TicketingShowingPrice tier in _section?.Prices ?? (showing.Prices.Count > 0 ? showing.Prices : NoTiers)) Tiers.Children.Add(TierRow(tier));
        int seats = _choice.Seats.Count;
        Guide.Text = !Seated ? string.Empty
            : seats > Tickets ? L($"Choisissez le billet de {seats - Tickets} siège(s).", $"Choose the ticket of {seats - Tickets} seat(s).")
            : seats < Tickets ? L($"Touchez {Tickets - seats} siège(s) sur le plan.", $"Touch {Tickets - seats} seat(s) on the plan.")
            : seats == 0 ? L("Touchez les sièges, puis choisissez les billets.", "Touch the seats, then choose the tickets.")
            : string.Empty;
        Guide.IsVisible = Guide.Text.Length > 0;
        AddButton.IsEnabled = !_adding && Tickets > 0 && (!Seated || seats == Tickets);
        _ = PreviewAsync(showing);
    }

    private Grid TierRow(TicketingShowingPrice tier)
    {
        int count = _counts.GetValueOrDefault(tier.TierId);
        StackPanel name = new() { VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock { Text = tier.Label, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        name.Children.Add(new TextBlock { Text = Screen.Format.Money(tier.Amount), Classes = { "muted" } });
        TextBlock shown = new() { Text = Lang.Count(count), FontWeight = FontWeight.ExtraBold, FontSize = 18, MinWidth = 26, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Button less = CountButton("moins", L("Un de moins : ", "One less: ") + tier.Label, () => Count(tier, -1));
        less.IsEnabled = count > 0;
        Button more = CountButton("plus", L("Un de plus : ", "One more: ") + tier.Label, () => Count(tier, 1));
        StackPanel counter = new() { Orientation = Orientation.Horizontal, Spacing = 6, Children = { less, shown, more } };
        Grid.SetColumn(counter, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { name, counter } };
    }

    private static Button CountButton(string icon, string name, Action change)
    {
        Button button = new() { Classes = { "count" }, Content = new Icon { Kind = icon, Size = 18, HorizontalAlignment = HorizontalAlignment.Center } };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => change();
        return button;
    }

    private void Count(TicketingShowingPrice tier, int step)
    {
        if (_adding) return;
        int count = _counts.GetValueOrDefault(tier.TierId) + step;
        if (count <= 0) _counts.Remove(tier.TierId);
        else _counts[tier.TierId] = count;
        ShowPrices();
    }

    /// <summary>What the counted tickets cost before taxes: asked to the engine at each change.</summary>
    private async Task PreviewAsync(EventSchedule showing)
    {
        int asked = ++_asked;
        if (Tickets == 0)
        {
            Subtotal.Text = L("Aucun billet", "No ticket");
            return;
        }
        string tickets = Lang.Count(Tickets, "billet", "billets", "ticket", "tickets");
        try
        {
            Money subtotal = await _core.PreviewAsync(showing, _section?.SectionId ?? string.Empty, _counts);
            if (asked == _asked) Subtotal.Text = $"{tickets} · {Screen.Format.Money(subtotal)}";
        }
        catch (RpcException ex)
        {
            if (asked != _asked) return;
            Subtotal.Text = tickets;
            _notice(Screen.Explain(ex), true);
        }
    }

    /// <summary>The counted tickets go to the cart with their seats; a refused tier stays counted, its seats stay chosen.</summary>
    private async void OnAdd(object? sender, RoutedEventArgs e)
    {
        if (_adding || _showing is not { } showing || _event is not { } film) return;
        _adding = true;
        AddButton.IsEnabled = false;
        try
        {
            Cart.StartNew();
            string section = _section?.SectionId ?? string.Empty;
            bool sent = await _choice.SendAsync(_section?.Prices ?? showing.Prices, new Dictionary<string, int>(_counts), Seated, async lot =>
            {
                if (await _core.AddTicketsAsync(showing, section, lot) is not { Cancelled: false }) return false;
                _counts.Remove(lot.TierId);
                return true;
            });
            if (sent) Added?.Invoke(film);
        }
        catch (RpcException ex)
        {
            _notice(Screen.Explain(ex), true);
        }
        finally
        {
            _adding = false;
            ShowPrices();
        }
    }

    /// <summary>The sale was paid or cancelled: the seats held under its cart went with it.</summary>
    private void OnCartChanged() => Dispatcher.UIThread.Post(() =>
    {
        if (_choice.LeftWithCart()) ShowPrices();
    });

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cart.Changed -= OnCartChanged;
            StopWatch();
        }
        base.Dispose(disposing);
    }
}
