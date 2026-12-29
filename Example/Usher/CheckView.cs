using SimpleCinema.Core;
using SimpleCinema.Forms;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimpleCinema.Usher;

/// <summary>
/// The entrance: a scanner types the code of the ticket and Enter, and the engine's answer fills the screen, green or red.
/// </summary>
[SignedInPage]
internal sealed class CheckView : UserControl
{
    private readonly StillDeepPost _post;
    private readonly TextBox _code = new() { Dock = DockStyle.Top };
    private readonly Label _answer = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(DefaultFont.FontFamily, 28) };

    public CheckView(StillDeepPost post)
    {
        _post = post;
        _answer.Text = Lang.T("Scannez un billet", "Scan a ticket");
        Controls.Add(_answer);
        Controls.Add(_code);
        _code.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await CheckAsync();
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        BeginInvoke(_code.Focus);
    }

    private async Task CheckAsync()
    {
        string code = _code.Text.Trim();
        _code.Clear();
        if (code.Length == 0) return;
        _answer.Text = string.Empty;
        _answer.BackColor = DefaultBackColor;
        await Ui.RunAsync(_post, null, async () =>
        {
            StayTicketCheck check = await _post.Door.CheckAsync(code);
            string seat = check.Seat.Length > 0 ? Environment.NewLine + Lang.T($"Rangée {check.Row}, siège {check.Seat}", $"Row {check.Row}, seat {check.Seat}") : string.Empty;
            _answer.Text = ResultText(check.Result) + seat;
            _answer.BackColor = check.Admitted ? Color.PaleGreen : Color.LightCoral;
        });
    }

    private static string ResultText(string result) => result switch
    {
        "valid" => Lang.T("Entrée admise", "Admitted"),
        "already_used" => Lang.T("Billet déjà utilisé", "Ticket already used"),
        "cancelled" => Lang.T("Billet annulé", "Ticket cancelled"),
        "expired" => Lang.T("Billet expiré", "Ticket expired"),
        "not_yet" => Lang.T("Trop tôt", "Too early"),
        _ => Lang.T("Billet non reconnu", "Ticket not recognized"),
    };
}
