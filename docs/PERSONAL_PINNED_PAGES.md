# Personal pinned pages — phases 1 and 2 (cached metadata)

Phase 1 supplies the database model, authenticated API and tests.
Phase 2 adds the personal shelf and catalog buttons on the home page,
poet/category/poem toolbar controls, confirmation and ordering.
An optional recent-visit shelf and dedicated user-panel page are not
included in phase 2.

## Database

The new table is `GanjoorUserPinnedPages`: Id (Guid), UserId (Guid),
PageId (int), DisplayOrder (int, zero-based) and DateTime (UTC).

* Foreign keys to the user and GanjoorPage have cascade deletion.
* Unique index (UserId, PageId) prevents duplicate shortcuts.
* Index (UserId, DisplayOrder) supports reads and writes for one user.
* No changes to GanjoorUserBookmarks or GanjoorPoet.PinOrder.
* The account-deletion process explicitly removes the user's pins too.
* The migration and EF snapshot are intentionally not hand-written.
  From the solution directory, after copying this patch, generate them:

  ```powershell
  dotnet ef migrations add AddGanjoorUserPinnedPages --project RMuseum --startup-project RMuseum
  ```

  Inspect the generated migration before applying it to the database.
  For an initial installation, it should create the new table, including
  the cached metadata below, and its indexes/foreign keys. No full-text
  index is needed.

### Cached metadata update (after the original phase-1 migration)

The pin now stores ten additional scalar columns:
`GanjoorPageType`, `Title`, `FullTitle`, `FullUrl` (maximum 450 characters),
`PoetId`, `PoetName`, `PoetImageUrl`, `CatId`, `CatType`, and `PoemId`.
These are display metadata captured at insertion, not additional foreign
keys. No HTML, verses, full image contents or other large page data are copied.

Apply this patch over phases 1 and 2. If the original phase-1 migration has
already been created, generate a new migration from the solution directory:

```powershell
dotnet ef migrations add CacheGanjoorUserPinnedPageMetadata --project RMuseum --startup-project RMuseum
```

Check that Up only adds the ten columns to GanjoorUserPinnedPages and Down
removes them (unless there are unrelated pending model changes). Retain the
existing keys and indexes. Apply the migration before deploying the new API.
The project-local migration and EF snapshot must be generated on the
developer's machine, using its current migration history.

Before applying, optionally check the pin count:

```sql
SELECT COUNT(*) AS PinCount FROM dbo.GanjoorUserPinnedPages;
```

If empty, no backfill is required. Existing rows without metadata still retain
their IDs, ordering and dates; they are displayed as unavailable and can be
removed. A repeated successful PUT for an existing incomplete record captures
its missing data if the page is still eligible. Alternatively, remove and
re-pin test shortcuts. No automatic migration-time or read-time backfill is
performed. The Razor client and API response shape remain unchanged.

## API

All endpoints require the existing authenticated bearer session and derive
the user ID from the token; they never accept a user ID from the caller.
Responses disable caching.

| Method | Route | Response on success |
| --- | --- | --- |
| GET | /api/pins | Array in display order |
| GET | /api/pins/{pageId} | boolean |
| PUT | /api/pins/{pageId} | true |
| PUT | /api/pins/by-url?fullUrl=/hafez | true |
| DELETE | /api/pins/{pageId} | true |
| PUT | /api/pins/order | true |

PUT and DELETE for an individual page do not require a body and are
idempotent. The by-url PUT resolves a single canonical URL using the
existing GanjoorPages.FullUrl index, checks publication eligibility and
uses the same insertion implementation as the by-ID PUT. It does not retrieve the complete
page or enrich the poet/book catalogs. New pins appear first. The maximum is 100 pins per user,
including temporarily unavailable pins. The model supports poets, books
(categories of type Book), other categories and poems, not special pages
such as similarity results.

The list contains the page ID, type, captured title/full title/URL, poet
name/id and relative portrait URL, category ID/type, poem ID, date,
display order and isAvailable. These fields are read directly from the
pin table without joins to the content tables. Reorder, status and removal
also use only the pin table. The insertion/repair query projects the
metadata of the selected eligible page; it does not fetch HTML or verses.

