// no-double exception (file): Avalonia sizes (double API), no amount.
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Examples.Cinema.Shell.Views;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Kiosk;

/// <summary>
/// Self-service kiosk: welcome screen, tickets (the same panel as the box office, <see cref="TicketPanel"/>), order, card,
/// thanks. Left alone, it asks whether someone is still there, cancels the order, which frees its seats, and goes back to the
/// welcome screen. Seats, prices, refusals and opening hours are the engine's. F11 leaves the full screen.
/// </summary>
public sealed partial class KioskWindow : Window
{
    private static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StillThereFor = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ThanksFor = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan OpenRetry = TimeSpan.FromSeconds(5);

    /// <summary>The kiosk is drawn for a screen this high, and enlarged on a bigger one.</summary>
    private const double DrawnFor = 720;

    /// <summary>Posters on the welcome screen.</summary>
    private const int PosterCount = 5;

    private readonly PosContext _home;
    private readonly KioskCore _core;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly IDisposable _session;
    private PosContext _context;
    private TicketPanel? _tickets;

    /// <summary>Last touch, on the machine's uptime: a duration, not an hour.</summary>
    private long _touched = Environment.TickCount64;

    /// <summary>The session holds the service shift: the kiosk sells.</summary>
    private bool _ready;

    /// <summary>A payment or a cancellation is on its way: the order no longer changes, nobody is timed.</summary>
    private bool _busy;

