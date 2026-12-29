using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>
/// Check of the tickets at the door: a scanned or typed code goes to the engine, which admits it once and says why it refuses
/// another. The screen shows that answer and nothing more: it keeps no list and counts nobody.
/// </summary>
[SignedInPage]
public partial class TicketCheckView : PosView
{
    /// <summary>Every call this screen makes to the POS core (TicketCheckView.Core.cs).</summary>
    private readonly TicketCheckCore _core;

    private IReadOnlyDictionary<string, string> _names = new Dictionary<string, string>();
    private IDisposable? _scan;
    private bool _checking;

    public TicketCheckView(PosContext context) : base(context)
    {
        _core = new TicketCheckCore(Screen);
        InitializeComponent();
        CodeBox.PlaceholderText = L("Code du billet", "Ticket code");
        CheckButton.Content = L("Vérifier", "Check");
        ShowReady();
    }

    public override async Task ShownAsync()
    {
        _scan ??= Screen.ExpectRaw(OnReadAsync);
        CodeBox.Focus();
        try
        {
            _names = await _core.NamesAsync(Lang.Culture.Name);
        }
        catch (RpcException ex)
        {
            // Without the programme, the answer still comes: it only lacks the name of the film.
            Screen.Report(ex);
        }
    }

    public override void Hidden()
    {
        _scan?.Dispose();
        _scan = null;
    }

    private Task OnReadAsync(ScanFeed item)
        => item.ItemCase == ScanFeed.ItemOneofCase.Raw ? CheckAsync(item.Raw.Code) : Task.CompletedTask;

    private async void OnCheck(object? sender, RoutedEventArgs e) => await CheckAsync(CodeBox.Text);

    private async void OnCodeKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await CheckAsync(CodeBox.Text);
    }

    /// <summary>One ticket at a time: a second read during the answer is left out, the next one starts from it.</summary>
    private async Task CheckAsync(string? code)
    {
        if (_checking || string.IsNullOrWhiteSpace(code)) return;
        _checking = true;
        CodeBox.Text = string.Empty;
        try
        {
            Show(await _core.CheckAsync(code.Trim()));
        }
        catch (RpcException ex)
        {
            Show(admitted: false, L("Pas vérifié", "Not checked"), string.Empty, string.Empty, Screen.Explain(ex));
        }
        finally
        {
            _checking = false;
            CodeBox.Focus();
        }
    }

    private void ShowReady()
    {
        Word.Text = L("Prêt à lire un billet", "Ready to read a ticket");
        Film.IsVisible = Seat.IsVisible = false;
        Detail.Text = L("Scannez le code QR du billet. Son numéro imprimé (BI…) ne suffit pas.", "Scan the QR code of the ticket. Its printed number (BI…) is not enough.");
    }

    private void Show(StayTicketCheck check)
    {
        string word = check.Result switch
        {
            "valid" => L("Entrée admise", "Admitted"),
            "already_used" => L("Billet déjà utilisé", "Ticket already used"),
            "cancelled" => L("Billet annulé", "Ticket cancelled"),
            "expired" => L("Billet expiré", "Ticket expired"),
            "not_yet" => L("Trop tôt", "Too early"),
            _ => L("Billet non reconnu", "Ticket not recognized"),
        };
        string seat = check.Row.Length + check.Seat.Length > 0
            ? L("Rangée ", "Row ") + check.Row + L(", siège ", ", seat ") + check.Seat
            : string.Empty;
        List<string> details = [];
        if (check is { Result: "already_used", FirstUsedAt: { } used }) details.Add(L("Entré le ", "Entered on ") + Screen.Format.DateTimeLabel(used));
        if (check.ValidFrom is { } from && check.ValidTo is { } to) details.Add(L($"Valable du {Screen.Format.DateTimeLabel(from)} au {Screen.Format.DateTimeLabel(to)}", $"Valid from {Screen.Format.DateTimeLabel(from)} to {Screen.Format.DateTimeLabel(to)}"));
        if (check.EntryCount > 1) details.Add(L($"Billet {check.EntryNumber} de {check.EntryCount}", $"Ticket {check.EntryNumber} of {check.EntryCount}"));
        if (check.Provisional) details.Add(L("Vérifié hors ligne : le serveur confirmera.", "Checked offline: the server will confirm."));
        Show(check.Admitted, word, _names.GetValueOrDefault(check.ProductId) ?? string.Empty, seat, string.Join('\n', details));
    }

    private void Show(bool admitted, string word, string film, string seat, string detail)
    {
        Answer.Classes.Set("yes", admitted);
        Answer.Classes.Set("no", !admitted);
        Sign.Kind = admitted ? "check" : "fermer";
        Word.Text = word;
        Film.Text = film;
        Film.IsVisible = film.Length > 0;
        Seat.Text = seat;
        Seat.IsVisible = seat.Length > 0;
        Detail.Text = detail;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _scan?.Dispose();
        base.Dispose(disposing);
    }
}
