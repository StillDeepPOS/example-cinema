using Grpc.Core;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>
/// Extensions the venue requires, read through the contract over a simulated link (<see cref="RequiredExtensions"/>);
/// nothing is decided on screen.
/// </summary>
public sealed class RequiredExtensionsTests
{
    private static HostLocalSettings Loaded(params string[] codes)
    {
        HostLocalSettings local = new();
        local.Extensions.AddRange(codes.Select(code => new HostLoadedExtension { Code = code }));
        return local;
    }

    private static PostScreenTests.FakeLink Post(HostLocalSettings local, HostLinkState link)
        => PostScreenTests.Post()
            .Reply<HostGetLocalSettingsRequest, HostLocalSettings>(_ => local)
            .Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = link });

    [Theory]
    [InlineData(HostLinkState.Online, true, MissingExtension.None)]
    [InlineData(HostLinkState.Slow, true, MissingExtension.None)]
    [InlineData(HostLinkState.Offline, true, MissingExtension.None)]
    [InlineData(HostLinkState.Online, false, MissingExtension.CashRounding)]
    // New post, server unreachable: its extensions come from the server, the refusal names the server.
    [InlineData(HostLinkState.Offline, false, MissingExtension.NotReceived)]
    public async Task Cash_rounding_is_required_and_the_refusal_says_whyAsync(HostLinkState state, bool rounding, MissingExtension expected)
    {
        PostScreenTests.FakeLink link = Post(rounding ? Loaded("gps", "cash_rounding") : Loaded("gps"), state);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Accueil" });

        Assert.Equal(expected, await RequiredExtensions.CheckAsync(screen));
    }

    /// <summary>Link back announced: the lack is told even if the link state read by the screen has not followed; the extensions are read again.</summary>
    [Fact]
    public async Task A_server_said_joined_is_believed_before_the_link_is_rereadAsync()
    {
        PostScreenTests.FakeLink link = Post(Loaded(), HostLinkState.Offline);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Accueil" });

        Assert.Equal(MissingExtension.CashRounding, await RequiredExtensions.CheckAsync(screen, serverJoined: true));
        Assert.Equal(2, link.Calls<HostGetLocalSettingsRequest>());
    }

    /// <summary>Post settings unreadable: nothing is refused for not reading them, the host shows the refusal and opens the post.</summary>
    [Fact]
    public async Task Unread_local_settings_never_pass_for_a_missing_extensionAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post().Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = HostLinkState.Online });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Accueil" });

        await Assert.ThrowsAsync<RpcException>(() => RequiredExtensions.CheckAsync(screen));
    }

    [Theory]
    [InlineData(ChatRegisterLinkState.Online, true)]
    [InlineData(ChatRegisterLinkState.Uncertain, true)]
    [InlineData(ChatRegisterLinkState.Slow, true)]
    [InlineData(ChatRegisterLinkState.Offline, false)]
    [InlineData(ChatRegisterLinkState.ServerDatabaseDown, false)]
    [InlineData(ChatRegisterLinkState.Unspecified, false)]
    public void The_link_says_when_the_server_joins(ChatRegisterLinkState state, bool joined)
        => Assert.Equal(joined, RequiredExtensions.Joined(new RegisterLinkChangedEvent { State = state }));

    [Theory]
    [InlineData(MissingExtension.CashRounding, "Extension Arrondi du comptant absente", "Cash rounding extension missing")]
    [InlineData(MissingExtension.NotReceived, "Serveur injoignable", "Server unreachable")]
    public void The_refusal_title_names_the_missing_extension(MissingExtension missing, string french, string english)
        => Assert.Equal((french, english), RequiredExtensions.Title(missing));
}
