using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Grpc.Core;
using StillDeep.Examples.Cinema.Kiosk;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Views;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>
/// The self-service kiosk drawn for real over a simulated link (<see cref="Playhouse"/>), from the welcome screen to the
/// payment: nobody is there to help the customer, so a lost answer never charges their card twice nor drops their order.
/// </summary>
[Collection("Avalonia")]
public sealed class KioskTests
{
    private static RpcException LinkDown() => new(new Status(StatusCode.Unavailable, "Link down."));

    /// <summary>The answer of the payment is lost: the next touch asks for it, the card is not read again.</summary>
    [Fact]
    public async Task A_lost_answer_never_reads_the_card_againAsync()
    {
        int calls = 0;
        PostScreenTests.FakeLink link = Link(() => ++calls == 1
            ? throw LinkDown()
            : new PaymentResponse { Payment = new Payment(), Transaction = new Transaction { TransactionId = Playhouse.CartId, ReceiptNumber = "RE7" } });
        await AtPaymentAsync(link, async (kiosk, cart) =>
        {
            await PayAsync(kiosk, link, 1);
            Assert.True(cart.PaymentUnanswered);
            Assert.False(kiosk.FindControl<Control>("End")!.IsVisible);
            Assert.Contains("deux fois", kiosk.FindControl<TextBlock>("NoticeText")!.Text, StringComparison.Ordinal);

            await PayAsync(kiosk, link, 2);
            Assert.True(kiosk.FindControl<Control>("End")!.IsVisible);
            Assert.Equal("RE7", kiosk.FindControl<TextBlock>("EndNumber")!.Text);
        });
        Assert.Single(link.Requests.OfType<ProcessPaymentRequest>().Distinct());
    }

    /// <summary>Start over while the answer is awaited: the payment is asked for, the order is not cancelled.</summary>
    [Fact]
    public async Task An_order_awaiting_its_payment_is_not_cancelledAsync()
    {
        PostScreenTests.FakeLink link = Link(() => throw LinkDown());
        await AtPaymentAsync(link, async (kiosk, cart) =>
        {
            await PayAsync(kiosk, link, 1);
            Click(kiosk.FindControl<Button>("RestartButton")!);
            await PostScreenTests.Eventually(() => link.Calls<ProcessPaymentRequest>() == 2);
            await SettleAsync(kiosk);
            Assert.True(cart.HasCart);
            Assert.True(cart.HoldsMoney);
        });
        Assert.Single(link.Requests.OfType<ProcessPaymentRequest>().Distinct());
    }

    /// <summary>The customer left: the payment asked for again is refused, so nothing was paid and the seats go back.</summary>
    [Fact]
    public async Task A_refused_payment_gives_the_seats_back_when_the_customer_leftAsync()
    {
        int calls = 0;
        int cancelled = 0;
        PostScreenTests.FakeLink link = Link(() => throw (++calls == 1 ? LinkDown() : PostScreenTests.Refused("payment_declined")))
            .Reply<GetCartRequest, SaleCancelResponse>(_ =>
            {
                cancelled++;
                return new SaleCancelResponse { Cancelled = true };
            });
        await AtPaymentAsync(link, async (kiosk, cart) =>
        {
            await PayAsync(kiosk, link, 1);
            await new KioskCore(cart.Screen, cart).LeaveAsync();
            Assert.False(cart.HasCart);
        });
        Assert.Equal(1, cancelled);
    }

    private static PostScreenTests.FakeLink Link(Func<PaymentResponse> pay) => Playhouse.Open()
        .Reply<GetPostConfigRequest, PostConfig>(_ => new PostConfig { PaymentMethods = { new PaymentMethodInfo { Code = "visa", DisplayName = "Visa", Category = "credit_card", OfferedAtCheckout = true } } })
        .Reply<BeginPaymentRequest, CartResponse>(_ => new CartResponse { Cart = Order() })
        .Reply<ProcessPaymentRequest, PaymentResponse>(_ => pay())
        .Reply<PrintingSalePrintsRequest, PrintingSalePrints>(_ => new PrintingSalePrints { State = PrintingState.Sent });

    private static Cart Order() => new()
    {
        CartId = Playhouse.CartId,
        Status = CartStatus.PaymentPending,
        GrandTotal = new Money { Cents = 3200 },
        Lines = { new CartLine { LineId = "l1", DisplayName = "Billet adulte" } },
    };

    /// <summary>The kiosk with an order to pay: the tickets of a hall without numbered seats, then Continue.</summary>
    private static async Task AtPaymentAsync(PostScreenTests.FakeLink link, Func<KioskWindow, SaleCart, Task> check)
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(ShowScreensTests.Headless));
        await session.Dispatch(async () =>
        {
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions
            {
                PostLabel = "Test",
                StoreName = "StillDeep Cinema",
                Culture = Lang.French.Culture,
                Context = SynchronizationContext.Current,
            });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            KioskWindow kiosk = new(new PosContext(Lang.French, screen, cart) { Design = Program.Design }) { WindowState = WindowState.Normal, Width = 1080, Height = 1400 };
            kiosk.Show();
            try
            {
                await PostScreenTests.Eventually(() => kiosk.FindControl<Control>("WelcomeTouch")!.IsVisible);
                await SettleAsync(kiosk);
                Click(kiosk.FindControl<Button>("Welcome")!);
                await SettleAsync(kiosk);
                Click(kiosk.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("showing") && b.IsEffectivelyVisible && Says(b, "Sans filet", "Studio", "22")));
                await SettleAsync(kiosk);
                Click(kiosk.GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetName(b)?.StartsWith("Un de plus", StringComparison.Ordinal) == true));
                await SettleAsync(kiosk);
                Click(kiosk.GetVisualDescendants().OfType<HallPanel>().Single().FindControl<Button>("AddButton")!);
                await PostScreenTests.Eventually(() => kiosk.GetVisualDescendants().OfType<OrderPage>().Any());
                await SettleAsync(kiosk);
                await check(kiosk, cart);
            }
            finally
            {
                kiosk.Close();
                await SettleAsync(kiosk);
            }
            return true;
        }, CancellationToken.None);
    }

    /// <summary>Touches the card and waits for payment <paramref name="count"/> to have its answer.</summary>
    private static async Task PayAsync(KioskWindow kiosk, PostScreenTests.FakeLink link, int count)
    {
        Click(kiosk.GetVisualDescendants().OfType<OrderPage>().Single().FindControl<Panel>("Cards")!.Children.OfType<Button>().Single());
        await PostScreenTests.Eventually(() => link.Calls<ProcessPaymentRequest>() == count);
        await SettleAsync(kiosk);
    }

    private static bool Says(Button button, params string[] words)
        => button.GetVisualDescendants().OfType<TextBlock>().Any(t => words.Any(w => t.Text?.Contains(w, StringComparison.Ordinal) == true));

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
}
