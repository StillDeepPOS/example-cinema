using System.Net;
using Google.Protobuf.WellKnownTypes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StillDeep.Examples.Cinema.Website.Components.Pages;
using StillDeep.Examples.Cinema.Website.Site;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Website.Tests;

/// <summary>The first page, rendered on a simulated contract link.</summary>
public sealed class HomePageTests
{
    [Fact]
    public async Task A_visitor_who_comes_before_the_post_has_started_is_told_soAsync()
        => Assert.Contains("Online ticketing opens in a moment", await RenderAsync(null), StringComparison.Ordinal);

    /// <summary>The link opens before the post knows the store's time zone: 8 p.m. in Montréal would read 1 a.m., so nothing is shown yet.</summary>
    [Fact]
    public async Task Before_the_store_time_is_known_no_hour_is_shownAsync()
    {
        EventSchedule evening = new() { ScheduleId = "70", EventId = "7", RoomLabel = "Hall 1", StartsAt = Tomorrow(8), Status = "open" };
        FakeLink starting = Programme(evening).Reply<SessionClockRequest, SessionClock>(_ => new SessionClock());

        Assert.Contains("opens in a moment", await RenderAsync(starting), StringComparison.Ordinal);
        Assert.Contains("8:00", await RenderAsync(Programme(evening)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_programme_without_a_showing_says_soAsync()
        => Assert.Contains("on sale right now", await RenderAsync(Programme()), StringComparison.Ordinal);

    /// <summary>Names, halls and what is left come from the engine; a sold-out showing leads nowhere.</summary>
    [Fact]
    public async Task The_programme_leads_to_the_showings_on_saleAsync()
    {
        string html = await RenderAsync(Programme(
            new EventSchedule { ScheduleId = "70", EventId = "7", RoomLabel = "Hall 1", StartsAt = Tomorrow(0), Status = "open" },
            new EventSchedule { ScheduleId = "71", EventId = "7", RoomLabel = "Hall 2", StartsAt = Tomorrow(1), Status = "sold_out" }));

        Assert.Contains("The Lighthouse", html, StringComparison.Ordinal);
        Assert.Contains("showing/70", html, StringComparison.Ordinal);
        Assert.DoesNotContain("showing/71", html, StringComparison.Ordinal);
    }

    private static Timestamp Tomorrow(int hours) => Timestamp.FromDateTime(DateTime.UtcNow.Date.AddDays(1).AddHours(17 + hours));

    private static FakeLink Programme(params EventSchedule[] showings) => new FakeLink().OnStoreTime()
        .Reply<ListEventsRequest, ListEventsResponse>(_ => new ListEventsResponse { Items = { new ScheduledEvent { EventId = "7", DisplayName = "The Lighthouse" } } })
        .Reply<GetSchedulesRequest, GetSchedulesResponse>(_ => new GetSchedulesResponse { Items = { showings } });

    private static async Task<string> RenderAsync(FakeLink? link)
    {
        System.Globalization.CultureInfo.CurrentUICulture = SiteLanguage.English;
        using ShowPost post = new(Options.Create(new SiteOptions()), NullLogger<ShowPost>.Instance);
        if (link is not null) await post.OpenContractAsync(link, CancellationToken.None);
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton(post);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Programme>();
        services.AddSingleton(Options.Create(new SiteOptions()));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, provider.GetRequiredService<ILoggerFactory>());
        string html = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<Home>(ParameterView.Empty)).ToHtmlString());
        await post.StopAsync(CancellationToken.None);
        return WebUtility.HtmlDecode(html);
    }
}
