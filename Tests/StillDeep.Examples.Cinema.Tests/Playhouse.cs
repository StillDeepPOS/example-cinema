using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.Cinema.Tests;

/// <summary>
/// A small venue behind the simulated link: two shows, a numbered hall with a balcony, a hall with open seating, a snack bar.
/// What the engine derives (what is still on sale, the state of a seat, the amounts) is given here as the contract carries it.
/// </summary>
internal static class Playhouse
{
    public const string Marie = "019a0000-0000-7000-8000-0000000f0001";
    public const string Olivier = "019a0000-0000-7000-8000-0000000f0002";
    public const string CartId = "019a0000-0000-7000-8000-0000000c0001";
    public const string SoldOnline = "019a0000-0000-7000-8000-0000000d0001";
    public const string SoldSnacks = "019a0000-0000-7000-8000-0000000d0002";

    /// <summary>Friday 2026-07-17, noon in Toronto (Eastern Standard Time all year in this bench).</summary>
    private static readonly DateTime s_now = new(2026, 7, 17, 17, 0, 0, DateTimeKind.Utc);

    private static readonly SessionState s_signedIn = new()
    {
        User = new UserSummary { UserId = "12", Login = "billet1", DisplayName = "Camille Billet" },
        Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000b0001", Status = ShiftStatus.Open },
        Opening = new SessionOpening { Open = true },
        Permissions = { "*" },
    };

    /// <summary>The session of an employee with every right, to change for a test.</summary>
    public static SessionState SignedIn() => s_signedIn.Clone();

