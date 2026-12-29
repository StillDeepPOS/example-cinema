// no-double exception (file): Avalonia sizes (double API), no amount.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using StillDeep.Examples.Cinema.Common;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell.Ui;

/// <summary>
/// Plan of a hall for a showing: the screen or the stage on top, then each seat at its place, under the name of its section.
/// A free seat, or one held here, can be touched; the state is the contract's (<c>Seat.status</c>), the plan decides
/// nothing. A change of state recolours the seat without drawing the hall again.
/// </summary>
public sealed class SeatPlan : UserControl
{
    private const double SeatSize = 36;
    private const double Gap = 5;

    /// <summary>A small hall is not blown up to the whole width: at most this many pixels per column.</summary>
    private const double MaxColumn = 64;

    /// <summary>A large hall shrinks to be seen whole, down to seats a finger still finds; then the plan scrolls.</summary>
    private const double MinColumn = 34;

    /// <summary>Height taken by the legend and its margin, under the hall.</summary>
    private const double LegendHeight = 44;

    private Viewbox? _hall;
    private double _viewHeight = double.PositiveInfinity;

    private readonly Dictionary<string, (Button Button, Seat Seat)> _seats = new(StringComparer.Ordinal);
    private string _drawn = string.Empty;

    /// <summary>A seat was touched; the screen holds it or gives it back.</summary>
    public event Action<Seat>? SeatTouched;

    /// <summary>Height the plan is seen through: the hall is drawn to fit it whole, when its seats stay large enough.</summary>
    public void FitTo(double height)
    {
        _viewHeight = height;
        Fit();
    }

    private void Fit()
    {
        if (_hall?.Child is not { } grid) return;
        grid.Measure(Size.Infinity);
        double scale = Math.Clamp((_viewHeight - LegendHeight) / Math.Max(1, grid.DesiredSize.Height), MinColumn / (SeatSize + Gap), MaxColumn / (SeatSize + Gap));
        _hall.MaxWidth = grid.DesiredSize.Width * scale;
    }

    /// <summary>
    /// Shows the hall. <paramref name="front"/>: what the seats look at (« ÉCRAN », « SCÈNE »). <paramref name="sections"/>:
    /// names of the numbered sections, written over their first row when the hall has several.
    /// </summary>
    public void Show(IReadOnlyCollection<Seat> seats, IReadOnlyDictionary<string, string> sections, string front, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(seats);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(lang);
        string hall = front + lang.IsEnglish + string.Join(',', seats.Select(s => s.SeatId).Order(StringComparer.Ordinal));
        if (hall != _drawn)
        {
            _drawn = hall;
            Draw(seats, sections, front, lang);
        }
        foreach (Seat seat in seats) Colour(seat, lang);
    }

    private void Draw(IReadOnlyCollection<Seat> seats, IReadOnlyDictionary<string, string> sections, string front, Lang lang)
    {
        _seats.Clear();
        if (seats.Count == 0)
        {
            Content = _hall = null;
            return;
        }
        List<(Seat Seat, int Column, int Row)> placed = [.. seats.Select(s => (s, SeatMarks.Place(s).Column, SeatMarks.Place(s).Row))];
        int first = placed.Min(p => p.Column);
        int columns = placed.Max(p => p.Column) - first + 1;

        Grid grid = new() { ColumnSpacing = Gap, RowSpacing = Gap, HorizontalAlignment = HorizontalAlignment.Center };
        // The row's letter on both sides: a wide hall is read from either end.
        grid.ColumnDefinitions.Add(new ColumnDefinition(26, GridUnitType.Pixel));
        for (int c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition(SeatSize, GridUnitType.Pixel));
        grid.ColumnDefinitions.Add(new ColumnDefinition(26, GridUnitType.Pixel));

        AddRow(grid, new Border { Classes = { "stage" }, Child = new TextBlock { Text = front } }, columns);
        string section = string.Empty;
        foreach (IGrouping<int, (Seat Seat, int Column, int Row)> row in placed.GroupBy(p => p.Row).OrderBy(r => r.Key))
        {
            // Boxes stand on both sides of the first rows: the row takes its name from the section that fills most of it.
            Seat head = row.GroupBy(p => (p.Seat.SectionId, p.Seat.RowLabel)).MaxBy(g => g.Count())!.First().Seat;
            if (head.SectionId != section && sections.Count > 1 && sections.TryGetValue(head.SectionId, out string? name))
            {
                AddRow(grid, new TextBlock { Text = name, Classes = { "group" }, HorizontalAlignment = HorizontalAlignment.Center }, columns);
            }
            section = head.SectionId;
            int at = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition(SeatSize, GridUnitType.Pixel));
            foreach (int side in (int[])[0, columns + 1])
            {
                Add(grid, new TextBlock { Text = head.RowLabel, Classes = { "muted" }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, at, side);
            }
            foreach ((Seat seat, int column, int _) in row) Add(grid, SeatButton(seat), at, column - first + 1);
        }

        StackPanel body = new() { Spacing = 14 };
        body.Children.Add(_hall = new Viewbox { Child = grid });
        body.Children.Add(Legend(seats, lang));
        Content = body;
        Fit();
    }

