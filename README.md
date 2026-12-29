# StillDeep Cinema

**Official site:** [stilldeeppos.com](https://stilldeeppos.com) · **Français :** [README.fr.md](README.fr.md) · Simple examples in French: [Example/README.fr.md](Example/README.fr.md)

A complete, working example of the software of a cinema built on **StillDeep**, a headless POS engine: a fictional cinema with
its numbered halls, its concession and its self-service kiosk. Clone it, build it, run it against the hosted demo server,
then copy and fork the screens for your own business.

- **Four programs for the premises** (Avalonia 12, Windows and Linux): the **box office** (films of the day, seat map, tickets
  with their code), the **concession** (popcorn and drinks, with the tickets within reach), the **self-service kiosk**
  (touch screen, card only) and the **ticket check** at the door of the halls, held in the hand.
- **The ticketing website** (ASP.NET Core): films, showtimes, seats, card payment and tickets to download. It is a post like
  the others: no database of its own.
- **The same five in their simplest form** (`Example/`): plain windows and two pages, every StillDeep call in one project.
- **The StillDeep packages** (`Core/`), so a fresh clone builds with nothing but the .NET SDK.

The screens never compute a price, a tax or a total: they ask the engine and show what it returns.

## Table of contents

1. [Requirements](#requirements) ([français](README.fr.md#prérequis))
2. [Build and run](#build-and-run) ([français](README.fr.md#compiler-et-lancer))
3. [Develop](#develop) ([français](README.fr.md#développer))
4. [Talking to the server](#talking-to-the-server) ([français](README.fr.md#communiquer-avec-le-serveur))
5. [Documentation and AI agents](#documentation-and-ai-agents) ([français](README.fr.md#documentation-et-agents-ia))
6. [License](#license) ([français](README.fr.md#licence))

## Requirements

- The **.NET SDK** pinned in `global.json` (11.0.101 or a later feature band), from
  <https://dotnet.microsoft.com/download/dotnet/11.0> or `winget install Microsoft.DotNet.SDK.11` (winget may first ask you to accept
  the terms of its sources). Nothing else to install to run the demo: no database, no server, no license; the StillDeep
  packages are in `Core/`. Git is only needed to clone (**Code > Download ZIP** works too), Python only for `build.py`.
- **Windows 11 24H2** or Windows Server 2025, or **Linux with OpenSSL 3.5** or later (macOS: libmsquic from
  Homebrew). The posts sign and exchange keys with ML-KEM and ML-DSA; an older system is refused at start, with
  the reason.
- An outbound **UDP** connection to the hosted demo server (port 50073) and HTTPS (TCP 443): see [Network](#network).

## Build and run

### From a fresh Ubuntu 26.04

```bash
sudo apt update && sudo apt install -y git
sudo add-apt-repository -y ppa:dotnet/backports
sudo apt update && sudo apt install -y dotnet-sdk-11.0
git clone https://github.com/StillDeepPOS/example-cinema.git
cd example-cinema
./run.sh
```

Nothing else: OpenSSL 3.5 and the libraries of the screens come with Ubuntu 26.04. An older Ubuntu has an OpenSSL that is
too old. Without a printer, a sale is recorded and nothing prints.

### One click

- **Windows:** double-click `run.cmd` and choose a program (the box office starts by itself after ten seconds), or name it:
  `run.cmd box-office`, `concession`, `kiosk`, `usher`, `website`, or `all`. The first build downloads its packages and takes
  a few minutes; the code analysis warnings it lists are harmless. The window can take a few seconds to show after the build.
- **Linux and macOS:** `./run.sh`, same names (`./run.sh website`, `./run.sh all`); the box office without a name.
- **Visual Studio or Rider:** open `StillDeep.Examples.Cinema.slnx` and run one of the projects of `Cinema/`.

The website answers on <http://localhost:5290>.

| Program | Project | Demo sign-in |
|---|---|---|
| Box office | `Cinema/BoxOffice` | `billet1` to `billet4` |
| Concession | `Cinema/Concession` | `comptoir1` |
| Self-service kiosk | `Cinema/Kiosk` | none: it opens by itself (F11 leaves the full screen) |
| Ticket check | `Cinema/Usher` | `placier1` to `placier4` |
| Website | `Cinema/Website` | none: visitors buy without an account |

The sign-in list shows names, and the last name is the workplace: Bianca Billetterie, Carl Comptoir, Paul Placier. The demo password is
already filled in.

Everyone's password is `stilldeep123`; `gerant-cine` is the manager. The website's payments are simulated: any valid test
card number is accepted and nothing is charged.

On first start, a post wakes the hosted demo server (a sleeping server can take up to a minute to answer), signs in with
the shared demo identity and receives its demo data and the extensions it needs (`cash_rounding` and `dbox`) from the server;
the start window shows each step and how far each download is. `--lang en` shows the screens in English.

### Command line

```bash
git clone https://github.com/StillDeepPOS/example-cinema.git
cd example-cinema
dotnet run --project Cinema/BoxOffice      # or Concession, Kiosk, Usher, Website
```

Build and test (Windows, Linux and macOS; StillDeep packages from `Core/` through `nuget.config`, everything else from
nuget.org):

```bash
python build.py                    # any OS: Release build of the solution + tests
python build.py --publish-linux    # also publishes the desktop posts for linux-x64
build.cmd                          # Windows: Release build + tests
dotnet build StillDeep.Examples.Cinema.slnx
dotnet test StillDeep.Examples.Cinema.slnx
```

- **Windows** builds the desktop posts for `net11.0-windows`: printers, cash drawer and serial scanners through the Windows
  driver (`StillDeep.Pos.Devices.Windows`).
- **Linux and macOS** build them for `net11.0`: printers through CUPS (`lp`, ESC/POS raw queue, drawer through the
  printer). From Windows, `dotnet publish Cinema/BoxOffice -r linux-x64 --self-contained -p:DeskWindows=false` builds the
  Linux post.
- The simple WinForms posts target Windows; they still compile on Linux (`EnableWindowsTargeting`) so the whole solution
  builds everywhere.

### Simple examples

```bat
dotnet run --project Example\BoxOffice
```

`Concession`, `Kiosk` and `Usher` the same way (WinForms, Windows); `Example\Website` runs on any system. A post runs in one
program at a time: close the full version of a program before starting its simple one. See
[Example/README.md](Example/README.md).

## Develop

### Repository layout

| Folder | What it holds |
|---|---|
| `Cinema/BoxOffice`, `Concession`, `Kiosk`, `Usher` | The desktop posts (Avalonia): one small host project each, with its name, its tabs, its colours and its `pos.json` |
| `Cinema/Website` | The ticketing website (ASP.NET Core, pages rendered on the server) and its `pos.json`; its look is `wwwroot/theme.css` |
| `Cinema/Lib/Shell` | Screens and startup shared by the desktop posts (`ShowApp`). Each screen is an AXAML file and a short code-behind, no MVVM framework; every call a screen `X` makes to the engine lives in its sibling `X.Core.cs` |
| `Cinema/Lib/Screen` | `PostScreen`: the post's connection to the public contract (`stilldeep.v1`), with no reference to the engine itself |
| `Cinema/Lib/Common` | What every screen reads the same way: the state of a seat, the payment methods, dates and customers in words |
| `Example` | The same programs in their simplest form: start here to see how a screen talks to StillDeep ([README](Example/README.md)) |
| `Core` | StillDeep engine packages (`StillDeep.*.nupkg`, proprietary, see [License](#license)) |
| `Tests` | Guards of the screens: language, rights, rules, contract calls on a simulated link (no engine, no database, no server) |
| `demo` | `demo-identity.enc`, the sealed connection to the hosted demo, shared by every program (see [Talking to the server](#talking-to-the-server)) |
| `graphify-out` | Code map for developers and agents ([graphify](https://pypi.org/project/graphifyy/)): `GRAPH_REPORT.md` lists the communities and their hubs |
| `AGENTS.md` | Instructions for coding agents (Claude Code, Codex and others) |

### Before you push

`git config core.hooksPath .githooks` turns on two hooks that run `scripts/check-push.py` (needs Python 3): they refuse a
commit or a push that carries keys, tokens, passwords, local paths, personal e-mail addresses, certificates, local
databases or oversized files; pushes to the public repository also need GitHub noreply commit addresses. Your own private
values (names, folders, addresses), one per line in `~/.stilldeep/publish-deny.txt`, are refused too and never stored
in the repository. A push to the public repository also runs `scripts/check-extra.py`: it checks author and committer
names, commit messages and the inside of every package or archive added (`.nupkg`, `.zip`, native libraries included)
for those private values and for local build folders. `.gitignore` keeps the same kinds of files out of the index.

### Rules for screens

Read `Example/Lib/Core` first: one file per topic, each method one call of the contract. Then the full
programs follow the same pattern with more screens.

- **Add or change a screen** in `Cinema/Lib/Shell`: the AXAML and its code-behind keep only display code; every call
  to the engine goes in the sibling `X.Core.cs` (class `XCore`).
- **Rights:** every tab, view and dialog declares its rule (`[RequiresPermission("sales.refund")]`, `[SignedInPage]`,
  `[PublicPage]`), checked by `SessionAccess.CanView` on the session the server returns. A screen without a rule is
  refused.
- **Language:** every text is written in both languages, `L("Fermer", "Close")`; amounts, dates and typed numbers
  follow the screen's language (`Lang`).
- **Money is integer cents** (`int64`), rates are integer millionths (GST 5 % = 50 000). Never floating point
  (`BannedSymbols.txt` enforces it).
- **Look:** colours only through the brushes of `Shell/Theme/Palette.axaml` (light and dark), shared styles in
  `Theme/Controls.axaml`, icons in `Theme/Icons.axaml`.
- **Phone:** the ticket check shows the same screens in a narrow window; under 760 px they show one pane at a time or stack them
  (`PosView`).
- **Time:** the posts are hosted posts: screens read the time from the contract's clock (`Screen.Clock`), never the
  machine's.
- **Tests** run without engine or server: `dotnet test StillDeep.Examples.Cinema.slnx`.

### Make it yours

A store's own software is more than its logo and colours on this example:

- **One program per workplace.** Each workplace gets its own post: a small host project beside `Cinema/BoxOffice` that calls
  `ShowApp.Run(args, new PostDesign { … })` with its name, logo, palette, tabs and its own screens. The example's screens are
  reused without being edited. The recipe, with code, is in [AGENTS.md](AGENTS.md#building-software-for-a-business); a coding
  agent follows it too.
- **Only what StillDeep does.** Your screens lay out what the contract offers in your own way; they do not add features to
  it. What the contract lacks (a count of the people in the hall, the cleaning between two showings, a seat upgrade) is left out,
  not imitated in a note or in the screen.
- **Your items, prices, services and employees** live on the StillDeep server and are entered in its Admin, not in the
  screens. The hosted demo is shared and keeps its own: never enter real customers in it.
- **Your own server** needs a license: the [development license](https://stilldeeppos.com/development-license) is free
  (test sales only); for a store in operation, see the [pricing](https://stilldeeppos.com/pricing.md).

**Fork for a business.** Keep this repository as `upstream` (`git remote rename origin upstream`), add your own posts,
skin, images and launchers next to the example's files rather than editing them, and `git merge upstream/main` stays
conflict-free.

**Updating StillDeep.** Replace the `.nupkg` files of `Core/` with a new release and set `StillDeepVersion` in
`Directory.Packages.props` (or `STILLDEEP_PACKAGE_VERSION` to try one).

## Talking to the server

```
 Screen (Avalonia, WinForms) or page (website)
   │  X.Core.cs: one method per gesture
   ▼
 PostScreen ── public contract stilldeep.v1 (StillDeep.Intelligence.Client), direct in-process link
   ▼
 StillDeep.Pos.Lib (the register, started in the same process: no Kestrel, no pipe)
   │  gRPC over HTTP/3 (QUIC, TLS 1.3): UDP 50073 for the hosted demo, 50053 by default
   ▼
 Server.Service (hosted demo, or the licensed store's own server)
```

- **The screens only speak the public contract.** `ShowApp` (`Cinema/Lib/Shell/ShowApp.cs`) starts the
  register in process with `StillDeep.Pos.Lib`; every screen then goes through `PostScreen` and the `stilldeep.v1`
  services (`SalesService`, `CatalogService`, `MemberService`, `ShiftService`, `SchedulingService`, ...). The register
  validates every input and talks to the server; the screen never does.
- **Secured configuration.** `pos.json` holds `demo_mode: true` and display preferences (label, currency, printer).
  It names no post, only the kind of post it plays (`demo_post`: `cinema-box-office`, `cinema-concession`, `cinema-kiosk`, `cinema-usher`, `cinema-website`):
  on first start each machine draws its own post id for it and keeps it, and the demo server creates that post as a copy
  of its template, so several developers work at the same time (two of them signed in at once
  use two different demo employees). The connection values are **not** in clear text: they live in
  `demo/demo-identity.enc`, sealed with a fixed portable key and copied next to each executable by the build. It holds
  the address of the demo `Server.Service` (`https://grpc-theatre.stilldeeppos.com:50073`), the shared public demo
  password and the server's wake URL. `PosApplication.LoadSettings` opens it at start; a demo post without it refuses
  to start. It is one file, the same for every clone and every developer. It carries no private secret: it only keeps
  the demo address out of plain configuration, and it is what a licensed installation replaces.
- **With a license.** The StillDeep installer seals a machine-bound post identity (server, certificate pinning, keys)
  instead of the demo file, and `pos.json` switches to `demo_mode: false`. The screens do not change.

### Network

A post reaches `Server.Service` over **HTTP/3 only** when the link is TLS: QUIC over **UDP** (port **50073** for the
hosted demo, 50053 for a StillDeep server's default), with no fallback to HTTP/2 over TCP. A firewall or network that blocks outbound UDP makes the post refuse to connect and say why. The wake
call is plain HTTPS (TCP 443). A clear-text link (`http://localhost:50053`) stays on HTTP/2. The posts ship their own
msquic (Windows and Linux); .NET still turns QUIC off on a Linux machine with IPv6 disabled in the kernel, and the post
then refuses to start with « HTTP/3 (QUIC) indisponible ».

A NAT that forgets idle UDP flows quickly (a virtual machine on VirtualBox NAT, some home routers) can make the link drop
every few minutes: the header reads "Offline" for a few seconds, the register keeps selling and reconnects by itself.
A bridged network adapter avoids it.

## Documentation and AI agents

- Documentation index for LLMs: https://stilldeeppos.com/llms.txt
- Build a screen: https://stilldeeppos.com/docs/build-a-client.md · gRPC reference: https://stilldeeppos.com/docs/reference/grpc.md
- Contract files: https://stilldeeppos.com/contracts/ (all of them: https://stilldeeppos.com/downloads/stilldeep-contracts.zip)
- Documentation MCP server (read-only, Streamable HTTP): `https://stilldeeppos.com/mcp`, already declared for Claude
  Code in `.mcp.json`; for Codex, `codex mcp add stilldeep --url https://stilldeeppos.com/mcp`.
- Coding agents: see [AGENTS.md](AGENTS.md) (also loaded by Claude Code through `CLAUDE.md`).

## License

The example source code is under the **MIT** license. The StillDeep engine packages in `Core/` are **proprietary**:
included so a clone builds and runs, not open source. See [LICENSE](LICENSE) and the "Usage terms" section of
[AGENTS.md](AGENTS.md).

---

StillDeep is published at [stilldeeppos.com](https://stilldeeppos.com): documentation, pricing and licenses.
