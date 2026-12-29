using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.Cinema.Screen;
using StillDeep.Examples.Cinema.Shell;
using StillDeep.Examples.Cinema.Shell.Dialogs;
using StillDeep.Examples.Cinema.Shell.Views;
using StillDeep.Examples.Cinema.Shell.Chat;
using StillDeep.Examples.Cinema.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>
/// Customer record of the posts on the contract, over a simulated link like <see cref="PostScreenTests"/>: a
/// reservation's state in plain words, a file's content and type.
/// No engine runs; the screens themselves are checked by running the posts.
/// </summary>
public sealed class CustomerHistoryTests
{
    private const string Marie = "019a0000-0000-7000-8000-0000000f0001";

    /// <summary>A reservation's state in plain words: open, completed, cancelled, or cancelled with an amount kept.</summary>
    [Theory]
    [InlineData("open", false, "En cours", "Open")]
    [InlineData("completed", false, "Terminée", "Completed")]
    [InlineData("cancelled", true, "Annulée", "Cancelled")]
    public async Task A_reservation_state_is_said_plainlyAsync(string status, bool cancelled, string french, string english)
    {
        await using PostScreen screen = await PostScreen.OpenAsync(PostScreenTests.Post(), new PostScreenOptions { PostLabel = "Caisse boutique" });
        Reservation reservation = new()
        {
            TransactionId = Marie,
            Number = "RV5000042",
            Status = status,
            Total = new Money { Cents = 5000 },
            Paid = new Money { Cents = 2000 },
            BalanceDue = new Money { Cents = status == "open" ? 3000 : 0 },
            CancelledAt = cancelled ? Timestamp.FromDateTime(new DateTime(2026, 11, 13, 15, 0, 0, DateTimeKind.Utc)) : null,
        };

        ReservationRow row = ReservationRow.From(reservation, screen.Format, Lang.French);

        Assert.Equal(french, row.State);
        Assert.Equal(english, ReservationRow.From(reservation, screen.Format, Lang.English).State);
        Assert.Equal(status == "open", row.Open);
        Assert.Equal(screen.Format.Cents(status == "open" ? 3000 : 0), row.Balance);
        Assert.Equal("-", row.Location);
        Assert.Equal(Guid.Parse(Marie), row.Id);
    }

    /// <summary>A cancellation that keeps paid items is completed and carries <c>cancelled_at</c>: its kept amount is shown.</summary>
    [Fact]
    public async Task A_cancellation_that_kept_lines_says_what_was_keptAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(PostScreenTests.Post(), new PostScreenOptions { PostLabel = "Caisse boutique" });
        Reservation reservation = new()
        {
            Status = "completed",
            Total = new Money { Cents = 1500 },
            CancelledAt = Timestamp.FromDateTime(new DateTime(2026, 11, 13, 15, 0, 0, DateTimeKind.Utc)),
            LocationName = "A-04",
        };

        ReservationRow row = ReservationRow.From(reservation, screen.Format, Lang.French);

        Assert.Equal("Annulée, " + screen.Format.Cents(1500) + " gardé", row.State);
        Assert.Equal("A-04", row.Location);
        Assert.False(row.Open);
    }

    /// <summary>The file handed to the screen keeps its type, given in the first chunk.</summary>
    [Fact]
    public async Task A_file_read_keeps_its_content_typeAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post().Finite(
            new CustomerFileChunk { FileName = "licence.jpg", ContentType = "image/jpeg", TotalBytes = 3, Content = ByteString.CopyFrom(1, 2) },
            new CustomerFileChunk { Content = ByteString.CopyFrom(3) });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        CustomerFileContent content = await CustomerFiles.ReadAsync(screen, "019a0000-0000-7000-8000-0000000f0009");

        Assert.Equal("image/jpeg", content.ContentType);
        Assert.Equal(new byte[] { 1, 2, 3 }, content.Content.ToArray());
    }

    /// <summary>A document's date is a day, kept at UTC midnight: it is read back as is, with no time zone.</summary>
    [Fact]
    public void A_document_day_is_kept_at_utc_midnight()
    {
        Timestamp kept = CustomerFiles.DateOf(new DateOnly(2026, 10, 16));

        Assert.Equal(new DateTime(2026, 10, 16, 0, 0, 0, DateTimeKind.Utc), kept.ToDateTime());
        Assert.Equal(new DateOnly(2026, 10, 16), CustomerFiles.DayOf(kept));
        Assert.Null(CustomerFiles.DayOf(null));
    }

    /// <summary>A chosen customer keeps their identifier; without a phone, none is shown.</summary>
    [Fact]
    public void A_chosen_customer_comes_from_the_record_of_the_contract()
    {
        CustomerChoice choice = CustomerChoice.From(new Member { MemberId = Marie, DisplayName = "Marie Tremblay", Phone = " " });

        Assert.Equal(Guid.Parse(Marie), choice.Id);
        Assert.Equal("Marie Tremblay", choice.DisplayName);
        Assert.Null(choice.Phone);
    }
}
