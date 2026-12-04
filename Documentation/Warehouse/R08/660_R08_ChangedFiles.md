# 660 R08 Changed Files

唯一Baseline：最新R07完整包；VERSION維持660。只修改4個正式檔，新增測試與本版說明。

| 檔案 | 用途 |
|---|---|
| `GTec.Application/Inventory/IInventoryOpeningQueryService.cs` | 新增全批驗證統計欄位 |
| `GTec.Infrastructure/Services/Inventory/InventoryOpeningQueryService.cs` | 從既有資料表讀取全批統計與原有分頁明細 |
| `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs` | 移除完整報告TempData，僅保留短訊息並清除舊key |
| `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml` | 以DB模型顯示摘要，移除TempData報告反序列化 |
| `Documentation/Warehouse/R08/660_R08_CookieRegression.log` | 測試／驗證證據／操作說明 |
| `Documentation/Warehouse/R08/660_R08_OpeningValidationCookieFix.md` | 測試／驗證證據／操作說明 |
| `Documentation/Warehouse/R08/660_R08_ProductionDiff.patch` | 測試／驗證證據／操作說明 |
| `Documentation/Warehouse/R08/660_R08_R06Cancellation_Backend.log` | 測試／驗證證據／操作說明 |
| `Documentation/Warehouse/R08/660_R08_R06Cancellation_Frontend.log` | 測試／驗證證據／操作說明 |
| `Documentation/Warehouse/R08/660_R08_RecoveryOperations.md` | 測試／驗證證據／操作說明 |
| `Documentation/Warehouse/R08/660_R08_WebRazor_Build.log` | 測試／驗證證據／操作說明 |
| `Tests/OpeningValidationCookie660/OpeningValidationCookie660.csproj` | 測試／驗證證據／操作說明 |
| `Tests/OpeningValidationCookie660/Program.cs` | 測試／驗證證據／操作說明 |
| `Tests/OpeningValidationCookie660/README.md` | 測試／驗證證據／操作說明 |

異動包另附Root `VERSION`（660）供既有同步腳本辨識，不增加Web實體VERSION。所有R07 SQL、InventoryFoundationService、R06Cancellation、其他模組均無變更。

完整生產程式Diff見660_R08_ProductionDiff.patch；此版沒有執行DB或Posting，無新SQL需要執行。
