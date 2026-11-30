# Showing where content comes from (DLC, Workshop)

Mock-ups: the "Content Source Badges" design canvas.

## Goal

Show the user which routes, scenarios and rolling stock came from Steam DLC or the Steam Workshop. This content can be
overwritten by a game update, a Workshop update or "Verify integrity of game files", so it should be easy to see
before editing it, and easy to filter for.

## What the game tells us

Checked against a real install with 289 routes, 5,038 loose scenario folders and 2,536 asset products.

| Signal | Where | Covers | Reliability |
|---|---|---|---|
| `WorkshopId` in `RouteProperties.xml` / `ScenarioProperties.xml` | Already read by `RouteDetails` and `ScenarioDetails` | 14 Workshop routes found; scenarios not counted | Exact. Non-zero means it came from the Workshop |
| `data/steam/database.json` | Steam DLC catalogue the game ships (375 add-ons) | `providedRoutes`, `providedScenarios` (route + scenario ids) and `providedBPSets` (provider + product), each with the Steam app id and title | Exact where present. 46 of 289 routes and 192 of 2,536 asset products match |
| `Locked` in `RouteProperties.xml` | Already read by `RouteDetails` | Only 7 routes | Not usable as a DLC signal on its own |
| Packed (`.ap`) vs loose | `PackagingType` | Everything | Not a DLC signal; third-party content is packed too |
| `PackageInfo/*.pi` | Written by the game's package installer for `.rwp` packages | 94 routes, 1,413 scenarios, 692 asset products | Exact for third-party packages (name, author, file list) |
| `steamapps/workshop/content/24010/<id>` | Workshop download folders | 42 items | Folders are empty after install; the id in the properties file is what matters |

`database.json` is dated November 2023, so DLC released after that is not in it. Anything it doesn't know about shows no
badge rather than a guess. Non-Steam installs simply have no catalogue, and only Workshop detection applies.

## Rules

Each item gets one `ContentSource`:

- **Route**: `WorkshopId` ≠ 0 → Workshop. Else in the catalogue's `providedRoutes` → DLC (with that add-on's title and
  app id). Else a Dovetail route ID (`000000NN-0000-0000-0000-00000000YYYY`, YYYY the release year or 0000) → DLC
  with no add-on named. Else none.