Later title/URL changes do not update a complete snapshot. If a once-public
page is unpublished, its previously captured public metadata remains in the
user's pin list; the page itself still follows normal publication rules.
The flag isAvailable now means the stored snapshot is usable, not that the
page is currently public. An incomplete legacy pin exposes only identity,
order and date. Physically deleted pages are automatically removed by
the foreign key.

Publication eligibility follows the public corpus: only the actual
poet's Published flag is authoritative, not the legacy flags on
GanjoorPage, GanjoorCat or GanjoorPoem. For categories and poems, the
actual owner is resolved through the content rather than trusting the
redundant page-level PoetId. Missing content and unpublished poets are
rejected. The owner and display metadata are queried only at insertion
or repair; listing still has no joins.
The public poet and book catalogs expose a nullable pageId on explicit
request:

* GET /api/ganjoor/poets?includePageId=true
* GET /api/ganjoor/book-catalog?includePageId=true

Ordinary catalog requests do not query GanjoorPages and leave pageId null.
When requested, IDs are resolved in batches using the existing FullUrl
index, without correlated subqueries by PoetId or CatId. Enriched responses
bypass the ordinary catalog caches and never modify the cached lists.

Do not confuse pageId with the poet's ID or the category's ID. The book
shelf in the current homepage uses colored covers derived from the
category ID, which is also returned in the pinned-page data. This hotfix
does not require a migration or a new database index.

Reorder body example (JSON content type):
```json
[10023, 45, 4312]
```
Use all available pinned page IDs (in the new order), not the record IDs.
The server rejects stale, incomplete, duplicate, foreign or extra IDs
with HTTP 400. Unavailable pins retain their slots and do not have to be
submitted. Reload the list after an unsuccessful reorder. SQL Server
serializable transactions plus the configured EF execution strategy protect
against simultaneous modifications, including duplicate pin requests.

## Verification

Run the existing test project:
```powershell
dotnet test Ganjoor.Search.Tests/Ganjoor.Search.Tests.csproj
```

The added xUnit tests cover eligibility, publication changes, reorder
validation, renumbering, authorization/no-store attributes, user identity,
snapshot mapping and EF model keys/foreign keys and query translation
without a live DB. The list query test asserts that only the pin table is
read and no JOIN is generated.
The existing tests' appsettings.json explicitly disables database migration
so that the model test does not connect to SQL Server.

On a migrated development database, use two test accounts/valid JWTs via
Swagger or another API client:
1. GET /api/pins with no token: must fail authorization.
2. With account A, obtain PageId for a published poet and a book from the
   catalogs using includePageId=true, and obtain a category and poem page ID.
3. PUT each page ID, twice for at least one of them. GET: no duplicates,
   all four types, newest first. GET /api/pins/{pageId}: true.
4. PUT /api/pins/order with all four in reverse order. GET must match.
   Try a duplicate, a missing ID and a foreign ID; GET must be unchanged.
5. Account B should see its own pins only. Its DELETE or PUT order must
   not remove or reorder account A's pins.
6. Delete a shortcut twice, check it is gone and the remaining order
   is contiguous. Verify the existing poem/couplet bookmarks remain.
7. Edit the title of a pinned test page; GET should retain the original
   title and URL. Temporarily unpublish its test poet; the old snapshot
   remains removable, but a new account should not be able to pin it.
   Republish the poet. Confirm that false legacy category and poem
   Published flags do not prevent pinning public pages.
8. Test simultaneous requests for the same page ID and for different IDs.
   Verify the unique index and that the limit of 100 cannot be exceeded.
9. On disposable test data, delete a page and a test account; their pins
   should be gone, but other users' pins should remain intact.

No production data or migrations have been applied by this patch.

## Catalog timeout regression checks

After deploying the updated RMuseum API, test from a cold application
cache (restart the API process once, if deployment has not done so).

1. GET /api/ganjoor/poets and GET /api/ganjoor/book-catalog. Both requests
   should complete promptly; pageId is null (or omitted by serialization).
2. Repeat those two requests with includePageId=true. For several known
   published poets and books, confirm that pageId is populated and identifies
   the corresponding GanjoorPage, not the poet/category record.
