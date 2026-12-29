# Graph Report - stilldeep-example-cinema  (2026-12-28)

## Corpus Check
- 266 files · ~135,700 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 59 file(s) not represented in the graph (top: .axaml 43, (none) 4, .ttf 3)

## Summary
- 3179 nodes · 9627 edges · 159 communities (97 shown, 62 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 866 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- SaleView
- Playhouse.Open
- StillDeep.Intelligence.Client
- DevicesView
- avalonia_controls
- Task
- KioskWindow
- stilldeep_intelligence_contracts_v1
- SaleCart
- CustomersView
- HistoryView
- PaymentView
- OrdersTests
- CustomerFilesTab
- PostScreenOptions
- MainShell
- Guid
- StillDeepPost
- Ui.RunAsync
- StillDeep.Examples.Cinema.Screen
- stilldeep_shared_access
- PostScreenTests.Post
- PostDesign
- Lang
- Sale
- AccountPanel
- PostScreen
- check-extra.py
- Lang.T
- CancellationToken
- DiscountDialog
- SessionState
- HallPanel
- TicketPanel
- SeatPlan
- CustomersCore
- FakeLink
- ChatPanel
- Interaction
- PosDialog.L
- Member
- Fact
- SaleView.OnScannedAsync
- PosDialog.Fail
- ShiftOpenView
- StillDeepPost.StillDeepPost
- Func
- MainShell.Notify
- ChatText
- Icon
- ShowApp
- SessionAccess.CanView
- LoginView
- ShowPost
- HistoryTests
- RefundDialog
- ShiftCloseDialog
- Theory
- IReadOnlyList
- FakeLink
- SiteLanguage
- CartLine
- RefundDialog.PreviewAsync
- SeatChoice
- PosDialog
- SaleReceipt
- OnlineTickets
- PostWindow
- TileArt
- Timestamp
- RefundCreditOffer
- HallPanel.Close
- CloseShiftDialog
- Components/_Imports.razor
- Employees
- DateTime
- ShowTabs
- PosView
- StillDeep.Examples.Cinema.slnx
- StillDeep Cinema
- ChatCore
- TicketCheckView
- StillDeep Cinema
- AGENTS.md
- InvoiceSearch.SearchAsync
- RefundOfferWatch
- CustomersView.SearchAsync
- StartupStep.Of
- CatalogView
- ChatPanel.RenderConversation
- PosView.Dispose
- ChatPanel.Render
- InteractionChoiceDialog
- OrderPage.razor
- ShowsView
- Window
- SiteLanguageTests
- ReservationCancel
- MissingExtension
- ChangeNoticeTests.OnDeskAsync
- PosView.PosView
- StillDeep.Examples.Cinema.Tests.csproj
- PauseView
- Components/Pages/Home.razor
- ShowingPage.razor
- SiteOptions
- ShiftPickerDialog.LoadAsync
- Ui.Button
- Buy.razor
- MediaImage
- ScreenFormat
- StillDeep.Examples.Cinema.Shell.csproj
- Event
- README.md
- StillDeep.Examples.Cinema.Website.csproj
- ShowApp.WatchPrintsAsync
- SaleShowcase.Fingerprint
- ChatPeer
- HostLinkState
- CultureInfo
- IOptions
- Thanks.razor
- TestCard
- SimpleCinema.Core.csproj
- ThemeStore
- PosContext.ShowDialogAsync
- CustomerChoice
- GateCard
- PostHealthCheck
- OrdersTests.OpenAsync
- Website/_Imports.razor
- StillDeep.Examples.Cinema.Website.Tests.csproj
- StillDeep.Examples.Cinema.BoxOffice.csproj
- StillDeep.Examples.Cinema.Concession.csproj
- StillDeep.Examples.Cinema.Kiosk.csproj
- ChatProductSearch.FindAsync
- RefundTerms
- StillDeep.Examples.Cinema.Usher.csproj
- Visitor
- HallPlan.razor
- Routes.razor
- Pages/App.razor
- LinkNotices.GoesWhenTheServerAnswers
- Error.razor
- NotFound.razor
- .mcp.json
- run.sh

## God Nodes (most connected - your core abstractions)
1. `SaleView` - 144 edges
2. `PostScreen` - 125 edges
3. `MainShell` - 86 edges
4. `StillDeep.Examples.Cinema.Screen` - 84 edges
5. `CustomersView` - 81 edges
6. `SaleCart` - 79 edges
7. `StillDeep.Intelligence.Client` - 66 edges
8. `StillDeepPost` - 61 edges
9. `ChatPanel` - 54 edges
10. `Lang` - 53 edges

## Surprising Connections (you probably didn't know these)
- `Règles des écrans` --references--> `PosView`  [INFERRED]
  README.fr.md → Cinema/Lib/Shell/PosView.cs
- `Rules for screens` --references--> `PosView`  [INFERRED]
  README.md → Cinema/Lib/Shell/PosView.cs
- `What this repository is` --references--> `PostScreen`  [INFERRED]
  AGENTS.md → Cinema/Lib/Screen/PostScreen.cs
- `Communiquer avec le serveur` --references--> `PostScreen`  [INFERRED]
  README.fr.md → Cinema/Lib/Screen/PostScreen.cs
- `Organisation du dépôt` --references--> `PostScreen`  [INFERRED]
  README.fr.md → Cinema/Lib/Screen/PostScreen.cs

## Import Cycles
- None detected.

## Communities (159 total, 62 thin omitted)

### Community 0 - "SaleView"
Cohesion: 0.05
Nodes (10): SaleTile, Chosen, Pane, Cards, Items, Tickets, SellsItems, SaleView (+2 more)

### Community 1 - "Playhouse.Open"
Cohesion: 0.05
Nodes (3): Playhouse, ShowScreensTests, HomePageTests

### Community 2 - "StillDeep.Intelligence.Client"
Cohesion: 0.06
Nodes (7): StillDeep.Examples.Cinema.Website.Tests, StillDeep.Examples.Cinema.Tests, StillDeep.Examples.Cinema.Common, StillDeep.Examples.Cinema.Website.Site, Grpc.Core, Microsoft.Extensions.Options, StillDeep.Intelligence.Client

### Community 3 - "DevicesView"
Cohesion: 0.05
Nodes (30): Choice, DevicesView, PrinterRow, EffectiveEndpoint, Endpoint, HasChanged, Label, Mode (+22 more)

### Community 6 - "KioskWindow"
Cohesion: 0.08
Nodes (15): DemoTerminal, KioskWindow, Cart, Screen, Sells, KioskCore, OrderPage, Program (+7 more)

### Community 7 - "stilldeep_intelligence_contracts_v1"
Cohesion: 0.07
Nodes (4): StillDeep.Examples.Cinema.Kiosk, StillDeep.Examples.Cinema.Shell, StillDeep.Examples.Cinema.Shell.Dialogs, StillDeep.Examples.Cinema.Shell.Chat

### Community 8 - "SaleCart"
Cohesion: 0.08
Nodes (15): SaleCart, Ask, AutoFinalize, CartId, Current, HasCart, HasLines, HoldsMoney (+7 more)

### Community 9 - "CustomersView"
Cohesion: 0.06
Nodes (15): CustomersView, CustomerTab, Account, Files, History, OpensInvoices, PastTab, Purchases (+7 more)

### Community 10 - "HistoryView"
Cohesion: 0.09
Nodes (10): RefundDraft, Ask, IdempotencyKey, Lines, Options, Sale, HistoryView, InvoiceLine (+2 more)

### Community 11 - "PaymentView"
Cohesion: 0.12
Nodes (7): ShowPayments, TipDialog, PaymentView, Active, Current, LineArt, Visible

### Community 13 - "CustomerFilesTab"
Cohesion: 0.09
Nodes (9): FileEditDialog, ListOrder, Names, CustomerFilesTab, CanAdd, MaxUploadBytes, Selected, FileRow (+1 more)

### Community 14 - "PostScreenOptions"
Cohesion: 0.10
Nodes (10): PostScreenOptions, Context, Culture, Deliver, DisplayLocale, Fault, PostLabel, StoreName (+2 more)

### Community 15 - "MainShell"
Cohesion: 0.08
Nodes (11): MainShell, Cart, Customers, History, Lang, OpensInvoices, Sale, Screen (+3 more)

### Community 16 - "Guid"
Cohesion: 0.10
Nodes (22): Order, Address, CardLastFour, Cart, CartId, FinishedAt, Gate, HeldUntil (+14 more)

### Community 17 - "StillDeepPost"
Cohesion: 0.06
Nodes (17): StillDeepPost, Catalog, Client, Customers, Door, Employees, Format, Local (+9 more)

### Community 18 - "Ui.RunAsync"
Cohesion: 0.11
Nodes (3): CartPanel, PaymentDialog, Ui

### Community 19 - "StillDeep.Examples.Cinema.Screen"
Cohesion: 0.10
Nodes (3): SaleUnits, StillDeep.Examples.Cinema.Shell.Views, StillDeep.Examples.Cinema.Screen

### Community 20 - "stilldeep_shared_access"
Cohesion: 0.10
Nodes (9): SimpleCinema.Core, SimpleCinema.Kiosk, SimpleCinema.Concession, SimpleCinema.Forms, SimpleCinema.BoxOffice, SimpleCinema.Usher, Program, Program (+1 more)

### Community 22 - "PostDesign"
Cohesion: 0.06
Nodes (23): Program, Design, Program, Design, PostDesign, Accent, DefaultTheme, DemoEmployee (+15 more)

### Community 23 - "Lang"
Cohesion: 0.09
Nodes (10): Lang, Culture, IsEnglish, Names, LinkWords, SaleWords, ShowWords, StatusText (+2 more)

### Community 24 - "Sale"
Cohesion: 0.12
Nodes (5): Sale, Ask, Current, InPayment, LastSale

### Community 26 - "PostScreen"
Cohesion: 0.09
Nodes (15): PostScreen, Chat, Client, Clock, DisplayLocale, Events, Format, Local (+7 more)

### Community 27 - "check-extra.py"
Cohesion: 0.13
Nodes (14): main(), run(), git(), main(), mask(), outgoing(), private_values(), commit_problems() (+6 more)

### Community 28 - "Lang.T"
Cohesion: 0.13
Nodes (7): Program, KioskWindow, Lang, Culture, English, WorkView, CheckView

### Community 29 - "CancellationToken"
Cohesion: 0.11
Nodes (10): PageContract, Client, Culture, Refusals, SiteContract, English, French, IsOpen (+2 more)

### Community 30 - "DiscountDialog"
Cohesion: 0.12
Nodes (8): DiscountEntry, Cents, Percent, PercentMillionths, DiscountDialog, Choice, ReasonMissing, ReasonText

### Community 31 - "SessionState"
Cohesion: 0.23
Nodes (3): PostChat, WholeCustomerFile, ChatTests

### Community 32 - "HallPanel"
Cohesion: 0.13
Nodes (3): HallPanel, Seated, Tickets

### Community 33 - "TicketPanel"
Cohesion: 0.17
Nodes (5): FilmFacts, StyleKeyOverride, TicketPanel, ProgrammeItem, ShowTime

### Community 34 - "SeatPlan"
Cohesion: 0.15
Nodes (3): ExampleExtensions, SeatMarks, SeatPlan

### Community 36 - "FakeLink"
Cohesion: 0.13
Nodes (5): FakeLink, Held, Open, Reader, Current

### Community 37 - "ChatPanel"
Cohesion: 0.11
Nodes (7): ChatPanel, Available, IsOpen, Online, Thinking, UnreadTotal, Usable

### Community 39 - "PosDialog.L"
Cohesion: 0.15
Nodes (5): CustomerEditDialog, QuantityDialog, ReservationCancelDialog, Reason, TextPromptDialog

### Community 40 - "Member"
Cohesion: 0.18
Nodes (3): MemberForm, MemberRequests, CustomerRecordTests

### Community 41 - "Fact"
Cohesion: 0.13
Nodes (7): CardSaleProblem, NeedsCustomer, None, NotAllowed, NotForSale, CardSaleTests, DemoIdentityLoadTests

### Community 43 - "PosDialog.Fail"
Cohesion: 0.13
Nodes (6): RefundPick, ItemOptionsDialog, Details, RefundChoice, TenderDialog, Tender

### Community 45 - "StillDeepPost.StillDeepPost"
Cohesion: 0.10
Nodes (10): Catalog, Customers, Door, ShiftDesk, CanResumeHere, Current, Elsewhere, Paused (+2 more)

### Community 48 - "ChatText"
Cohesion: 0.19
Nodes (6): ChatText, Rich, Source, StyleKeyOverride, ItemText, SiteThemeTests

### Community 49 - "Icon"
Cohesion: 0.11
Nodes (8): FillWrapPanel, MinItemWidth, Icon, Kind, Size, ShowMark, Logo, Size

### Community 51 - "SessionAccess.CanView"
Cohesion: 0.13
Nodes (9): SessionAccess, TableHead, Columns, RightColumns, StyleKeyOverride, CanPickCustomer, WorkTab, SessionAccessTests (+1 more)

### Community 53 - "ShowPost"
Cohesion: 0.18
Nodes (4): ShowPost, Contract, IsOpen, LoopLogger

### Community 55 - "RefundDialog"
Cohesion: 0.15
Nodes (7): RefundDialog, English, Line, MethodCode, MoneyBack, Offer, Reason

### Community 56 - "ShiftCloseDialog"
Cohesion: 0.17
Nodes (3): ShiftCloseDialog, ClosingThisPost, ShiftCloseCore

### Community 58 - "IReadOnlyList"
Cohesion: 0.16
Nodes (5): Poster, Programme, Contract, Today, ProgrammeItem

### Community 59 - "FakeLink"
Cohesion: 0.12
Nodes (7): FakeLink, Events, Headers, Open, Requests, Stream, Current

### Community 60 - "SiteLanguage"
Cohesion: 0.14
Nodes (5): SiteLanguage, Code, Current, IsEnglish, Tag

### Community 63 - "SeatChoice"
Cohesion: 0.18
Nodes (4): SeatChoice, MustFollowAgain, Seats, TicketLot

### Community 64 - "PosDialog"
Cohesion: 0.12
Nodes (12): PosDialog, Cart, Context, FirstField, FooterBar, Lang, Screen, DialogFooter (+4 more)

### Community 66 - "OnlineTickets"
Cohesion: 0.14
Nodes (7): TaxNames, OnlineTickets, Held, ClosingKey, OneAtATime, Payment, Sold

### Community 67 - "PostWindow"
Cohesion: 0.18
Nodes (6): LoginPanel, OpenShiftPanel, ElsewhereId, ResumableHere, PausedPanel, PostWindow

### Community 70 - "Timestamp"
Cohesion: 0.16
Nodes (4): CustomerFileContent, CustomerFiles, DateOnly, CustomerHistoryTests

### Community 72 - "HallPanel.Close"
Cohesion: 0.18
Nodes (3): HeldCartsDialog, SplitDialog, Split

### Community 74 - "Components/_Imports.razor"
Cohesion: 0.11
Nodes (10): Microsoft.AspNetCore.Components.Forms, Microsoft.AspNetCore.Components.Routing, Microsoft.AspNetCore.Components.Web, StillDeep.Intelligence.Contracts.V1, System.Globalization, SecurityHeaders, Messages, StillDeep.Examples.Cinema.Website.Components (+2 more)

### Community 75 - "Employees"
Cohesion: 0.13
Nodes (9): Employees, DemoPassword, SignedIn, Règles que suit cet exemple, Rules this example follows, Run, Simple Cinema, `SimpleCinema.Core`, one file per topic (+1 more)

### Community 76 - "DateTime"
Cohesion: 0.23
Nodes (3): PostDays, SteppedClock, Now

### Community 77 - "ShowTabs"
Cohesion: 0.21
Nodes (13): PosTab, ShowTabs, BoxOffice, Concession, Context, Customers, Devices, Invoices (+5 more)

### Community 78 - "PosView"
Cohesion: 0.16
Nodes (7): PosView, Cart, Context, Lang, Screen, Shell, RefreshingView

### Community 79 - "StillDeep.Examples.Cinema.slnx"
Cohesion: 0.15
Nodes (16): SimpleCinema.BoxOffice, net11.0-windows, Microsoft.NET.Sdk, SimpleCinema.Concession, net11.0-windows, Microsoft.NET.Sdk, SimpleCinema.Kiosk, net11.0-windows (+8 more)

### Community 80 - "StillDeep Cinema"
Cohesion: 0.12
Nodes (17): Before you push, Build and run, Command line, Develop, Documentation and AI agents, From a fresh Ubuntu 26.04, License, Make it yours (+9 more)

### Community 83 - "StillDeep Cinema"
Cohesion: 0.12
Nodes (16): Avant de pousser, Communiquer avec le serveur, Compiler et lancer, Documentation et agents IA, Développer, En ligne de commande, En un clic, Exemples simples (+8 more)

### Community 84 - "AGENTS.md"
Cohesion: 0.13
Nodes (14): 1. Know the business before writing code, 2. Build only what StillDeep does, 3. One post per workplace, with its own screens, 4. Design it, then look at it, 5. What the demo gives, and what it does not, 6. Before saying it is done, Build and test, Building software for a business (+6 more)

### Community 86 - "RefundOfferWatch"
Cohesion: 0.14
Nodes (9): RefundOfferWatch, Answered, Credits, Known, Offer, Refusal, State, Ticket (+1 more)

### Community 89 - "CatalogView"
Cohesion: 0.21
Nodes (5): SelectedLine, CatalogView, CustomerDialog, Chosen, Showing

### Community 90 - "ChatPanel.RenderConversation"
Cohesion: 0.21
Nodes (6): Bubble, HasText, HasTime, Reports, ProductRow, ReportRow

### Community 92 - "ChatPanel.Render"
Cohesion: 0.20
Nodes (3): ContactRow, HasUnread, Unread

### Community 93 - "InteractionChoiceDialog"
Cohesion: 0.25
Nodes (3): InteractionChoiceDialog, ChoiceAnswer, InteractionChoiceCore

### Community 94 - "OrderPage.razor"
Cohesion: 0.14
Nodes (10): CancelAsync, OnInitialized, PayAsync, AntiforgeryToken, HeadContent, OrderSummary, OrderTitle, PageTitle (+2 more)

### Community 98 - "ReservationCancel"
Cohesion: 0.35
Nodes (4): ReservationCancel, Ask, IdempotencyKey, Preview

### Community 99 - "MissingExtension"
Cohesion: 0.26
Nodes (5): MissingExtension, CashRounding, None, NotReceived, RequiredExtensions

### Community 100 - "ChangeNoticeTests.OnDeskAsync"
Cohesion: 0.23
Nodes (3): ChangeNoticeTests, PosDialogTests, QuantityDialogTests

### Community 101 - "PosView.PosView"
Cohesion: 0.29
Nodes (3): Showings, ShowingsView, TicketCore

### Community 102 - "StillDeep.Examples.Cinema.Tests.csproj"
Cohesion: 0.17
Nodes (10): net11.0, StillDeep.Intelligence.Client, Microsoft.NET.Sdk, Avalonia.Headless, net11.0, net11.0-windows, Microsoft.NET.Test.Sdk, xunit (+2 more)

### Community 104 - "Components/Pages/Home.razor"
Cohesion: 0.17
Nodes (9): OnInitializedAsync, HeadContent, PageTitle, ProgrammeItem, route:/, ShowFacts, ShowPoster, SiteOptions (+1 more)

### Community 105 - "ShowingPage.razor"
Cohesion: 0.17
Nodes (11): ChooseAsync, LoadAsync, OnInitializedAsync, AntiforgeryToken, PageTitle, Seat, ShowFacts, ShowPoster (+3 more)

### Community 106 - "SiteOptions"
Cohesion: 0.17
Nodes (11): SiteOptions, FormsPerMinute, Name, OpenOrdersPerAddress, PathBase, PaymentMethodCode, PostId, ServerAddress (+3 more)

### Community 109 - "Buy.razor"
Cohesion: 0.18
Nodes (8): HoldAsync, OnInitializedAsync, PayAsync, AntiforgeryToken, OnInitializedAsync, route:/, ShowTime, route:/buy

### Community 110 - "MediaImage"
Cohesion: 0.20
Nodes (5): MediaImage, Client, HasImage, StyleKeyOverride, Url

### Community 111 - "ScreenFormat"
Cohesion: 0.27
Nodes (3): RefundCreditTests, English, French

### Community 112 - "StillDeep.Examples.Cinema.Shell.csproj"
Cohesion: 0.20
Nodes (9): net11.0, net11.0-windows, Avalonia.Desktop, StillDeep.Intelligence.Client, StillDeep.Pos.Devices.Windows, StillDeep.Pos.Lib, Microsoft.NET.Sdk, Avalonia (+1 more)

### Community 114 - "README.md"
Cohesion: 0.31
Nodes (4): Cinéma simple, Lancer, Où regarder, `SimpleCinema.Core`, un fichier par sujet

### Community 115 - "StillDeep.Examples.Cinema.Website.csproj"
Cohesion: 0.22
Nodes (8): StillDeep.Examples.Cinema.Common, net11.0, StillDeep.Intelligence.Client, Microsoft.NET.Sdk, net11.0, StillDeep.Intelligence.Client, StillDeep.Pos.Lib, Microsoft.NET.Sdk.Web

### Community 122 - "IOptions"
Cohesion: 0.25
Nodes (5): SiteOptions, SiteOptions, HeadOutlet, LayoutComponentBase, Routes

### Community 123 - "Thanks.razor"
Cohesion: 0.25
Nodes (6): HeadContent, OrderSummary, OrderTitle, PageTitle, SiteOptions, route:/thanks/{Token:guid}

### Community 124 - "TestCard"
Cohesion: 0.32
Nodes (3): TestCard, Digits, LastFour

### Community 125 - "SimpleCinema.Core.csproj"
Cohesion: 0.25
Nodes (7): net11.0, StillDeep.Intelligence.Client, StillDeep.Pos.Lib, Microsoft.NET.Sdk, SimpleCinema.Website, net11.0, Microsoft.NET.Sdk.Web

### Community 129 - "GateCard"
Cohesion: 0.33
Nodes (3): GateCard, Subtitle, Title

### Community 132 - "Website/_Imports.razor"
Cohesion: 0.33
Nodes (5): Microsoft.AspNetCore.Components.Forms, Microsoft.AspNetCore.Components.Routing, Microsoft.AspNetCore.Components.Web, StillDeep.Intelligence.Contracts.V1, System.Globalization

### Community 133 - "StillDeep.Examples.Cinema.Website.Tests.csproj"
Cohesion: 0.33
Nodes (5): net11.0, Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, Microsoft.NET.Sdk

### Community 134 - "StillDeep.Examples.Cinema.BoxOffice.csproj"
Cohesion: 0.40
Nodes (4): net11.0, net11.0-windows, Avalonia.Desktop, Microsoft.NET.Sdk

### Community 135 - "StillDeep.Examples.Cinema.Concession.csproj"
Cohesion: 0.40
Nodes (4): net11.0, net11.0-windows, Avalonia.Desktop, Microsoft.NET.Sdk

### Community 136 - "StillDeep.Examples.Cinema.Kiosk.csproj"
Cohesion: 0.40
Nodes (4): net11.0, net11.0-windows, Avalonia.Desktop, Microsoft.NET.Sdk

### Community 137 - "ChatProductSearch.FindAsync"
Cohesion: 0.50
Nodes (3): ChatProductSearch, ChatProductsFound, None

### Community 139 - "RefundTerms"
Cohesion: 0.40
Nodes (5): RefundTerms, Asked, Known, Refused, Unknown

### Community 140 - "StillDeep.Examples.Cinema.Usher.csproj"
Cohesion: 0.40
Nodes (4): net11.0, net11.0-windows, Avalonia.Desktop, Microsoft.NET.Sdk

### Community 145 - "HallPlan.razor"
Cohesion: 0.50
Nodes (3): Name, OnParametersSet, Seat

### Community 146 - "Routes.razor"
Cohesion: 0.50
Nodes (3): Found, Router, RouteView

### Community 147 - "Pages/App.razor"
Cohesion: 0.50
Nodes (3): Found, Router, RouteView

## Knowledge Gaps
- **412 isolated node(s):** `Design`, `net11.0`, `net11.0-windows`, `Avalonia.Desktop`, `Microsoft.NET.Sdk` (+407 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 688 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **62 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `PostScreen` connect `PostScreen` to `StillDeep.Intelligence.Client`, `DevicesView`, `Task`, `KioskWindow`, `SaleCart`, `HistoryView`, `CustomerFilesTab`, `PostScreenOptions`, `MainShell`, `StillDeepPost`, `PostScreenTests.Post`, `Lang`, `AccountPanel`, `CancellationToken`, `SessionState`, `CustomersCore`, `Interaction`, `Fact`, `ShiftOpenView`, `Func`, `ShowApp`, `LoginView`, `HistoryTests`, `ShiftCloseDialog`, `FakeLink`, `PosDialog`, `SaleReceipt`, `TileArt`, `Timestamp`, `DateTime`, `PosView`, `StillDeep Cinema`, `ChatCore`, `TicketCheckView`, `StillDeep Cinema`, `AGENTS.md`, `InvoiceSearch.SearchAsync`, `InteractionChoiceDialog`, `ReservationCancel`, `MissingExtension`, `ChangeNoticeTests.OnDeskAsync`, `PosView.PosView`, `PauseView`, `ShiftPickerDialog.LoadAsync`, `ScreenFormat`, `ShowApp.WatchPrintsAsync`, `CultureInfo`, `ChatProductSearch.FindAsync`, `ValueTask`?**
  _High betweenness centrality (0.062) - this node is a cross-community bridge._
- **Are the 5 inferred relationships involving `PostScreen` (e.g. with `What this repository is` and `Communiquer avec le serveur`) actually correct?**
  _`PostScreen` has 5 INFERRED edges - model-reasoned connections that need verification._
- **What connects `Design`, `net11.0`, `net11.0-windows` to the rest of the system?**
  _412 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `SaleView` be split into smaller, more focused modules?**
  _Cohesion score 0.05201465201465202 - nodes in this community are weakly interconnected._
- **Why does `SaleView` connect `SaleView` to `Playhouse.Open`, `avalonia_controls`, `Task`, `SaleCart`, `PaymentView`, `MainShell`, `DiscountDialog`, `TicketPanel`, `FakeLink`, `Interaction`, `SaleView.OnScannedAsync`, `Func`, `SessionAccess.CanView`, `CartLine`, `SeatChoice`, `SaleReceipt`, `ShowTabs`, `PosView`, `PosView.Dispose`, `ChangeNoticeTests.OnDeskAsync`, `Event`, `SaleView.SaleView`?**
  _High betweenness centrality (0.050) - this node is a cross-community bridge._
- **Should `Playhouse.Open` be split into smaller, more focused modules?**
  _Cohesion score 0.05056179775280899 - nodes in this community are weakly interconnected._
- **Why does `MainShell` connect `MainShell` to `SaleView`, `Playhouse.Open`, `avalonia_controls`, `Task`, `KioskWindow`, `SaleCart`, `CustomersView`, `HistoryView`, `Lang`, `PostScreen`, `ChatPanel`, `Interaction`, `PosDialog.L`, `Func`, `MainShell.Notify`, `ShowApp`, `SessionAccess.CanView`, `ShiftCloseDialog`, `IReadOnlyList`, `ShowTabs`, `PosView`, `PosView.Dispose`, `Window`, `ChangeNoticeTests.OnDeskAsync`?**
  _High betweenness centrality (0.042) - this node is a cross-community bridge._