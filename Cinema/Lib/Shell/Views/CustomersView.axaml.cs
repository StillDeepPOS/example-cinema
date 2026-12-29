using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Grpc.Core;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>Row of the customer list, as the post's search returns it.</summary>
public sealed record MemberRow(Member Member, string Name, string Phone, string Email, string City, string FoundBy)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;
}

/// <summary>The customer's purchase: invoice, end, type, total and post, as the post returns them.</summary>
public sealed record PurchaseRow(Guid Id, string TransactionId, string Invoice, string Date, string Type, string Total, string Post)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Invoice;
}

/// <summary>
/// The customer's reservation, as the post returns it (<c>SalesService.ListReservations</c>): its state spelled out (open,
/// completed, cancelled with or without an amount kept) and what is left to pay.
/// </summary>
public sealed record ReservationRow(Guid Id, string TransactionId, string Number, string Date, string State, string Location,
    string Total, string Paid, string Balance, bool Open)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Number;

    /// <summary>The reservation's state: <c>status</c> "open", "completed" or "cancelled"; <c>cancelled_at</c> set once cancelled.</summary>
    public static ReservationRow From(Reservation reservation, ScreenFormat format, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(lang);
        bool open = reservation.Status == "open";
        string state = open ? lang.L("En cours", "Open")
            : reservation.CancelledAt is null ? lang.L("Terminée", "Completed")
            : reservation.Status == "cancelled" ? lang.L("Annulée", "Cancelled")
            : lang.L("Annulée, " + format.Money(reservation.Total) + " gardé", "Cancelled, " + format.Money(reservation.Total) + " kept");
        return new(
            ContractIds.TryGuid(reservation.TransactionId, out Guid id) ? id : Guid.Empty, reservation.TransactionId,
            reservation.Number, format.DateTimeLabel(reservation.OpenedAt), state,
            string.IsNullOrWhiteSpace(reservation.LocationName) ? "-" : reservation.LocationName,
            format.Cents(reservation.Total?.Cents ?? 0), format.Cents(reservation.Paid?.Cents ?? 0),
            format.Cents(reservation.BalanceDue?.Cents ?? 0), open);
    }
}

/// <summary>
/// Customer files, through the contract: every customer on opening, filtered while typing; one single search at the post
/// (<c>MemberService.SearchMembers</c>) covers name, phone, email, member number, card, address and invoice number. The
/// customer file opens only on demand (double-click, Open file, scan) and replaces the list until going back: Account tab
/// (<see cref="AccountPanel"/>: unpaid invoices, charge account, cards), Files tab, History tab (purchases,
/// reservations resumed at the register or cancelled from here). Any scan that carries a customer opens their file, the
/// scanned purchase already selected. In choice mode (sale), a double-click chooses the customer without opening their file.
/// </summary>
[RequiresPermission("member.search")]
public partial class CustomersView : PosView
{
    /// <summary>Cancelling a reservation gives money back: same right as a refund.</summary>
    private const string CancelPermission = "sales.refund";

    private const int SearchPageSize = 50;
    private const int PurchasesPageSize = 25;

    private enum CustomerTab
    {
        Account,
        Files,
        History,
    }

    private enum PastTab
    {
        Purchases,
        Reservations,
    }

    /// <summary>Every call this tab makes to the POS core (CustomersView.Core.cs).</summary>
    private readonly CustomersCore _core;

    /// <summary>Choice mode: label of the button that returns the customer, and the caller that receives it; null = Customers tab.</summary>
    private readonly string? _pickLabel;
    private readonly Func<CustomerChoice, Task>? _picked;

    private readonly CustomerFilesTab _files;
    private readonly AccountPanel _account;
    private IDisposable? _scans;

    /// <summary>Opened customer file; null: the list.</summary>
    private Member? _selected;

    /// <summary>Number of the last selection: the answer of an outdated selection never replaces the shown customer file.</summary>
    private int _selection;

    /// <summary>Number of the last search: an outdated list (next keystroke, file opened by a scan) is not shown.</summary>
    private int _search;

    /// <summary>The customer file left on screen dates from before a visit to another tab (sale done, card sold).</summary>
    private bool _stale;
    private bool _searched;
    private bool _assigning;

