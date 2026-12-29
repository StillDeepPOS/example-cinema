using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using ContractMoney = StillDeep.Intelligence.Contracts.V1.Money;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>
/// Language of the website: English by default, French on request. The address gives it (<c>?lang=en</c> or
/// <c>?lang=fr</c>) and a cookie keeps it from page to page; the switch in the header goes to the other language. Each
/// request sets its culture (<see cref="CultureInfo.CurrentCulture"/>, its own): texts, amounts, dates and times follow
/// it.
/// </summary>
internal static class SiteLanguage
{
    /// <summary>Address parameter that carries the language.</summary>
    public const string QueryName = "lang";

    /// <summary>Cookie that keeps the chosen language (one year, no personal data).</summary>
    public const string CookieName = "StillDeep.Cinema.Lang";

    public static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-CA");

    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-CA");

    /// <summary>The current request is in English.</summary>
    public static bool IsEnglish => IsEnglishCulture(CultureInfo.CurrentUICulture);

    /// <summary>Culture of the current request: <c>fr-CA</c> or <c>en-CA</c>.</summary>
    public static CultureInfo Current => IsEnglish ? English : French;

    /// <summary>
    /// BCP 47 tag of the current language (<c>lang</c> of the page, translated names of the programme).
    /// </summary>
    public static string Tag => Current.Name;

    /// <summary>Code of the current language, as in the address: <c>fr</c> or <c>en</c>.</summary>
    public static string Code => IsEnglish ? "en" : "fr";

    /// <summary>The text in the request's language.</summary>
    public static string T(string french, string english) => IsEnglish ? english : french;

    public static string Cents(long cents) => (cents / 100m).ToString("C", Current);

    /// <summary>An amount of the contract; missing, zero.</summary>
    public static string Money(ContractMoney? amount) => Cents(amount?.Cents ?? 0);

    /// <summary><c>en</c>, <c>en-CA</c>, <c>EN</c>...: English; <c>fr</c>...: French; anything else: nothing.</summary>
    public static CultureInfo? Parse(string? value)
    {
        if (value is not { Length: >= 2 } text || (text.Length > 2 && text[2] is not ('-' or '_'))) return null;
        return text.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? English
            : text.StartsWith("fr", StringComparison.OrdinalIgnoreCase) ? French
            : null;
    }

    /// <summary>Language of a request: the address's, else the cookie's, else English.</summary>
    public static CultureInfo Resolve(HttpRequest request, out bool fromQuery)
    {
        ArgumentNullException.ThrowIfNull(request);
        CultureInfo? asked = request.Query.TryGetValue(QueryName, out Microsoft.Extensions.Primitives.StringValues values) ? Parse(values.ToString()) : null;
        fromQuery = asked is not null;
        return asked ?? Parse(request.Cookies[CookieName]) ?? English;
    }

