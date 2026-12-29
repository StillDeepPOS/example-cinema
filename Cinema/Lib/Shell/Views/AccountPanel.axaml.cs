using Avalonia.Controls;
using Avalonia.Layout;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>
/// Account of the customer whose file is open: unpaid invoices of the family, checked and paid together;
/// charge account; cards, topped up through the sale, shared with the family, or given back.
/// </summary>
[RequiresPermission("member.search")]
public partial class AccountPanel : PosView
{
    private const string PayPermission = "sales.process_payment";
    private const string SharePermission = "member.update";
    private const string RefundPermission = "sales.refund";

    /// <summary>Every call this tab makes to the POS core (AccountPanel.Core.cs).</summary>
    private readonly AccountCore _core;

    /// <summary>Tells a result or a refusal in the banner of the customer's file.</summary>
    private readonly Action<string, bool> _say;

    /// <summary>Customer of the open file, from the start of the reading; <see cref="_member"/> is the one whose account is shown.</summary>
    private Guid? _file;
    private Guid? _member;
    private BillingAccount _account = new();
    private IReadOnlyList<CustomerCardOffer> _offers = [];
    private IReadOnlyList<PaymentMethodInfo> _methods = [];

    /// <summary>Invoices to pay (<c>Reservation.transaction_id</c>), all of them at first.</summary>
    private readonly HashSet<string> _chosen = new(StringComparer.Ordinal);

    /// <summary>What the engine asks for the checked invoices.</summary>
    private Money? _due;

    /// <summary>Number of the last reading or choice: a late answer never replaces a more recent one.</summary>
    private int _turn;
    private bool _busy;

    public AccountPanel(PosContext context, Action<string, bool> say) : base(context)
    {
        _core = new AccountCore(context.Screen, context.Cart);
        _say = say;
        InitializeComponent();
        InvoicesTitle.Text = L("Factures à payer", "Unpaid invoices");
        CardsTitle.Text = L("Cartes", "Cards");
        Clear();
    }

    /// <summary>Another customer's file opens: nothing of the previous one stays on screen.</summary>
    public void Clear()
    {
        _turn++;
        _file = null;
        _member = null;
        _account = new BillingAccount();
        _chosen.Clear();
        _due = null;
        Render();
        Reading.IsVisible = true;
        Reading.Text = L("Lecture du compte…", "Reading the account…");
        NoInvoice.IsVisible = NoCard.IsVisible = Figures.IsVisible = false;
    }

    /// <summary>The account of this customer, read from the server; without the server, the tab says so.</summary>
    public async Task ShowAsync(Guid memberId)
    {
        int turn = ++_turn;
        _file = memberId;
        try
        {
            Task<BillingAccount> account = _core.AccountAsync(memberId);
            if (_offers.Count == 0) _offers = await _core.OffersAsync();
            if (_methods.Count == 0) _methods = await _core.MethodsAsync();
            BillingAccount read = await account;
            if (turn != _turn) return;
            _member = memberId;
            _account = read;
            _chosen.Clear();
            _chosen.UnionWith(read.Invoices.Select(i => i.TransactionId));
            _due = read.Balance;
            Reading.IsVisible = false;
            Render();
        }
        catch (RpcException ex)
        {
            if (turn != _turn) return;
            Reading.IsVisible = true;
            Reading.Text = Screen.Explain(ex);
        }
    }

    /// <summary>
    /// A gesture ended: its customer's account is read again and the result told in their file. When the employee opened another
    /// file meanwhile, that file stays as it is and the result, which may name change to give back, goes to the post's notices.
    /// </summary>
    private async Task DoneAsync(Guid member, string told, bool refused)
    {
        if (_file == member) await ShowAsync(member);
        Tell(member, told, refused);
    }

    private void Tell(Guid? member, string told, bool refused)
    {
        if (_file == member || Shell is not { } shell) _say(told, refused);
        else if (refused) Notice(told);
        else shell.NotifySuccess(told);
    }