    private List<PurchaseRow> _purchases = [];

    public CustomersView(PosContext context, string? pickLabel = null, Func<CustomerChoice, Task>? picked = null) : base(context)
    {
        _core = new CustomersCore(context.Screen);
        InitializeComponent();
        _pickLabel = pickLabel;
        _picked = picked;
        _files = new CustomerFilesTab(context, ShowMessage);
        FilesHost.Content = _files;
        _account = new AccountPanel(context, ShowMessage);
        AccountHost.Content = _account;

        SearchBox.PlaceholderText = L("Nom, téléphone, courriel, carte, facture…", "Name, phone, email, card, invoice…");
        SearchButton.Content = L("Chercher", "Search");
        PickButton.Content = PickDetailButton.Content = pickLabel;
        PickButton.IsVisible = PickDetailButton.IsVisible = PickMode;
        OpenButton.Content = L("Ouvrir le dossier", "Open the file");
        NewText.Text = L("Nouveau client", "New customer");
        CreateSearchedButton.Content = L("Créer ce client", "Create this customer");
        MembersHead.Titles(L("Client", "Customer"), L("Téléphone", "Phone"), L("Courriel", "Email"), L("Ville", "City"), L("Trouvé par", "Found by"));

        BackText.Text = L("Liste", "List");
        EditButton.Content = L("Modifier", "Edit");
        CardText.Text = L("Émettre une carte", "Issue a card");
        AddressesLabel.Text = L("Adresses", "Addresses");
        CardsLabel.Text = L("Cartes", "Cards");
        NoteLabel.Text = L("Note", "Note");
        AccountTab.Content = L("Compte", "Account");
        FilesTab.Content = L("Fichiers", "Files");
        HistoryTab.Content = L("Historique", "History");

        PurchasesTab.Content = L("Achats", "Purchases");
        ReservationsTab.Content = L("Réservations", "Reservations");
        InvoiceText.Text = L("Voir la facture", "View the invoice");
        InvoiceButton.IsVisible = ReservationInvoiceButton.IsVisible = OpensInvoices;
        PurchasesHead.Titles(L("Facture", "Invoice"), L("Date", "Date"), L("Type", "Type"), L("Total", "Total"), L("Poste", "Register"));
        ResumeButton.Content = L("Reprendre à la caisse", "Resume at the register");
        CancelReservationButton.Content = L("Annuler la réservation", "Cancel the reservation");
        ReservationInvoiceButton.Content = L("Voir la facture", "View the invoice");
        ReservationsHead.Titles(L("Numéro", "Number"), L("Date", "Date"), L("État", "Status"), L("Emplacement", "Location"),
            L("Total", "Total"), L("Payé", "Paid"), L("Solde dû", "Balance due"));

        ShowReservationButtons();
    }

    private bool PickMode => _picked is not null;

    private bool OpensInvoices => Shell is { OpensInvoices: true };

    /// <summary>Customer of the opened file; null without a file.</summary>
    private Guid? SelectedId => _selected is { } member && ContractIds.TryGuid(member.MemberId, out Guid id) ? id : null;

    // ---- Screen shown or hidden ------------------------------------------------------------------------------------------

    /// <summary>Screen shown: the post's reads come back to it, the search has focus, a customer file left open is read again.</summary>
    public override async Task ShownAsync()
    {
        _scans ??= Screen.ExpectCustomers(OnScanAsync);
        if (_stale && _selected is { } member)
        {
            _stale = false;
            await RunAsync(() => ReopenAsync(member.MemberId));
        }
        else if (_selected is null && !_searched)
        {
            await SearchAsync();
        }
        if (_selected is null) SearchBox.Focus();
    }

    /// <summary>Screen left: reads go to the next screen, the customer file will be read again on return.</summary>
    public override void Hidden()
    {
        _scans?.Dispose();
        _scans = null;
        _stale = true;
    }

