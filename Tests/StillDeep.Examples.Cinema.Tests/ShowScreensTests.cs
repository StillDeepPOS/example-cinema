// no-double exception (file): sizes on screen (Avalonia double API), no amount.
#pragma warning disable RS0030
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Chat;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Examples.Cinema.Shell.Views;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>
/// The posts drawn for real (Avalonia without a window system, their own fonts and colours) over a simulated link
/// (<see cref="Playhouse"/>): the tabs of each post, nothing cut on a small screen, and what each gesture asks the engine.
/// </summary>
// One Avalonia application per process at a time: the tests that draw screens run one after the other.
[Collection("Avalonia")]
public sealed class ShowScreensTests
{
    public static TheoryData<string, string, int, int, bool, bool> Screens()
    {
        TheoryData<string, string, int, int, bool, bool> data = [];
        foreach (string tab in (string[])["Billetterie", "Séances", "Clients", "Factures"])
        {
            data.Add("box-office", tab, 1024, 768, false, false);
            data.Add("box-office", tab, 1920, 1080, false, true);
        }
        data.Add("box-office", "Box office", 1280, 800, true, true);
        data.Add("box-office", "Showings", 1280, 800, true, false);
        data.Add("usher", "Contrôle", 400, 820, false, false);
        data.Add("usher", "Check", 400, 820, true, true);
        data.Add("usher", "Séances", 400, 820, false, true);
        data.Add("concession", "Casse-croûte", 1024, 768, false, false);
        data.Add("concession", "Concession", 1920, 1080, true, true);
        return data;
    }

    /// <summary>
    /// No word cut in two, no text past the edge of the window. To look at the screens: SCREENSHOTS=&lt;existing folder&gt;
    /// dotnet test --filter ShowScreens
    /// </summary>
    [Theory]
    [MemberData(nameof(Screens))]
    public async Task A_screen_fits_the_windowAsync(string post, string tab, int width, int height, bool english, bool dark)
        => await OnPostAsync(post, tab, width, height, english, dark, Playhouse.Open(), async shell =>
        {
            string look = $"{width}-{(english ? "en" : "fr")}{(dark ? "-dark" : "")}";
            Shoot(shell, $"{post}-{tab}-{look}");
            Assert.Empty(Faults(shell));
            if (tab is not ("Billetterie" or "Box office")) return;
            await OpenHallAsync(shell);
            Shoot(shell, $"{post}-hall-{look}");
            Assert.Empty(Faults(shell));
        });

    [Theory]
    [InlineData("box-office", "Billetterie", "Billetterie|Séances|Clients|Factures|Matériel")]
    [InlineData("usher", "Contrôle", "Contrôle|Séances")]
    [InlineData("concession", "Casse-croûte", "Casse-croûte|Clients|Factures|Matériel")]
    public async Task Each_post_opens_with_its_own_tabsAsync(string post, string title, string tabs)
        => await OnPostAsync(post, string.Empty, 1440, 900, false, false, Playhouse.Open(), shell =>
        {
            Assert.Equal(title, shell.Title);
            Assert.Equal(tabs.Split('|'), shell.FindControl<StackPanel>("TabBar")!.Children.OfType<Button>().Select(TextOf));
            return Task.CompletedTask;
        });

    /// <summary>
    /// The programme is what the engine still sells: asked without a start time, or the engine would also return showings that
    /// are over.
    /// </summary>
    [Fact]
    public async Task The_programme_is_never_filtered_by_the_screenAsync()
    {
        PostScreenTests.FakeLink link = Playhouse.Open();
        await OnPostAsync("box-office", "Billetterie", 1440, 900, false, false, link, _ => Task.CompletedTask);
        Assert.NotEmpty(link.Requests.OfType<GetSchedulesRequest>());
        Assert.All(link.Requests.OfType<GetSchedulesRequest>(), r => Assert.Null(r.From));
    }