    private void Render()
    {
        Figures.IsVisible = true;
        Figures.Children.Clear();
        Figures.Children.Add(Figure(L("Solde à payer", "Balance due"), Screen.Format.Money(_account.Balance),
            Lang.Count(_account.Invoices.Count, "facture", "factures", "invoice", "invoices"), _account.Balance is { Cents: > 0 }));
        Figures.Children.Add(_account.HasAccount
            ? Figure(L("Compte de dépenses", "Charge account"), L($"{Screen.Format.Money(_account.Available)} permis", $"{Screen.Format.Money(_account.Available)} left"),
                L($"Limite de {Screen.Format.Money(_account.Limit)}", $"Limit of {Screen.Format.Money(_account.Limit)}"), due: false)
            : Figure(L("Compte de dépenses", "Charge account"), L("Aucun", "None"), L("Les achats se paient sur place", "Purchases are paid on the spot"), due: false));
        Figures.Children.Add(Figure(L("Cartes", "Cards"), Screen.Format.Money(_account.CardsBalance),
            L("Utilisées avant le compte", "Used before the account"), due: false));

        Invoices.Children.Clear();
        foreach (Reservation invoice in _account.Invoices) Invoices.Children.Add(InvoiceRow(invoice));
        NoInvoice.IsVisible = _account.Invoices.Count == 0;
        NoInvoice.Text = L("Aucune facture à payer.", "No invoice to pay.");

        Cards.Children.Clear();
        foreach (Card card in _account.AllCards) Cards.Children.Add(CardRow(card));
        NoCard.IsVisible = _account.AllCards.Count == 0;
        NoCard.Text = L("Aucune carte. Une carte se vend dans la vente, volet Cartes, au client choisi.", "No card. A card is sold from the sale, Cards pane, to the chosen customer.");
        ShowPay();
    }

