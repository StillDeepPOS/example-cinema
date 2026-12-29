using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace StillDeep.Examples.Cinema.Shell.Ui;

/// <summary>The post's entry card (sign-in, shift opening, pause): its template is in Theme/Controls.axaml.</summary>
[PseudoClasses(":narrow")]
public class GateCard : ContentControl
{
    /// <summary>Card and its margins: under it, the card takes the width of the window.</summary>
    private const int CardRoom = 568;

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<GateCard, string?>(nameof(Title));

    public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<GateCard, string?>(nameof(Subtitle));

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        PseudoClasses.Set(":narrow", e.NewSize.Width < CardRoom);
    }
}
