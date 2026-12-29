using SimpleCinema.Core;
using SimpleCinema.Forms;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimpleCinema.Kiosk;

/// <summary>
/// The kiosk: nobody signs in, the post holds its own shift (<see cref="StillDeepPost.OpenServiceAsync"/>). The films and the seats
/// are those of the box office; the sale is paid by card, whole, in one gesture.
/// </summary>
[PublicPage]
internal sealed class KioskWindow : Form
{
    private readonly ListView _lines = Ui.List((Lang.T("Billets", "Tickets"), 230), (Lang.T("Qté", "Qty"), 50), (Lang.T("Total", "Total"), 80));
    private readonly Label _totals = new() { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
    private readonly Panel _sale = new() { Dock = DockStyle.Right, Width = 380 };
    private StillDeepPost? _post;
    private bool _stopped;

    public KioskWindow()
    {
        Text = Lang.T("Borne", "Kiosk");
        Width = 1280;
        Height = 760;
        StartPosition = FormStartPosition.CenterScreen;
        FlowLayoutPanel buttons = Ui.Row(Ui.Button(Lang.T("Payer par carte", "Pay by card"), OnPay), Ui.Button(Lang.T("Recommencer", "Start over"), OnStartOver));
        buttons.Dock = DockStyle.Bottom;
        _sale.Controls.Add(_lines);
        _sale.Controls.Add(_totals);
        _sale.Controls.Add(buttons);
    }

    /// <summary>Starts StillDeep inside this process, opens the shift of the kiosk, then shows the films.</summary>
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            _post = await StillDeepPost.StartAsync(Lang.Culture, new StillDeep.Pos.Devices.Windows.WindowsPosDevices());
            await _post.OpenServiceAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Ui.Error(Lang.T("La borne n'a pas démarré : ", "The kiosk did not start: ") + StillDeepPost.ExplainStart(ex));
            Close();
            return;
        }
        // A sale left by a stop of the kiosk comes back: its customer is gone.
        await Ui.RunAsync(_post, null, async () =>
        {
            await _post.Sale.StartAsync();
            await _post.Sale.CancelAsync();
        });
        _post.Sale.Changed += Render;
        Controls.Add(new ShowsView(_post) { Dock = DockStyle.Fill });
        Controls.Add(_sale);
        Render();
    }

    /// <summary>The sale exactly as the register returned it, or the invoice just paid.</summary>
    private void Render()
    {
        if (_post is not { } post) return;
        Cart? cart = post.Sale.Current;
        _lines.Items.Clear();
        foreach (CartLine line in cart?.Lines ?? [])
        {
            _lines.Items.Add(new ListViewItem([line.DisplayName, post.Format.Quantity(line.Quantity, line.SaleUnit), post.Format.Money(line.ShownSubtotal)]));
        }
        _totals.Text = cart is not null
            ? $"{Lang.T("Taxes : ", "Taxes: ")}{post.Format.Money(cart.TaxTotal)}{Environment.NewLine}{Lang.T("Total : ", "Total: ")}{post.Format.Money(cart.GrandTotal)}"
            : post.Sale.LastSale is { } sold ? Lang.T($"Merci ! Facture {sold.ReceiptNumber}. Prenez vos billets.", $"Thank you! Invoice {sold.ReceiptNumber}. Take your tickets.")
            : Lang.T("Choisissez un film.", "Choose a film.");
    }

    /// <summary>A real kiosk asks its card terminal for the amount due here, and pays only when the bank accepts.</summary>
    private async void OnPay(object? sender, EventArgs e)
    {
        if (_post is not { Sale.Current.Lines.Count: > 0 } post) return;
        await Ui.RunAsync(post, sender as Control, async () =>
        {
            PaymentMethodInfo? card = (await post.Sale.PaymentMethodsAsync()).FirstOrDefault(m => m.Category == "credit_card");
            if (card is null)
            {
                Ui.Info(Lang.T("Cette borne ne prend aucune carte.", "This kiosk takes no card."));
                return;
            }
            if (!post.Sale.InPayment) await post.Sale.BeginPaymentAsync();
            await post.Sale.SelectPaymentMethodAsync(card.Code);
            if (post.Sale.Current is { RemainingDue: { } due }) await post.Sale.PayAsync(card.Code, due);
        });
    }

    private async void OnStartOver(object? sender, EventArgs e)
    {
        if (_post is { } post) await Ui.RunAsync(post, sender as Control, post.Sale.CancelAsync);
    }

    /// <summary>Closing the window stops StillDeep cleanly first.</summary>
    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_stopped || _post is not { } post) return;
        e.Cancel = true;
        _stopped = true;
        await post.DisposeAsync();
        Close();
    }
}
