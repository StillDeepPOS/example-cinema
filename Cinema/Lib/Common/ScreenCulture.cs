using System.Globalization;

namespace StillDeep.Examples.Cinema.Common;

/// <summary>
/// Language of a shared text: without a culture, the store's (French); an English culture gives English.
/// </summary>
public static class ScreenCulture
{
    /// <summary>Culture of the store's posts, used by a shared text without a culture.</summary>
    private static readonly CultureInfo Post = CultureInfo.GetCultureInfo("fr-CA");

    public static bool IsEnglish(CultureInfo? culture) => culture?.TwoLetterISOLanguageName == "en";

    /// <summary>Amount in the screen's culture; the store's without one.</summary>
    public static string Cents(long cents, CultureInfo? culture) => (cents / 100m).ToString("C", culture ?? Post);
}