3. Repeat step 1. Its responses must still omit the optional IDs; the
   default cache must not be polluted by the enriched responses.
4. Open the home page in a private browser window, including its poet
   and book lists, without signing in.

If the default requests still time out, inspect actual SQL Server
execution plans and blocking/wait information rather than increasing
the command timeout or rolling back the pin table migration.

## Phase 2 — client interface

Deploy RMuseum first (new authenticated by-url endpoint), then GanjooRazor.
Apply these files over the phase-1 and catalog-timeout-fix changes.
The original phase-2 UI patch required no migration; the later cached
metadata update requires the migration described above. No new SQL index
or configuration is needed.

* Only signed-in visitors can see and use personal pins. Read-only and
  offline instances suppress the UI and reject direct bridge requests.
* The private home shelf appears above the popular poets if there are pins.
  A user with no pins sees no empty shelf.
* Each poet, book spine, and book/poet home search result has a pin
  control. All copies of the same URL reflect the same saved state.
* Poets, books, sections and poems have a distinct pin control in their
  page utilities toolbar. The existing bookmark and toolbar-sticky controls
  remain separate.
* Remove any pin with confirmation, including unavailable pins. The
  small grip supports mouse and touch dragging onto another card; a
  full-size, noninteractive card preview follows the pointer while the
  source remains a faded placeholder and the destination is highlighted.
  Escape, pointer cancellation and loss of focus remove the preview
  without saving. Focused grips support arrow keys (Right/Up = earlier,
  Left/Down = later). Order is persisted after dropping. The complete list of available IDs,
  excluding unavailable ones, is sent; on error the authoritative list is
  reloaded.
* Personal data is fetched via /personal-pins (Razor page handlers), with
  the existing cookie/session helper on the server and normal antiforgery
  validation on each POST. Responses are not cached or put in browser
  storage. Anonymous readers do not load the new CSS/JS or call the API.
  The public catalog request paths and their caching are unchanged.
* The client never asks for includePageId=true. A single page is looked
  up by URL only on a catalog pin action. Page-toolbar actions use the
  actual GanjoorPage.Id, and removal/order use IDs from the saved list.
* New CSS and JS use asp-append-version, just like the other assets.

### Phase 2 verification

1. Build both projects and run the xUnit suite from the solution root:
   `dotnet test Ganjoor.Search.Tests/Ganjoor.Search.Tests.csproj`
2. Run the independent JavaScript regression tests with Node:
   `node Ganjoor.Search.Tests/PersonalPinsUiTests.js`
3. Optional real-browser automation with Playwright/Chromium installed:
   `node Ganjoor.Search.Tests/PersonalPinsBrowserTests.js`
   Set CHROMIUM_PATH to an installed Chromium binary if needed. The test
   uses simulated API responses, not a production database.
4. Sign in with an empty test account. The personal shelf is hidden. Pin
   a popular poet, a poet from a century, a book from the shelf and a book
   from the home search results. All duplicate cards should update.
5. Pin and unpin the same book with its spine collapsed and its cover
   expanded. Pin/unpin must not expand, collapse or navigate the book.
   Open its category page and a poem page and pin them from the toolbar.
   Return home and verify their titles, order and links. Verify that
   the toolbar circle and icon match adjacent controls in size and
   vertical alignment. Existing stars (bookmarks) must be unaffected.
6. On desktop and mobile, drag from the grip to another card. While
   dragging, verify the preview follows the cursor/finger, the source
   fades and the destination is highlighted. Cancel with Escape or
   pointer cancellation and verify no reorder. Drop, reload and check the
   order. Test keyboard arrows, confirm and cancel unpinning,
   and verify updates from two separate tabs.
7. Test a separate account and a private browser window. No personal
   information, pin controls or pin requests should be present for an
   anonymous visitor. Inspect the network tab to confirm neither ordinary
   catalog request contains includePageId=true.
8. Test both a temporary API failure and an expired session: no data
   should be marked as saved before the server confirms; reload/retry
   should recover the actual saved state.

The coding environment could run the independent Node tests and syntax
checks, but did not have a working Chromium executable or the .NET SDK.
The Playwright and xUnit suites must be run on a suitably equipped machine.
