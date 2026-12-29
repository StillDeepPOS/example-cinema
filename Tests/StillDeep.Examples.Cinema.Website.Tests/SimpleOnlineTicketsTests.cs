using Grpc.Core;
using SimpleCinema.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Website.Tests;

/// <summary>
/// The tickets of the simple website (<see cref="OnlineTickets"/>) on a simulated link: whatever happens between the payment and
/// the end of the sale, paying again finishes the same payment. The card is charged once.
/// </summary>
public sealed class SimpleOnlineTicketsTests
{
    private int _charged;

    private static FakeLink Site()
        => new FakeLink()
            .Reply<CreateCartRequest, CartResponse>(_ => new CartResponse { Cart = new Cart { CartId = "c1", Status = CartStatus.Open } })
            .Reply<TicketingAddTicketsRequest, CartResponse>(_ => new CartResponse { Cart = new Cart { CartId = "c1", Status = CartStatus.Open } })
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = new Cart { CartId = "c1", Status = CartStatus.Open } })
            .Reply<BeginPaymentRequest, CartResponse>(_ => new CartResponse { Cart = new Cart { CartId = "c1", Status = CartStatus.PaymentPending } })
            .Reply<SelectPaymentMethodRequest, CartResponse>(_ => new CartResponse { Cart = new Cart { CartId = "c1", Status = CartStatus.PaymentPending } });

    private Task<string> ChargeAsync() => Task.FromResult($"APPROVAL-{++_charged}");

    private static async Task<OnlineTickets> HeldAsync(IntelligenceClient client)
    {
        OnlineTickets online = new(client);
        await online.HoldAsync(new EventSchedule { EventId = "7", ScheduleId = "70" }, string.Empty, new Dictionary<string, int> { ["adult"] = 2 }, []);
        return online;
    }

    /// <summary>The payment is kept, the server cannot record the sale: the refusal goes up, and the next try only completes the sale.</summary>
    [Fact]
    public async Task A_paid_order_not_completed_is_completed_by_the_next_tryAsync()
    {
        bool reachable = false;
        FakeLink link = Site()
            .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment(), Cart = new Cart { CartId = "c1", ReadyToFinalize = true } })
            .Reply<FinalizeRequest, TransactionResponse>(_ => reachable
                ? new TransactionResponse { Transaction = new Transaction { ReceiptNumber = "RE1" } }
                : throw new RpcException(new Status(StatusCode.Unavailable, "Server unreachable.")));
        using IntelligenceClient client = new(link);
        OnlineTickets online = await HeldAsync(client);

        await Assert.ThrowsAsync<RpcException>(() => online.PayAsync("c1", ChargeAsync));
        Assert.True(online.Holds("c1"));
        reachable = true;
        Transaction? sold = await online.PayAsync("c1", ChargeAsync);

        Assert.Equal("RE1", sold?.ReceiptNumber);
        Assert.False(online.Holds("c1"));
        Assert.Equal(1, _charged);
        Assert.Single(link.Requests<ProcessPaymentRequest>().Distinct());
        Assert.Single(link.Requests<FinalizeRequest>().Distinct());
    }

    /// <summary>An extension's question has no one to answer it on a website: no sale yet, and the seats stay held.</summary>
    [Fact]
    public async Task A_question_at_the_end_keeps_the_seatsAsync()
    {
        FakeLink link = Site()
            .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment(), Question = new Interaction { Code = "x.y" } })
            .Reply<FinalizeRequest, TransactionResponse>(_ => new TransactionResponse { Question = new Interaction { Code = "x.y" } });
        using IntelligenceClient client = new(link);
        OnlineTickets online = await HeldAsync(client);

        Assert.Null(await online.PayAsync("c1", ChargeAsync));
        Assert.True(online.Holds("c1"));
    }

    /// <summary>The answer of the payment is lost: the same request goes again, without a new charge.</summary>
    [Fact]
    public async Task A_lost_answer_sends_the_same_payment_againAsync()
    {
        int calls = 0;
        FakeLink link = Site().Reply<ProcessPaymentRequest, PaymentResponse>(_ => ++calls == 1
            ? throw new RpcException(new Status(StatusCode.Unavailable, "Link down."))
            : new PaymentResponse { Payment = new Payment(), Transaction = new Transaction { ReceiptNumber = "RE2" } });
        using IntelligenceClient client = new(link);
        OnlineTickets online = await HeldAsync(client);

        await Assert.ThrowsAsync<RpcException>(() => online.PayAsync("c1", ChargeAsync));
        Transaction? sold = await online.PayAsync("c1", ChargeAsync);

        Assert.Equal("RE2", sold?.ReceiptNumber);
        Assert.Equal(1, _charged);
        Assert.Equal(2, link.Requests<ProcessPaymentRequest>().Count);
        Assert.Single(link.Requests<ProcessPaymentRequest>().Distinct());
        await Assert.ThrowsAsync<KeyNotFoundException>(() => online.PayAsync("c1", ChargeAsync));
    }

    /// <summary>
    /// The engine sent the sale but lost the server's answer: while nobody knows, the refusal goes up and the seats stay held;
    /// once the sale is found recorded, the next try returns it, whether the cart is still frozen or already gone.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_sale_without_an_answer_is_found_recordedAsync(bool cartGone)
    {
        bool known = false;
        FakeLink link = Site()
            .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment(), Cart = new Cart { CartId = "c1" } })
            .Reply<FinalizeRequest, TransactionResponse>(_ => throw (known && cartGone
                ? new RpcException(new Status(StatusCode.NotFound, "Cart not found."))
                : new RpcException(new Status(StatusCode.FailedPrecondition, "Unknown."), new Metadata { { Refusal.FailureCodeTrailer, "sale_unconfirmed" } })))
            .Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(_ => known
                ? new HistoryDocumentOutcome { State = HistoryDocumentState.Recorded, Transaction = new Transaction { ReceiptNumber = "RE3" } }
                : new HistoryDocumentOutcome { State = HistoryDocumentState.Unconfirmed });
        using IntelligenceClient client = new(link);
        OnlineTickets online = await HeldAsync(client);

        await Assert.ThrowsAsync<RpcException>(() => online.PayAsync("c1", ChargeAsync));
        Assert.True(online.Holds("c1"));
        known = true;
        Transaction? sold = await online.PayAsync("c1", ChargeAsync);

        Assert.Equal("RE3", sold?.ReceiptNumber);
        Assert.False(online.Holds("c1"));
        Assert.Equal(1, _charged);
        Assert.All(link.Requests<HistoryDocumentOutcomeRequest>(), asked => Assert.Equal("c1", asked.DocumentId));
    }

    /// <summary>Tickets are given only for a sale made here, whatever address the browser asks.</summary>
    [Fact]
    public async Task Only_a_sale_made_here_gives_its_ticketsAsync()
    {
        FakeLink link = Site()
            .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment(), Transaction = new Transaction { TransactionId = "s1", ReceiptNumber = "RE4" } })
            .Reply<EmitReceiptRequest, ReceiptRenderResult>(_ => new ReceiptRenderResult { ContentBytes = Google.Protobuf.ByteString.CopyFromUtf8("%PDF") });
        using IntelligenceClient client = new(link);
        OnlineTickets online = await HeldAsync(client);
        await online.PayAsync("c1", ChargeAsync);

        Assert.Null(await online.PrintAsync("s2"));
        Assert.NotNull(await online.PrintAsync("s1"));
        Assert.Equal("s1", Assert.Single(link.Requests<EmitReceiptRequest>()).TransactionId);
    }
}
