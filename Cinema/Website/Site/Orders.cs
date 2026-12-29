using System.Collections.Concurrent;
using Grpc.Core;
using Microsoft.Extensions.Options;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Hosting;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>What the visitor chose for a showing: tickets by tier, and one seat per ticket in a numbered section.</summary>
internal sealed record TicketWish(EventSchedule Showing, TicketingShowingSection? Section, IReadOnlyDictionary<string, int> Tickets, IReadOnlyList<string> Seats);

internal enum OrderState
{
    Held,
    Paid,
    Cancelled,
}

/// <summary>
/// A visitor's order: a cart of the contract whose tickets hold their seats on the server until <see cref="HeldUntil"/>.
/// Lines, taxes and total are the engine's, read once in each language.
/// </summary>
internal sealed class Order(Guid token, string scheduleId, string address, DateTime heldUntil, Cart french, Cart english)
{
    public Guid Token { get; } = token;

    public string ScheduleId { get; } = scheduleId;

    /// <summary>Network address that opened it, counted in the limit of unpaid orders.</summary>
    public string Address { get; } = address;

    public DateTime HeldUntil { get; } = heldUntil;

    public string CartId => french.CartId;

    /// <summary>The cart in the page's language: lines, show, hall, taxes, total.</summary>
    public Cart Cart => SiteLanguage.IsEnglish ? english : french;

    public OrderState State { get; set; } = OrderState.Held;

    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>The recorded sale (<c>Transaction.transaction_id</c>), whose tickets the visitor downloads.</summary>
    public string SaleId { get; set; } = string.Empty;

    public DateTime FinishedAt { get; set; }

    /// <summary>
    /// The payment sent, kept until the sale is recorded or refused: it goes again as it was (same key, same approval), so the
    /// engine gives its first answer and never charges twice.
    /// </summary>
    public ProcessPaymentRequest? Payment { get; set; }

    /// <summary>The payment is taken but the sale not recorded yet: the card is never charged again, the sale is completed.</summary>
    public bool Captured { get; set; }

    /// <summary>Key of the closing, the same for each try: the sale is recorded once.</summary>
    public string ClosingKey { get; } = Guid.NewGuid().ToString("D");

    /// <summary>Last four digits of the card that paid.</summary>
    public string CardLastFour => Payment is { Reference.Length: > 4 } sent ? sent.Reference[^4..] : string.Empty;

    /// <summary>
    /// Given up by its visitor or out of time, while the engine has not confirmed the cancellation: it is no longer paid, but its
    /// seats are still held, so it still counts and the cancellation goes again.
    /// </summary>
    public bool GivenUp { get; set; }

    /// <summary>One gesture at a time on the order.</summary>
    public SemaphoreSlim Gate { get; } = new(1, 1);
}

/// <summary>The order, or the refusal: its code, and its text when the post wrote it in the page's language.</summary>
internal sealed record OrderOutcome(Order? Order, string? Refused = null, string? Said = null);

/// <summary>
/// The website's orders, through the contract of its post: a cart created just before its tickets
/// (<c>SalesService.CreateCart</c>, then <c>AddTickets</c>, one call per tier), paid by card, recorded by the engine. The
/// engine checks showing, grid, section and seats, and holds the seats. An order not paid in time is cancelled and its seats
/// go back to the hall. Nothing is charged: see <see cref="TestCard"/>.
/// </summary>
internal sealed partial class Orders(ShowPost post, IOptions<SiteOptions> options, TimeProvider clock, ILogger<Orders> log) : ResilientBackgroundService
{
    /// <summary>Tickets of one order.</summary>
    public const int MaxTickets = 10;
    private static readonly TimeSpan KeepFinished = TimeSpan.FromHours(2);
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(15);
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();
    private readonly Lock _slots = new();
    private readonly Dictionary<string, int> _opening = [];

    /// <summary>The instant at the post's clock, never this machine's alone: holds end when the register says so.</summary>
    private DateTime Now => post.Contract?.UtcNow(clock) ?? clock.GetUtcNow().UtcDateTime;

