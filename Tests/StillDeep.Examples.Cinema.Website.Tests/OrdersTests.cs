using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StillDeep.Examples.Cinema.Website.Site;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Website.Tests;

/// <summary>
/// Orders of the website (<see cref="Orders"/>) on a simulated link: one cart per order, one call per tier with its seats,
/// lines and amounts read from the engine in both languages, a refusal that gives the seats back, a card charged once
/// whatever happens to the answers. No page is rendered.
/// </summary>
public sealed class OrdersTests : IAsyncLifetime
{
    private static readonly TestCard Visa = new("Marie Tremblay", "4242 4242 4242 4242", "12/40", "123", new DateTime(2026, 11, 13, 12, 0, 0, DateTimeKind.Utc));
    private static readonly EventSchedule Showing = new() { EventId = "7", ScheduleId = "70", StartsAt = Timestamp.FromDateTime(new DateTime(2027, 1, 9, 0, 30, 0, DateTimeKind.Utc)) };
    private static readonly TicketingShowingSection Numbered = new() { SectionId = "3", Assigned = true };

    private readonly FakeLink _link = Site();
    private readonly SteppedClock _clock = new();
    private readonly ShowPost _post = new(Options.Create(new SiteOptions()), NullLogger<ShowPost>.Instance);
    private Orders _orders = null!;

    public async Task InitializeAsync()
    {
        CultureInfo.CurrentUICulture = SiteLanguage.French;
        await _post.OpenContractAsync(_link, CancellationToken.None);
        _orders = new Orders(_post, Options.Create(new SiteOptions()), _clock, NullLogger<Orders>.Instance);
    }

    public async Task DisposeAsync()
    {
        _orders.Dispose();
        await _post.StopAsync(CancellationToken.None);
        _post.Dispose();
    }

    private static Money Cents(long cents) => new() { Cents = cents, CurrencyCode = "CAD" };

    private static RpcException Refused(string code) => new(new Status(StatusCode.FailedPrecondition, code), new Metadata { { Refusal.FailureCodeTrailer, code } });

    private static RpcException LinkDown() => new(new Status(StatusCode.Unavailable, "Link down."));

    private static Cart Tickets(string locale = "") => new()
    {
        CartId = "c1",
        Status = CartStatus.Open,
        GrandTotal = Cents(4599),
        Lines = { new CartLine { LineId = "l1", DisplayName = locale == "en-CA" ? "Adult ticket" : "Billet adulte" } },
    };

    private static Transaction Sale(string number) => new() { TransactionId = "s1", ReceiptNumber = number };

