using Avalonia.Styling;

namespace StillDeep.Examples.Cinema.Shell;

/// <summary>
/// The post's theme (System, Light, Dark), kept on this machine in a small file, never in the database: each post has its
/// own. The choice applies right away and comes back at the next startup.
/// </summary>
public static class ThemeStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StillDeep", "Cinema", $"{AppDomain.CurrentDomain.FriendlyName}.theme.txt");

    /// <summary>The kept choice; <paramref name="initial"/> when there is none (or it cannot be read).</summary>
    public static ThemeVariant Load(ThemeVariant initial)
    {
        try
        {
            return File.Exists(FilePath) ? Parse(File.ReadAllText(FilePath).Trim()) : initial;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return initial;
        }
    }

    /// <summary>Keeps the choice; throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> if the file cannot be written.</summary>
    public static void Save(ThemeVariant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, variant == ThemeVariant.Light ? "light" : variant == ThemeVariant.Dark ? "dark" : "system");
    }

    private static ThemeVariant Parse(string text) => text switch
    {
        "light" => ThemeVariant.Light,
        "dark" => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