    public Order? Find(Guid token) => _orders.GetValueOrDefault(token);

    /// <summary>The order can still be paid.</summary>
    public bool IsHeld(Order order) => order.State == OrderState.Held && !order.GivenUp && Now <= order.HeldUntil;

    /// <summary>Opens the order and holds its seats. The one the browser held (<paramref name="former"/>) is given back first.</summary>
    public async Task<OrderOutcome> OpenAsync(TicketWish wish, string address, Guid? former, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(wish);
        if (post.Contract is not { IsOpen: true } contract) return new OrderOutcome(null, "store_closed");
        int count = wish.Tickets.Values.Sum();
        if (count is < 1 or > MaxTickets || wish.Tickets.Values.Any(q => q < 0)) return new OrderOutcome(null, "ticket_count");
        if (wish.Section is { Assigned: true } && wish.Seats.Count != count) return new OrderOutcome(null, "seats_mismatch");
        if (former is { } token) await CancelAsync(token).ConfigureAwait(false);
        if (!TakeSlot(address)) return new OrderOutcome(null, "orders_per_address");
        try
        {
            return await HoldAsync(contract, wish, address, count, ct).ConfigureAwait(false);
        }
        finally
        {
            FreeSlot(address);
        }
    }

    /// <summary>Orders being opened count too: many requests at once do not pass the limit of an address together.</summary>
    private bool TakeSlot(string address)
    {
        lock (_slots)
        {
            int opening = _opening.GetValueOrDefault(address);
            if (opening + _orders.Values.Count(o => o.State == OrderState.Held && o.Address == address) >= options.Value.OpenOrdersPerAddress) return false;
            _opening[address] = opening + 1;
            return true;
        }
    }

    private void FreeSlot(string address)
    {
        lock (_slots)
        {
            if (_opening[address] == 1) _opening.Remove(address);
            else _opening[address]--;
        }
    }

