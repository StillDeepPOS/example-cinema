using System.Globalization;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Common;

/// <summary>
/// The post's link in words, the same on every screen: a cut that is not sure yet is said, and offline is not a normal
/// state. The state comes from the contract (<c>SyncStatus.link</c>, <c>register_link_changed</c>).
/// </summary>
public static class LinkWords
{
    public static string Desk(HostLinkState link, CultureInfo? culture = null) => ScreenCulture.IsEnglish(culture) ? English(link) : link switch
    {
        HostLinkState.Online => "En ligne",
        HostLinkState.Uncertain => "Liaison incertaine",
        HostLinkState.Slow => "Liaison lente",
        HostLinkState.ServerDatabaseDown => "Serveur sans sa base",
        _ => "Hors ligne",
    };

    /// <summary>
    /// The link as <c>register_link_changed</c> pushes it, as a <c>SyncStatus.link</c> state; unknown: <paramref
    /// name="unchanged"/>.
    /// </summary>
    public static HostLinkState StateOf(ChatRegisterLinkState state, HostLinkState unchanged) => state switch
    {
        ChatRegisterLinkState.Online => HostLinkState.Online,
        ChatRegisterLinkState.Slow => HostLinkState.Slow,
        ChatRegisterLinkState.Uncertain => HostLinkState.Uncertain,
        ChatRegisterLinkState.Offline => HostLinkState.Offline,
        ChatRegisterLinkState.ServerDatabaseDown => HostLinkState.ServerDatabaseDown,
        _ => unchanged,
    };

    /// <summary>A live session with the server, slow or uncertain included.</summary>
    public static bool Connected(HostLinkState link) => link is HostLinkState.Online or HostLinkState.Uncertain or HostLinkState.Slow;

    private static string English(HostLinkState link) => link switch
    {
        HostLinkState.Online => "Online",
        HostLinkState.Uncertain => "Uncertain link",
        HostLinkState.Slow => "Slow link",
        HostLinkState.ServerDatabaseDown => "Server without its database",
        _ => "Offline",
    };
}
