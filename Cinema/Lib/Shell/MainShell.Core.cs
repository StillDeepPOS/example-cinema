using StillDeep.Examples.Cinema.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Shell;

/// <summary>
/// Every call the post's window (<see cref="MainShell"/>) makes to the POS core itself; each tab has its own .Core.cs file.
/// No display code here. Session, link, clock and notices reach the window through the post's feeds (<see cref="PostScreen"/>).
/// </summary>
public sealed class ShellCore(PostScreen screen)
{
    /// <summary>Prints a copy of a receipt the post offered to print again.</summary>
    public async Task PrintReceiptCopyAsync(string printId)
        => await screen.Client.Receipt.EmitReceiptAsync(new EmitReceiptRequest { PrintId = printId, Channel = ReceiptChannel.Printer, IsDuplicate = true });

    /// <summary>Pauses the shift; the current sale is settled as the register's pause does (unpaid cancelled, paid kept).</summary>
    public async Task PauseAsync(string shiftId)
        => await screen.Client.Shift.PauseShiftAsync(new PauseShiftRequest { ShiftId = shiftId, SettleSale = true });

    /// <summary>Signs the employee out.</summary>
    public async Task SignOutAsync()
        => await screen.Client.Session.SignOutAsync(new SessionSignOutRequest());
}
