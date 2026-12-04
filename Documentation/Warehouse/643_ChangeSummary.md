# 643 修改摘要

唯一 Baseline：修正後 642。無 DB Schema 變更／新 EF Migration；新增唯讀 T-SQL metadata 檢查。依指示未 Build、未實測、未呼叫 AI API。

共用 Excel／Image／PWA Matching／Validation 與手動候選提示；Draft 寫入邊界、圖片候選狀態、來源追溯、安全錯誤與狀態文案已整理。PWA／Desktop 保持同一 Image／Storage Flow，Posting／Reversal 核心原文保留，No-Opening 政策未改。

## 新增檔案

- `Documentation/Warehouse/643_ChangeSummary.md`
- `Documentation/Warehouse/643_ChangedFiles.txt`
- `Documentation/Warehouse/643_ChangedFiles_SHA256.tsv`
- `Documentation/Warehouse/643_InventoryOpeningPhase1Integration.md`
- `Documentation/Warehouse/643_VisualStudio_Mobile_Verification.md`
- `GTec.Infrastructure/Sql/20261002_150000_643_CheckOpeningPhase1.sql`
- `GTec.Procurix.Web/Areas/Inventory/Models/OpeningPresentation.cs`

## 修改檔案

- `CHANGELOG.md`
- `GTec.Domain/Inventory/OpeningImageStatus.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs`
- `GTec.Infrastructure/Services/Inventory/MaterialReviewService.cs`
- `GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs`
- `GTec.Infrastructure/Services/Inventory/OpeningImageImportService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/MaterialReviewController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningImageImportController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Models/OpeningBalanceViewModels.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/MaterialReview/Aliases.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/MaterialReview/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/MaterialReview/Review.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Edit.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Item.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Trace.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_BatchActions.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Preview.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningImageImport/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningImageImport/Preview.cshtml`
- `GTec.Procurix.Web/wwwroot/js/inventory/opening-images.js`
- `VERSION`

驗證項目見 `643_VisualStudio_Mobile_Verification.md`；完整異動 before／after hash 見 `643_ChangedFiles_SHA256.tsv`（manifest 本身不列自己的 hash，避免自我參照）。
