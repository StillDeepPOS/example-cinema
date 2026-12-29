using StillDeep.Examples.Cinema.Common;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Kiosk;

/// <summary>
/// Every call the kiosk makes to the POS core, apart from the tickets (<c>TicketCore</c>) and the payment
/// (<see cref="SaleCart"/>). No display code here.
/// </summary>
public sealed class KioskCore(PostScreen screen, SaleCart cart)
{
    /// <summary>
    /// The session takes the service shift of the post: nobody signs in, the shift belongs to the default employee of the
    /// post, which rolls it over every day. A sale left by a stop of the kiosk comes back: paid, it waits for an employee;
    /// otherwise it is cancelled, its seats free again.
    /// </summary>
    public async Task OpenAsync()
    {
        await screen.Client.Session.OpenServiceSessionAsync(new SessionOpenServiceRequest());
        await cart.RestoreAsync();
        await LeaveAsync();
    }

    /// <summary>The post speaks the customer's language: names of the films, prices, refusals.</summary>
    public async Task UseLanguageAsync(Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        await screen.UseLanguageAsync(lang.Culture);
        await StartupCore.SetScreenLanguageAsync(screen);
    }

    /// <summary>The tickets are chosen: the sale takes its payment.</summary>
    public Task<CartResponse?> BeginPaymentAsync()
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.BeginPaymentAsync(
            new BeginPaymentRequest { CartId = cartId, Answers = { answers } }).ResponseAsync);

    /// <summary>Cards the kiosk takes.</summary>
    public async Task<IReadOnlyList<PaymentMethodInfo>> CardsAsync()
        => ShowPayments.AtKiosk((await screen.Client.Config.GetPostConfigAsync(new GetPostConfigRequest())).PaymentMethods);

    /// <summary>What came out of the printer for the sale, once its prints are over.</summary>
    public async Task<PrintingSalePrints> PrintsAsync(string transactionId)
        => await screen.Client.Printing.GetSalePrintsAsync(new PrintingSalePrintsRequest { TransactionId = transactionId, Wait = true },
            deadline: DateTime.UtcNow.AddSeconds(30));

    /// <summary>
    /// The customer is gone: the unpaid sale is cancelled, its seats free again. A payment without an answer is asked for again
    /// first, as their card may have paid; a sale that holds money stays.
    /// </summary>
    public async Task LeaveAsync()
    {
        try
        {
            await cart.ResendPaymentAsync();
        }
        catch (RpcException) when (!cart.PaymentUnanswered)
        {
            // Refused: nothing was paid, the sale is cancelled.
        }
        if (cart.HoldsMoney) return;
        if (cart.HasCart) await cart.CancelAsync();
        cart.StartNew();
    }
}