    /// <summary>The cart and its tickets, seats held by the server; a refusal gives back what was taken.</summary>
    private async Task<OrderOutcome> HoldAsync(SiteContract contract, TicketWish wish, string address, int count, CancellationToken ct)
    {
        IntelligenceClient client = contract.Page.Client;
        string? cartId = null;
        try
        {
            CartResponse opened = Answered(await client.Sales.CreateCartAsync(new CreateCartRequest(), cancellationToken: ct).ResponseAsync.ConfigureAwait(false));
            cartId = opened.Cart.CartId;
            int seated = 0;
            foreach ((string tierId, int quantity) in wish.Tickets.Where(t => t.Value > 0))
            {
                TicketingAddTicketsRequest add = new()
                {
                    CartId = cartId,
                    EventId = wish.Showing.EventId,
                    ScheduleId = wish.Showing.ScheduleId,
                    StartsAt = wish.Showing.StartsAt,
                    SectionId = wish.Section?.SectionId ?? string.Empty,
                    TierId = tierId,
                    Quantity = quantity,
                    SeatIds = { wish.Seats.Skip(seated).Take(quantity) },
                };
                seated += add.SeatIds.Count;
                Answered(await client.Sales.AddTicketsAsync(add, cancellationToken: ct).ResponseAsync.ConfigureAwait(false));
            }
            Cart french = await CartInAsync(contract.French, cartId, ct).ConfigureAwait(false);
            Cart english = await CartInAsync(contract.English, cartId, ct).ConfigureAwait(false);
            PostConfig config = await client.Config.GetPostConfigAsync(new GetPostConfigRequest(), cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
            Order order = new(Guid.NewGuid(), wish.Showing.ScheduleId, address, HeldUntil(config, french), french, english);
            _orders[order.Token] = order;
            cartId = null;
            LogHeld(log, order.Token, count);
            return new OrderOutcome(order);
        }
        catch (RefusedByExtension)
        {
            return new OrderOutcome(null, "sale_refused");
        }
        catch (RpcException ex)
        {
            return Refused(contract, ex);
        }
        finally
        {
            if (cartId is not null) await CancelCartAsync(client, cartId).ConfigureAwait(false);
        }
    }

    /// <summary>Pays the order with the typed card and records the sale. Sent twice, it returns the order already paid.</summary>
    public async Task<OrderOutcome> PayAsync(Guid token, TestCard card, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (Find(token) is not { } order) return new OrderOutcome(null, "order_unknown");
        if (post.Contract is not { IsLinked: true } contract) return new OrderOutcome(null, "store_closed");
        await order.Gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (order.State == OrderState.Paid) return new OrderOutcome(order);
            // A payment already sent is followed to its end, even past the hold: it may be recorded.
            if (order.Payment is null)
            {
                if (!IsHeld(order)) return new OrderOutcome(null, "order_expired");
                if (card.Problem() is { } problem) return new OrderOutcome(null, problem);
                order.Payment = await PrepareAsync(contract.Page.Client, order, card, ct).ConfigureAwait(false);
                if (order.Payment is null) return new OrderOutcome(null, "payment_method_missing");
            }
            if (await RecordAsync(contract.Page.Client, order, order.Payment).ConfigureAwait(false) is { } sale)
            {
                Paid(order, sale);
                return new OrderOutcome(order);
            }
            await LeavePaymentAsync(contract, order).ConfigureAwait(false);
            return new OrderOutcome(null, "sale_refused");
        }
        catch (RpcException ex)
        {
            Refusal refusal = Refusal.Of(ex);
            if (order.Payment is not null && (refusal.LinkDown || refusal.Code is "sale_unconfirmed" or "server_unreachable" || ex.StatusCode == StatusCode.NotFound))
            {
                // The answer was lost: only the post knows if the sale is recorded.
                OrderOutcome settled = await SettleAsync(contract, order).ConfigureAwait(false);
                if (settled.Refused != "sale_refused") return settled;
                // Taken but not recorded: the payment is kept, the next try completes the sale.
                if (order.Captured) return new OrderOutcome(null, "sale_unconfirmed");
                await LeavePaymentAsync(contract, order).ConfigureAwait(false);
                return settled;
            }
            await LeavePaymentAsync(contract, order).ConfigureAwait(false);
            return Refused(contract, ex);
        }
        finally
        {
            order.Gate.Release();
        }
    }

    /// <summary>
    /// Takes the payment and records the sale; null when an extension stops it (nobody answers its question on the website). A
    /// payment taken whose closing did not happen (server unreachable, closing refused) is completed by
    /// <c>FinalizeTransaction</c>, or the refusal says why. A visitor who leaves does not cut these calls.
    /// </summary>
    private static async Task<Transaction?> RecordAsync(IntelligenceClient client, Order order, ProcessPaymentRequest payment)
    {
        PaymentResponse paid = await client.Sales.ProcessPaymentAsync(payment).ResponseAsync.ConfigureAwait(false);
        if (paid.Transaction is not null || paid.Payment is null || paid.Question is not null) return paid.Transaction;
        order.Captured = true;
        return (await client.Sales.FinalizeTransactionAsync(new FinalizeRequest { CartId = order.CartId, IdempotencyKey = order.ClosingKey })
            .ResponseAsync.ConfigureAwait(false)).Transaction;
    }

