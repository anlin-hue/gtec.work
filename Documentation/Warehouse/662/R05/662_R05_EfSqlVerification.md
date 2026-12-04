# 662 R05 EF / SQL Server verification

PASS for executed query/service checks. Database: localhost/TestProcurixDb_R05 (independent, retained). No existing TestProcurixDb or Production connection, copy or restore.

Command: `dotnet run --project Tests/StockItemR05 -- C:\dev\repos\wave0707\Test.Procurix`.

The runner refuses a different workspace and uses a fixed localhost integrated-security connection. A preexisting database is writable only if it carries this runner's R05 synthetic-fixture ownership marker. It creates the latest repository EF model's prerequisite schema without the new ProductSkuPhoto batches, then applies the delivered R05 T-SQL twice. It does not create a Migration or update any Snapshot.

40 executed checks cover partial ProductName and Brand search; disabled, HasInventory and brand filters; page 4; list main-photo scalar metadata projection with SQL interception proving bounded query count; Available stock versus all-status ledger totals; position count; shared primary selection; inactive-primary fallback; no-balance/no-photo detail; formal attributes; existing LocalFileStorageService/FileStorageAppService read; SKU/photo association; validation against live primary metadata; stock grouped queries, all exposed sorts and page 3; transaction searches/sorts/page 3; warehouse/location/status/type/date query translation; dropdown scopes; DB primary uniqueness; multi-row active-photo limit rollback; file formats/size/count/primary validation; denied access.

The list count/projection assertion isolates the read-model SQL using a label stub; the real localization implementation performs a fixed number of batched unit-label reads, independent of row count. Image bytes are never loaded by list/detail metadata queries.

Synthetic fixtures: 66 SKUs (22 inactive), 45 positions and ledger transactions, 3 synthetic raster images at landscape/portrait/square dimensions stored through the existing storage provider under the existing Web App_Data/LocalStorage root. The original query runner creates no Identity users or real photo seeds. Continuation provisioning separately created the authorized local account through UserManager; see RuntimeIdentityInspection. The fixtures are test-only and excluded from any eventual runtime-data packaging.

Evidence: 662_R05_EfSqlTests.log; Tests/StockItemR05/Program.cs. Service-level isolated tests do not assert completion of authenticated HTTP/browser verification.

## Continuation verification

The original 40-check suite was not rerun. New runtime fixes change only post-materialization unit display and UI behavior, not query predicates/grouping/photo ordering/pagination or SQL expressions. Real authenticated browser requests exercised item search/filters, stock/transaction filters/sorts/pages and primary fallback against SQL Server. One synthetic bin was added to exercise both Bin filters; original photo/product/unit fixtures were restored after edge-case tests. Original 57 endpoint and 22 static suites were not rerun.