    private static Border Figure(string label, string value, string detail, bool due)
    {
        Border figure = new()
        {
            Classes = { "figure" },
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = label, Classes = { "label" }, Margin = default },
                    new TextBlock { Text = value, Classes = { "title" }, FontSize = 20 },
                    new TextBlock { Text = detail, Classes = { "muted" }, FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                },
            },
        };
        figure.Classes.Set("due", due);
        return figure;
    }

    private Border InvoiceRow(Reservation invoice)
    {
        string detail = string.Join(" · ", new[] { Screen.Format.DateTimeLabel(invoice.OpenedAt), invoice.LocationName, invoice.MemberDisplayName }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        CheckBox row = new()
        {
            IsChecked = _chosen.Contains(invoice.TransactionId),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Row(invoice.Number, detail, Screen.Format.Money(invoice.BalanceDue)),
        };
        row.IsCheckedChanged += async (_, _) =>
        {
            if (row.IsChecked == true) _chosen.Add(invoice.TransactionId);
            else _chosen.Remove(invoice.TransactionId);
            await QuoteAsync();
        };
        return new Border { Classes = { "item" }, Child = row };
    }

    private static Grid Row(string title, string detail, string amount)
    {
        TextBlock value = new() { Text = amount, FontWeight = Avalonia.Media.FontWeight.ExtraBold, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(value, 1);
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children =
            {
                new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = title, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                        new TextBlock { Text = detail, Classes = { "muted" }, FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    },
                },
                value,
            },
        };
    }

    /// <summary>The invoices checked changed: the engine says what they ask together.</summary>
    private async Task QuoteAsync()
    {
        int turn = ++_turn;
        _due = null;
        ShowPay();
        if (_chosen.Count == 0) return;
        try
        {
            Money? due = await _core.DueAsync(Checked());
            if (turn != _turn) return;
            _due = due;
            ShowPay();
        }
        catch (RpcException ex)
        {
            if (turn == _turn) _say(Screen.Explain(ex), true);
        }
    }

    /// <summary>The checked invoices, in the order of the account (oldest first): the engine pays them in that order.</summary>
    private List<string> Checked() => [.. _account.Invoices.Select(i => i.TransactionId).Where(_chosen.Contains)];

    private void ShowPay()
    {
        PayBar.IsVisible = _chosen.Count > 0 && Screen.Can(PayPermission);
        DueText.Text = _due is null ? L("Calcul…", "Computing…") : L("À payer : ", "To pay: ") + Screen.Format.Money(_due);
        Methods.Children.Clear();
        foreach (PaymentMethodInfo method in _methods)
        {
            Button button = new() { Content = Lang.PaymentMethod(method.Code, method.DisplayName), Classes = { method.IsCash ? "primary" : "action" }, IsEnabled = _due is not null && !_busy };
            button.Click += async (_, _) => await PayAsync(method);
            Methods.Children.Add(button);
        }
    }

    /// <summary>One amount for the checked invoices; what could not be paid stays on the account, with its reason.</summary>
    private async Task PayAsync(PaymentMethodInfo method)
    {
        if (_member is not { } member || _due is not { } due) return;
        List<string> invoices = Checked();
        if (await Context.ShowDialogAsync<TenderDialog.Tender>(new TenderDialog(Context, method, due, exactWhenEmpty: method.IsCash)) is not { } tender) return;
        await GestureAsync(async () =>
        {
            // What the customer handed over goes as typed: the engine says if it is short, and what to give back.
            BillingPaySettlementResponse paid;
            try
            {
                paid = await _core.PayAsync(invoices, method.Code, tender.Tendered, tender.Reference);
            }
            catch (RpcException)
            {
                // The answer may be lost after the payment: the account is read again, an invoice already paid leaves the list.
                if (_file == member) await ShowAsync(member);
                throw;
            }
            List<string> told = [];
            if (paid.PaidInvoices.Count > 0) told.Add(L("Payé : ", "Paid: ") + string.Join(", ", paid.PaidInvoices.Select(Taken)) + ".");
            if (paid.ChangeDue is { Cents: > 0 } change) told.Add(L($"Monnaie à rendre : {Screen.Format.Money(change)}.", $"Change due: {Screen.Format.Money(change)}."));
            bool stopped = paid.StoppedCode.Length > 0;
            if (stopped) told.Add(Screen.Refusals.Of(paid.StoppedCode) ?? paid.StoppedMessage);
            await DoneAsync(member, string.Join(" ", told), stopped);
        });
    }

    /// <summary>A paid invoice and what this payment took for it, cash rounding included: the last of its payments.</summary>
    private string Taken(Transaction invoice)
        => invoice.Payments.LastOrDefault()?.Amount is { } taken ? $"{invoice.ReceiptNumber} ({Screen.Format.Money(taken)})" : invoice.ReceiptNumber;

    private Border CardRow(Card card)
    {
        bool own = ContractIds.TryGuid(card.MemberId, out Guid holder) && holder == _member;
        string detail = UnusableText(card) ?? (own
            ? card.SharedWithGroup ? L("Partagée avec la famille", "Shared with the family") : L("Au client seulement", "This customer only")
            : L($"Partagée par {card.MemberDisplayName}", $"Shared by {card.MemberDisplayName}"));
        WrapPanel gestures = new() { ItemSpacing = 6, LineSpacing = 6 };
        if (card.Rechargeable && _offers.FirstOrDefault(o => o.ProductId == card.TemplateProductId) is { RechargeTiers.Count: > 0 } offer)
        {
            gestures.Children.Add(Gesture(L("Recharger", "Top up"), () => ReloadAsync(card, offer)));
        }
        if (own && Screen.Can(SharePermission))
        {
            gestures.Children.Add(Gesture(card.SharedWithGroup ? L("Ne plus partager", "Stop sharing") : L("Partager à la famille", "Share with the family"), () => ShareAsync(card)));
        }
        if (own && card.Refundable && card.CurrentBalance is { Cents: > 0 } && Screen.Can(RefundPermission))
        {
            gestures.Children.Add(Gesture(L("Rembourser", "Give back"), () => RefundAsync(card), danger: true));
        }
        return new Border
        {
            Classes = { "item" },
            Child = new StackPanel { Spacing = 6, Children = { Row($"{card.DisplayName} {card.Barcode}", detail, Screen.Format.Money(card.CurrentBalance)), gestures } },
        };
    }

    private static Button Gesture(string text, Func<Task> action, bool danger = false)
    {
        Button button = new() { Content = text, Classes = { danger ? "danger" : "action" }, FontSize = 12, MinHeight = 28 };
        button.Click += async (_, _) => await action();
        return button;
    }

    /// <summary>Why a card cannot be used: the post's text for its code, else the screen's; null for a usable card.</summary>
    private string? UnusableText(Card card) => card.UnusableCode.Length == 0 ? null : Screen.Refusals.Of(card.UnusableCode) ?? card.UnusableCode switch
    {
        "card_cancelled" => L("Carte annulée", "Card cancelled"),
        "card_expired" => L("Carte expirée", "Card expired"),
        "card_not_started" => L("Carte pas encore valide", "Card not valid yet"),
        "card_empty" => L("Solde épuisé", "Balance used up"),
        _ => L("Carte inutilisable", "Card not usable"),
    };

    /// <summary>The top-up goes into the sale, where it is paid.</summary>
    private async Task ReloadAsync(Card card, CustomerCardOffer offer)
    {
        Interaction question = new()
        {
            Code = CardSale.TierQuestionCode,
            Kind = InteractionKind.Choice,
            Required = true,
            Title = L($"Recharger {card.Barcode}", $"Top up {card.Barcode}"),
            Message = L($"Solde actuel : {Screen.Format.Money(card.CurrentBalance)}.", $"Current balance: {Screen.Format.Money(card.CurrentBalance)}."),
        };
        question.Choices.AddRange(offer.RechargeTiers.Select(t => new InteractionChoice { Value = t.TierId, Label = t.Label, Detail = Screen.Format.Money(t.Price) }));
        if (await InteractionChoiceDialog.ShowAsync(Context, question) is not { } tierId) return;
        await GestureAsync(async () =>
        {
            if (await _core.ReloadAsync(card.Barcode, tierId) is null || Shell is not { } shell) return;
            await shell.ShowSaleAsync();
            shell.NotifySuccess(L($"Recharge de {card.Barcode} au panier.", $"Top-up of {card.Barcode} in the cart."));
        });
    }

    private Task ShareAsync(Card card) => GestureAsync(async () =>
    {
        if (_member is not { } member) return;
        Card now = await _core.ShareAsync(card.Barcode, !card.SharedWithGroup);
        await DoneAsync(member, now.SharedWithGroup
            ? L($"{card.Barcode} paie aussi pour la famille.", $"{card.Barcode} also pays for the family.")
            : L($"{card.Barcode} n'est plus partagée.", $"{card.Barcode} is no longer shared."), refused: false);
    });

    /// <summary>The whole balance is given back in cash, after the holder's unpaid invoices; the engine says what went where.</summary>
    private async Task RefundAsync(Card card)
    {
        if (Shell is not { } shell || _member is not { } member) return;
        if (_methods.FirstOrDefault(m => m.IsCash) is not { } cash)
        {
            _say(L("Aucun mode comptant à ce poste : la carte ne se rembourse pas ici.", "No cash method at this register: the card cannot be given back here."), true);
            return;
        }
        if (!await shell.ConfirmAsync(L($"Rembourser {card.Barcode}", $"Give back {card.Barcode}"),
                L($"Le solde de {Screen.Format.Money(card.CurrentBalance)} paie d'abord les factures du client ; le reste est rendu comptant. La carte reste au client, à zéro.",
                    $"The balance of {Screen.Format.Money(card.CurrentBalance)} first pays the customer's invoices; the rest is given back in cash. The customer keeps the card, at zero."),
                L("Rembourser", "Give back"), danger: true))
        {
            return;
        }
        await GestureAsync(async () =>
        {
            CustomerCardCashOutResponse returned = await _core.CashOutAsync(card.Barcode, cash.Code);
            List<string> told = [];
            if (returned.PaidToAccount is { Cents: > 0 } paid) told.Add(L($"{Screen.Format.Money(paid)} au compte.", $"{Screen.Format.Money(paid)} to the account."));
            told.Add(returned.CashOut is { Cents: > 0 } cashOut
                ? L($"Rendre {Screen.Format.Money(cashOut)} au client ({returned.RefundInvoiceNumber}).", $"Give {Screen.Format.Money(cashOut)} back to the customer ({returned.RefundInvoiceNumber}).")
                : L("Rien à rendre.", "Nothing to give back."));
            await DoneAsync(member, string.Join(" ", told), refused: false);
        });
    }

    /// <summary>One gesture at a time; a refusal is told in the banner.</summary>
    private async Task GestureAsync(Func<Task> gesture)
    {
        if (_busy) return;
        _busy = true;
        Guid? member = _file;
        ShowPay();
        try
        {
            await gesture();
        }
        catch (RpcException ex)
        {
            Tell(member, Screen.Explain(ex), refused: true);
        }
        finally
        {
            _busy = false;
            ShowPay();
        }
    }
}