    private static FakeLink Site() => new FakeLink().OnStoreTime()
        .Reply<HostListRefusalTextsRequest, HostListRefusalTextsResponse>(request => new HostListRefusalTextsResponse { Locale = request.Locale, Version = "1" })
        .Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = HostLinkState.Online })
        .Reply<GetPostConfigRequest, PostConfig>(_ => new PostConfig { OrderHoldMinutes = 10, PaymentMethods = { new PaymentMethodInfo { Code = new SiteOptions().PaymentMethodCode } } })
        .Reply<CreateCartRequest, CartResponse>(_ => new CartResponse { Cart = Tickets() })
        .Reply<TicketingAddTicketsRequest, CartResponse>(_ => new CartResponse { Cart = Tickets() })
        .Reply<GetCartRequest, CartResponse>("GetCart", request => new CartResponse { Cart = Tickets(request.Locale) })
        .Reply<GetCartRequest, SaleCancelResponse>("CancelSale", _ => new SaleCancelResponse { Cancelled = true })
        .Reply<GetCartRequest, CartResponse>("CancelPayment", _ => new CartResponse { Cart = Tickets() })
        .Reply<BeginPaymentRequest, CartResponse>(_ => new CartResponse { Cart = Tickets() })
        .Reply<SelectPaymentMethodRequest, CartResponse>(_ => new CartResponse { Cart = Tickets() })
        .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment(), Transaction = Sale("RE1") });

    private Task<OrderOutcome> OpenAsync(TicketWish? wish = null, string address = "192.0.2.1", Guid? former = null)
        => _orders.OpenAsync(wish ?? Wish(), address, former, CancellationToken.None);

    private static TicketWish Wish(params string[] seats)
        => new(Showing, seats.Length > 0 ? Numbered : null, new Dictionary<string, int> { ["adult"] = 2, ["child"] = 1, ["senior"] = 0 }, seats);

    private async Task<Order> HeldAsync() => Assert.IsType<Order>((await OpenAsync()).Order);

    private Task<OrderOutcome> PayAsync(Order order) => _orders.PayAsync(order.Token, Visa, CancellationToken.None);

    [Fact]
    public async Task Each_tier_takes_its_own_seats_and_the_engine_names_the_lines_in_both_languagesAsync()
    {
        Order order = Assert.IsType<Order>((await OpenAsync(Wish("A1", "A2", "A3"))).Order);

        IReadOnlyList<TicketingAddTicketsRequest> added = _link.Requests<TicketingAddTicketsRequest>();
        Assert.Equal(["adult", "child"], added.Select(a => a.TierId));
        Assert.Equal(["A1", "A2"], added[0].SeatIds);
        Assert.Equal(["A3"], added[1].SeatIds);
        Assert.All(added, a => Assert.Equal(("c1", "7", "70", "3"), (a.CartId, a.EventId, a.ScheduleId, a.SectionId)));
        Assert.Equal("Billet adulte", order.Cart.Lines[0].DisplayName);
        CultureInfo.CurrentUICulture = SiteLanguage.English;
        Assert.Equal("Adult ticket", order.Cart.Lines[0].DisplayName);
        Assert.Equal(4599, order.Cart.GrandTotal.Cents);
    }

    [Fact]
    public async Task Refused_tickets_give_their_code_and_their_seats_backAsync()
    {
        _link.Reply<TicketingAddTicketsRequest, CartResponse>(_ => throw Refused("seat_taken"));

        OrderOutcome outcome = await OpenAsync();

        Assert.Null(outcome.Order);
        Assert.Equal("seat_taken", outcome.Refused);
        Assert.Equal("CancelSale", _link.Methods()[^1]);
    }

    [Fact]
    public async Task A_seat_is_asked_for_each_ticket_of_a_numbered_sectionAsync()
    {
        Assert.Equal("seats_mismatch", (await OpenAsync(Wish("A1"))).Refused);
        Assert.Equal("ticket_count", (await OpenAsync(new TicketWish(Showing, null, new Dictionary<string, int>(), []))).Refused);
        Assert.Empty(_link.Requests<CreateCartRequest>());
    }

    /// <summary>Nobody signs in: one address holds only so many unpaid orders, and a new one from the same browser replaces its former.</summary>
    [Fact]
    public async Task An_address_holds_few_unpaid_ordersAsync()
    {
        Order first = await HeldAsync();
        await HeldAsync();
        await HeldAsync();

        Assert.Equal("orders_per_address", (await OpenAsync()).Refused);
        Assert.NotNull((await OpenAsync(address: "192.0.2.2")).Order);
        Assert.NotNull((await OpenAsync(former: first.Token)).Order);
        Assert.Equal(OrderState.Cancelled, first.State);
    }

    [Fact]
    public async Task A_paid_order_is_paid_once_and_gives_its_ticketsAsync()
    {
        _link.Reply<EmitReceiptRequest, ReceiptRenderResult>(_ => new ReceiptRenderResult { ContentBytes = ByteString.CopyFromUtf8("%PDF") });
        Order order = await HeldAsync();
        Assert.Null(await _orders.TicketsAsync(order.Token, CancellationToken.None));

        await PayAsync(order);
        OrderOutcome again = await PayAsync(order);

        Assert.Same(order, again.Order);
        Assert.Equal((OrderState.Paid, "RE1", "4242"), (order.State, order.InvoiceNumber, order.CardLastFour));
        ProcessPaymentRequest payment = Assert.Single(_link.Requests<ProcessPaymentRequest>());
        Assert.True(payment.FinalizeWhenPaid);
        Assert.NotEmpty(payment.IdempotencyKey);
        Assert.NotNull(await _orders.TicketsAsync(order.Token, CancellationToken.None));
        EmitReceiptRequest printed = Assert.Single(_link.Requests<EmitReceiptRequest>());
        Assert.Equal(("s1", ReceiptChannel.None, ReceiptFormat.TicketThermal), (printed.TransactionId, printed.Channel, printed.Format));
        Assert.Equal(SiteLanguage.Tag, printed.Locale);
    }

    /// <summary>The answer is lost and nobody knows yet: the seats stay held, and paying again sends the same payment.</summary>
    [Fact]
    public async Task A_payment_without_an_answer_is_sent_again_as_it_wasAsync()
    {
        int calls = 0;
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => ++calls == 1 ? throw LinkDown() : new PaymentResponse { Payment = new Payment(), Transaction = Sale("RE2") })
            .Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(_ => throw LinkDown());
        Order order = await HeldAsync();

        Assert.Equal("sale_unconfirmed", (await PayAsync(order)).Refused);
        await _orders.CancelAsync(order.Token);
        Assert.Equal(OrderState.Held, order.State);
        _clock.Now += TimeSpan.FromHours(1);
        await PayAsync(order);

        Assert.Equal((OrderState.Paid, "RE2"), (order.State, order.InvoiceNumber));
        Assert.Single(_link.Requests<ProcessPaymentRequest>().Distinct());
    }

    [Fact]
    public async Task A_sale_recorded_without_an_answer_is_foundAsync()
    {
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => throw Refused("sale_unconfirmed"))
            .Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(_ => new HistoryDocumentOutcome { State = HistoryDocumentState.Recorded, Transaction = Sale("RE3") });
        Order order = await HeldAsync();

        await PayAsync(order);

        Assert.Equal((OrderState.Paid, "RE3"), (order.State, order.InvoiceNumber));
    }

    [Fact]
    public async Task A_refused_payment_leaves_the_seats_held_for_another_cardAsync()
    {
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => throw Refused("payment_declined"));
        Order order = await HeldAsync();

        Assert.Equal("payment_declined", (await PayAsync(order)).Refused);
        Assert.Equal("card_number_invalid", (await _orders.PayAsync(order.Token, Visa with { Number = "4242" }, CancellationToken.None)).Refused);

        Assert.Contains("CancelPayment", _link.Methods());
        Assert.True(_orders.IsHeld(order));
        Assert.Null(order.Payment);
    }

    /// <summary>The post says how long an order is held (<c>PostConfig.order_hold_minutes</c>); after it, nothing is charged.</summary>
    [Fact]
    public async Task An_order_past_its_hold_is_not_chargedAsync()
    {
        Order order = await HeldAsync();
        Assert.Equal(_clock.Now.UtcDateTime.AddMinutes(10), order.HeldUntil);
        _clock.Now += TimeSpan.FromMinutes(11);

        Assert.Equal("order_expired", (await PayAsync(order)).Refused);
        Assert.Empty(_link.Requests<ProcessPaymentRequest>());
    }

    /// <summary>Requests sent together count each other: the limit of an address holds before any of them has its seats.</summary>
    [Fact]
    public async Task Orders_opened_together_do_not_pass_the_limitAsync()
    {
        TaskCompletionSource answers = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _link.Held = answers.Task;
        Task<OrderOutcome>[] opening = [.. Enumerable.Range(0, 6).Select(_ => OpenAsync())];
        answers.SetResult();
        OrderOutcome[] outcomes = await Task.WhenAll(opening);

        Assert.Equal(new SiteOptions().OpenOrdersPerAddress, outcomes.Count(o => o.Order is not null));
        Assert.All(outcomes.Where(o => o.Order is null), o => Assert.Equal("orders_per_address", o.Refused));
    }

    /// <summary>An order that could not be opened leaves its place in the limit.</summary>
    [Fact]
    public async Task A_refused_order_does_not_count_in_the_limitAsync()
    {
        _link.Reply<TicketingAddTicketsRequest, CartResponse>(_ => throw Refused("seat_taken"));
        for (int i = 0; i < 5; i++) Assert.Equal("seat_taken", (await OpenAsync()).Refused);
        _link.Reply<TicketingAddTicketsRequest, CartResponse>(_ => new CartResponse { Cart = Tickets() });

        Assert.NotNull((await OpenAsync()).Order);
    }

    /// <summary>The payment is taken but the sale not recorded in the same call: it is completed, the card is not charged again.</summary>
    [Fact]
    public async Task A_payment_taken_without_its_sale_is_completedAsync()
    {
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment() })
            .Reply<FinalizeRequest, TransactionResponse>(_ => new TransactionResponse { Transaction = Sale("RE4") });
        Order order = await HeldAsync();

        await PayAsync(order);

        Assert.Equal((OrderState.Paid, "RE4"), (order.State, order.InvoiceNumber));
        Assert.DoesNotContain("CancelPayment", _link.Methods());
    }

    /// <summary>The server does not answer the closing: the payment is kept, and the next try sends the same payment and the same closing.</summary>
    [Theory]
    [InlineData(HistoryDocumentState.NotRecorded)]
    [InlineData(HistoryDocumentState.Unspecified)]
    public async Task A_payment_taken_is_kept_until_its_sale_is_recordedAsync(HistoryDocumentState fate)
    {
        int closings = 0;
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment() })
            .Reply<FinalizeRequest, TransactionResponse>(_ => ++closings == 1 ? throw Refused("server_unreachable") : new TransactionResponse { Transaction = Sale("RE5") })
            .Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(_ => new HistoryDocumentOutcome { State = fate });
        Order order = await HeldAsync();

        Assert.Equal("sale_unconfirmed", (await PayAsync(order)).Refused);
        Assert.NotNull(order.Payment);
        await PayAsync(order);

        Assert.Equal((OrderState.Paid, "RE5"), (order.State, order.InvoiceNumber));
        Assert.Single(_link.Requests<ProcessPaymentRequest>().Distinct());
        Assert.Single(_link.Requests<FinalizeRequest>().Distinct());
        Assert.DoesNotContain("CancelPayment", _link.Methods());
    }

    /// <summary>The visitor gives up after a payment that recorded nothing: the sale leaves payment, then its seats go back.</summary>
    [Fact]
    public async Task An_order_given_up_after_a_lost_payment_leaves_payment_firstAsync()
    {
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => throw LinkDown())
            .Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(_ => throw LinkDown());
        Order order = await HeldAsync();
        await PayAsync(order);
        _link.Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(_ => new HistoryDocumentOutcome { State = HistoryDocumentState.NotRecorded });

        await _orders.CancelAsync(order.Token);

        Assert.Equal(OrderState.Cancelled, order.State);
        Assert.Equal(["CancelPayment", "CancelSale"], _link.Methods().TakeLast(2));
    }

    /// <summary>
    /// The engine does not confirm the cancellation (no answer, or an extension keeps the sale): the seats are still held, the order
    /// is not said cancelled and counts in the limit; the cancellation goes again, and a cart gone from the post ends it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_order_is_cancelled_only_when_the_engine_says_soAsync(bool answered)
    {
        Order order = await HeldAsync();
        await HeldAsync();
        await HeldAsync();
        _link.Reply<GetCartRequest, SaleCancelResponse>("CancelSale", _ => answered ? new SaleCancelResponse { Question = new Interaction { Code = "shop.why" } } : throw LinkDown());

        await _orders.CancelAsync(order.Token);

        Assert.Equal(OrderState.Held, order.State);
        Assert.False(_orders.IsHeld(order));
        Assert.Equal("order_expired", (await PayAsync(order)).Refused);
        Assert.Equal("orders_per_address", (await OpenAsync()).Refused);

        _link.Reply<GetCartRequest, SaleCancelResponse>("CancelSale", _ => throw new RpcException(new Status(StatusCode.NotFound, "Gone.")));
        await _orders.CancelAsync(order.Token);

        Assert.Equal(OrderState.Cancelled, order.State);
        Assert.NotNull((await OpenAsync()).Order);
    }

    /// <summary>An extension that asks before the closing gets no answer on the website: the payment is given up, the seats stay held.</summary>
    [Fact]
    public async Task A_question_before_the_closing_refuses_the_paymentAsync()
    {
        _link.Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment(), Question = new Interaction { Code = "loyalty.card" } });
        Order order = await HeldAsync();

        Assert.Equal("sale_refused", (await PayAsync(order)).Refused);
        Assert.Contains("CancelPayment", _link.Methods());
        Assert.Empty(_link.Requests<FinalizeRequest>());
        Assert.True(_orders.IsHeld(order));
    }

    /// <summary>This machine's clock is an hour late: the hold follows the post's clock, as the register abandons the sale by it.</summary>
    [Fact]
    public async Task The_hold_follows_the_clock_of_the_postAsync()
    {
        FakeLink link = Site().Reply<SessionClockRequest, SessionClock>(_ => new SessionClock { ZonesKnown = true, ServerZone = "America/Toronto", MachineOffsetKnown = true, MachineOffsetMs = 3_600_000 })
            .Reply<GetCartRequest, CartResponse>("GetCart", request =>
            {
                Cart cart = Tickets(request.Locale);
                cart.SaleAbandonsAt = Timestamp.FromDateTime(_clock.Now.UtcDateTime.AddMinutes(65));
                return new CartResponse { Cart = cart };
            });
        using ShowPost post = new(Options.Create(new SiteOptions()), NullLogger<ShowPost>.Instance);
        await post.OpenContractAsync(link, CancellationToken.None);
        using Orders orders = new(post, Options.Create(new SiteOptions()), _clock, NullLogger<Orders>.Instance);

        Order order = Assert.IsType<Order>((await orders.OpenAsync(Wish(), "192.0.2.1", null, CancellationToken.None)).Order);

        Assert.Equal(_clock.Now.UtcDateTime.AddMinutes(65), order.HeldUntil);
        Assert.True(orders.IsHeld(order));
        _clock.Now += TimeSpan.FromMinutes(6);
        Assert.False(orders.IsHeld(order));
        await post.StopAsync(CancellationToken.None);
    }

    private sealed class SteppedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 8, 20, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
