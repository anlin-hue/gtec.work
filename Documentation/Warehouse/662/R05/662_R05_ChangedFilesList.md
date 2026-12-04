# 662 R05 Changed files

Compared to the saved pre-R05 working tree, not HEAD. Branch master / HEAD 0210cea5cc60db1cbf1cb31cd9e33995b4690d6a. Existing R04 work is preserved.

## Existing R04 Modified Files

- `GTec.Infrastructure/Services/Inventory/MaterialReviewService.cs`
- `GTec.Procurix.Web/Areas/Product/Controllers/ProductsController.cs`
- `GTec.Procurix.Web/Areas/Product/Models/ProductViewModels.cs`
- `GTec.Procurix.Web/Areas/Product/Views/Products/_SkuForm.cshtml`

## Existing R04 Untracked Files

- `Documentation/Warehouse/662/R04/662_R04_ChangedFiles.diff`
- `Documentation/Warehouse/662/R04/662_R04_ChangedFilesList.md`
- `Documentation/Warehouse/662/R04/662_R04_FormatterChecks.json`
- `Documentation/Warehouse/662/R04/662_R04_SelfAcceptance.md`
- `Documentation/Warehouse/662/R04/662_R04_StaticVerification.json`
- `GTec.Domain/Products/SkuNameFormatter.cs`
- `GTec.Infrastructure/Services/Products/ProductSkuNamingService.cs`
- `GTec.Procurix.Web/REVISION`
- `REVISION`

## R05 Modified Existing Files

- `GTec.Application/Inventory/Lookup/StockLookupContracts.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/StockLookupController.cs`
- `GTec.Procurix.Web/Inventory/Lookup/StockLookupControllerBase.cs`
- `GTec.Procurix.Web/Program.cs`
- `GTec.Procurix.Web/REVISION`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx`
- `GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx`
- `GTec.Procurix.Web/Views/Shared/_Breadcrumbs.cshtml`
- `GTec.Procurix.Web/Views/StockLookup/Index.cshtml`
- `GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml`
- `GTec.Procurix.Web/wwwroot/css/stock-lookup-desktop.css`
- `GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js`
- `REVISION`
- `Tests/StockLookupCancellation660/Program.cs`
- `Tests/StockLookupCancellation660/frontend-cancellation-check.cjs`

## R05 Newly Added Source / Test Files

- `GTec.Application/Inventory/Lookup/ItemLookupContracts.cs`
- `GTec.Application/Inventory/Lookup/SkuPhotoRules.cs`
- `GTec.Domain/Entities/ProductSkuPhoto.cs`
- `GTec.Infrastructure/Persistence/Configurations/ProductSkuPhotoConfiguration.cs`
- `GTec.Infrastructure/Services/Inventory/ItemLookupService.cs`
- `GTec.Infrastructure/Sql/662_R05_ProductSkuPhoto.sql`
- `GTec.Procurix.Web/Inventory/Lookup/ItemDetailPage.cs`
- `GTec.Procurix.Web/Views/StockLookup/Item.cshtml`
- `GTec.Procurix.Web/wwwroot/css/stock-item-detail.css`
- `GTec.Procurix.Web/wwwroot/js/inventory/stock-item-detail.js`
- `Tests/R05LocalIdentity/Program.cs`
- `Tests/R05LocalIdentity/R05LocalIdentity.csproj`
- `Tests/StockItemR05/662_R05_StaticVerify.py`
- `Tests/StockItemR05/Fixtures/photo0.png`
- `Tests/StockItemR05/Fixtures/photo1.png`
- `Tests/StockItemR05/Fixtures/photo2.png`
- `Tests/StockItemR05/Program.cs`
- `Tests/StockItemR05/StockItemR05.csproj`
- `Tests/StockItemR05/state-check.cjs`

Source/test/revision delta: **35 files** (16 existing modified; 19 newly added). Reports/evidence in this R05 directory are additional delivery files. Root VERSION is unchanged but is a required ChangedFiles ZIP inclusion. Both preexisting untracked REVISION files are modifications relative to the saved R04 state, not new R05 additions.

Packaging omits runtime App_Data, bin/obj, IDE/cache data, raw runtime/intermediate logs, internal reference ZIPs, local secrets/DB/certificate files and the external final-archive checksum report. Archive-only credential sanitation is reported in DeliveryIntegrity; repository configuration bytes remain untouched. Final archive entry counts are in DeliveryIntegrity.json.

## Final delivery counts

ChangedFiles ZIP: 68 entries = 67 actual R05 changed delivery files (35 source/test/revision + 32 documentation/evidence) + unchanged mandatory VERSION. Full ZIP: 3466 entries. Internal audit/reference/runtime artifacts omitted from payloads are documented above.
