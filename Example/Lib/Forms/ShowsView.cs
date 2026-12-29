using SimpleCinema.Core;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimpleCinema.Forms;

/// <summary>
/// The showings on sale on the left; for the one selected, its section, the tickets at each price and the seats. « Add » puts the
/// tickets into the sale, where the engine prices them and holds the seats.
/// </summary>
[RequiresPermission("sales.create_cart")]
public sealed class ShowsView : UserControl
{
    private readonly StillDeepPost _post;
    private readonly ListView _showings = Ui.List((Lang.T("Film", "Film"), 210), (Lang.T("Quand", "When"), 150), (Lang.T("Salle", "Hall"), 120), (Lang.T("Places", "Left"), 60));
    private readonly ComboBox _sections = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, DisplayMember = nameof(TicketingShowingSection.Name) };
    private readonly FlowLayoutPanel _prices = new() { Dock = DockStyle.Top, AutoSize = true };
    private readonly FlowLayoutPanel _hall = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
    private readonly List<string> _seats = [];
    private int _lines;

    public ShowsView(StillDeepPost post)
    {
        _post = post;
        Panel tickets = new() { Dock = DockStyle.Fill };
        tickets.Controls.Add(_hall);
        tickets.Controls.Add(_prices);
        tickets.Controls.Add(Ui.Row(_sections, Ui.Button(Lang.T("Ajouter les billets", "Add the tickets"), OnAdd), Ui.Button(Lang.T("Actualiser", "Refresh"), async (_, _) => await LoadAsync())));
        SplitContainer halves = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 60 };
        halves.Panel1.Controls.Add(_showings);
        halves.Panel2.Controls.Add(tickets);
        Controls.Add(halves);
        _showings.SelectedIndexChanged += (_, _) => ShowSections();
        _sections.SelectedIndexChanged += async (_, _) => await ShowSectionAsync();
        post.Sale.Changed += OnSaleChanged;
    }

    private EventSchedule? Showing => Ui.Selected<ShowTime>(_showings)?.Showing;

    private TicketingShowingSection? Section => _sections.SelectedItem as TicketingShowingSection;

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await LoadAsync();
    }

    private async Task LoadAsync()
        => await Ui.RunAsync(_post, null, async () =>
        {
            string selected = Showing?.ScheduleId ?? string.Empty;
            IReadOnlyList<ShowTime> found = await _post.Shows.OnSaleAsync();
            _showings.BeginUpdate();
            _showings.Items.Clear();
            foreach (ShowTime time in found)
            {
                _showings.Items.Add(new ListViewItem([time.Show.DisplayName, _post.Format.DateTimeLabel(time.Showing.StartsAt), time.Showing.RoomLabel,
                    time.Showing.HasAvailable ? time.Showing.Available.ToString(Lang.Culture) : string.Empty]) { Tag = time, Selected = time.Showing.ScheduleId == selected });
            }
            _showings.EndUpdate();
            ShowSections();
        });

    /// <summary>A hall without sections has its prices on the showing itself: nothing to choose.</summary>
    private void ShowSections()
    {
        // Never null: a combo box without a source forgets which property it displays.
        _sections.DataSource = Showing?.Sections.ToList() ?? [];
        _sections.Visible = Showing is { Sections.Count: > 0 };
        if (Section is null) _ = ShowSectionAsync();
    }

    /// <summary>The prices of the section, and its seats when they are numbered.</summary>
    private async Task ShowSectionAsync()
    {
        Clear(_prices);
        Clear(_hall);
        _seats.Clear();
        if (Showing is not { } showing) return;
        TicketingShowingSection? section = Section;
        foreach (TicketingShowingPrice price in Shows.Prices(showing, section))
        {
            _prices.Controls.Add(new Label { Text = $"{price.Label} {_post.Format.Money(price.Amount)}", AutoSize = true, Padding = new Padding(6, 6, 0, 0) });
            _prices.Controls.Add(new NumericUpDown { Maximum = 50, Width = 50, Tag = price.TierId });
        }
        if (section is not { Assigned: true }) return;
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<IGrouping<string, Seat>> rows = await _post.Shows.SeatsAsync(showing.ScheduleId, section.SectionId);
            if (Showing != showing || Section != section) return; // another showing or section was chosen meanwhile
            Clear(_hall);
            _hall.SuspendLayout();
            foreach (IGrouping<string, Seat> row in rows)
            {
                FlowLayoutPanel line = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
                line.Controls.Add(new Label { Text = row.Key, Width = 28, TextAlign = ContentAlignment.MiddleRight, Height = 28 });
                line.Controls.AddRange([.. row.Select(Square)]);
                _hall.Controls.Add(line);
            }
            _hall.ResumeLayout();
        });
    }

    /// <summary>A free seat is chosen by a click; the others are greyed.</summary>
    private CheckBox Square(Seat seat)
    {
        CheckBox square = new() { Appearance = Appearance.Button, Text = seat.SeatNumber, Size = new Size(36, 28), Margin = new Padding(1), TextAlign = ContentAlignment.MiddleCenter, Enabled = seat.Status == SeatStatus.Available };
        if (square.Enabled) square.BackColor = Color.PaleGreen;
        square.CheckedChanged += (_, _) =>
        {
            square.BackColor = square.Checked ? Color.Gold : Color.PaleGreen;
            if (square.Checked) _seats.Add(seat.SeatId);
            else _seats.Remove(seat.SeatId);
        };
        return square;
    }

    /// <summary>The engine refuses when the seats do not match the tickets, or when someone else was faster.</summary>
    private async void OnAdd(object? sender, EventArgs e)
    {
        if (Showing is not { } showing) return;
        Dictionary<string, int> tickets = _prices.Controls.OfType<NumericUpDown>().ToDictionary(n => (string)n.Tag!, n => (int)n.Value);
        if (tickets.Values.Sum() == 0) return;
        if (Section is { Assigned: true } && tickets.Values.Sum() != _seats.Count)
        {
            Ui.Info(Lang.T("Choisissez un siège par billet.", "Choose one seat per ticket."));
            return;
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Shows.AddTicketsAsync(showing, Section?.SectionId ?? string.Empty, tickets, _seats));
        await LoadAsync();
    }

    /// <summary>A line taken out, or a sale over, may have given seats back.</summary>
    private async void OnSaleChanged()
    {
        int before = _lines;
        _lines = _post.Sale.Current?.Lines.Count ?? 0;
        if (_lines < before) await LoadAsync();
    }

    private static void Clear(Control parent)
    {
        Control[] shown = [.. parent.Controls.Cast<Control>()];
        parent.Controls.Clear();
        foreach (Control control in shown) control.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _post.Sale.Changed -= OnSaleChanged;
        base.Dispose(disposing);
    }
}
