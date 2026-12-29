namespace StillDeep.Examples.Cinema.Website.Site;

/// <summary><c>Ticketing</c> section of the configuration (variables <c>Ticketing__PostId</c>, <c>Ticketing__ServerAddress</c>...).</summary>
internal sealed class SiteOptions
{
    public const string Section = "Ticketing";

    public string Name { get; set; } = "StillDeep Cinema";

    /// <summary>
    /// The website's <c>web_storefront</c> post, with its default employee (service shift); empty, the post is the one of
    /// <c>pos.json</c>.
    /// </summary>
    public Guid PostId { get; set; }

    public string ServerAddress { get; set; } = "http://localhost:50053";

    public string? ServerCertificateSha512 { get; set; }

    public string? SqlitePath { get; set; }

    /// <summary>Payment method of the cards typed on the website (no integrated terminal).</summary>
    public string PaymentMethodCode { get; set; } = Common.ShowPayments.WebCardCode;

    /// <summary>Unpaid orders one network address may hold at once: nobody signs in, and each order holds its seats.</summary>
    public int OpenOrdersPerAddress { get; set; } = 3;

    /// <summary>Forms one network address may send in a minute.</summary>
    public int FormsPerMinute { get; set; } = 20;

    /// <summary>StillDeep's website, linked from the footer; /fr or / by language.</summary>
    public string SiteUrl { get; set; } = "https://stilldeeppos.com";

    /// <summary>Path the website is served under behind a relay; empty = at the root.</summary>
    public string? PathBase { get; set; }
}