    /// <summary>Two seats touched, two adults counted: the engine holds the seats, gives the price and receives one call for the tier.</summary>
    [Fact]
    public async Task Tickets_carry_the_seats_and_the_price_of_the_engineAsync()
    {
        PostScreenTests.FakeLink link = Playhouse.Open();
        await OnPostAsync("box-office", "Billetterie", 1440, 900, false, false, link, async shell =>
        {
            await OpenHallAsync(shell);
            Click(SeatOf(shell, "B-4"));
            await PostScreenTests.Eventually(() => link.Calls<HoldSeatRequest>() == 1);
            await SettleAsync(shell);
            Click(SeatOf(shell, "B-5"));
            await PostScreenTests.Eventually(() => link.Calls<HoldSeatRequest>() == 2);
            await SettleAsync(shell);
            Button add = shell.GetVisualDescendants().OfType<HallPanel>().Single().FindControl<Button>("AddButton")!;
            Assert.False(add.IsEnabled); // two seats, no ticket yet
            Click(Named(shell, "Un de plus : Adulte"));
            await SettleAsync(shell);
            Click(Named(shell, "Un de plus : Adulte"));
            await SettleAsync(shell);
            Shoot(shell, "hall-chosen");
            Assert.True(Says(shell, "96,00"));
            Click(add);
            await PostScreenTests.Eventually(() => link.Calls<TicketingAddTicketsRequest>() == 1);
        });
        TicketingAddTicketsRequest tickets = Assert.Single(link.Requests.OfType<TicketingAddTicketsRequest>());
        Assert.Equal(("31", "10", "1", 2), (tickets.ScheduleId, tickets.SectionId, tickets.TierId, tickets.Quantity));
        Assert.Equal(["204", "205"], tickets.SeatIds);
    }

    /// <summary>A seat sold, or held at another register, is never asked to the engine.</summary>
    [Fact]
    public async Task A_taken_seat_cannot_be_touchedAsync()
        => await OnPostAsync("box-office", "Billetterie", 1440, 900, false, false, Playhouse.Open(), async shell =>
        {
            await OpenHallAsync(shell);
            Assert.False(SeatOf(shell, "A-3").IsEnabled);
            Assert.False(SeatOf(shell, "A-4").IsEnabled);
            Assert.True(SeatOf(shell, "A-1").IsEnabled);
        });