    /// <summary>
    /// The tickets of a paid order, as the engine draws them: a PDF with one code per person, read at the door. Null for an
    /// order not paid, or when the post cannot answer.
    /// </summary>
    public async Task<byte[]?> TicketsAsync(Guid token, CancellationToken ct)
    {
        if (Find(token) is not { State: OrderState.Paid } order || post.Contract is not { } contract) return null;
        try
        {
            ReceiptRenderResult tickets = await contract.Page.Client.Receipt.EmitReceiptAsync(
                new EmitReceiptRequest { TransactionId = order.SaleId, Channel = ReceiptChannel.None, Format = ReceiptFormat.TicketThermal, Locale = SiteLanguage.Tag },
                cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
            return tickets.ContentBytes.ToByteArray();
        }
        catch (RpcException ex)
        {
            LogRefused(log, Refusal.Of(ex).Code);
            return null;
        }
    }

    /// <summary>
    /// The visitor gives up, or the time is over: the sale is cancelled, its seats go back. A payment sent is settled first. The
    /// order is cancelled only when the engine says so; otherwise <see cref="RunAsync"/> asks again.
    /// </summary>
    public async Task CancelAsync(Guid token)
    {
        if (Find(token) is not { } order || post.Contract is not { } contract) return;
        await order.Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (order.State != OrderState.Held) return;
            if (order.Payment is not null && (await SettleAsync(contract, order).ConfigureAwait(false)).Refused == "sale_unconfirmed") return;
            if (order.State != OrderState.Held) return;
            if (order.Payment is not null || order.GivenUp) await LeavePaymentAsync(contract, order).ConfigureAwait(false);
            order.GivenUp = true;
            if (await CancelCartAsync(contract.Page.Client, order.CartId).ConfigureAwait(false)) Finish(order, OrderState.Cancelled);
        }
        finally
        {
            order.Gate.Release();
        }
    }

    protected override ILogger LoopLogger => log;

