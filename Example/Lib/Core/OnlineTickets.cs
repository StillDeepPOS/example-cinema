using System.Collections.Concurrent;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace SimpleCinema.Core;

/// <summary>
/// Tickets sold by the website. A website is a post like the others, with two differences: nobody signs in on it (its shift
/// opens by itself, <see cref="StillDeepPost.OpenServiceAsync"/>), and it serves many visitors at once, so each order has its own
/// cart instead of the one of <see cref="Sale"/>.
/// </summary>
public sealed class OnlineTickets(IntelligenceClient client)
{
    /// <summary>Payment method of the website in the demo data.</summary>
    private const string CardMethod = "card_web";

    /// <summary>The orders held here, by cart, until they are paid or given back.</summary>
    private readonly ConcurrentDictionary<string, Held> _held = new(StringComparer.Ordinal);

    /// <summary>The sales made here, whose tickets can be downloaded.</summary>
    private readonly ConcurrentDictionary<string, bool> _sold = new(StringComparer.Ordinal);

    /// <summary>
    /// Holds the seats for a visitor: opens a cart and adds the tickets. The cart returned carries the taxes and the total to show
    /// before paying.
    /// </summary>
    public async Task<Cart> HoldAsync(EventSchedule showing, string sectionId, IReadOnlyDictionary<string, int> tickets, IReadOnlyList<string> seats)
    {
        Cart cart = (await client.Sales.CreateCartAsync(new CreateCartRequest())).Cart;
        try
        {
            foreach (TicketingAddTicketsRequest request in Shows.Requests(showing, sectionId, tickets, seats))
            {
                request.CartId = cart.CartId;
                cart = (await client.Sales.AddTicketsAsync(request)).Cart ?? cart;
            }
            _held[cart.CartId] = new Held();
            return cart;
        }
        catch (RpcException)
        {
            await CancelAsync(cart.CartId);
            throw;
        }
    }

    /// <summary>
    /// The tickets of a sale made here, with their codes, as a PDF (<c>ReceiptService.EmitReceipt</c>); null for any other sale,
    /// whatever address the browser asks.
    /// </summary>
    public async Task<byte[]?> PrintAsync(string transactionId)
    {
        if (!_sold.ContainsKey(transactionId)) return null;
        ReceiptRenderResult tickets = await client.Receipt.EmitReceiptAsync(new EmitReceiptRequest
        {
            TransactionId = transactionId,
            Channel = ReceiptChannel.None,
            Format = ReceiptFormat.TicketThermal,
            Locale = Lang.Culture.Name,
        });
        return tickets.ContentBytes.ToByteArray();
    }

    /// <summary>The order held by <see cref="HoldAsync"/>, or null when it is paid, given back or was never held here.</summary>
    public async Task<Cart?> HeldAsync(string cartId)
        => Holds(cartId) ? (await client.Sales.GetCartAsync(new GetCartRequest { CartId = cartId })).Cart : null;

    /// <summary>This order is still held here: it can be paid, or its payment finished.</summary>
    public bool Holds(string? cartId) => cartId is not null && _held.ContainsKey(cartId);

    /// <summary>
    /// Pays the order and completes the sale. <paramref name="charge"/> charges the card at your payment provider and returns its
    /// approval: StillDeep only records it. It runs once per order: when an answer is lost or the sale cannot be completed yet,
    /// call this again and it goes on from there. Null when the payment is kept but the sale still waits (an extension asks a
    /// question that a website cannot answer).
    /// </summary>
    public async Task<Transaction?> PayAsync(string cartId, Func<Task<string>> charge)
    {
        ArgumentNullException.ThrowIfNull(charge);
        // Only an order held here can be paid here, whatever the browser sends back.
        if (!_held.TryGetValue(cartId, out Held? order)) throw new KeyNotFoundException(cartId);
        await order.OneAtATime.WaitAsync();
        try
        {
            if (order.Sold is not null) return order.Sold;
            if (order.Payment is null)
            {
                Cart cart = (await client.Sales.GetCartAsync(new GetCartRequest { CartId = cartId })).Cart;
                if (cart.Status != CartStatus.PaymentPending) await client.Sales.BeginPaymentAsync(new BeginPaymentRequest { CartId = cartId });
                await client.Sales.SelectPaymentMethodAsync(new SelectPaymentMethodRequest { CartId = cartId, MethodCode = CardMethod });
                order.Payment = new ProcessPaymentRequest
                {
                    CartId = cartId,
                    MethodCode = CardMethod,
                    Reference = await charge(),
                    IdempotencyKey = Guid.CreateVersion7().ToString(),
                    FinalizeWhenPaid = true,
                };
            }
            try
            {
                // The same payment sent again returns its first answer: it is never taken twice.
                PaymentResponse paid = await client.Sales.ProcessPaymentAsync(order.Payment);
                order.Sold = paid.Transaction;
                if (order.Sold is null && paid.Payment is not null)
                {
                    // Paid but not completed (server unreachable, refusal): completed here, or the refusal says why.
                    order.Sold = (await client.Sales.FinalizeTransactionAsync(
                        new FinalizeRequest { CartId = cartId, IdempotencyKey = order.ClosingKey })).Transaction;
                }
            }
            catch (RpcException ex) when (Refusal.Of(ex).Code == "sale_unconfirmed" || ex.StatusCode == StatusCode.NotFound)
            {
                // The server's answer was lost, or the cart left with the recorded sale: only the register knows. Still unknown,
                // the refusal goes up and the next try asks again.
                order.Sold = await RecordedAsync(cartId);
                if (order.Sold is null) throw;
            }
            if (order.Sold is not null)
            {
                _sold[order.Sold.TransactionId] = true;
                _held.TryRemove(cartId, out _);
            }
            return order.Sold;
        }
        finally
        {
            order.OneAtATime.Release();
        }
    }

    /// <summary>The sale of this cart when it is recorded (<c>HistoryRecoveryService.GetDocumentOutcome</c>); null when it is not, or not known yet.</summary>
    private async Task<Transaction?> RecordedAsync(string cartId)
    {
        try
        {
            HistoryDocumentOutcome outcome = await client.HistoryRecovery.GetDocumentOutcomeAsync(new HistoryDocumentOutcomeRequest { DocumentId = cartId });
            return outcome.State == HistoryDocumentState.Recorded ? outcome.Transaction : null;
        }
        catch (RpcException)
        {
            return null;
        }
    }

    /// <summary>Gives the seats back (<c>SalesService.CancelSale</c>). An order left alone is also given back by the post after a while.</summary>
    public async Task CancelAsync(string cartId)
    {
        _held.TryRemove(cartId, out _);
        await client.Sales.CancelSaleAsync(new GetCartRequest { CartId = cartId });
    }

    /// <summary>What an order keeps so that paying it again never charges nor records it twice.</summary>
    private sealed class Held
    {
        /// <summary>A double click waits for the first one.</summary>
        public SemaphoreSlim OneAtATime { get; } = new(1, 1);

        /// <summary>The payment sent, with the approval of the card.</summary>
        public ProcessPaymentRequest? Payment { get; set; }

        public string ClosingKey { get; } = Guid.CreateVersion7().ToString();

        public Transaction? Sold { get; set; }
    }
}
