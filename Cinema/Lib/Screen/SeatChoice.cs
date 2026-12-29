using Grpc.Core;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Screen;

/// <summary>Tickets of one tier to add to the cart, with their seats (none for general places).</summary>
public sealed record TicketLot(string TierId, int Count, IReadOnlyList<string> Seats);

/// <summary>
/// Seats chosen for the sale of a screen: a free seat is held (<c>HoldSeat</c>, the first one opens the cart), a chosen seat
/// is given back (<c>ReleaseSeat</c>). No rule here: what is free and what is refused is the engine's answer.
/// </summary>
public sealed class SeatChoice(SaleCart sale)
{
    private readonly List<string> _chosen = [];

    /// <summary>Hold of each chosen seat (<c>hold_id</c>).</summary>
    private readonly Dictionary<string, string> _holds = new(StringComparer.Ordinal);

    /// <summary>Holds of the seats on their way to the cart with their ticket: leaving the showing does not give them back.</summary>
    private readonly Dictionary<string, string> _leaving = new(StringComparer.Ordinal);

    /// <summary>Seats touched whose answer is not back yet: a double touch counts once.</summary>
    private readonly HashSet<(string ScheduleId, string SeatId)> _asked = [];

    private string _heldCart = string.Empty;
    private string _followedCart = string.Empty;

    /// <summary>Changes when every seat is given back: a hold asked before no longer counts.</summary>
    private int _round;

    /// <summary>Seats held for the sale, in the order they were touched.</summary>
    public IReadOnlyList<string> Seats => _chosen;

    public bool Contains(string seatId) => _holds.ContainsKey(seatId);

    /// <summary>
    /// The plan is followed for another cart than the one that holds the seats (the cart was just opened): on a kiosk the
    /// engine would show them held elsewhere until <see cref="Follow"/> is asked again.
    /// </summary>
    public bool MustFollowAgain => _holds.Count > 0 && _followedCart != _heldCart;

    /// <summary>
    /// The seat stream to open for a showing, for the cart of this sale: the whole hall, else section by section; none without
    /// a numbered seat.
    /// </summary>
    public IReadOnlyList<TicketingWatchSeatMapRequest> Follow(EventSchedule showing)
    {
        ArgumentNullException.ThrowIfNull(showing);
        List<TicketingShowingSection> numbered = [.. showing.Sections.Where(s => s.Assigned)];
        if (numbered.Count == 0) return [];
        _followedCart = sale.CartId;
        return showing.VenueId.Length > 0
            ? [new TicketingWatchSeatMapRequest { ScheduleId = showing.ScheduleId, VenueId = showing.VenueId, CartId = _followedCart }]
            : [.. numbered.Select(s => new TicketingWatchSeatMapRequest { ScheduleId = showing.ScheduleId, SectionId = s.SectionId, CartId = _followedCart })];
    }

    /// <summary>
    /// A chosen seat is given back, a free one is held; a hold that comes back after the showing was left is given back.
    /// Returns the post's warning, empty without one (<c>HoldSeatResponse.warning</c>); throws <see cref="RpcException"/> when
    /// the engine refuses (seat taken meanwhile).
    /// </summary>
    public async Task<string> TouchAsync(string scheduleId, Seat seat)
    {
        ArgumentNullException.ThrowIfNull(seat);
        (string, string) touch = (scheduleId, seat.SeatId);
        if (!_asked.Add(touch)) return string.Empty;
        try
        {
            if (_holds.Remove(seat.SeatId, out string? hold))
            {
                _chosen.Remove(seat.SeatId);
                await ReleaseAsync(hold).ConfigureAwait(true);
                return string.Empty;
            }
            return seat.Status == SeatStatus.Available ? await HoldAsync(scheduleId, seat.SeatId).ConfigureAwait(true) : string.Empty;
        }
        finally
        {
            _asked.Remove(touch);
        }
    }

