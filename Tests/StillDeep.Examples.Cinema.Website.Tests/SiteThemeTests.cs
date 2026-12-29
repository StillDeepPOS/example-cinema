using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace StillDeep.Examples.Cinema.Website.Tests;

/// <summary>The website carries its own look: every colour, font and image it names is in its <c>wwwroot</c>.</summary>
public sealed partial class SiteThemeTests
{
    [Fact]
    public void Every_value_of_the_pages_is_defined_by_the_theme()
    {
        string theme = Read("theme.css");
        string[] missing = [.. Value().Matches(Read("site.css")).Select(m => m.Groups[1].Value).Distinct()
            .Where(name => !theme.Contains($"  {name}: ", StringComparison.Ordinal))];
        Assert.Empty(missing);
    }

    [Fact]
    public void The_fonts_and_logos_named_are_in_the_website()
    {
        string pages = File.ReadAllText(Path.Combine(Website(), "Components", "App.razor"))
            + File.ReadAllText(Path.Combine(Website(), "Components", "Layout", "MainLayout.razor"));
        string[] files = [.. Font().Matches(Read("theme.css")).Concat(Logo().Matches(pages)).Select(m => m.Groups[1].Value).Distinct()];
        Assert.Contains("stilldeep-light.svg", files);
        Assert.Contains("fonts/manrope-latin.woff2", files);
        Assert.All(files, file => Assert.True(File.Exists(Path.Combine(Website(), "wwwroot", file)), file));
        Assert.DoesNotContain("_content/", pages, StringComparison.Ordinal);
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(Website(), "wwwroot", file));

    private static string Website([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "../../Cinema/Website"));

    [GeneratedRegex(@"var\((--[a-z0-9-]+)")]
    private static partial Regex Value();

    [GeneratedRegex(@"url\(([^)]+)\)")]
    private static partial Regex Font();

    [GeneratedRegex("(?:href|src|srcset)=\"([^\"]+\\.svg)\"")]
    private static partial Regex Logo();
}
