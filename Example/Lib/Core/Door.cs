using StillDeep.Intelligence.Contracts.V1;

namespace SimpleCinema.Core;

/// <summary>The entrance: each ticket carries a code, read once.</summary>
public sealed class Door(StillDeepPost post)
{
    /// <summary>
    /// Checks a ticket and records its entry when it is admitted (<c>StayAdmissionService.CheckTicket</c>). The engine decides: too
    /// early, already used, cancelled...
    /// </summary>
    public async Task<StayTicketCheck> CheckAsync(string code)
        => await post.Client.StayAdmission.CheckTicketAsync(new StayCheckTicketRequest { Code = code });
}
