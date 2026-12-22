# Category transfer: manual destination selection

Apply the changed files to the GanjoorService solution. Deploy **both**
RMuseum (API) and GanjooRazor. No database migration or backfill is required.
Previously saved similarity results in GanjoorDuplicates are retained.

## Administrator workflow

1. Open /Admin/CatTrans?id=2944 (or another source category).
2. The destination category is inferred from existing mappings if they
   all point to the same category. Otherwise enter its category ID and
   select it. Review the displayed destination category title.
3. Filter to only poems without a destination if desired.
4. Choose تعیین مقصد or تغییر مقصد next to a source poem.
5. Paste a Ganjoor poem URL or enter the poem ID (Persian, Arabic or
   Western digits are accepted; the site's /?p=ID short link is accepted).
6. Choose بررسی مقصد and check the title, ID and first line. Confirm
   with تأیید و ثبت مقصد. The server validates the target again on saving.
   No poem text is moved or removed at this stage.
7. Correct all missing and invalid mappings. More than one source
   cannot use the same destination in this transfer because a page has
   only one RedirectFromFullUrl field. Clearing a destination deletes
   only the mapping. Changing it does not require deleting it first.
8. Finalize only after reviewing all mappings and taking a database
   backup. The confirmation explicitly states the source category and
   its poems will be deleted; monitor the queued job in LongRunningJobs.

The existing duplicate-transfer operation moves supported related data
(comments, bookmarks, metre where absent, songs, recitations, links and
Pinterest links), not the source poem's verses. The transfer still uses
the existing single RedirectFromFullUrl field and existing related-data
rules. It does not merge text, transfer personal home-page pins, or
introduce a multi-redirect history.

## API

The existing manual POST route remains add-only, with validation.
New routes:
* GET /api/ganjoor/duplicates/preview/{srcCatId}/{destCatId}/{srcPoemId}?target=...
* PUT /api/ganjoor/duplicates/manual/{srcCatId}/{destCatId}/{srcPoemId}/{destPoemId}

Both use the existing Ganjoor modify permission. The PUT revalidates
category membership and destination uniqueness; it can also repair
multiple legacy mapping rows for a single source poem. The existing
GET duplicates/{catId} response additionally includes DestCatId and
MappingCount, and now fetches metadata in two batched queries.

The existing finalize PUT route validates the complete mapping set
before queueing and again inside a serializable transaction. Empty
source categories, source categories with child categories, missing
pages, repeated mappings, missing destinations, and wrong-category
destinations are rejected. All transfer changes are explicitly saved
and committed together; the progress record is updated only after
the transaction ends, rather than saving partly transferred source
data while logging progress.

The duplicate finder still uses its existing matching algorithm, but
checks for a newly saved source mapping before inserting its result and
reports errors returned by the matching service.

## Tests

From the solution directory:

```powershell
dotnet test Ganjoor.Search.Tests/Ganjoor.Search.Tests.csproj
node --test Ganjoor.Search.Tests/CategoryTransferUiTests.js
```

The JS tests use a mock DOM and API; they do not prove browser rendering
or Razor compilation. The xUnit tests cover URL/ID parsing and complete
mapping validation. Before running a real transfer, test on a restored
or disposable development database:

* Check inference, counts and filtering with existing similarity results.
* Preview a correct poem, a wrong-category poem and a non-poem URL.
* Confirm changing an existing mapping and clearing it does not delete
  the source poem.
* Verify a repeated destination or incomplete plan is rejected.
* Check that a source with child categories is rejected before queueing.
* Finalize a small valid category; confirm redirects and related data are
  attached to their intended poems and the source is removed.
* Force a failure in a disposable database during transfer and verify
  the transaction leaves the original source and mappings intact.

No production transfer or database change was performed while preparing
this patch.