    /// <summary>Read awaited by this screen: the customer it designates, and a receipt's purchase already selected.</summary>
    private async Task OnScanAsync(ScanFeed item)
    {
        if (item.ItemCase != ScanFeed.ItemOneofCase.Read || item.Read is not { Found: true } read) return;
        if (!ContractIds.TryGuid(read.MemberId, out Guid member))
        {
            ShowMessage(L("Ce code ne désigne aucun client.", "This code does not point to any customer."), error: true);
            return;
        }
        Guid? purchase = read.Receipt is { } receipt && ContractIds.TryGuid(receipt.TransactionId, out Guid sale) ? sale : null;
        await ShowAsync(member, purchase);
    }

    /// <summary>This customer's account: unpaid invoices, charge account, cards.</summary>
    public async Task ShowAccountAsync(Guid memberId)
    {
        await ShowAsync(memberId, null);
        ShowTab(CustomerTab.Account);
    }

    /// <summary>This customer's file; <paramref name="transactionId"/> already selected in their purchases.</summary>
    public async Task ShowAsync(Guid memberId, Guid? transactionId)
    {
        _stale = false;
        _search++;
        await RunAsync(async () =>
        {
            int seq = ++_selection;
            Member profile = await _core.MemberAsync(ContractIds.Text(memberId));
            await ShowProfileAsync(seq, profile, related: true);
            if (transactionId is { } id && seq == _selection) await SelectPurchaseAsync(id);
        });
    }

    // ---- List --------------------------------------------------------------------------------------------------------------