    /// <summary>The venue open, an employee signed in, their shift open.</summary>
    public static PostScreenTests.FakeLink Open()
    {
        Cart cart = new() { CartId = CartId, Status = CartStatus.Open };
        PostScreenTests.FakeLink link = PostScreenTests.Post("StillDeep Cinema")
            .Reply<SessionGetRequest, SessionState>(_ => s_signedIn)
            .Reply<SessionOpenServiceRequest, SessionState>(_ => s_signedIn)
            .Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = HostLinkState.Online })
            .Reply<SessionClockRequest, SessionClock>(_ => new SessionClock
            {
                ZonesKnown = true,
                ServerZone = "America/Toronto",
                PostZone = "America/Toronto",
                BusinessDay = "2026-07-17",
                UtcNow = Timestamp.FromDateTime(s_now),
                MachineOffsetKnown = true,
                MachineOffsetMs = (long)(s_now - DateTime.UtcNow).TotalMilliseconds,
            })
            .Reply<SessionToUtcRequest, SessionToUtcResponse>(request =>
            {
                SessionToUtcResponse instants = new();
                instants.Instants.AddRange(request.Walls.Select(w => At(DateTime.Parse(w, CultureInfo.InvariantCulture))));
                return instants;
            })
            .Reply<ListEventsRequest, ListEventsResponse>(request => new ListEventsResponse { Items = { Shows(request.Locale == "en-CA") } })
            .Reply<GetSchedulesRequest, GetSchedulesResponse>(request => new GetSchedulesResponse { Items = { Showings(request.Locale == "en-CA").Where(s => s.EventId == request.EventId) } })
            .Reply<TicketingPreviewTicketsRequest, TicketingPreviewTicketsResponse>(request => new TicketingPreviewTicketsResponse
            {
                Subtotal = new Money { Cents = request.Tickets.Sum(t => t.Quantity * (t.TierId == "1" ? 4800L : 3200L)) },
                TicketCount = request.Tickets.Sum(t => t.Quantity),
            })
            .Reply<HoldSeatRequest, HoldSeatResponse>(request => new HoldSeatResponse { HoldId = "hold-" + request.SeatId, Verified = true })
            .Reply<ReleaseSeatRequest, ActionResponse>(_ => new ActionResponse())
            .Reply<TicketingAddTicketsRequest, CartResponse>(request => new CartResponse { Cart = cart = WithLine(cart, $"{request.Quantity} billets", request.Quantity * 4800L) })
            .Reply<CreateCartRequest, CartResponse>(_ => new CartResponse { Cart = cart })
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = cart })
            .Reply<SaleOpenCartsRequest, SaleOpenCartsResponse>(_ => new SaleOpenCartsResponse())
            .Reply<HistoryKeptSalesRequest, HistoryKeptSalesResponse>(_ => new HistoryKeptSalesResponse())
            .Reply<GetPostConfigRequest, PostConfig>(_ => new PostConfig())
            .Reply<AddItemRequest, CartResponse>(request => new CartResponse { Cart = cart = WithItem(cart, request.ProductId) })
            .Reply<ListCategoriesRequest, ListCategoriesResponse>(_ => new ListCategoriesResponse
            {
                Items = { new Category { CategoryId = "1", DisplayName = "Maïs soufflé", ProductCount = 2 }, new Category { CategoryId = "2", DisplayName = "Boissons", DisplayOrder = 1, ProductCount = 2 } },
            })
            .Reply<SearchProductsRequest, SearchProductsResponse>(request => new SearchProductsResponse
            {
                PageInfo = new PageInfo { TotalPages = 1 },
                Items = { Snacks().Where(p => request.CategoryId.Length == 0 || p.CategoryId == request.CategoryId) },
            })
            .Reply<SearchMembersRequest, SearchMembersResponse>(_ => new SearchMembersResponse { Items = { Guests() } })
            .Reply<CustomerFilesRequest, CustomerFilesResponse>(_ => new CustomerFilesResponse())
            .Reply<GetMemberRequest, Member>(request => Guests().Single(m => m.MemberId == request.MemberId))
            .Reply<ListReservationsRequest, ListReservationsResponse>(_ => new ListReservationsResponse())
            .Reply<SearchTransactionsRequest, SearchTransactionsResponse>(_ => new SearchTransactionsResponse { Items = { Sales() } })
            .Reply<GetTransactionRequest, TransactionResponse>(request => new TransactionResponse { Transaction = Sale(request.TransactionId) })
            .Reply<BillingGetAccountRequest, BillingAccount>(_ => new BillingAccount { HasAccount = true, Balance = new Money(), CardsBalance = new Money() })
            .Reply<CustomerCardOffersRequest, CustomerCardOffersResponse>(_ => new CustomerCardOffersResponse());
        link.Live(Task.CompletedTask, new TicketingSeatMapUpdate { Snapshot = true, Verified = true, Items = { Seats() } });
        return link;
    }

    private static List<ScheduledEvent> Shows(bool english) =>
    [
        new ScheduledEvent
        {
            EventId = "1", ProductId = "2001", DisplayName = english ? "The Last Tide of the Winter Season" : "La dernière marée de la saison d'hiver", Description = english ? "A family, a lighthouse, a storm." : "Une famille, un phare, une tempête.",
            Status = "published", DurationMinutes = 100, RatingLabel = "G", Genres = english ? "Drama" : "Drame", CastNames = "Anaïs Verne, Luc Fontaine",
        },
        new ScheduledEvent { EventId = "2", ProductId = "2002", DisplayName = english ? "No Safety Net" : "Sans filet", Status = "published", DurationMinutes = 75, RatingLabel = "18+", MinimumAge = 18, Genres = english ? "Comedy" : "Humour" },
    ];

    private static List<EventSchedule> Showings(bool english)
    {
        EventSchedule Showing(string id, string show, DateTime wall, bool numbered)
        {
            EventSchedule showing = new()
            {
                ScheduleId = id, EventId = show, StartsAt = At(wall), EndsAt = At(wall.AddHours(2)), Capacity = 40, Available = 34, Sold = 6, Verified = true, Status = "open",
                RoomLabel = numbered ? "Salle Marquise" : "Studio", HasAssignedSeating = numbered, FromPrice = new Money { Cents = 3200 },
            };
            TicketingShowingPrice[] prices = [new() { TierId = "1", Label = english ? "Adult" : "Adulte", Amount = new Money { Cents = 4800 } }, new() { TierId = "2", Label = english ? "Student" : "Étudiant", Amount = new Money { Cents = 3200 } }];
            if (!numbered)
            {
                showing.Prices.AddRange(prices);
                return showing;
            }
            showing.Sections.Add(new TicketingShowingSection { SectionId = "10", Code = "ORC", Name = english ? "Orchestra" : "Parterre", Assigned = true, FromPrice = new Money { Cents = 3200 }, Prices = { prices } });
            showing.Sections.Add(new TicketingShowingSection { SectionId = "11", Code = "BAL", Name = english ? "Balcony" : "Balcon", Capacity = 20, Available = 18, FromPrice = new Money { Cents = 1800 }, Prices = { new TicketingShowingPrice { TierId = "3", Label = english ? "Adult" : "Adulte", Amount = new Money { Cents = 1800 } } } });
            return showing;
        }
        DateTime tonight = new(2026, 7, 17, 20, 0, 0);
        return [Showing("31", "1", tonight, numbered: true), Showing("32", "1", tonight.AddDays(1), numbered: true), Showing("33", "2", tonight.AddHours(-2.5), numbered: false)];
    }

    /// <summary>Four rows of eight: A-3 is sold, A-4 is held at another register, A-1 and A-2 are for a wheelchair and its companion.</summary>
    private static IEnumerable<Seat> Seats()
        => from row in Enumerable.Range(0, 4)
           from number in Enumerable.Range(1, 8)
           let letter = (char)('A' + row)
           select new Seat
           {
               SeatId = $"{(row + 1) * 100 + number}", RowLabel = letter.ToString(), SeatNumber = number.ToString(CultureInfo.InvariantCulture), Code = $"{letter}-{number}", SectionId = "10", VenueId = "4",
               Status = (row, number) switch { (0, 3) => SeatStatus.Sold, (0, 4) => SeatStatus.Held, _ => SeatStatus.Available },
               Mark = (row, number) switch { (0, 1) => "accessible", (0, 2) => "companion", _ => string.Empty },
               AttributesJson = $$"""{"x":{{number + (number > 4 ? 1 : 0)}},"y":{{row + 1}}}""",
           };

    private static Cart WithItem(Cart cart, string productId)
    {
        Product item = Snacks().Single(i => i.ProductId == productId);
        return WithLine(cart, item.DisplayName, item.TilePrice.Price.Cents);
    }

    private static Cart WithLine(Cart cart, string name, long cents)
    {
        Cart changed = cart.Clone();
        changed.Lines.Add(new CartLine
        {
            LineId = Guid.CreateVersion7().ToString(),
            DisplayName = name,
            Quantity = new Quantity { MilliUnits = 1000 },
            LineTotal = new Money { Cents = cents },
            ShownSubtotal = new Money { Cents = cents },
        });
        changed.GrandTotal = new Money { Cents = (cart.GrandTotal?.Cents ?? 0) + cents };
        return changed;
    }

    private static Timestamp At(DateTime wall) => Timestamp.FromDateTime(DateTime.SpecifyKind(wall.AddHours(5), DateTimeKind.Utc));

    private static List<Product> Snacks() =>
    [
        Good("51", "MAIS-M", "Maïs soufflé moyen, beurre de l'érablière", "1", 750), Good("52", "MAIS-G", "Maïs soufflé géant", "1", 950),
        Good("53", "COLA", "Cola", "2", 450), Good("54", "EAU", "Eau de source", "2", 350),
    ];

    private static Product Good(string id, string sku, string name, string category, long cents, string unit = "") => new()
    {
        ProductId = id,
        Sku = sku,
        DisplayName = name,
        CategoryId = category,
        ProductKind = "restaurant",
        TilePrice = new SaleTilePrice { Kind = SaleTilePriceKind.Fixed, Price = new Money { Cents = cents }, SaleUnit = unit },
    };

    private static List<Member> Guests() =>
    [
        new Member
        {
            MemberId = Marie, DisplayName = "Marie-Christine Tremblay", FirstName = "Marie-Christine", LastName = "Tremblay", Email = "marie.tremblay@example.com", Phone = "+18195550142",
            Addresses = { new MemberAddress { Kind = "residential", IsPrimary = true, Line1 = "100, rue des Exemples", City = "Drummondville", Region = "QC", PostalCode = "H0H 0H0", Country = "CA" } },
        },
        new Member { MemberId = Olivier, DisplayName = "Olivier Roy", FirstName = "Olivier", LastName = "Roy", Email = "olivier.roy@example.com", Phone = "+18195550143" },
    ];

    private static List<TransactionSummary> Sales() => [Summary(SoldOnline, "RE40000101", 9), Summary(SoldSnacks, "RE40000102", 11)];

    private static TransactionSummary Summary(string id, string number, int hour) => new()
    {
        TransactionId = id,
        InvoiceNumber = number,
        Type = "sale",
        Status = "completed",
        GrandTotal = new Money { Cents = 5519 },
        OpenedAt = At(new DateTime(2026, 7, 17, hour, 20, 0)),
        FinalizedAt = At(new DateTime(2026, 7, 17, hour, 20, 0)),
    };

    /// <summary>The first sale holds tickets, the other one popcorn only.</summary>
    private static Transaction Sale(string id) => new()
    {
        TransactionId = id,
        ReceiptNumber = id == SoldOnline ? "RE40000101" : "RE40000102",
        FinalizedAt = At(new DateTime(2026, 7, 17, 9, 20, 0)),
        Lines =
        {
            id == SoldOnline
                ? new TransactionLine { LineId = "l1", DisplayName = "La dernière marée", Quantity = new Quantity { MilliUnits = 1000 }, Admission = new TicketingLineAdmission { ScheduleId = "31", EventName = "La dernière marée" } }
                : new TransactionLine { LineId = "l2", DisplayName = "Maïs soufflé moyen", Quantity = new Quantity { MilliUnits = 1000 } },
        },
    };
}