    /// <summary>
    /// The same address in another language: the <see cref="QueryName"/> parameter replaced, the others and the
    /// fragment kept.
    /// </summary>
    public static string WithLanguage(string uri, string code)
    {
        ArgumentNullException.ThrowIfNull(uri);
        int fragmentAt = uri.IndexOf('#', StringComparison.Ordinal);
        string fragment = fragmentAt < 0 ? string.Empty : uri[fragmentAt..];
        string rest = fragmentAt < 0 ? uri : uri[..fragmentAt];
        int queryAt = rest.IndexOf('?', StringComparison.Ordinal);
        string path = queryAt < 0 ? rest : rest[..queryAt];
        IEnumerable<string> kept = queryAt < 0
            ? []
            : rest[(queryAt + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries).Where(pair => !IsLanguagePair(pair));
        return path + "?" + string.Join('&', [.. kept, $"{QueryName}={code}"]) + fragment;
    }

    /// <summary>
    /// Sets the request's language and, when the address asks for it, keeps it in the cookie: the next pages, the forms
    /// sent and the error pages keep it.
    /// </summary>
    public static async Task ApplyAsync(HttpContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        CultureInfo culture = Resolve(context.Request, out bool fromQuery);
        if (fromQuery)
        {
            context.Response.Cookies.Append(CookieName, culture.TwoLetterISOLanguageName, new CookieOptions
            {
                Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/",
                MaxAge = TimeSpan.FromDays(365),
                SameSite = SameSiteMode.Lax,
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                IsEssential = true,
            });
        }
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        context.Response.Headers.ContentLanguage = culture.Name;
        await next().ConfigureAwait(false);
    }

    /// <summary>
    /// StillDeep's website in the page's language: <c>https://stilldeeppos.com</c> becomes
    /// <c>https://stilldeeppos.com/</c> in English, <c>/fr</c> in French; replaces a former language suffix.
    /// </summary>
    public static string SiteIn(string siteUrl)
    {
        ArgumentNullException.ThrowIfNull(siteUrl);
        string root = siteUrl.TrimEnd('/');
        if (root.EndsWith("/fr", StringComparison.OrdinalIgnoreCase) || root.EndsWith("/en", StringComparison.OrdinalIgnoreCase)) root = root[..^3];
        return IsEnglish ? $"{root}/" : $"{root}/fr";
    }

    /// <summary>Address parameters, without the language's.</summary>
    public static Dictionary<string, Microsoft.Extensions.Primitives.StringValues> QueryWithout(IQueryCollection query)
        => query.Where(q => !string.Equals(q.Key, QueryName, StringComparison.OrdinalIgnoreCase)).ToDictionary(q => q.Key, q => q.Value);

    private static bool IsEnglishCulture(CultureInfo culture) => culture.TwoLetterISOLanguageName == "en";

    private static bool IsLanguagePair(string pair)
    {
        int equals = pair.IndexOf('=', StringComparison.Ordinal);
        string key = Uri.UnescapeDataString(equals < 0 ? pair : pair[..equals]);
        return string.Equals(key, QueryName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Address relative to the website's base (no leading slash), without the language parameter.</summary>
    public static string Relative(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string path = request.Path.HasValue ? request.Path.Value!.TrimStart('/') : string.Empty;
        Dictionary<string, Microsoft.Extensions.Primitives.StringValues> kept = QueryWithout(request.Query);
        return kept.Count == 0 ? path : QueryHelpers.AddQueryString(path, kept);
    }

    /// <summary>« lundi 9 novembre », « Monday, November 9 ».</summary>
    public static string LongDay(DateTime wall) => wall.ToString(IsEnglish ? "dddd, MMMM d" : wall.Day == 1 ? "dddd 1'er' MMMM" : "dddd d MMMM", Current);

    /// <summary>« ven. 1er janv. », « Fri, Jan 1 ».</summary>
    public static string ShortDay(DateTime wall) => wall.ToString(IsEnglish ? "ddd, MMM d" : wall.Day == 1 ? "ddd 1'er' MMM" : "ddd d MMM", Current);

    /// <summary>« 19 h 30 », « 7:30 p.m. », never cut at the end of a line.</summary>
    public static string Time(DateTime wall) => wall.ToString(IsEnglish ? "h:mm tt" : wall.Minute == 0 ? "H 'h'" : "H 'h' mm", Current).Replace(' ', '\u00A0');

    /// <summary>« Lundi 9 novembre à 19 h 30 », « Monday, November 9 at 7:30 p.m. ».</summary>
    public static string When(DateTime wall) => T($"{Capital(LongDay(wall))} à {Time(wall)}", $"{LongDay(wall)} at {Time(wall)}");

    public static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0], Current) + text[1..];

    /// <summary>« 2 h 05 », « 2 h 05 min »; « 95 min » under the hour.</summary>
    public static string Duration(int minutes)
        => minutes < 60 ? $"{minutes} min" : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60:00}{(IsEnglish ? " min" : string.Empty)}");
}