    /// <summary>The list follows the typing, once the cashier pauses briefly.</summary>
    private async void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        int request = ++_search;
        await Task.Delay(250);
        if (request == _search) await SearchAsync();
    }

    private async void OnSearchKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SearchAsync();
    }

    private async void OnSearch(object? sender, RoutedEventArgs e) => await SearchAsync();

    /// <summary>Customers for whom each typed word is contained in a field; empty field: all.</summary>
    private async Task SearchAsync()
    {
        string text = SearchBox.Text ?? string.Empty;
        int request = ++_search;
        await RunAsync(async () =>
        {
            SearchMembersResponse page = await _core.SearchAsync(text, SearchPageSize);
            if (request != _search) return;
            _searched = true;
            List<MemberRow> rows = [.. page.Items.Select(m => new MemberRow(m, m.DisplayName, m.Phone, m.Email, m.City, MatchedOnName(m.MatchedOn)))];
            Members.ItemsSource = rows;
            Members.SelectedItem = rows.Count == 1 ? rows[0] : null;
            NoResult.IsVisible = rows.Count == 0 && !string.IsNullOrWhiteSpace(text);
            NoResultText.Text = L($"Aucun client pour « {text.Trim()} ».", $"No customer for \"{text.Trim()}\".");
            ShowListButtons();
        });
    }

    private MemberRow? SelectedRow => Members.SelectedItem as MemberRow;

    private void OnMemberSelected(object? sender, SelectionChangedEventArgs e) => ShowListButtons();

    private void ShowListButtons() => PickButton.IsEnabled = OpenButton.IsEnabled = SelectedRow is not null;

    /// <summary>Double-click on a row: in choice mode this customer, without waiting for their file; otherwise their file.</summary>
    private async void OnMemberActivated(object? sender, TappedEventArgs e)
    {
        if (SelectedRow is not { } row) return;
        if (_picked is { } picked) await picked(CustomerChoice.From(row.Member));
        else await OpenAsync(row.Member.MemberId);
    }

    private async void OnOpenSelected(object? sender, RoutedEventArgs e)
    {
        if (SelectedRow is { } row) await OpenAsync(row.Member.MemberId);
    }

    private Task OpenAsync(string memberId) => RunAsync(() => ReopenAsync(memberId));

    /// <summary>The customer file is read at the post (<c>GetMemberByNumber</c>), with its account and its history.</summary>
    private async Task ReopenAsync(string memberId)
    {
        int seq = ++_selection;
        await ShowProfileAsync(seq, await _core.FindMemberAsync(memberId) ?? _selected, related: true);
    }

    /// <summary>Back to the list read again (customer created or edited); the customer left stays selected.</summary>
    private async void OnBack(object? sender, RoutedEventArgs e)
    {
        string? left = _selected?.MemberId;
        _selection++;
        _selected = null;
        ShowPanes();
        await SearchAsync();
        if (Members.ItemsSource is List<MemberRow> rows && rows.Find(r => r.Member.MemberId == left) is { } row)
        {
            Members.SelectedItem = row;
            Members.ScrollIntoView(row);
        }
        else
        {
            SearchBox.Focus();
        }
    }

    private async void OnPick(object? sender, RoutedEventArgs e)
    {
        if (_picked is not { } picked) return;
        if (_selected is { } member) await picked(CustomerChoice.From(member));
        else if (SelectedRow is { } row) await picked(CustomerChoice.From(row.Member));
    }

    // ---- Customer file -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// Customer file of the selection <paramref name="seq"/>; a more recent selection already replaced it: nothing moves. With
    /// <paramref name="related"/>, the account, the purchases and the reservations are read together.
    /// </summary>
    private async Task ShowProfileAsync(int seq, Member? profile, bool related)
    {
        if (seq != _selection) return;
        // Another customer: the previous one's account, purchases and reservations do not stay, nor their buttons, during the read.
        if (_selected?.MemberId != profile?.MemberId)
        {
            _account.Clear();
            _purchases = [];
            Purchases.ItemsSource = _purchases;
            Reservations.ItemsSource = null;
            ShowReservationButtons();
        }
        _selected = profile;
        ShowPanes();
        if (profile is null) return;
        ShowProfile(profile);
        if (!related || !ContractIds.TryGuid(profile.MemberId, out Guid memberId)) return;
        _files.Show(memberId, seq);
        await LoadRelatedAsync(seq, memberId);
    }

    private void ShowPanes()
    {
        ListPane.IsVisible = _selected is null;
        DetailPane.IsVisible = _selected is not null;
    }

    private void ShowProfile(Member member)
    {
        Initials.Text = MainShell.Initials(member.DisplayName);
        MemberName.Text = member.DisplayName;
        Fields.Children.Clear();
        Fields.Children.Add(Field(L("Téléphone", "Phone"), Fallback(member.Phone)));
        Fields.Children.Add(Field(L("Courriel", "Email"), Fallback(member.Email).Replace("@", BreakHere + "@", StringComparison.Ordinal)));
        Fields.Children.Add(Field(L("Langue", "Language"), LocaleName(member.Locale)));
        Fields.Children.Add(Field(L("Naissance", "Date of birth"), member.DateOfBirth is { } birth ? Lang.Date(birth.ToDateTime()) : "-"));
        Fields.Children.Add(Field(L("Client depuis", "Customer since"), member.JoinedAt is { } since ? Screen.Format.DateLabel(Screen.Format.Wall(since)) : "-"));
        Fields.Children.Add(Field(L("Statut", "Status"), StatusName(member.Status)));
        Fields.Children.Add(Field(L("Infolettre", "Newsletter"), member.NewsletterOptIn ? L("Abonné", "Subscribed") : L("Non abonné", "Not subscribed")));
        AddressesText.Text = member.Addresses.Count == 0 ? "-" : string.Join(Environment.NewLine,
            member.Addresses.OrderByDescending(a => a.IsPrimary).Select(a => string.Join(", ",
                new[] { a.Line1, a.Line2, a.City, a.Region, a.PostalCode }.Where(p => !string.IsNullOrWhiteSpace(p)))));
        CardsText.Text = member.Cards.Count == 0 ? "-" : string.Join(Environment.NewLine, member.Cards.Select(c => $"{c.Code}  {c.TemplateName}"));
        NoteText.Text = Fallback(member.Notes);
        StatsText.Text = StatsOf(member.Stats);
    }

    /// <summary>A field of the customer file as a tile: its name in small, its value below (never cut: it wraps).</summary>
    /// <summary>Zero-width space: a long address breaks before its « @ », never inside a word.</summary>
    private const string BreakHere = "\u200B";

    private static Border Field(string label, string value) => new()
    {
        Classes = { "field-tile" },
        Child = new StackPanel
        {
            Classes = { "field" },
            Children =
            {
                new TextBlock { Text = label, Classes = { "label" } },
                new TextBlock { Text = value, Classes = { "strong" }, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
            },
        },
    };

    /// <summary>The profile only carries the counters: the account, the purchases and the reservations are read together.</summary>
    private async Task LoadRelatedAsync(int seq, Guid memberId)
    {
        Task account = _account.ShowAsync(memberId);
        CustomerHistory history = await _core.HistoryAsync(memberId, PurchasesPageSize);
        await account;
        if (seq != _selection) return;
        _purchases = [.. history.Purchases.Select(t => PurchaseOf(t.TransactionId, t.InvoiceNumber, t.FinalizedAt, t.Type, t.GrandTotal, t.PostName))];
        Purchases.ItemsSource = _purchases;
        Reservations.ItemsSource = history.Reservations.Select(r => ReservationRow.From(r, Screen.Format, Lang)).ToList();
        ShowReservationButtons();
    }

    private PurchaseRow PurchaseOf(string transactionId, string invoice, Timestamp? closedAt, string type, Money? total, string post) => new(
        ContractIds.TryGuid(transactionId, out Guid id) ? id : Guid.Empty, transactionId, invoice,
        closedAt is null ? string.Empty : Screen.Format.DateTimeLabel(closedAt), StatusText.Of(type, Lang), Screen.Format.Money(total), post);

    /// <summary>A purchase older than the loaded page is added on top to be shown.</summary>
    private async Task SelectPurchaseAsync(Guid transactionId)
    {
        int seq = _selection;
        PurchaseRow? purchase = _purchases.Find(t => t.Id == transactionId);
        if (purchase is null && await _core.SaleAsync(transactionId) is { } sale)
        {
            // Another customer chosen during the read: their history does not receive the previous one's purchase.
            if (seq != _selection) return;
            purchase = PurchaseOf(sale.TransactionId, sale.ReceiptNumber, sale.FinalizedAt, sale.Type, sale.GrandTotal, sale.PostName);
            _purchases = [purchase, .. _purchases];
            Purchases.ItemsSource = _purchases;
        }
        ShowTab(CustomerTab.History);
        ShowPast(PastTab.Purchases);
        Purchases.SelectedItem = purchase;
        if (purchase is not null) Purchases.ScrollIntoView(purchase);
    }

    // ---- Customer file gestures ----------------------------------------------------------------------------------------------

    /// <summary>Search without result: the record opens with what was searched.</summary>
    private async void OnCreateSearched(object? sender, RoutedEventArgs e) => await CreateAsync(SearchBox.Text);

    private async void OnNew(object? sender, RoutedEventArgs e) => await CreateAsync(null);

    /// <summary>The record is created under an id chosen for this gesture: a repeated send finds the record already made.</summary>
    private async Task CreateAsync(string? searched)
    {
        if (await CustomerEditDialog.ShowAsync(Context, null, searched) is not { } form) return;
        await SaveAsync(() => _core.CreateAsync(form), created: true);
    }

    /// <summary>Only what was typed changes (<c>UpdateMember</c>); an erased name goes in <c>clear_fields</c>.</summary>
    private async void OnEdit(object? sender, RoutedEventArgs e)
    {
        if (_selected is not { } member) return;
        if (await CustomerEditDialog.ShowAsync(Context, member) is not { } form) return;
        await SaveAsync(() => _core.UpdateAsync(member, form), created: false);
    }

    /// <summary>In choice mode, the created customer is also the chosen customer.</summary>
    private Task SaveAsync(Func<Task<Member>> save, bool created) => RunAsync(async () =>
    {
        int seq = _selection;
        Member saved = await save();
        if (created && _picked is { } picked)
        {
            await picked(CustomerChoice.From(saved));
            return;
        }
        // Another customer opened during the call: the record is saved, the screen stays on theirs.
        if (seq == _selection) await ShowProfileAsync(++_selection, saved, related: true);
    });

    /// <summary>Each touch creates a card on the server: the button greys out during the call, and the issued number is told.</summary>
    private async void OnAssignCard(object? sender, RoutedEventArgs e)
    {
        if (_selected is not { } member || _assigning) return;
        int seq = _selection;
        _assigning = true;
        CardButton.IsEnabled = false;
        try
        {
            await RunAsync(async () =>
            {
                MemberCard card = await _core.AssignCardAsync(member.MemberId);
                await ShowProfileAsync(seq, await _core.FindMemberAsync(member.MemberId) ?? member, related: false);
                ShowMessage(L($"Carte {card.Code} émise pour {member.DisplayName}.", $"Card {card.Code} issued to {member.DisplayName}."), error: false);
            });
        }
        finally
        {
            _assigning = false;
            CardButton.IsEnabled = true;
        }
    }

    // ---- Tabs -------------------------------------------------------------------------------------------------------------

    private void OnAccountTab(object? sender, RoutedEventArgs e) => ShowTab(CustomerTab.Account);

    private void OnFilesTab(object? sender, RoutedEventArgs e) => ShowTab(CustomerTab.Files);

    private void OnHistoryTab(object? sender, RoutedEventArgs e) => ShowTab(CustomerTab.History);

    private void ShowTab(CustomerTab tab)
    {
        AccountTab.IsChecked = AccountHost.IsVisible = tab == CustomerTab.Account;
        FilesTab.IsChecked = FilesHost.IsVisible = tab == CustomerTab.Files;
        HistoryTab.IsChecked = HistoryPane.IsVisible = tab == CustomerTab.History;
    }

    private void OnPurchasesTab(object? sender, RoutedEventArgs e) => ShowPast(PastTab.Purchases);

    private void OnReservationsTab(object? sender, RoutedEventArgs e) => ShowPast(PastTab.Reservations);

    private void ShowPast(PastTab tab)
    {
        PurchasesTab.IsChecked = PurchasesPane.IsVisible = tab == PastTab.Purchases;
        ReservationsTab.IsChecked = ReservationsPane.IsVisible = tab == PastTab.Reservations;
    }

    // ---- History ----------------------------------------------------------------------------------------------------------

    private async void OnOpenInvoice(object? sender, RoutedEventArgs e) => await OpenInvoiceAsync((Purchases.SelectedItem as PurchaseRow)?.Id);

    private async void OnPurchaseActivated(object? sender, TappedEventArgs e) => await OpenInvoiceAsync((Purchases.SelectedItem as PurchaseRow)?.Id);

    private async void OnOpenReservation(object? sender, RoutedEventArgs e) => await OpenInvoiceAsync(SelectedReservation?.Id);

    private async void OnReservationActivated(object? sender, TappedEventArgs e) => await OpenInvoiceAsync(SelectedReservation?.Id);

    /// <summary>The invoice opens in the Invoices tab; opened in choice mode, the customer file closes its dialog first.</summary>
    private async Task OpenInvoiceAsync(Guid? transactionId)
    {
        if (!OpensInvoices || transactionId is not { } id || LeaveToShell() is not { } shell) return;
        await shell.ShowInvoiceAsync(id);
    }

    /// <summary>
    /// The main window; opened from a choice dialog (sale), the customer file closes its dialogs so the invoice
    /// or the resumed reservation shows in front.
    /// </summary>
    private MainShell? LeaveToShell()
    {
        Window? window = TopLevel.GetTopLevel(this) as Window;
        while (window is PosDialog dialog)
        {
            window = dialog.Owner as Window;
            dialog.Close();
        }
        return Shell;
    }

    private ReservationRow? SelectedReservation => Reservations.SelectedItem as ReservationRow;

    private void OnReservationSelected(object? sender, SelectionChangedEventArgs e) => ShowReservationButtons();

    /// <summary>Resume: a reservation in progress. Cancel: in addition, the right to refund and a shift open here.</summary>
    private void ShowReservationButtons()
    {
        bool open = SelectedReservation is { Open: true };
        bool canCancel = Screen.Can(CancelPermission);
        ResumeButton.IsEnabled = open;
        CancelReservationButton.IsEnabled = open && canCancel && Screen.State.Shift?.Status == ShiftStatus.Open;
        ToolTip.SetTip(CancelReservationButton, canCancel ? null : L("Votre rôle ne permet pas d'annuler une réservation.", "Your role does not allow cancelling a reservation."));
        ReservationInvoiceButton.IsEnabled = SelectedReservation is not null;
    }

    /// <summary>The reservation goes to the register, reserved lines frozen; a refusal is told at the register.</summary>
    private async void OnResumeReservation(object? sender, RoutedEventArgs e)
    {
        if (SelectedReservation is not { } row) return;
        await RunAsync(async () =>
        {
            if (LeaveToShell() is { } shell) await shell.ResumeReservationAsync(row.Id);
        });
    }

    /// <summary>
    /// The post's preview first (what is kept, what is given back), then the method and reason dialog, then the cancellation at
    /// the amount shown. An extension's question is asked and the gesture goes again with the answer.
    /// </summary>
    private async void OnCancelReservation(object? sender, RoutedEventArgs e)
    {
        if (SelectedReservation is not { } row || SelectedId is not { } member) return;
        int seq = _selection;
        await RunAsync(async () =>
        {
            ReservationCancel cancel = new(Screen, row.TransactionId) { Ask = question => InteractionChoiceDialog.ShowAsync(Context, question) };
            if (await cancel.PreviewAsync(string.Empty, string.Empty) is not { } preview) return;
            PostConfig config = await _core.PostConfigAsync();
            if (await ReservationCancelDialog.ShowAsync(Context, cancel, preview, config.PaymentMethods) is null) return;
            if (await cancel.CancelAsync() is not { } cancelled) return;
            Shell?.NotifySuccess(ReservationCancelDialog.Notice(cancelled, row.Number, config, Screen.Format, Lang));
            // Another customer opened meanwhile: this one's reservations and account are not written over theirs.
            if (seq != _selection) return;
            ShowMessage(cancelled.Refund is { Cents: > 0 } refund
                ? L($"Réservation {row.Number} annulée : rendez {Screen.Format.Money(refund)}.", $"Reservation {row.Number} cancelled: give back {Screen.Format.Money(refund)}.")
                : L($"Réservation {row.Number} annulée.", $"Reservation {row.Number} cancelled."), error: false);
            await LoadRelatedAsync(seq, member);
        });
    }

    // ---- Texts -------------------------------------------------------------------------------------------------------------

    private static string Fallback(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value;

    private string LocaleName(string? locale) => locale?.Split('-')[0] switch
    {
        null or "" => "-",
        "fr" => L("Français", "French"),
        "en" => L("Anglais", "English"),
        _ => locale,
    };

    private string StatusName(MemberStatus status) => status switch
    {
        MemberStatus.Active => L("Actif", "Active"),
        MemberStatus.Suspended => L("Suspendu", "Suspended"),
        _ => L("Inactif", "Inactive"),
    };

    /// <summary>Field that matched the search (the post's <c>matched_on</c>), as a readable word.</summary>
    private string MatchedOnName(string? field) => field switch
    {
        "name" => L("Nom", "Name"),
        "email" => L("Courriel", "Email"),
        "phone" => L("Téléphone", "Phone"),
        "card" => L("Carte", "Card"),
        "address" => L("Adresse", "Address"),
        "member_number" => L("Numéro de client", "Customer number"),
        "invoice" => L("Facture", "Invoice"),
        null or "" => string.Empty,
        string other => other,
    };

    /// <summary>The record's counters, as the post returns them (purchases, total spent, last visit).</summary>
    private string StatsOf(MemberStats? counts)
    {
        MemberStats stats = counts ?? new MemberStats();
        return L(string.Create(Lang.Culture, $"{stats.TransactionCount} {(stats.TransactionCount > 1 ? "achats" : "achat")}   "),
                string.Create(Lang.Culture, $"{stats.TransactionCount} {(stats.TransactionCount == 1 ? "purchase" : "purchases")}   "))
            + L($"{Screen.Format.Money(stats.TotalSpent)} cumul   ", $"{Screen.Format.Money(stats.TotalSpent)} total   ")
            + L($"dernière visite {Screen.Format.DateTimeLabel(stats.LastVisitAt)}", $"last visit {Screen.Format.DateTimeLabel(stats.LastVisitAt)}");
    }

    // ---- Notices -----------------------------------------------------------------------------------------------------------

    private void ShowMessage(string message, bool error)
    {
        BannerText.Text = message;
        Banner.Classes.Set("ok", !error);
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
            ShowMessage(Screen.Explain(ex), error: true);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _scans?.Dispose();
            _scans = null;
            _files.Dispose();
            _account.Dispose();
        }
        base.Dispose(disposing);
    }
}
