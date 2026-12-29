using System.Net;
using System.Net.Sockets;

namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary>What the website knows of a visitor who does not sign in: a network address, and the order their browser holds.</summary>
internal static class Visitor
{
    /// <summary>Cookie of the browser's order: opening another one gives its seats back first.</summary>
    private const string OrderCookie = "StillDeep.Cinema.Order";

    /// <summary>IPv4 address as is; IPv6, its /64, which one subscriber holds.</summary>
    public static string Address(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.Connection.RemoteIpAddress is not { } address) return "?";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6) return address.ToString();
        byte[] bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }

    public static Guid? HeldOrder(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        return Guid.TryParse(http.Request.Cookies[OrderCookie], out Guid token) ? token : null;
    }

    public static void Hold(HttpContext http, Guid order)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.Cookies.Append(OrderCookie, order.ToString("D"), new CookieOptions
        {
            HttpOnly = true,
            Secure = http.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            IsEssential = true,
            Path = http.Request.PathBase.HasValue ? http.Request.PathBase.Value : "/",
        });
    }
}
