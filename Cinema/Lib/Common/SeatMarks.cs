using System.Text.Json;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Common;

/// <summary>What the contract says of a seat, read the same way by every plan: its place in the hall, its marks.</summary>
public static class SeatMarks
{
    /// <summary>Marks of a seat (<c>Seat.mark</c>).</summary>
    public const string Accessible = "accessible";
    public const string Companion = "companion";
    public const string Couple = "couple";
    public const string Vip = "vip";

    /// <summary>Flag the D-BOX extension puts on a motion seat (<c>Seat.flags</c>).</summary>
    public const string Dbox = "dbox.motion";

    public static bool Moves(Seat seat)
    {
        ArgumentNullException.ThrowIfNull(seat);
        return seat.Flags.Contains(Dbox);
    }

    /// <summary>Column and row of the seat in the hall, from 1 (<c>Seat.attributes_json</c>, <c>x</c> and <c>y</c>).</summary>
    public static (int Column, int Row) Place(Seat seat)
    {
        ArgumentNullException.ThrowIfNull(seat);
        try
        {
            using JsonDocument json = JsonDocument.Parse(string.IsNullOrWhiteSpace(seat.AttributesJson) ? "{}" : seat.AttributesJson);
            return (Coordinate(json.RootElement, "x"), Coordinate(json.RootElement, "y"));
        }
        catch (JsonException)
        {
            return (1, 1);
        }
    }

    /// <summary>« Row F, seat 12 » is said by the seat's code; the mark adds what the seat is.</summary>
    public static string Name(string mark, bool english) => mark switch
    {
        Accessible => english ? "wheelchair space" : "place pour fauteuil roulant",
        Companion => english ? "companion seat" : "accompagnateur",
        Couple => english ? "love seat" : "siège duo",
        Vip => "VIP",
        Dbox => english ? "D-BOX motion seat" : "siège D-BOX en mouvement",
        _ => string.Empty,
    };

    private static int Coordinate(JsonElement root, string name)
        => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement value)
            && value.TryGetInt32(out int coordinate) && coordinate > 0 ? coordinate : 1;
}
