using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.Cinema.Shell.Views;

/// <summary>
/// Today's showings that are not over, in the order they start: hour, film, hall and tickets sold, as the engine counts them.
/// Its calls are the ones of the box office (<see cref="TicketCore"/>).
/// </summary>
[SignedInPage]
public partial class ShowingsView : RefreshingView
{
    private readonly TicketCore _core;

    public ShowingsView(PosContext context) : base(context)
    {
        _core = new TicketCore(Screen, Cart);
        InitializeComponent();
        Empty.Text = L("Aucune autre séance aujourd'hui.", "No other showing today.");
    }

    protected override async Task LoadAsync()
    {
        DateTime today = PostDays.Today(Screen);
        IReadOnlyList<ProgrammeItem> programme = await _core.ProgrammeAsync(Lang.Culture.Name, await PostDays.StartAsync(Screen, today.AddDays(1)));
        Heading.Text = Lang.LongDay(today);
        Rows.Children.Clear();
        foreach ((ScheduledEvent film, EventSchedule showing) in programme.SelectMany(p => p.Showings.Select(s => (p.Event, s))).OrderBy(x => x.s.StartsAt))
        {
            Rows.Children.Add(Row(film, showing));
        }
        Empty.IsVisible = Rows.Children.Count == 0;
    }

    private Border Row(ScheduledEvent film, EventSchedule showing)
    {
        StackPanel name = new() { VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock { Text = film.DisplayName, FontWeight = FontWeight.Bold, FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis });
        name.Children.Add(new TextBlock { Text = showing.RoomLabel, Classes = { "muted" } });
        Grid.SetColumn(name, 1);
        TextBlock sold = new()
        {
            Text = showing.HasCapacity ? L($"{showing.Sold} vendus sur {showing.Capacity}", $"{showing.Sold} sold of {showing.Capacity}") : L($"{showing.Sold} vendus", $"{showing.Sold} sold"),
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeight.SemiBold,
        };
        Grid.SetColumn(sold, 2);
        return new Border
        {
            Classes = { "card" },
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 16,
                Children = { new TextBlock { Text = Screen.Format.TimeLabel(showing.StartsAt), Classes = { "title" }, FontSize = 22, VerticalAlignment = VerticalAlignment.Center }, name, sold },
            },
        };
    }
}
