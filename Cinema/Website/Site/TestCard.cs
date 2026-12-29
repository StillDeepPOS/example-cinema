using System.Security.Cryptography;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>
/// Card typed on the website, never kept nor logged. Test processor: any card with a valid number (Luhn) that has not
/// expired is accepted, nothing is charged; the payment reference carries only the last four digits.
/// </summary>
internal sealed record TestCard(string HolderName, string Number, string Expiry, string Code, DateTime Today)
{
    private string Digits => new([.. (Number ?? string.Empty).Where(char.IsDigit)]);

    public string LastFour => Digits.Length >= 4 ? Digits[^4..] : Digits;

    /// <summary>What refuses the card (checked here whatever the browser checked); null when it passes.</summary>
    public string? Problem()
    {
        string digits = Digits;
        if (string.IsNullOrWhiteSpace(HolderName) || HolderName.Trim().Length > 80) return "card_holder_invalid";
        if (digits.Length is < 12 or > 19 || !Luhn(digits)) return "card_number_invalid";
        string[] parts = (Expiry ?? string.Empty).Trim().Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int month) || !int.TryParse(parts[1], out int year) || month is < 1 or > 12)
        {
            return "card_expiry_invalid";
        }
        year += year < 100 ? 2000 : 0;
        if (year < Today.Year || (year == Today.Year && month < Today.Month)) return "card_expired_payment";
        if ((Code ?? string.Empty).Trim() is not { Length: 3 or 4 } cvc || !cvc.All(char.IsDigit)) return "card_code_invalid_payment";
        return null;
    }

    public string Approve() => $"TEST-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))} ****{LastFour}";

    private static bool Luhn(string digits)
    {
        int sum = 0;
        for (int i = 0; i < digits.Length; i++)
        {
            int d = digits[digits.Length - 1 - i] - '0';
            if (i % 2 == 1)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }
            sum += d;
        }
        return sum % 10 == 0;
    }
}
