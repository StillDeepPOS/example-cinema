using System.Security.Cryptography;

namespace StillDeep.Examples.Cinema.Kiosk;

/// <summary>
/// Payment terminal of the demo: nothing is charged, and its reference says « TEST ». A real kiosk pays through a payment
/// extension that drives a P2PE terminal; the card never goes through the kiosk nor the server.
/// </summary>
public static class DemoTerminal
{
    /// <summary>Time a customer takes to tap a card.</summary>
    private static readonly TimeSpan Tap = TimeSpan.FromSeconds(2.5);

    /// <summary>Waits for the card and returns the reference of its authorization (<c>ProcessPaymentRequest.reference</c>).</summary>
    public static async Task<string> ReadCardAsync()
    {
        await Task.Delay(Tap);
        return "TEST-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)) + " ****4242";
    }
}
