# Personal pinned pages — phase 1

This phase supplies the database model, authenticated API and tests. The
homepage UI, drag-and-drop, remove confirmation, page toolbar, user
management page and optional history display are subsequent phases.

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
  It should only create the new table and its indexes/foreign keys
  in Up (and drop the table in Down), unless the local solution has
  other unapplied model changes. No backfill or full-text index is needed.

## API

All endpoints require the existing authenticated bearer session and derive
the user ID from the token; they never accept a user ID from the caller.
Responses disable caching.

| Method | Route | Response on success |
| --- | --- | --- |
| GET | /api/pins | Array in display order |
| GET | /api/pins/{pageId} | boolean |
| PUT | /api/pins/{pageId} | true |
| DELETE | /api/pins/{pageId} | true |
| PUT | /api/pins/order | true |

PUT and DELETE for an individual page do not require a body and are
idempotent. New pins appear first. The maximum is 100 pins per user,
including temporarily unavailable pins. The model supports poets, books
(categories of type Book), other categories and poems, not special pages
such as similarity results.

The list contains the page ID, type, current title/full title/URL, poet
name/id and relative portrait URL, category ID/type, poem ID, date,
display order and isAvailable. It does not duplicate metadata in storage.
If a page becomes unavailable due to publication changes, only its ID,
date and display order are returned; it can still be removed. Physically
deleted pages are automatically removed by the foreign key.

For historical SQLite imports, publication checks use the actual
poet/category/poem, not the sometimes-false GanjoorPage.Published flag.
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
and EF model keys/foreign keys and query translation without a live DB.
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
7. Temporarily unpublish a test page; its pin should be unavailable, with
   no title/URL disclosure, and removable. Republish or restore the page.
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
