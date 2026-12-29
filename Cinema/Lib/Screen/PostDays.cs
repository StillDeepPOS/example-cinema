using System.Globalization;
using Google.Protobuf.Collections;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.Cinema.Screen;

/// <summary>
/// The days of the store, at the post's clock and in its time zone, never the machine's
/// (<c>SessionClockService</c>). A daylight-saving day lasts 23 or 25 hours: the post knows it, a screen never counts 24
/// hours itself.
/// </summary>
public static class PostDays
{
    /// <summary>Refusal of a conversion on a post that has never read its time zones: it works in UTC days, like the register.</summary>
    internal const string ZonesUnknown = "post_zones_unknown";

    /// <summary>The current day, at midnight.</summary>
    public static DateTime Today(PostScreen screen) => Today(screen, TimeProvider.System);

    /// <param name="machine">This machine's clock (a test gives its own).</param>
    internal static DateTime Today(PostScreen screen, TimeProvider machine)
    {
        DateTime now = UtcNow(screen, machine);
        return screen.Format.Wall(Timestamp.FromDateTime(now)).Date;
    }

    /// <summary>The current instant (UTC) at the post's clock: the machine's, corrected by the offset the post measured.</summary>
    public static DateTime UtcNow(PostScreen screen) => UtcNow(screen, TimeProvider.System);

    /// <param name="machine">This machine's clock (a test gives its own).</param>
    internal static DateTime UtcNow(PostScreen screen, TimeProvider machine)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(machine);
        SessionClock clock = screen.Clock;
        TimeSpan offset = clock.MachineOffsetKnown ? TimeSpan.FromMilliseconds(clock.MachineOffsetMs) : TimeSpan.Zero;
        return machine.GetUtcNow().UtcDateTime + offset;
    }

    /// <summary>Wall times of the store as instants, converted by the post. Throws <see cref="RpcException"/> when it does not answer.</summary>
    public static async Task<IReadOnlyList<Timestamp>> InstantsAsync(PostScreen screen, IReadOnlyList<DateTime> walls, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        SessionToUtcRequest request = new() { Source = SessionTimeSource.Post };
        request.Walls.AddRange(walls.Select(w => w.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)));
        try
        {
            RepeatedField<Timestamp> instants = (await screen.Client.SessionClock.ToUtcAsync(request, cancellationToken: ct).ResponseAsync.ConfigureAwait(false)).Instants;
            return instants;
        }
        catch (RpcException ex) when (Refusal.Of(ex).Code == ZonesUnknown)
        {
            return [.. walls.Select(w => Timestamp.FromDateTime(DateTime.SpecifyKind(w, DateTimeKind.Utc)))];
        }
    }

    /// <summary>Start of a day, as an instant.</summary>
    public static async Task<Timestamp> StartAsync(PostScreen screen, DateTime day, CancellationToken ct = default)
        => (await InstantsAsync(screen, [day.Date], ct).ConfigureAwait(false))[0];
}
