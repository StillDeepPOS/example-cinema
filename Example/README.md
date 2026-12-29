# Simple Cinema

> [Version française](README.fr.md) · [Main README](../README.md)

The smallest readable example of the programs of a cinema, in plain WinForms (standard controls, no styling, no external
component) and, for the website, two small pages. The point is not the screens: it is **how a screen talks to StillDeep**. The
full-featured programs of this repository are in `Cinema/`.

## Where to look

| Project | What it holds |
|---|---|
| `Lib/Core` (`SimpleCinema.Core`) | **Every call to StillDeep, and nothing else.** No window, no WinForms reference. Start here. |
| `Lib/Forms` (`SimpleCinema.Forms`) | The windows shared by the posts: sign in, open/close the shift, showings and seats, catalog, cart, payment, customer search, extension questions. Display only: they call `SimpleCinema.Core`, never the contract. |
| `BoxOffice` | The films and their showings, the seats, the tickets of each price; the cart and its payment beside them |
| `Concession` | The concession's items, with the tickets in a second tab: one cart, one payment |
| `Kiosk` | A window without an employee: showing, seats, card |
| `Usher` | The code of a ticket is read at the door; the engine says whether it is good |
| `Website` | Showings, then seats and payment: two pages rendered on the server, no script, no database |

### `SimpleCinema.Core`, one file per topic

| File | Contract calls |
|---|---|
| `StillDeepPost.cs` | Starts the post in this process (`StillDeep.Pos.Lib`), opens the contract on its direct link, follows the session. |
| `Employees.cs` | `UserService.ListUsersForPost`, `SessionService.SignIn` / `SignOut` |
| `ShiftDesk.cs` | `ShiftService.OpenShift`, `PrepareCloseShift`, `CloseShift`, `PauseShift`, `ResumeShift` |
| `Catalog.cs` | `CatalogService.ListCategories`, `SearchProducts` |
| `Sale.cs` | `SalesService.CreateCart`, `AddItem`, `UpdateQuantity`, `RemoveLine`, `AssociateMember`, `CancelSale`, `BeginPayment`, `SelectPaymentMethod`, `ProcessPayment`, `FinalizeTransaction`, `HistoryRecoveryService.GetDocumentOutcome`, `AgeVerificationService.ConfirmAge`, `ReceiptService.EmitReceipt`, `PrintingService.GetSalePrints`, and the questions of extensions |
| `Customers.cs` | `MemberService.SearchMembers` |
| `Shows.cs` | `SchedulingService.ListEvents`, `GetSchedules`, `GetSeatMap`, `SalesService.AddTickets` |
| `Door.cs` | `StayAdmissionService.CheckTicket` |
| `OnlineTickets.cs` | One cart per visitor: `SalesService.CreateCart`, `AddTickets`, `BeginPayment`, `ProcessPayment`, `FinalizeTransaction`, `CancelSale`, then the tickets as a PDF (`ReceiptService.EmitReceipt`) |

## Rules this example follows

- **The engine decides, the screen shows.** Prices, taxes, totals, change due, rights, which seats are free, how long a
  showing that has started is still sold, whether a ticket opens the door: all come from StillDeep. A refusal comes back as an `RpcException`;
  `StillDeepPost.Explain` gives its text in the screen language, and the window shows it.
- **Each window says who may open it.** Every view and dialog declares its rule (`[RequiresPermission]`, `[SignedInPage]`,
  `[PublicPage]`), judged by `Employees.CanView` on the rights of the session: a tab the employee may not open is not built, and
  the work screen is dropped when they sign out.
- **A payment is never taken twice.** After a lost answer, the same request goes again with the same `idempotency_key`: the
  register returns its first answer.
- **One cart per post.** Tickets and popcorn go into the same sale and are paid together. The seats are held as soon as they are in the
  cart, and given back when the sale is cancelled.
- **Extensions and items may ask before they accept** (the age of a buyer, for example). `Sale` asks the question and sends
  the same gesture again with the answer.
- **Money is integer cents** (`Money.Cents`), quantities are thousandths of a unit (`Quantity.MilliUnits`). No floating point.
- **StillDeep counts no one in the hall**: the door says whether a ticket is good, not how many people are inside. Nothing is
  imitated.

## Run

A plain clone runs against the hosted demo server: the StillDeep packages committed in `Core/` at the root are restored by
the build, and each program connects with the sealed demo identity.

```bat
dotnet run --project Example\BoxOffice
dotnet run --project Example\Concession
dotnet run --project Example\Kiosk
dotnet run --project Example\Usher
```

The posts are Windows only. The website runs on any system and answers on <http://localhost:5290>:

```bash
dotnet run --project Example/Website
```

`pos.json` next to each executable holds `demo_mode: true` and the kind of post it plays (`demo_post`); the server address
is not in it but in `demo-identity.enc`, the same file as the full programs (see "Talking to the server" in the root
[README](../README.md#talking-to-the-server)). On one machine a simple program is the same post as its full version, and a
post runs in one program at a time: close the full one first. `--lang en` shows the screens in English. Demo employees:
`billet1`, `comptoir1`, `placier1`; password `stilldeep123`; nobody signs in on the website nor on the kiosk.
