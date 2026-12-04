# 662 R05 Changed files diff review

PASS for source scope/preservation review; authenticated UI acceptance is complete. Review uses saved R04 bytes, not git diff HEAD.

| File | Reason / review |
|---|---|
| `GTec.Application/Inventory/Lookup/StockLookupContracts.cs` | Additive desktop photo/status metadata; existing PWA/Location/Bin semantics retained. |
| `GTec.Procurix.Web/Areas/Inventory/Controllers/StockLookupController.cs` | Desktop-only item read model, detail/table and permission-protected private photo endpoints. |
| `GTec.Procurix.Web/Inventory/Lookup/StockLookupControllerBase.cs` | Virtual Item entry enables desktop override; reuse existing authorization instance without a new warning. |
| `GTec.Procurix.Web/Program.cs` | Only one DI registration added; no configuration, authentication or storage-provider changes. |
| `GTec.Procurix.Web/REVISION` | Authorized R04 to R05 revision change; VERSION unchanged. |
| `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx` | R05 localization labels in the existing resource catalog. |
| `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx` | R05 localization labels in the existing resource catalog. |
| `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx` | R05 localization labels in the existing resource catalog. |
| `GTec.Procurix.Web/Views/StockLookup/Index.cshtml` | Desktop-only localization boot keys; existing PWA rendering and scripts retained. |
| `GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml` | Seven columns, existing accordion/table/sticky integration and five item filters. |
| `GTec.Procurix.Web/wwwroot/css/stock-lookup-desktop.css` | 48px cover thumbnail only; no new sticky framework. |
| `GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js` | Desktop item links, return state, one thumbnail, disabled badge, 3-dot menu and filters; retain other tab/cancellation behavior. |
| `REVISION` | Authorized R04 to R05 revision change; VERSION unchanged. |
| `Tests/StockLookupCancellation660/Program.cs` | Adapt to new desktop item service and retain cancellation/access behavior across Item, Location and Bin (57 checks). |
| `Tests/StockLookupCancellation660/frontend-cancellation-check.cjs` | Preserve legacy suggestions/cancellation tests and verify Item typing does not query. |
| `GTec.Application/Inventory/Lookup/ItemLookupContracts.cs` | Read-only desktop DTO/filter/validation foundation contracts. |
| `GTec.Application/Inventory/Lookup/SkuPhotoRules.cs` | Fixed photo types, safe raster MIME/extensions, 10MB and active/primary limits. |
| `GTec.Domain/Entities/ProductSkuPhoto.cs` | SKU-owned FileMaster reference and product-style audit/rowversion fields; no duplicated file metadata. |
| `GTec.Infrastructure/Persistence/Configurations/ProductSkuPhotoConfiguration.cs` | Existing EF model configuration convention, restrictive FKs, rowversion and read/primary indexes; no Migration. |
| `GTec.Infrastructure/Services/Inventory/ItemLookupService.cs` | SQL Server-translated desktop read models and shared photo ordering; reuse file storage and access checks. |
| `GTec.Infrastructure/Sql/662_R05_ProductSkuPhoto.sql` | Only new revision-prefixed schema script with guarded transactional constraints/indexes/trigger; no seeds. |
| `GTec.Procurix.Web/Inventory/Lookup/ItemDetailPage.cs` | Page shell read model and permission-aware return integration. |
| `GTec.Procurix.Web/Views/StockLookup/Item.cshtml` | One hero and one content card, existing page/sidebar/drawer/modal/table patterns and localized labels. |
| `GTec.Procurix.Web/wwwroot/css/stock-item-detail.css` | Scoped aspect ratios, contain/cover, responsive hero and wrapping details. |
| `GTec.Procurix.Web/wwwroot/js/inventory/stock-item-detail.js` | Gallery and URL/tab/sidebar/table query-state integration using existing KTUI components. |
| `Tests/StockItemR05/662_R05_StaticVerify.py` | Reproducible scoped source and R04-preservation checks. |
| `Tests/StockItemR05/Fixtures/photo0.png` | Synthetic landscape/portrait/square PNG fixture for required photo geometry checks. |
| `Tests/StockItemR05/Fixtures/photo1.png` | Synthetic landscape/portrait/square PNG fixture for required photo geometry checks. |
| `Tests/StockItemR05/Fixtures/photo2.png` | Synthetic landscape/portrait/square PNG fixture for required photo geometry checks. |
| `Tests/StockItemR05/Program.cs` | Existing web Program adds only IItemLookupService DI; test Program verifies the isolated R05 DB and services. |
| `Tests/StockItemR05/StockItemR05.csproj` | Minimal existing-style console verifier; no added NuGet dependencies. |
| `Tests/StockItemR05/state-check.cjs` | Execute production state handlers to check independent pages, return state and back/forward restoration. |

All 11 preexisting R04 modified/untracked non-Revision files retain their baseline SHA-256. Root/Web Revision are the two intentional R04-file changes. No R04 naming source, old SQL, migrations/snapshot, Production configuration, CloudRun script or unrelated module is changed. New test storage bytes were created only through the existing provider in Web/App_Data/LocalStorage and are runtime fixtures, not source/production photo seeds.

Runtime acceptance and scoped fixes are now complete. Final standard build passes. Packaging is independently checked before COMPLETE.

## Continuation per-file review

| File | Reason / scope review |
|---|---|
| Tests/R05LocalIdentity/Program.cs | LOCAL/TEST ONLY UserManager/RoleManager bootstrap with fixed localhost DB and ownership guard; process-only credentials; no manual hash, policy change or runtime startup integration. Minimal role and isolated edit permission toggle only. |
| Tests/R05LocalIdentity/R05LocalIdentity.csproj | Reuses Infrastructure and built-in Identity; no new packages; outside production application startup/Solution. |
| GTec.Procurix.Web/Views/Shared/_Breadcrumbs.cshtml | Only Inventory StockLookup Item mapping and Index/Item wrap class; fixes observed English fallback and narrow breadcrumb overflow. Other routes retain existing behavior. |
| GTec.Procurix.Web/Views/StockLookup/Item.cshtml | Three-line Return List icon and exact localized Stock/Transaction column labels for observed runtime discrepancies. |
| GTec.Procurix.Web/Resources/Inventory/InventoryResource*.resx | R05-only Location/TransactionDate labels in existing languages. |
| GTec.Procurix.Web/wwwroot/js/inventory/stock-item-detail.js | Native KTDrawer shown/hidden/breakpoint integration resolves fast resize residue and preserves shared Layout collapsed state; Info link highlight corrected. No new sidebar framework. |
| GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml | Bounded quick-search sizing and explicit supported Item-table minimum width; same shared table/sticky classes; Location/Bin behavior preserved. |
| GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js | Code and disabled badge remain on one line to preserve equal responsive row heights. Existing search/paging/cancellation paths retained. |
| GTec.Infrastructure/Services/Inventory/ItemLookupService.cs | Post-materialization unit display normalizes blank values to dash; no SQL expression, filtering, grouping, photo ordering or paging change. |
| Documentation/Warehouse/662/R05/* | Update existing reports, browser measurements/screenshots and final acceptance; credential-safe packaging helper/evidence. No duplicate-purpose requirement analysis report. |

35 source/test/revision files reviewed relative to saved R04 bytes; 11 original non-Revision R04 modified/untracked files and 45 protected files match their saved hashes. The existing PWA attachment-module issue is documented with byte-identical baseline evidence and intentionally not modified. No production tree/configuration write, deployment, migration/snapshot update, package upgrade, new branch or commit.
