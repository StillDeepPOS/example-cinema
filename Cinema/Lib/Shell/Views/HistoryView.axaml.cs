using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;
using StatusCode = Grpc.Core.StatusCode;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>Invoice in the list: number, end, customer, total, type and cashier, as the post returns them.</summary>
public sealed record InvoiceRow(string TransactionId, string Invoice, string Date, string Customer, string Total, string Type, string Cashier)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Invoice;
}

/// <summary>Line of the opened invoice: item, quantity, price, total and quantity already refunded.</summary>
public sealed record InvoiceLine(string Name, string Quantity, string Price, string Total, string Refunded)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Sales history, through the contract: search by invoice number or customer name (<see cref="InvoiceSearch"/>), line
/// detail (<c>GetTransaction</c>), partial or full refund (<see cref="RefundDraft"/>), reprint and gift receipt
/// (<c>EmitReceipt</c>). A scanned receipt, refund or ticket opens its invoice; a complete invoice number is searched
/// without the dates.
/// </summary>
[RequiresPermission("receipt.find")]
public partial class HistoryView : PosView
{
    private IDisposable? _scans;
    private Transaction? _detail;

    /// <summary>What the open shift may do with the displayed invoice; null as long as the post has not said.</summary>
    private HistoryRefundOptions? _options;

    /// <summary>Number of the last invoice asked for: the detail of an outdated request is never shown or refunded.</summary>
    private int _selection;

    /// <summary>Number of the last list asked for (search, or invoice opened by code): an outdated search does not replace it.</summary>
    private int _listed;

    /// <summary>Refund sent whose answer was lost: Refund sends it again as it was, before any other one of this invoice.</summary>
    private RefundDraft? _unconfirmed;

    /// <summary>Invoice opened by code (<see cref="ShowAsync"/>): as long as the tab stays shown, the list does not replace it.</summary>
    private bool _opened;

    /// <summary>The list is set by code: its selection change does not read the invoice again.</summary>
    private bool _listing;

    /// <summary>Every call this tab makes to the POS core (HistoryView.Core.cs).</summary>
    private readonly HistoryCore _core;

    public HistoryView(PosContext context) : base(context)
    {
        _core = new HistoryCore(context.Screen);
        InitializeComponent();
        SearchBox.PlaceholderText = L("Numéro de facture ou nom du client", "Invoice number or customer name");
        From.PlaceholderText = L("Du", "From");
        To.PlaceholderText = L("Au", "To");
        From.SelectedDate = PostDays.Today(Screen).AddDays(-30);
        SearchButton.Content = L("Chercher", "Search");
        InvoicesHead.Titles(L("Facture", "Invoice"), L("Date", "Date"), L("Client", "Customer"), L("Total", "Total"), L("Type", "Type"), L("Caissier", "Cashier"));
        NoDetailText.Text = L("Choisissez une facture.", "Choose an invoice.");
        LinesHead.Titles(L("Article", "Item"), L("Qté", "Qty"), L("Prix", "Price"), L("Total", "Total"), L("Remboursé", "Refunded"));
        RefundButton.Content = L("Rembourser", "Refund");
        ReprintButton.Content = L("Réimprimer", "Reprint");
        GiftButton.Content = L("Reçu-cadeau", "Gift receipt");
        TicketsText.Text = L("Billets", "Tickets");
        CustomerText.Text = L("Fiche du client", "Customer file");
    }

    /// <summary>Tab shown: it waits for receipts, the list is read again unless an invoice was just opened.</summary>
    public override async Task ShownAsync()
    {
        _scans ??= Screen.ExpectReceipts(OnScanAsync);
        SearchBox.Focus();
        if (!_opened) await SearchAsync();
    }

    /// <summary>Tab hidden: a receipt scanned elsewhere no longer touches it; on return, the list picks up the sales made in the meantime.</summary>
    public override void Hidden()
    {
        _scans?.Dispose();
        _scans = null;
        _opened = false;
    }

    private async Task OnScanAsync(ScanFeed item)
    {
        if (PostScreen.SaleOf(item) is { } sale) await ShowAsync(sale);
    }

    /// <summary>This invoice alone in the list, opened; a sale the server does not know yet says so.</summary>
    public async Task ShowAsync(Guid transactionId)
    {
        _opened = true;
        await RunAsync(async () =>
        {
            _listed++;
            int seq = ++_selection;
            if (await _core.SaleAsync(ContractIds.Text(transactionId)) is not { } detail)
            {
                ShowError(L("Vente pas encore reçue par le serveur (faite hors ligne) : réessayez plus tard.",
                    "Sale not yet received by the server (made offline): try again later."));
                return;
            }
            HistoryRefundOptions? options = await OptionsAsync(detail);
            if (seq != _selection) return;
            SearchBox.Text = detail.ReceiptNumber;
            NoResult.IsVisible = false;
            InvoiceRow row = RowOf(detail.TransactionId, detail.ReceiptNumber, detail.FinalizedAt, detail.MemberDisplayName, detail.GrandTotal, detail.Type, detail.CashierName);
            SetList([row], row);
            Show(detail, options);
        });
    }