- **Scenario**: `WorkshopId` ≠ 0 → Workshop. Else `(routeId, scenarioId)` in `providedScenarios` → DLC with that
  add-on's title, which may differ from the route's (a loco add-on's scenario pack). Else packed in the route's
  `MainContent.ap` (or a loose copy of one that is) → the route's source. Else packed in another `.ap` in the route
  folder, which is a separate add-on's scenario pack → DLC with no add-on named when the route is DLC, otherwise the
  route's source. Else none. A Workshop scenario on a
  DLC route shows Workshop; the scenario's own source always wins over the route's.
- **Asset product** (provider/product folder, and every blueprint inside it): `(provider, product)` in
  `providedBPSets` → DLC. Else none. Workshop doesn't ship assets.

No badge means "unknown". There's no "user-made" label, because we can't tell user-made from third-party or new DLC.

## Core

New folder `RailworksForge.Core/Content/`:

- `ContentSource` enum: `None`, `Dlc`, `Workshop`.
- `ContentOrigin` record: `Source`, `SteamAppId?`, `Title?`, `WorkshopId?`. `ContentOrigin.None` singleton.
- `SteamDlcCatalogue`: parses `database.json` with `System.Text.Json` source generation (add it to
  `SourceGenerationContext`) into three dictionaries: route id, `(route id, scenario id)` and `(provider, product)` →
  `(appId, title)`. All case-insensitive. A missing title falls back to null, and the UI shows "Steam DLC 325981".
- `IContentOriginService` / `ContentOriginService`: `ForRoute(Route)`, `ForScenario(Scenario)` and
  `ForProduct(string provider, string product)`. Loads the catalogue once, the first time it's used, and reloads it when
  `IGameDirectoryService` reports a new game directory. A missing or unreadable file logs a warning and gives an empty
  catalogue.
- `Route` gains `WorkshopId` (read in `RouteService.ReadRouteProperties`, which already has the document). `Scenario`
  gains `WorkshopId` (read in `Scenario.New`). Neither needs an extra file read.
- Tests: catalogue parsing from a trimmed fixture `database.json`; the precedence rules above; a missing file.

## UI

### Component

`Badge` gains an optional `Icon` property (`LucideIconNames?`, like `IconLabel`) and two classes:

| Class | Icon | Light bg / fg | Dark bg / fg |
|---|---|---|---|
| `dlc` | `Package` | `#EDE9FE` / `#5B21B6` | `#2A2140` / `#C4B5FD` |
| `workshop` | `Users` | `#CCFBF1` / `#115E59` | `#132F2C` / `#5EEAD4` |

New tokens `DlcSubtleBrush`, `DlcForegroundBrush`, `WorkshopSubtleBrush`, `WorkshopForegroundBrush` in both theme
dictionaries. Class `icon-only` hides the label and makes the badge a 22×22 circle, for dense rows; it always has a
tooltip.

Item view models (`RouteViewModel`, `ScenarioRowViewModel`, the vehicle library rows) gain an `Origin` property, set when
they're built. One converter pair turns a `ContentOrigin` into the badge text and tooltip.

### Where it shows

1. **Routes library, grid**: an icon-only badge in the top-left of the card thumbnail. `RouteCard` gets a
   `Source` property and an `Origin` tooltip slot, so the component stays free of view-model types.
2. **Routes library, list**: a Source column with the full badge, replacing the Packaging column (packaging stays on
   the route page).
3. **Routes library, filter**: chips `All`, `DLC`, `Workshop`, `Other` next to the sort dropdown, with counts.
   Persisted with the rest of the routes page settings.
4. **Route page header**: a full badge such as "DLC · Settle to Carlisle". Tooltip: "Steam DLC 65255". The More menu
   gains "View on Steam", which opens `steam://store/<appId>` or `steam://url/CommunityFilePage/<workshopId>` through
   `ILauncherService`.
5. **Route page, scenarios table**: a narrow Source column (icon-only badge, sortable) and the same chips as the routes
   library, on the row with the completion and season chips.
6. **Scenario page header**: the scenario's own badge, plus "View on Steam".
7. **Edit details dialogs**: the existing Workshop and locked notices stay. A new notice for DLC scenarios and routes:
   "This comes from DLC. A game update or verifying the game files can undo your changes." It replaces the locked notice
   when both apply.
8. **Vehicle library picker** (consist editor): icon-only DLC badge on product folders in Browse stock, and on rows in
   Search all vehicles, plus a DLC chip filter in search.

The scenario page's services table doesn't get a column. Every vehicle in a DLC scenario is usually DLC, so it would be
noise.

### Strings

New keys in `Strings.toml`, `_de`, `_es` and `_fr`: `source`, `source_dlc`, `source_workshop`, `source_other`,
`source_all`, `source_dlc_tooltip` ("Steam DLC {0}"), `source_workshop_tooltip` ("Steam Workshop item {0}"),
`view_on_steam`, `details_dlc_warning_route`, `details_dlc_warning_scenario`.

## As built

- The badge is its own `SourceBadge` component (`Source`, optional `Text`; no text gives the icon-only circle)
  rather than an `Icon` property and classes on `Badge`, so pages bind the enum directly.
- `IContentOriginService` reads the catalogue once, on first use. The game directory only changes on restart, so there
  is no reload.
- Product origins are attached in Core: `BrowserDirectory.Origin` (via `AssetDirectoryTreeService`) and
  `RollingStockEntry.Origin` (via the vehicle index search).
- The routes library source chips are not persisted. Both pages reset the source filter to All when a reload leaves
  nothing with a known source, since the chips hide then.
- Strings as built: `filter_all` is reused for "All" (no `source_all`), and `source_dlc_named` ("DLC · {0}") and
  `source_dlc_unlisted_tooltip` were added.
- The vehicle search's Source column can't be sorted, as search results are paged.
- The catalogue turned out to miss most official routes on this install: 53 routes with Dovetail IDs aren't in it,
  including Huddersfield Line (2023) and many from 2015–2019. The route ID rule catches these (50 more routes here). Steam
  keeps no local file-to-DLC mapping for them, so they get a plain "DLC" badge, no "View on Steam", and a tooltip saying
  they aren't in the game's DLC list. Routes that ship with the base game, such as Castle Rock and Hedborough North,
  use the same IDs and are marked DLC too.
- Not done yet: the "DLC only" chip in vehicle search. Search pages through SQLite, so the filter has to go into the
  query rather than the loaded page.

## Order

1. Core: `ContentSource`, catalogue, service, `WorkshopId` on `Route` and `Scenario`, with tests.
2. Tokens and `Badge` icon and classes, with a render test.
3. Route page header and scenarios table (the most useful place).
4. Routes library grid, list and filter.
5. Scenario header, dialog notices, View on Steam.
6. Vehicle library picker.

Each step leaves the app working.

## Later, if wanted

- **Third-party packages** (decided against for now; only DLC and Workshop get badges): `PackageInfo/*.pi` gives an
  exact "Installed package: <name> by <author>" for content installed from `.rwp` files. It would be a third, neutral
  grey `package` badge. It covers far more of this install than the DLC catalogue does (94 routes compared with 46), but
  it means reading about 900 small files at startup.
- **Newer DLC**: the Steam store API could fill in DLC that isn't in the November 2023 catalogue, but it needs network
  access and the depot-to-file mapping isn't public. Not planned.