    private static void AddRow(Grid grid, Control control, int columns)
    {
        int at = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Add(grid, control, at, 1);
        Grid.SetColumnSpan(control, columns);
    }

    private static void Add(Grid grid, Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private Button SeatButton(Seat seat)
    {
        Panel face = new();
        string mark = SeatMarks.Moves(seat) && seat.Mark.Length == 0 ? SeatMarks.Dbox : seat.Mark;
        face.Children.Add(MarkIcon(mark) is { } icon
            ? new Icon { Kind = icon, Size = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            : new TextBlock { Text = seat.SeatNumber, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        Button button = new() { Classes = { "seat" }, Content = face, Width = SeatSize, Height = SeatSize };
        button.Click += (_, _) => SeatTouched?.Invoke(_seats[seat.SeatId].Seat);
        _seats[seat.SeatId] = (button, seat);
        return button;
    }

    /// <summary>State of the seat as the engine tells it: its colour, its tooltip, whether it can be touched.</summary>
    private void Colour(Seat seat, Lang lang)
    {
        if (!_seats.TryGetValue(seat.SeatId, out (Button Button, Seat Seat) drawn)) return;
        Button button = drawn.Button;
        _seats[seat.SeatId] = (button, seat);
        button.IsEnabled = seat.Status is SeatStatus.Available or SeatStatus.HeldByCart;
        button.Classes.Set("mine", seat.Status == SeatStatus.HeldByCart);
        button.Classes.Set("held", seat.Status == SeatStatus.Held);
        button.Classes.Set("sold", seat.Status is SeatStatus.Sold or SeatStatus.Blocked);
        string state = seat.Status switch
        {
            SeatStatus.Available => lang.L("libre", "free"),
            SeatStatus.HeldByCart => lang.L("choisi", "chosen"),
            SeatStatus.Held => lang.L("retenu à un autre poste", "held at another register"),
            _ => lang.L("vendu", "sold"),
        };
        IEnumerable<string> marks = new[] { SeatMarks.Name(seat.Mark, lang.IsEnglish), SeatMarks.Moves(seat) ? SeatMarks.Name(SeatMarks.Dbox, lang.IsEnglish) : string.Empty }
            .Where(m => m.Length > 0);
        string label = string.Join(", ", [lang.L("Siège ", "Seat ") + seat.Code, .. marks, state]);
        ToolTip.SetTip(button, label);
        AutomationProperties.SetName(button, label);
    }

    private static WrapPanel Legend(IReadOnlyCollection<Seat> seats, Lang lang)
    {
        WrapPanel legend = new() { ItemSpacing = 16, LineSpacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        legend.Children.Add(Key(Swatch(string.Empty), lang.L("Libre", "Free")));
        legend.Children.Add(Key(Swatch("mine"), lang.L("Choisi", "Chosen")));
        legend.Children.Add(Key(Swatch("held"), lang.L("Retenu ailleurs", "Held elsewhere")));
        legend.Children.Add(Key(Swatch("sold"), lang.L("Vendu", "Sold")));
        IEnumerable<string> marks = seats.Select(s => s.Mark).Concat(seats.Where(SeatMarks.Moves).Select(_ => SeatMarks.Dbox));
        foreach (string mark in marks.Distinct(StringComparer.Ordinal))
        {
            if (MarkIcon(mark) is { } icon) legend.Children.Add(Key(new Icon { Kind = icon, Size = 16 }, SeatMarks.Name(mark, lang.IsEnglish)));
        }
        return legend;
    }

    private static Border Swatch(string state)
    {
        Border swatch = new() { Classes = { "seat-key" } };
        if (state.Length > 0) swatch.Classes.Add(state);
        return swatch;
    }

    private static StackPanel Key(Control sign, string text)
    {
        sign.VerticalAlignment = VerticalAlignment.Center;
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { sign, new TextBlock { Text = text, Classes = { "muted" }, FontSize = 12 } } };
    }

    private static string? MarkIcon(string mark) => mark switch
    {
        SeatMarks.Accessible => "fauteuil",
        SeatMarks.Companion => "clients",
        SeatMarks.Couple => "duo",
        SeatMarks.Vip => "etoile",
        SeatMarks.Dbox => "mouvement",
        _ => null,
    };
}
