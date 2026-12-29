using Avalonia.Controls;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell.Ui;

/// <summary>Rating, running time and genres of a film or a show, on one line.</summary>
public sealed class FilmFacts : WrapPanel
{
    /// <summary>Styled like a WrapPanel.</summary>
    protected override Type StyleKeyOverride => typeof(WrapPanel);

    public FilmFacts(ScheduledEvent film, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(film);
        ArgumentNullException.ThrowIfNull(lang);
        ItemSpacing = 10;
        LineSpacing = 4;
        if (film.RatingLabel.Length > 0)
        {
            Border rating = new() { Classes = { "rating" }, Child = new TextBlock { Text = film.RatingLabel } };
            if (film.MinimumAge > 0) rating.Classes.Add("adult");
            Children.Add(rating);
        }
        if (film.DurationMinutes > 0) Children.Add(new TextBlock { Text = lang.Duration(film.DurationMinutes), Classes = { "muted" } });
        if (film.Genres.Length > 0) Children.Add(new TextBlock { Text = film.Genres, Classes = { "muted" } });
    }
}