    /// <summary>Cancels the orders not paid in time and forgets those finished two hours ago.</summary>
    protected override async Task RunAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Tick);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            foreach (Order order in _orders.Values)
            {
                if (order.State != OrderState.Held && Now - order.FinishedAt > KeepFinished) _orders.TryRemove(order.Token, out _);
                else if (order.State == OrderState.Held && !IsHeld(order)) await CancelAsync(order.Token).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// The post's own hold of a website order (<c>PostConfig.order_hold_minutes</c>), never later than the hour it abandons the
    /// sale (<c>Cart.sale_abandons_at</c>).
    /// </summary>
    private DateTime HeldUntil(PostConfig config, Cart cart)
    {
        DateTime? abandons = cart.SaleAbandonsAt?.ToDateTime();
        DateTime? held = config.OrderHoldMinutes > 0 ? Now.AddMinutes(config.OrderHoldMinutes) : null;
        return abandons is null || held < abandons ? held ?? Now.AddMinutes(10) : abandons.Value;
    }

    /// <summary>The cart in the language of <paramref name="page"/>: tickets, show and hall named again by the engine.</summary>
    private static async Task<Cart> CartInAsync(PageContract page, string cartId, CancellationToken ct)
        => (await page.Client.Sales.GetCartAsync(new GetCartRequest { CartId = cartId, Locale = page.Culture.Name }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false)).Cart;

    /// <summary>The sale goes to payment by card; null when the post does not take the website's card.</summary>
    private async Task<ProcessPaymentRequest?> PrepareAsync(IntelligenceClient client, Order order, TestCard card, CancellationToken ct)
    {
        string method = options.Value.PaymentMethodCode;
        PostConfig config = await client.Config.GetPostConfigAsync(new GetPostConfigRequest(), cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
        if (config.PaymentMethods.All(m => m.Code != method)) return null;
        await client.Sales.BeginPaymentAsync(new BeginPaymentRequest { CartId = order.CartId }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
        await client.Sales.SelectPaymentMethodAsync(new SelectPaymentMethodRequest { CartId = order.CartId, MethodCode = method }, cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
        // No amount: the whole balance; the paid sale is recorded in the same call.
        return new ProcessPaymentRequest
        {
            CartId = order.CartId,
            MethodCode = method,
            Reference = card.Approve(),
            IdempotencyKey = Guid.NewGuid().ToString("D"),
            FinalizeWhenPaid = true,
        };
    }

    /// <summary>
    /// What became of a payment without an answer (<c>HistoryRecoveryService.GetDocumentOutcome</c>): recorded, the order is paid;
    /// not recorded, <c>sale_refused</c>; still unknown, <c>sale_unconfirmed</c>.
    /// </summary>
    private async Task<OrderOutcome> SettleAsync(SiteContract contract, Order order)
    {
        try
        {
            HistoryDocumentOutcome outcome = await contract.Page.Client.HistoryRecovery
                .GetDocumentOutcomeAsync(new HistoryDocumentOutcomeRequest { DocumentId = order.CartId }).ResponseAsync.ConfigureAwait(false);
            if (outcome is { State: HistoryDocumentState.Recorded, Transaction: { } sale })
            {
                Paid(order, sale);
                return new OrderOutcome(order);
            }
            if (outcome.State != HistoryDocumentState.NotRecorded) return new OrderOutcome(null, "sale_unconfirmed");
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            // Neither recorded nor kept by the post: no sale was made of this cart.
        }
        catch (RpcException)
        {
            return new OrderOutcome(null, "sale_unconfirmed");
        }
        return new OrderOutcome(null, "sale_refused");
    }

    /// <summary>The payment is refused: the sale leaves payment, the visitor may try another card.</summary>
    private async Task LeavePaymentAsync(SiteContract contract, Order order)
    {
        order.Payment = null;
        order.Captured = false;
        try
        {
            await contract.Page.Client.Sales.CancelPaymentAsync(new GetCartRequest { CartId = order.CartId }).ResponseAsync.ConfigureAwait(false);
        }
        catch (RpcException ex)
        {
            LogGestureFailed(log, ex);
        }
    }

    /// <summary>
    /// True once the cart is gone: cancelled now, or no longer at the post, which abandons a cart by itself at its own delay. An
    /// extension may keep the sale (a question, a message): its seats are then still held.
    /// </summary>
    private async Task<bool> CancelCartAsync(IntelligenceClient client, string cartId)
    {
        try
        {
            SaleCancelResponse answer = await client.Sales.CancelSaleAsync(new GetCartRequest { CartId = cartId }).ResponseAsync.ConfigureAwait(false);
            if (!answer.Cancelled) LogKept(log, answer.Question?.Code ?? answer.Message);
            return answer.Cancelled;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return true;
        }
        catch (RpcException ex)
        {
            LogGestureFailed(log, ex);
            return false;
        }
    }

    private void Paid(Order order, Transaction sale)
    {
        order.InvoiceNumber = sale.ReceiptNumber;
        order.SaleId = sale.TransactionId;
        Finish(order, OrderState.Paid);
        LogSold(log, sale.ReceiptNumber);
    }

    private void Finish(Order order, OrderState state)
    {
        order.State = state;
        order.FinishedAt = Now;
    }

    /// <summary>Refusal of the post: its code, and its text in the page's language.</summary>
    private OrderOutcome Refused(SiteContract contract, RpcException ex)
    {
        Refusal refusal = Refusal.Of(ex);
        LogRefused(log, refusal.LinkDown ? "link_down" : refusal.Code);
        return refusal.LinkDown ? new OrderOutcome(null, "store_closed") : new OrderOutcome(null, refusal.Code, contract.Page.Refusals.Explain(refusal));
    }

    /// <summary>Nobody answers an extension's question on the website: the gesture is refused.</summary>
    private static CartResponse Answered(CartResponse response)
        => response.Question is null && !response.Cancelled && response.Cart is not null ? response : throw new RefusedByExtension();

    private sealed class RefusedByExtension : Exception;

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {Token}: {Count} ticket(s) held.")]
    private static partial void LogHeld(ILogger logger, Guid token, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Website: sale {Invoice} recorded.")]
    private static partial void LogSold(ILogger logger, string invoice);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Website: order refused ({Code}).")]
    private static partial void LogRefused(ILogger logger, string code);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Website: the engine keeps a cart given up ({Reason}).")]
    private static partial void LogKept(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Website: a cart could not be given back.")]
    private static partial void LogGestureFailed(ILogger logger, Exception exception);
}