    /// <summary>
    /// The counted tickets go to the cart, one call per tier (<paramref name="add"/>), with their seats in the order chosen.
    /// They are shared out before the first call: what is touched meanwhile changes nothing. <paramref name="add"/> returns
    /// false when a tier did not go: the next ones do not go either, and their seats stay chosen. True when all are in the cart.
    /// </summary>
    public async Task<bool> SendAsync(
        IEnumerable<TicketingShowingPrice> tiers, IReadOnlyDictionary<string, int> counts, bool seated, Func<TicketLot, Task<bool>> add)
    {
        ArgumentNullException.ThrowIfNull(tiers);
        ArgumentNullException.ThrowIfNull(counts);
        ArgumentNullException.ThrowIfNull(add);
        List<TicketLot> lots = Share(tiers, counts, seated);
        foreach (string seat in lots.SelectMany(lot => lot.Seats)) _leaving[seat] = _holds[seat];
        int round = _round;
        try
        {
            foreach (TicketLot lot in lots)
            {
                if (!await add(lot).ConfigureAwait(true)) return false;
                Ticketed(lot.Seats);
            }
            return true;
        }
        finally
        {
            List<string> left = round == _round ? [] : [.. _leaving.Values];
            _leaving.Clear();
            foreach (string hold in left) _ = ReleaseAsync(hold);
        }
    }

    private List<TicketLot> Share(IEnumerable<TicketingShowingPrice> tiers, IReadOnlyDictionary<string, int> counts, bool seated)
    {
        List<TicketLot> lots = [];
        int shared = 0;
        foreach (TicketingShowingPrice tier in tiers)
        {
            int count = counts.GetValueOrDefault(tier.TierId);
            if (count == 0) continue;
            lots.Add(new TicketLot(tier.TierId, count, seated ? [.. _chosen.Skip(shared).Take(count)] : []));
            shared += count;
        }
        return lots;
    }

    /// <summary>
    /// Gives every seat back (other showing, other section, screen left), except those on their way to the cart: they wait for
    /// the end of <see cref="SendAsync"/>.
    /// </summary>
    public void ReleaseAll()
    {
        _round++;
        foreach ((string seat, string hold) in _holds)
        {
            if (_leaving.GetValueOrDefault(seat) != hold) _ = ReleaseAsync(hold);
        }
        Clear();
    }

    /// <summary>
    /// The sale changed cart (paid, cancelled, gone): the seats held under the previous one went with it. True when there
    /// were some.
    /// </summary>
    public bool LeftWithCart()
    {
        if (_holds.Count == 0 || sale.CartId == _heldCart) return false;
        Clear();
        _leaving.Clear();
        return true;
    }

    /// <summary>Seats gone to the cart with their ticket: they stay held there, the hold of the choice ends.</summary>
    private void Ticketed(IReadOnlyList<string> seats)
    {
        foreach (string seat in seats)
        {
            if (!_leaving.Remove(seat, out string? hold) || _holds.GetValueOrDefault(seat) != hold) continue;
            _holds.Remove(seat);
            _chosen.Remove(seat);
        }
    }

    private async Task<string> HoldAsync(string scheduleId, string seatId)
    {
        int round = _round;
        string cart = string.Empty;
        HoldSeatResponse? held = await sale.WithCartAsync(cartId =>
        {
            cart = cartId;
            return sale.Screen.Client.Scheduling.HoldSeatAsync(
                new HoldSeatRequest { ScheduleId = scheduleId, SeatId = seatId, CartId = cartId }).ResponseAsync;
        }).ConfigureAwait(true);
        if (held is null) return string.Empty;
        if (round != _round || cart != sale.CartId)
        {
            await ReleaseAsync(held.HoldId).ConfigureAwait(true);
        }
        else
        {
            _heldCart = cart;
            _holds[seatId] = held.HoldId;
            _chosen.Add(seatId);
        }
        return held.Warning;
    }

    /// <summary>A hold already over (expired, cart gone) has nothing left to give back.</summary>
    private async Task ReleaseAsync(string hold)
    {
        try
        {
            await sale.Screen.Client.Scheduling.ReleaseSeatAsync(new ReleaseSeatRequest { HoldId = hold }).ResponseAsync.ConfigureAwait(true);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            // Nothing to give back.
        }
        catch (RpcException ex)
        {
            sale.Screen.Report(ex);
        }
    }

    private void Clear()
    {
        _holds.Clear();
        _chosen.Clear();
    }
}