    private async void OnSearch(object? sender, RoutedEventArgs e) => await SearchAsync();

    private async void OnSearchKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SearchAsync();
    }

    /// <summary>A complete invoice number (« RE5000123 ») is searched over all dates: the period does not hide it.</summary>
    private async Task SearchAsync()
    {
        string text = (SearchBox.Text ?? string.Empty).Trim();
        await RunAsync(async () =>
        {
            int seq = ++_listed;
            InvoiceSearchResult found = await InvoiceSearch.SearchAsync(Screen, text, From.SelectedDate, To.SelectedDate);
            if (seq != _listed) return;
            // Same order as the Date column (the end of the sale).
            List<InvoiceRow> rows = [.. found.Items.OrderByDescending(t => t.FinalizedAt)
                .Select(t => RowOf(t.TransactionId, t.InvoiceNumber, t.FinalizedAt, t.MemberDisplayName, t.GrandTotal, t.Type, t.CashierName))];
            SetList(rows, null);
            NoResult.Text = found.Invoice
                ? L($"Aucune facture {text}.", $"No invoice {text}.")
                : L("Aucune facture sur la période : élargissez les dates ou tapez le numéro complet de la facture.",
                    "No invoice in this period: widen the dates or type the full invoice number.");
            NoResult.IsVisible = rows.Count == 0;
            if (rows.Count == 1) Invoices.SelectedItem = rows[0];
        });
    }

    private InvoiceRow RowOf(string id, string invoice, Timestamp? closedAt, string customer, Money? total, string type, string cashier)
        => new(id, invoice, closedAt is null ? string.Empty : Screen.Format.DateTimeLabel(closedAt),
            customer.Length > 0 ? customer : L("Sans client", "No customer"), Screen.Format.Money(total), StatusText.Of(type, Lang), cashier);

    private void SetList(List<InvoiceRow> rows, InvoiceRow? selected)
    {
        _listing = true;
        Invoices.ItemsSource = rows;
        Invoices.SelectedItem = selected;
        _listing = false;
        if (selected is not null) return;
        // A detail still being read belongs to the former list: it does not come back.
        _selection++;
        Show(null, null);
    }

    /// <summary>Invoice selected in the list: its detail, unless a more recent request overtook it.</summary>
    private async void OnInvoiceSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_listing || Invoices.SelectedItem is not InvoiceRow row) return;
        await RunAsync(async () =>
        {
            int seq = ++_selection;
            Transaction? detail = await _core.SaleAsync(row.TransactionId);
            HistoryRefundOptions? options = detail is null ? null : await OptionsAsync(detail);
            if (seq == _selection) Show(detail, options);
        });
    }

    /// <summary>What the open shift may do with the sale; a failing read leaves Refund greyed out and goes to the report.</summary>
    private async Task<HistoryRefundOptions?> OptionsAsync(Transaction sale)
    {
        try
        {
            return await RefundDraft.OptionsAsync(Screen, sale.TransactionId);
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
            return null;
        }
    }

    /// <summary>The invoice's detail and its gestures; Refund only if the post says the open shift may.</summary>
    private void Show(Transaction? detail, HistoryRefundOptions? options)
    {
        _detail = detail;
        _options = options;
        NoDetail.IsVisible = detail is null;
        Detail.IsVisible = detail is not null;
        if (detail is null) return;
        DetailTitle.Text = L("Facture ", "Invoice ") + detail.ReceiptNumber;
        DetailMeta.Text = $"{Screen.Format.DateTimeLabel(detail.FinalizedAt)}   {detail.CashierName}   {detail.PostName}"
            + (string.IsNullOrWhiteSpace(detail.MemberDisplayName) ? string.Empty : L($"   Client : {detail.MemberDisplayName}", $"   Customer: {detail.MemberDisplayName}"));
        Lines.ItemsSource = detail.Lines.Select(l => new InvoiceLine(
            (l.ParentLineId.Length == 0 ? l.DisplayName : "   " + l.DisplayName) + ShowingText.Of(l.Admission, Screen, Lang),
            ScreenFormat.Units(l.Quantity).ToString("0.####", Lang.Culture),
            Screen.Format.Money(l.UnitPrice), Screen.Format.Money(l.LineTotal),
            ScreenFormat.Units(l.RefundedQuantity).ToString("0.####", Lang.Culture))).ToList();
        Totals.Text = $"{L("Sous-total", "Subtotal")} {Screen.Format.Money(detail.Subtotal)}   {L("Taxes", "Taxes")} {Screen.Format.Money(detail.TaxTotal)}   Total {Screen.Format.Money(detail.GrandTotal)}"
            + (detail.Refunds.Count > 0
                ? $"\n{L("Remboursements :", "Refunds:")} {string.Join(", ", detail.Refunds.Select(r => $"{r.InvoiceNumber} {Screen.Format.Money(r.GrandTotal)}"))}"
                : string.Empty);
        bool canRefund = options?.CanRefund == true;
        RefundButton.IsEnabled = canRefund;
        ToolTip.SetTip(RefundButton, canRefund ? null : L("Rien à rembourser sur cette facture, ou votre rôle ne le permet pas.", "Nothing to refund on this invoice, or your role does not allow it."));
        TicketsButton.IsVisible = detail.Lines.Any(l => l.Admission is not null);
        CustomerButton.IsVisible = ContractIds.TryGuid(detail.MemberId, out _);
    }

    private async void OnCustomer(object? sender, RoutedEventArgs e)
    {
        if (_detail is not { } detail || !ContractIds.TryGuid(detail.MemberId, out Guid member) || Shell is not { } shell) return;
        await shell.ShowCustomerAsync(member, ContractIds.TryGuid(detail.TransactionId, out Guid sale) ? sale : null);
    }

    private async void OnReprint(object? sender, RoutedEventArgs e) => await ReprintAsync(gift: false);

    private async void OnGift(object? sender, RoutedEventArgs e) => await ReprintAsync(gift: true);

    /// <summary>Copy of the invoice, or its gift receipt without prices, through the post's printer.</summary>
    private async Task ReprintAsync(bool gift)
    {
        if (_detail is not { } detail) return;
        ReprintButton.IsEnabled = GiftButton.IsEnabled = false;
        try
        {
            await RunAsync(() => _core.PrintReceiptAsync(detail.TransactionId, gift));
        }
        finally
        {
            ReprintButton.IsEnabled = GiftButton.IsEnabled = true;
        }
    }

    /// <summary>The tickets of the sale again (lost, or bought online): the engine's PDF, opened and printed by the system.</summary>
    private async void OnTickets(object? sender, RoutedEventArgs e)
    {
        if (_detail is not { } detail || TopLevel.GetTopLevel(this) is not { } top) return;
        TicketsButton.IsEnabled = false;
        try
        {
            await RunAsync(async () =>
            {
                byte[] tickets = await _core.TicketsAsync(detail.TransactionId);
                FileInfo file = await TicketFile.WriteAsync(Path.Combine(Path.GetTempPath(), "stilldeep-cinema"), detail.ReceiptNumber, tickets);
                if (!await top.Launcher.LaunchFileInfoAsync(file)) ShowError(L("Aucune application n'ouvre les PDF.", "No application opens PDF files."));
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError(ex.Message);
        }
        finally
        {
            TicketsButton.IsEnabled = true;
        }
    }

    /// <summary>The refund chosen in its dialog goes to the post; the invoice and the list are read again afterwards.</summary>
    private async void OnRefund(object? sender, RoutedEventArgs e)
    {
        if (_detail is not { } detail || _options is not { CanRefund: true } options) return;
        RefundDraft? waiting = _unconfirmed?.Sale.TransactionId == detail.TransactionId ? _unconfirmed : null;
        RefundDraft draft = waiting ?? new(Screen, detail, options) { Ask = question => InteractionChoiceDialog.ShowAsync(Context, question) };
        RefundDialog.RefundChoice? choice = waiting is null ? await RefundDialog.ShowAsync(Context, draft) : null;
        if (waiting is null && choice is null) return;
        RefundButton.IsEnabled = false;
        await RunAsync(async () =>
        {
            TransactionResponse? done;
            try
            {
                done = choice is null
                    ? await draft.ResendAsync()
                    : await draft.RefundAsync(choice.Picks, choice.MethodCode, choice.Reason, choice.ReturnToInventory, choice.MoneyBack);
            }
            finally
            {
                if (draft.Unconfirmed) _unconfirmed = draft;
                else if (ReferenceEquals(_unconfirmed, draft)) _unconfirmed = null;
            }
            if (done is null) return;
            // The extensions' notices, then the money to give back method by method; the post opens the drawer and prints the RF receipt itself.
            foreach (Notice notice in done.Notices) Notice(notice.Message, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
            Shell?.NotifySuccess(RefundDraft.DoneNotice(done, Screen.Format));
            await SearchAsync();
            // Another invoice already chosen, or this one alone in the list: its detail is on its way.
            if (Invoices.SelectedItem is not null) return;
            int seq = ++_selection;
            Transaction? after = await _core.SaleAsync(detail.TransactionId);
            HistoryRefundOptions? refreshed = after is null ? null : await OptionsAsync(after);
            if (seq == _selection) Show(after ?? detail, refreshed);
        });
        if (draft.Unconfirmed)
        {
            ShowError(L("La réponse du remboursement s'est perdue : ne rendez rien encore. Touchez Rembourser de nouveau pour la redemander, il ne sera jamais fait deux fois.",
                "The answer to the refund was lost: give nothing back yet. Press Refund again to ask for it, it is never made twice."));
        }
        // Refusal from the post or question cancelled: the invoice stays refundable, the button comes back.
        if (ReferenceEquals(_detail, detail)) RefundButton.IsEnabled = _options?.CanRefund == true;
    }

    private void ShowError(string message)
    {
        BannerText.Text = message;
        Banner.IsVisible = true;
    }

    /// <summary>A refusal from the post is told in the banner, in the post's language; any other error goes up.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        Banner.IsVisible = false;
        try
        {
            await action();
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _scans?.Dispose();
            _scans = null;
        }
        base.Dispose(disposing);
    }
}