    /// <summary>The hall is left without buying: the seat goes back at once, not when its hold expires.</summary>
    [Fact]
    public async Task A_seat_left_without_a_ticket_is_given_backAsync()
    {
        PostScreenTests.FakeLink link = Playhouse.Open();
        await OnPostAsync("box-office", "Billetterie", 1440, 900, false, false, link, async shell =>
        {
            await OpenHallAsync(shell);
            Click(SeatOf(shell, "C-2"));
            await PostScreenTests.Eventually(() => link.Calls<HoldSeatRequest>() == 1);
            await SettleAsync(shell);
            Click(shell.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "BackButton"));
            await PostScreenTests.Eventually(() => link.Calls<ReleaseSeatRequest>() == 1);
        });
        Assert.Equal("hold-302", Assert.Single(link.Requests.OfType<ReleaseSeatRequest>()).HoldId);
    }

    /// <summary>Tickets lost or bought online: the Invoices tab gives them again, and only for a sale that holds tickets.</summary>
    [Theory]
    [InlineData("RE40000101", true)]
    [InlineData("RE40000102", false)]
    public async Task Only_a_sale_with_tickets_offers_themAsync(string invoice, bool offered)
        => await OnPostAsync("box-office", "Factures", 1440, 900, false, false, Playhouse.Open(), async shell =>
        {
            HistoryView history = shell.GetVisualDescendants().OfType<HistoryView>().Single();
            Control row = history.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text?.Contains(invoice, StringComparison.Ordinal) == true);
            row.FindAncestorOfType<ListBoxItem>()!.IsSelected = true;
            await SettleAsync(shell);
            Assert.Equal(offered, history.FindControl<Button>("TicketsButton")!.IsVisible);
        });

    /// <summary>A search replaces the list while a detail is still being read: that detail does not come back.</summary>
    [Fact]
    public async Task A_new_search_does_not_bring_a_former_invoice_backAsync()
    {
        TaskCompletionSource read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PostScreenTests.FakeLink link = Playhouse.Open();
        await OnPostAsync("box-office", "Factures", 1440, 900, false, false, link, async shell =>
        {
            HistoryView history = shell.GetVisualDescendants().OfType<HistoryView>().Single();
            ListBox invoices = history.GetVisualDescendants().OfType<ListBox>().First(l => l.Name == "Invoices");
            link.Hold<GetTransactionRequest>(read.Task);
            invoices.SelectedIndex = 0;
            await PostScreenTests.Eventually(() => link.Calls<GetTransactionRequest>() == 1);
            Click(history.FindControl<Button>("SearchButton")!);
            await SettleAsync(shell);
            read.SetResult();
            await SettleAsync(shell);
            Assert.False(history.FindControl<Control>("Detail")!.IsVisible);
        });
    }

    /// <summary>Another customer opens: the purchases of the former one do not stay while theirs are read.</summary>
    [Fact]
    public async Task A_customer_never_shows_the_purchases_of_anotherAsync()
    {
        TaskCompletionSource read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PostScreenTests.FakeLink link = Playhouse.Open();
        await OnPostAsync("box-office", "Clients", 1440, 900, false, false, link, async shell =>
        {
            await shell.ShowCustomerAsync(Guid.Parse(Playhouse.Marie), null);
            await SettleAsync(shell);
            CustomersView customers = shell.GetVisualDescendants().OfType<CustomersView>().Single();
            ListBox purchases = customers.FindControl<ListBox>("Purchases")!;
            Assert.NotEqual(0, purchases.ItemCount);

            link.Hold<SearchTransactionsRequest>(read.Task);
            Task other = shell.ShowCustomerAsync(Guid.Parse(Playhouse.Olivier), null);
            await SettleAsync(shell);
            Assert.Equal(0, purchases.ItemCount);
            read.SetResult();
            await other;
            Assert.NotEqual(0, purchases.ItemCount);
        });
    }

    /// <summary>
    /// Another customer opens while a reservation of the first one is being cancelled: the cancellation goes to its end, and the
    /// screen keeps the reservations and the account of the customer it shows.
    /// </summary>
    [Fact]
    public async Task A_cancellation_never_writes_over_another_customerAsync()
    {
        TaskCompletionSource config = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PostScreenTests.FakeLink link = Playhouse.Open()
            .Reply<ListReservationsRequest, ListReservationsResponse>(request => new ListReservationsResponse
            {
                Items = { new Reservation { TransactionId = Playhouse.CartId, Number = request.MemberId == Playhouse.Marie ? "RV1" : "RV2", Status = "open", MemberId = request.MemberId } },
            })
            .Reply<CancelReservationRequest, ReservationCancellationResponse>(_ => new ReservationCancellationResponse { Reservation = new Reservation { Number = "RV1" } });
        await OnPostAsync("box-office", "Clients", 1440, 900, false, false, link, async shell =>
        {
            await shell.ShowCustomerAsync(Guid.Parse(Playhouse.Marie), null);
            await SettleAsync(shell);
            CustomersView customers = shell.GetVisualDescendants().OfType<CustomersView>().Single();
            ListBox reservations = customers.FindControl<ListBox>("Reservations")!;
            reservations.SelectedIndex = 0;
            link.Hold<GetPostConfigRequest>(config.Task);
            Click(customers.FindControl<Button>("CancelReservationButton")!);
            await PostScreenTests.Eventually(() => link.Calls<CancelReservationRequest>() == 1);
            await SettleAsync(shell);

            await shell.ShowCustomerAsync(Guid.Parse(Playhouse.Olivier), null);
            await SettleAsync(shell);
            config.SetResult();
            await PostScreenTests.Eventually(() => shell.OwnedWindows.Count == 1);
            await SettleAsync(shell);
            List<Button> dialog = [.. shell.OwnedWindows[0].GetVisualDescendants().OfType<Button>()];
            Click(dialog.Single(b => b.Content as string == "Client ne vient plus"));
            Click(dialog.Single(b => b.Name == "ConfirmButton"));
            await PostScreenTests.Eventually(() => link.Calls<CancelReservationRequest>() == 3);
            await SettleAsync(shell);

            Assert.Empty(shell.OwnedWindows);
            Assert.Equal("RV2", Assert.IsType<ReservationRow>(Assert.Single(reservations.Items)).Number);
        });
        Assert.Equal(Playhouse.Olivier, link.Requests.OfType<BillingGetAccountRequest>().Last().MemberId);
    }

    /// <summary>
    /// Unpaid invoices settled in cash: the engine rounds each one, so an amount typed goes as typed, even equal to the balance
    /// shown, and an empty field asks for the exact balance. The notice says what was taken.
    /// </summary>
    [Theory]
    [InlineData("10,03", 1003L)]
    [InlineData("", null)]
    public async Task Invoices_paid_in_cash_send_what_was_handed_overAsync(string typed, long? sent)
    {
        PostScreenTests.FakeLink link = Playhouse.Open()
            .Reply<GetPostConfigRequest, PostConfig>(_ => new PostConfig { PaymentMethods = { new PaymentMethodInfo { Code = "cash", DisplayName = "Comptant", IsCash = true, OfferedAtCheckout = true } } })
            .Reply<BillingGetAccountRequest, BillingAccount>(_ => new BillingAccount
            {
                HasAccount = true,
                Balance = new Money { Cents = 1003 },
                CardsBalance = new Money(),
                Invoices = { new Reservation { TransactionId = Playhouse.CartId, Number = "RV1", Status = "open", BalanceDue = new Money { Cents = 1003 } } },
            })
            .Reply<BillingQuoteSettlementRequest, BillingQuoteSettlementResponse>(_ => new BillingQuoteSettlementResponse { InvoicesDue = new Money { Cents = 1003 }, TotalDue = new Money { Cents = 1003 } })
            .Reply<BillingPaySettlementRequest, BillingPaySettlementResponse>(_ => new BillingPaySettlementResponse
            {
                PaidInvoices = { new Transaction { ReceiptNumber = "RE9", Payments = { new Payment { MethodCode = "cash", Amount = new Money { Cents = 1005 } } } } },
            });
        await OnPostAsync("box-office", "Clients", 1440, 900, false, false, link, async shell =>
        {
            await shell.ShowCustomerAsync(Guid.Parse(Playhouse.Marie), null);
            await SettleAsync(shell);
            AccountPanel account = shell.GetVisualDescendants().OfType<AccountPanel>().Single();
            if (!account.FindControl<Control>("PayBar")!.IsVisible)
            {
                account.FindControl<Panel>("Invoices")!.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked = true;
                await SettleAsync(shell);
            }
            Click(account.FindControl<Panel>("Methods")!.Children.OfType<Button>().Single());
            await PostScreenTests.Eventually(() => shell.OwnedWindows.Count == 1);
            await SettleAsync(shell);
            Window dialog = shell.OwnedWindows[0];
            Shoot(dialog, "settlement-cash");
            Assert.True(string.IsNullOrEmpty(dialog.FindControl<TextBox>("Amount")!.Text));
            dialog.FindControl<TextBox>("Amount")!.Text = typed;
            Click(dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ConfirmButton"));
            await PostScreenTests.Eventually(() => link.Calls<BillingPaySettlementRequest>() == 1);
            await SettleAsync(shell);
            Assert.True(Says(shell, "RE9 (10,05"));
        });
        Assert.Equal(sent, Assert.Single(link.Requests.OfType<BillingPaySettlementRequest>()).Amount?.Cents);
    }

    /// <summary>A reservation is confirmed at once, with its number and its balance: a slow printer hides nothing.</summary>
    [Fact]
    public async Task A_reservation_shows_before_its_receipt_is_printedAsync()
    {
        TaskCompletionSource printed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PostScreenTests.FakeLink link = Playhouse.Open()
            .Reply<PrintingSettingsRequest, PrintingSettings>(_ => new PrintingSettings { PrintsReceipts = true })
            .Reply<PrintingSalePrintsRequest, PrintingSalePrints>(_ => new PrintingSalePrints { State = PrintingState.Sent, DuplicateAvailable = true })
            .Reply<ReserveCartRequest, ReserveCartResponse>(_ => new ReserveCartResponse { Reservation = new Reservation { TransactionId = Playhouse.CartId, Number = "RV7", BalanceDue = new Money { Cents = 2500 } } });
        link.Hold<PrintingSalePrintsRequest>(printed.Task);
        await OnPostAsync("box-office", "Billetterie", 1440, 900, false, false, link, async shell =>
        {
            await shell.Cart().EnsureAsync();
            // The opening of the cart is drawn first: a second change on its way would draw the receipt by luck.
            await SettleAsync(shell);
            await shell.Cart().ReserveAsync();
            await PostScreenTests.Eventually(() => link.Calls<PrintingSalePrintsRequest>() == 1);
            await SettleAsync(shell);
            Assert.True(Says(shell, "Réservation RV7 enregistrée"));
            printed.SetResult();
        });
    }

    /// <summary>A right withdrawn during the shift closes the tab it opened: the first allowed one takes its place.</summary>
    [Fact]
    public async Task A_right_withdrawn_closes_its_tabAsync()
    {
        TaskCompletionSource withdrawn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PostScreenTests.FakeLink link = Playhouse.Open();
        SessionState fewer = Playhouse.SignedIn();
        fewer.Revision = 5;
        fewer.Permissions.Clear();
        fewer.Permissions.Add("sales.create_cart");
        link.Live(withdrawn.Task, fewer);
        await OnPostAsync("box-office", "Factures", 1440, 900, false, false, link, async shell =>
        {
            Assert.Single(shell.GetVisualDescendants().OfType<HistoryView>());
            withdrawn.SetResult();
            await SettleAsync(shell);
            await SettleAsync(shell);
            Assert.Empty(shell.GetVisualDescendants().OfType<HistoryView>());
            Assert.Single(shell.GetVisualDescendants().OfType<SaleView>(), v => v.IsVisible);
        });
    }

    /// <summary>The engine decides at the door: the screen shows its answer, and an entry is asked once per read.</summary>
    [Theory]
    [InlineData("valid", true, "Entrée admise")]
    [InlineData("not_yet", false, "Trop tôt")]
    [InlineData("already_used", false, "Billet déjà utilisé")]
    public async Task The_door_shows_the_answer_of_the_engineAsync(string result, bool admitted, string word)
    {
        PostScreenTests.FakeLink link = Playhouse.Open()
            .Reply<StayCheckTicketRequest, StayTicketCheck>(_ => new StayTicketCheck { Result = result, Admitted = admitted, ProductId = "2001", Row = "B", Seat = "4" });
        await OnPostAsync("usher", "Contrôle", 440, 820, false, false, link, async shell =>
        {
            TicketCheckView door = shell.GetVisualDescendants().OfType<TicketCheckView>().Single();
            door.FindControl<TextBox>("CodeBox")!.Text = "CODE";
            Click(door.FindControl<Button>("CheckButton")!);
            await SettleAsync(shell);
            Shoot(shell, "usher-" + result);
            Assert.True(Says(shell, word));
            Assert.True(Says(shell, "Rangée B, siège 4"));
            Assert.Equal(admitted, door.FindControl<Border>("Answer")!.Classes.Contains("yes"));
        });
        Assert.Equal("CODE", Assert.Single(link.Requests.OfType<StayCheckTicketRequest>()).Code);
    }

    /// <summary>Sign-in, shift opening and pause share this card: in the hand, it takes the width of the window instead of going past it.</summary>
    [Theory]
    [InlineData(400, 376)]
    [InlineData(480, 456)]
    [InlineData(1024, 520)]
    public async Task The_entry_card_fits_the_windowAsync(int width, int card)
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(Headless));
        await session.Dispatch(() =>
        {
            Window window = new() { Width = width, Height = 820, Content = new GateCard { Title = "StillDeep Cinema", Subtitle = "Contrôle", Content = new TextBox() } };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(card, window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Card").Bounds.Width);
            window.Close();
            return true;
        }, CancellationToken.None);
    }

    /// <summary>A dialog asks for its own right, whoever opens it: the clerk who may search customers but not edit them reads why.</summary>
    [Fact]
    public async Task A_dialog_the_employee_may_not_open_stays_closedAsync()
    {
        SessionState clerk = new()
        {
            User = new UserSummary { UserId = "12", Login = "billet1", DisplayName = "Camille Billet" },
            Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000b0001", Status = ShiftStatus.Open },
            Permissions = { "member.search" },
        };
        PostScreenTests.FakeLink link = Playhouse.Open().Reply<SessionGetRequest, SessionState>(_ => clerk);
        await OnPostAsync("box-office", string.Empty, 1024, 768, true, false, link, async shell =>
        {
            Assert.Null(await CustomerEditDialog.ShowAsync((PosContext)shell.Tag!, existing: null));
            Assert.Empty(shell.OwnedWindows);
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => t is { IsEffectivelyVisible: true, Text: "Your account has no access to this screen." });
        });
    }

    /// <summary>A report a colleague shared reads as a button; its press asks the server where it opens, and a refusal reads in the conversation.</summary>
    [Fact]
    public async Task A_shared_report_is_a_button_the_server_answersAsync()
    {
        PostScreenTests.FakeLink link = Playhouse.Open()
            .Reply<ChatGetStateRequest, ChatState>(_ => new ChatState { Presence = new ChatPresence { UserId = "12", DisplayName = "Marie T." } })
            .Reply<ChatListContactsRequest, ChatListContactsResponse>(_ => new ChatListContactsResponse { Contacts = { new ChatContact { UserId = "40", DisplayName = "Luc Roy", Initials = "LR", IsOnline = true } } })
            .Reply<ChatGetConversationRequest, ChatGetConversationResponse>(_ => new ChatGetConversationResponse
            {
                Messages = { new ChatMessage { MessageId = "m1", SenderUserId = "40", CreatedAt = new() { Seconds = 1_780_000_000 }, Reports = { new ChatReport { Title = "Sales by day", Address = "http://other-computer/reports/1" } } } },
            })
            .Reply<ChatOpenReportRequest, ChatOpenReportResponse>(_ => throw new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.NotFound, "This report is not in your conversations.")));
        await OnPostAsync("usher", string.Empty, 480, 860, true, false, link, async shell =>
        {
            Click(shell.FindControl<Button>("MessagesButton")!);
            await SettleAsync(shell);
            ListBox contacts = shell.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Contacts");
            contacts.SelectedIndex = 0;
            await SettleAsync(shell);
            Button report = shell.GetVisualDescendants().OfType<Button>().Single(b => b.DataContext is ReportRow);
            Shoot(shell, "usher-chat-report");
            Assert.Equal("Sales by day", ((Panel)report.Content!).Children.OfType<TextBlock>().Single().Text);
            Click(report);
            await SettleAsync(shell);
            Assert.Equal("http://other-computer/reports/1", Assert.Single(link.Requests.OfType<ChatOpenReportRequest>()).Address);
            Assert.Contains(shell.GetVisualDescendants().OfType<ItemsControl>().Single(i => i.Name == "Messages").ItemsSource!.Cast<Bubble>(), b => b.Failure && b.Text.Contains("not in your conversations", StringComparison.Ordinal));
        });
    }

    /// <summary>In the hand, the customers table scrolls sideways: its columns still line up from one row to the next.</summary>
    [Fact]
    public async Task The_customers_line_up_in_the_handAsync()
        => await OnPostAsync("box-office", "Clients", 480, 860, false, false, Playhouse.Open(), shell =>
        {
            ListBox members = shell.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Members");
            double[] phones = [.. members.GetVisualDescendants().OfType<TextBlock>().Where(t => Grid.GetColumn(t) == 1 && t.Text?.Length > 0).Select(t => t.TranslatePoint(default, shell)!.Value.X)];
            Assert.True(phones.Length > 1);
            Assert.Single(phones.Distinct());
            return Task.CompletedTask;
        });

    private static bool Says(MainShell shell, string text) => shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.Contains(text, StringComparison.Ordinal) == true);

    /// <summary>The hall of tonight's first show, whether the post lists its showings by day or by show.</summary>
    private static async Task OpenHallAsync(MainShell shell)
    {
        TicketPanel tickets = shell.GetVisualDescendants().OfType<TicketPanel>().Single();
        if (tickets.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("tile") && b.IsEffectivelyVisible && Holds(b, "La dernière marée", "The Last Tide")) is { } show)
        {
            Click(show);
            await SettleAsync(shell);
        }
        Click(tickets.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("showing") && b.IsEffectivelyVisible && Holds(b, "20:00", "20 h", "8:00")));
        await SettleAsync(shell);
    }

    private static bool Holds(Button button, params string[] words)
        => button.GetVisualDescendants().OfType<TextBlock>().Any(t => words.Any(w => t.Text?.Contains(w, StringComparison.Ordinal) == true));

    private static Button Named(MainShell shell, string name)
        => shell.GetVisualDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name);

    private static Button SeatOf(MainShell shell, string code)
        => shell.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("seat") && Avalonia.Automation.AutomationProperties.GetName(b)?.StartsWith($"Siège {code},", StringComparison.Ordinal) == true);

    // ---- Bench ------------------------------------------------------------------------------------------------------------

    private static async Task OnPostAsync(string post, string tab, int width, int height, bool english, bool dark, PostScreenTests.FakeLink link, Func<MainShell, Task> check)
    {
        PostDesign design = post switch
        {
            "box-office" => BoxOffice.Program.Design,
            "concession" => Concession.Program.Design,
            _ => Usher.Program.Design,
        };
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(Headless));
        await session.Dispatch(async () =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Lang lang = english ? Lang.English : Lang.French;
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions
            {
                PostLabel = "Test",
                StoreName = "StillDeep Cinema",
                Culture = lang.Culture,
                Context = SynchronizationContext.Current,
            });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            PosContext context = new(lang, screen, cart) { Design = design };
            MainShell shell = new(context) { WindowState = WindowState.Normal, Width = width, Height = height, MinWidth = 320, MinHeight = 320, Tag = context };
            shell.Show();
            Panel views = shell.FindControl<Panel>("TabViews")!;
            await PostScreenTests.Eventually(() => views.Children.Count > 0);
            if (tab.Length > 0)
            {
                Click(shell.FindControl<StackPanel>("TabBar")!.Children.OfType<Button>().Single(b => TextOf(b) == tab));
            }
            await SettleAsync(shell);
            try
            {
                await check(shell);
            }
            finally
            {
                // What is left to draw ends here: drawn after the application, it would hide why the test failed.
                shell.Close();
                await SettleAsync(shell);
            }
            return true;
        }, CancellationToken.None);
    }

    /// <summary>Readings done, tab slide over, layout up to date.</summary>
    private static async Task SettleAsync(Window window)
    {
        for (int i = 0; i < 6; i++)
        {
            await Task.Delay(60);
            Dispatcher.UIThread.RunJobs();
        }
        window.UpdateLayout();
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static Button ButtonOf(MainShell shell, string text) => shell.GetVisualDescendants().OfType<Button>().Single(b => (b.Content as string)?.Replace('\u00A0', ' ') == text);

    private static string TextOf(Button button) => button.Content as string ?? ((Panel)button.Content!).Children.OfType<TextBlock>().First().Text!;

    private static void Shoot(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("SCREENSHOTS") is { Length: > 0 } folder) window.CaptureRenderedFrame()?.Save(Path.Combine(folder, name.Replace(' ', '-') + ".png"));
    }

    private static List<string> Faults(MainShell shell)
    {
        List<string> faults = [];
        foreach (TextBlock text in shell.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)))
        {
            foreach (TextLine line in text.TextLayout.TextLines.SkipLast(1))
            {
                int end = line.FirstTextSourceIndex + line.Length;
                if (!char.IsWhiteSpace(text.Text![end - 1]) && text.Text[end - 1] is not ('-' or '\u200B')) faults.Add($"cut inside a word: {text.Text}");
            }
            // What scrolls sideways goes past the window on purpose.
            if (text.GetVisualAncestors().OfType<ScrollViewer>().Any(s => s.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled)) continue;
            double right = text.TranslatePoint(new Point(text.Bounds.Width, 0), shell)!.Value.X;
            if (right > shell.Bounds.Width) faults.Add($"past the edge: {text.Text}");
        }
        return faults;
    }

    public static class Headless
    {
        public static AppBuilder BuildAvaloniaApp()
            => ShowApp.Configure(Lang.French, BoxOffice.Program.Design).UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

/// <summary>What a post window was opened with.</summary>
internal static class ShellBench
{
    public static SaleCart Cart(this MainShell shell) => ((PosContext)shell.Tag!).Cart;

    public static StillDeep.Intelligence.Client.IntelligenceClient Client(this MainShell shell) => ((PosContext)shell.Tag!).Screen.Client;
}
