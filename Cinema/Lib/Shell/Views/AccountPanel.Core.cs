using StillDeep.Examples.Cinema.Common;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>
/// Every call the Account tab of a customer (<see cref="AccountPanel"/>) makes to the POS core: unpaid invoices, charge
/// account and cards. Balances, totals and change come from the engine. A refusal comes back as an <see cref="RpcException"/>.
/// </summary>
public sealed class AccountCore(PostScreen screen, SaleCart cart)
{
    /// <summary>Refund of a card left without an answer, by its code: the same key sent again never gives the money back twice.</summary>
    private readonly Dictionary<string, string> _cashOuts = new(StringComparer.Ordinal);

    /// <summary>Unpaid invoices of the customer and their family, charge account, and every card they may use.</summary>
    public async Task<BillingAccount> AccountAsync(Guid memberId)
        => await screen.Client.Billing.GetAccountAsync(new BillingGetAccountRequest { MemberId = ContractIds.Text(memberId) });

    /// <summary>Store cards on sale and their top-ups.</summary>
    public async Task<IReadOnlyList<CustomerCardOffer>> OffersAsync()
        => (await screen.Client.CustomerCard.ListCardOffersAsync(new CustomerCardOffersRequest())).Items;

    /// <summary>Payment methods the post offers a button for.</summary>
    public async Task<IReadOnlyList<PaymentMethodInfo>> MethodsAsync() => ShowPayments.AtCounter((await cart.ConfigAsync()).PaymentMethods);

    /// <summary>What these invoices ask, read again by the server.</summary>
    public async Task<Money?> DueAsync(IEnumerable<string> invoices)
        => (await screen.Client.Billing.QuoteSettlementAsync(new BillingQuoteSettlementRequest { InvoiceTransactionIds = { invoices } })).TotalDue;

    /// <summary>Pays the invoices in one gesture; without <paramref name="tendered"/>, the exact balance.</summary>
    public async Task<BillingPaySettlementResponse> PayAsync(IEnumerable<string> invoices, string methodCode, Money? tendered, string? reference)
        => await screen.Client.Billing.PaySettlementAsync(new BillingPaySettlementRequest
        {
            InvoiceTransactionIds = { invoices },
            MethodCode = methodCode,
            Amount = tendered,
            Reference = reference ?? string.Empty,
        });

    /// <summary>The top-up of a card goes into the sale; its holder becomes the customer of a sale that has none.</summary>
    public Task<CartResponse?> ReloadAsync(string code, string tierId)
        => cart.ChangeAsync((cartId, answers) => screen.Client.CustomerCard.ReloadCardAsync(
            new CustomerCardReloadRequest { CartId = cartId, Code = code, TierId = tierId, Answers = { answers } }).ResponseAsync, create: true);

    /// <summary>Shares the card with the family of its holder, or stops sharing it.</summary>
    public async Task<Card> ShareAsync(string code, bool shared)
        => await screen.Client.CustomerCard.SetCardSharingAsync(new CustomerCardSharingRequest { Code = code, Shared = shared });

    /// <summary>Gives back the whole balance of a card: it first pays the account of its holder, the rest goes out by <paramref name="methodCode"/>.</summary>
    public async Task<CustomerCardCashOutResponse> CashOutAsync(string code, string methodCode)
    {
        if (!_cashOuts.TryGetValue(code, out string? key)) _cashOuts[code] = key = ContractIds.Text(Guid.CreateVersion7());
        try
        {
            CustomerCardCashOutResponse returned = await screen.Client.CustomerCard.CashOutCardAsync(
                new CustomerCardCashOutRequest { Code = code, RefundMethodCode = methodCode, IdempotencyKey = key });
            _cashOuts.Remove(code);
            return returned;
        }
        catch (RpcException ex) when (!Refusal.Of(ex).LinkDown)
        {
            // Refused by the engine: nothing went out, the next gesture is a new one. Link lost: the key is kept.
            _cashOuts.Remove(code);
            throw;
        }
    }
}