    public KioskWindow(PosContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _home = _context = context;
        _core = new KioskCore(context.Screen, context.Cart);
        InitializeComponent();
        Title = Store.Text = context.Design.StoreName;
        ShowTexts();
        SizeChanged += (_, e) =>
        {
            double scale = Math.Clamp(Math.Min(e.NewSize.Width, e.NewSize.Height) / DrawnFor, 1, 2.5);
            Zoom.LayoutTransform = new ScaleTransform(scale, scale);
        };
        AddHandler(PointerPressedEvent, (_, _) => Touched(), RoutingStrategies.Tunnel);
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
        };
        _tick.Tick += async (_, _) => await TickAsync();
        _session = context.Screen.Session.Listen(_ =>
        {
            ShowWelcome();
            return Task.CompletedTask;
        });
        context.Cart.Changed += OnCartChanged;
        Opened += async (_, _) => await OpenAsync();
        Closed += (_, _) =>
        {
            _tick.Stop();
            _session.Dispose();
            context.Cart.Changed -= OnCartChanged;
            _tickets?.Dispose();
        };
    }

    private PostScreen Screen => _context.Screen;

    private SaleCart Cart => _context.Cart;

    private string L(string french, string english) => _context.Lang.L(french, english);

    // ---- Welcome ----------------------------------------------------------------------------------------------------------

    /// <summary>The service shift, asked again until the post gives it.</summary>
    private async Task OpenAsync()
    {
        _tick.Start();
        while (!_ready && IsVisible)
        {
            try
            {
                await _core.OpenAsync();
                _ready = true;
            }
            catch (RpcException ex)
            {
                Screen.Report(ex);
            }
            ShowWelcome();
            if (!_ready) await Task.Delay(OpenRetry);
        }
        await ShowPostersAsync();
    }

    /// <summary>The kiosk sells: shift held, server there, post open by its hours, no paid sale waiting for an employee.</summary>
    private bool Sells => _ready && Screen.ServerConnected && !Cart.HoldsMoney && Screen.State.Opening is not { Open: false };

    /// <summary>The welcome screen says whether the kiosk sells, in both languages.</summary>
    private void ShowWelcome()
    {
        bool sells = Sells;
        bool closed = _ready && Screen.State.Opening is { Open: false };
        WelcomeTitle.Text = sells ? "Achetez vos billets ici" : closed ? "Borne fermée" : "Borne hors service";
        WelcomeTitleEnglish.Text = sells ? "Buy your tickets here" : closed ? "This kiosk is closed" : "Out of service: see the box office";
        WelcomeTouch.IsVisible = sells;
    }

    private async Task ShowPostersAsync()
    {
        try
        {
            IReadOnlyList<ProgrammeItem> programme = await new TicketCore(Screen, Cart).ProgrammeAsync(_context.Lang.Culture.Name);
            Posters.Children.Clear();
            foreach (ProgrammeItem item in programme.Take(PosterCount))
            {
                Posters.Children.Add(new Border { Classes = { "welcome-poster" }, Child = new MediaImage { Url = item.Event.ImageUrl, Stretch = Stretch.UniformToFill } });
            }
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
    }

    private void OnWelcome(object? sender, RoutedEventArgs e)
    {
        ShowWelcome();
        if (!Sells) return;
        Welcome.IsVisible = false;
        ShowTickets();
    }

    // ---- Purchase ---------------------------------------------------------------------------------------------------------

    /// <summary>A new purchase, from the programme.</summary>
    private void ShowTickets()
    {
        _tickets?.Dispose();
        _tickets = new TicketPanel(_context, ProgrammeOrder.ByDay, (message, _) => Tell(message), L("Continuer", "Continue"));
        _tickets.Added += film => _ = OrderAsync(film);
        Show(_tickets);
        // The names of a cart stay in the language they were added in: the language is chosen before the tickets.
        LanguageButton.IsVisible = true;
        _ = _tickets.ActivateAsync();
    }

    private void Show(PosView page)
    {
        End.IsVisible = Terminal.IsVisible = LanguageButton.IsVisible = false;
        Page.Content = page;
    }

    /// <summary>The tickets are in the cart: the sale takes its payment.</summary>
    private Task OrderAsync(ScheduledEvent film) => OnceAsync(async () =>
    {
        _tickets?.Deactivate();
        if (await _core.BeginPaymentAsync() is null)
        {
            await LeaveAsync(L("Cette commande se fait à la billetterie.", "This order is made at the box office."));
            return;
        }
        OrderPage order = new(_context, film, await _core.CardsAsync());
        order.Paying += card => _ = PayAsync(card);
        Show(order);
    });

    /// <summary>
    /// The whole balance on the card. Only the recorded sale thanks the customer: a refusal leaves the order on screen, to
    /// pay again; a payment taken without its sale sends the customer to an employee. A payment without an answer goes again as
    /// it was: the card is not read a second time.
    /// </summary>
    private Task PayAsync(PaymentMethodInfo card) => OnceAsync(() => Cart.PaymentUnanswered
        ? CheckPaymentAsync()
        : TakePaymentAsync(L("Approchez ou insérez votre carte", "Tap or insert your card"), async () =>
        {
            string reference = await DemoTerminal.ReadCardAsync();
            TerminalText.Text = L("Autorisation en cours…", "Authorizing…");
            return await Cart.PayAsync(new ProcessPaymentRequest { MethodCode = card.Code, Reference = reference });
        }));

    /// <summary>The answer of the payment already sent.</summary>
    private Task CheckPaymentAsync() => TakePaymentAsync(L("Vérification de votre paiement…", "Checking your payment…"), Cart.ResendPaymentAsync);

    private async Task TakePaymentAsync(string text, Func<Task<PaymentResponse?>> take)
    {
        TerminalText.Text = text;
        Terminal.IsVisible = true;
        try
        {
            PaymentResponse? paid = await take();
            if (Cart.LastSale is null && !Cart.HoldsMoney)
            {
                Tell(paid?.Notices.FirstOrDefault(n => n.Message.Length > 0)?.Message ?? L("Paiement refusé.", "Payment declined."));
            }
        }
        catch (RpcException ex)
        {
            Tell(Cart.PaymentUnanswered
                ? L("Nous attendons la réponse de votre paiement. Touchez de nouveau le mode de paiement pour vérifier : votre carte ne sera pas débitée deux fois.",
                    "We are waiting for the answer to your payment. Touch the payment method again to check: your card will not be charged twice.")
                : Screen.Explain(ex));
        }
        finally
        {
            Terminal.IsVisible = false;
        }
        if (Cart.LastSale is { } sold) _ = ThankAsync(sold);
        else if (Cart.HoldsMoney && !Cart.PaymentUnanswered)
        {
            ShowEnd(L("Allez à la billetterie", "Go to the box office"), string.Empty,
                L("Votre paiement est accepté, mais votre billet n'a pas pu sortir. Un employé s'en occupe.", "Your payment went through, but your ticket could not be issued. An employee will take care of it."));
        }
    }

    /// <summary>The sale is recorded: what came out of the printer tells the customer what to take.</summary>
    private async Task ThankAsync(Transaction sold)
    {
        ShowEnd(L("Merci et bon film !", "Thank you, enjoy the film!"), sold.ReceiptNumber, L("Vos billets s'impriment…", "Your tickets are printing…"));
        PrintingState state = PrintingState.NotConfirmed;
        try
        {
            state = (await _core.PrintsAsync(sold.TransactionId)).State;
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
        if (Cart.LastSale?.TransactionId != sold.TransactionId) return;
        EndText.Text = state == PrintingState.Sent
            ? L("Prenez vos billets : leur code ouvre la salle.", "Take your tickets: their code opens the hall.")
            : L("Vos billets ne sont pas sortis d'ici : donnez ce numéro à la billetterie.", "Your tickets did not print here: give this number to the box office.");
        _touched = Environment.TickCount64;
    }

    private void ShowEnd(string title, string number, string text)
    {
        EndTitle.Text = title;
        EndNumber.Text = number;
        EndNumber.IsVisible = number.Length > 0;
        EndText.Text = text;
        EndButton.Content = L("Terminer", "Done");
        End.IsVisible = true;
    }

    // ---- Leaving ----------------------------------------------------------------------------------------------------------

    private async void OnRestart(object? sender, RoutedEventArgs e)
        => await OnceAsync(Cart.PaymentUnanswered ? CheckPaymentAsync : ResetAsync);

    /// <summary>Back to the welcome screen, in the kiosk's own language: the seats and the unpaid order are given back.</summary>
    private async Task ResetAsync()
    {
        StillThere.IsVisible = End.IsVisible = NoticeBanner.IsVisible = false;
        _tickets?.Dispose();
        _tickets = null;
        Page.Content = null;
        Welcome.IsVisible = true;
        await CancelAsync();
        if (_context != _home) await UseAsync(_home);
        ShowWelcome();
        await ShowPostersAsync();
    }

    /// <summary>The order cannot be made here: it is given back, and the programme says why.</summary>
    private async Task LeaveAsync(string message)
    {
        await CancelAsync();
        ShowTickets();
        Tell(message);
    }

    private async Task CancelAsync()
    {
        try
        {
            await _core.LeaveAsync();
        }
        catch (RpcException ex)
        {
            // The post drops an unpaid sale by itself after its delay, seats included. A payment without an answer stays.
            Screen.Report(ex);
            if (!Cart.HoldsMoney) Cart.Forget();
        }
    }

    /// <summary>
    /// The post dropped the order after its delay: the purchase starts again. Or it recorded the sale whose answer was lost: the
    /// customer is thanked.
    /// </summary>
    private void OnCartChanged() => Dispatcher.UIThread.Post(() =>
    {
        if (_busy || End.IsVisible || Page.Content is not OrderPage || Cart.HasCart) return;
        if (Cart.LastSale is { } sold)
        {
            _ = ThankAsync(sold);
            return;
        }
        ShowTickets();
        Tell(L("La commande a expiré : ses sièges sont libérés.", "The order has expired: its seats are free again."));
    });

    // ---- Language, notices, time ------------------------------------------------------------------------------------------

    private async void OnLanguage(object? sender, RoutedEventArgs e) => await OnceAsync(async () =>
    {
        await CancelAsync();
        await UseAsync(new PosContext(_context.Lang.IsEnglish ? Lang.French : Lang.English, Screen, Cart) { Design = _context.Design });
        ShowTickets();
    });

    private async Task UseAsync(PosContext context)
    {
        _context = context;
        ShowTexts();
        try
        {
            await _core.UseLanguageAsync(context.Lang);
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
    }

    private void ShowTexts()
    {
        LanguageButton.Content = L("English", "Français");
        RestartText.Text = L("Recommencer", "Start over");
        TerminalDemo.Text = L("Démonstration : aucune carte n'est débitée.", "Demo: no card is charged.");
        StillThereTitle.Text = L("Êtes-vous toujours là ?", "Are you still there?");
        StillThereText.Text = L("Touchez l'écran pour continuer votre achat.", "Touch the screen to go on with your purchase.");
    }

    private void Tell(string message)
    {
        NoticeText.Text = message;
        NoticeBanner.IsVisible = true;
    }

    private void Touched()
    {
        _touched = Environment.TickCount64;
        StillThere.IsVisible = NoticeBanner.IsVisible = false;
    }

    private async Task TickAsync()
    {
        if (Welcome.IsVisible)
        {
            ShowWelcome();
            // The customer is gone, their payment still has no answer: it is asked for until the post gives it.
            if (Cart.PaymentUnanswered && Environment.TickCount64 - _touched >= OpenRetry.TotalMilliseconds) await OnceAsync(CancelAsync);
            return;
        }
        if (_busy)
        {
            _touched = Environment.TickCount64;
            return;
        }
        TimeSpan idle = TimeSpan.FromMilliseconds(Environment.TickCount64 - _touched);
        TimeSpan leave = End.IsVisible ? ThanksFor : IdleAfter + StillThereFor;
        if (idle >= leave)
        {
            await OnceAsync(ResetAsync);
            return;
        }
        StillThere.IsVisible = !End.IsVisible && idle >= IdleAfter;
        StillThereCount.Text = _context.Lang.Count((int)Math.Ceiling((leave - idle).TotalSeconds));
    }

    /// <summary>One gesture at a time: a second touch during the first changes nothing. A refusal is told.</summary>
    private async Task OnceAsync(Func<Task> gesture)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await gesture();
        }
        catch (RpcException ex)
        {
            Tell(Screen.Explain(ex));
        }
        finally
        {
            _busy = false;
            _touched = Environment.TickCount64;
        }
    }
}
