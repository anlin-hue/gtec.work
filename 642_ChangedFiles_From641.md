# 642 相對 641 的實際異動清單

唯一基準：交付的 641 完整 ZIP。VERSION = 642。沒有刪除檔案。

新增 15 個檔案；修改 14 個檔案。根目錄保留 VERSION，GTec.* 保留原相對目錄。

## 新增檔案

- `642_ChangedFiles_From641.md`
- `CHANGELOG/642_ItemDedupAndMasterCleanup_From641_20261002.md`
- `Documentation/Warehouse/642_ItemDedupAndMasterCleanup.md`
- `GTec.Application/Inventory/IMaterialReviewService.cs`
- `GTec.Domain/Entities/ProductSkuSourceAlias.cs`
- `GTec.Domain/Inventory/MaterialText.cs`
- `GTec.Infrastructure/Persistence/Configurations/MaterialReviewConfiguration.cs`
- `GTec.Infrastructure/Services/Inventory/MaterialMatchingService.cs`
- `GTec.Infrastructure/Services/Inventory/MaterialReviewService.cs`
- `GTec.Infrastructure/Sql/20261002_111500_642_MaterialReview.sql`
- `GTec.Infrastructure/Sql/20261002_111600_642_CheckMaterialReview.sql`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/MaterialReviewController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/MaterialReview/Aliases.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/MaterialReview/Index.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/MaterialReview/Review.cshtml`

## 修改檔案

- `CHANGELOG.md`
- `GTec.Application/Inventory/IOpeningExcelImportService.cs`
- `GTec.Infrastructure/Persistence/ApplicationDbContext.cs`
- `GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs`
- `GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs`
- `GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_BatchActions.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Preview.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningImageImport/Preview.cshtml`
- `GTec.Procurix.Web/Program.cs`
- `Tests/Inventory637/Program.cs`
- `Tests/Inventory638/Program.cs`
- `VERSION`

## 驗證狀態

依指示未 Build、未執行實際測試／SQL／AI API。僅執行檔案差異與 ZIP 完整性核對。測試程式修改僅同步新資料表的模型範圍，未執行。

DB：新增 prd.ProductSkuSourceAlias 與 inv.OpeningMaterialDecision；以 T-SQL 套用，沒有新 EF Migration／Snapshot。

完整說明及 Visual Studio 驗證項目：Documentation/Warehouse/642_ItemDedupAndMasterCleanup.md。
