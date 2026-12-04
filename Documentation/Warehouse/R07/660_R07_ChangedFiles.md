# 660 R07 Changed Files

唯一 Baseline：660_R06_Test.Procurix_StockLookupCancellationFix_20261027(3).zip。
所有既有檔案逐位元一致；不變更 VERSION=660、R06 Cancellation、Review／Posting Service、Schema、其他模組或歷史 SQL。
新增檔如下。201 筆 #Manifest 僅為暫存唯一定位／數量控制，不是重新匯入 OpeningBalanceItem。

ChangedFiles 另必須隨附 Repository Root `VERSION`，內容維持 `660`，與完整包及 R06 完全一致。
此檔是同步腳本辨識 Root 的必要中繼資料，不代表版本內容異動。不得另外加入 Web 實體 VERSION。
本次已修補異動包漏放 VERSION 的打包問題；檔名與 Revision 維持 R07，無 SQL 或程式內容變更。

| 新增檔案 | 用途 |
|---|---|
| `Documentation/Warehouse/R07/660_R07_FullSolution_PlatformLimitation.log` | 實際檢查紀錄 |
| `Documentation/Warehouse/R07/660_R07_PostingOperations.md` | 本機執行順序 |
| `Documentation/Warehouse/R07/660_R07_PrePostingAudit.md` | 匯出現況、差異與計畫值 |
| `Documentation/Warehouse/R07/660_R07_R06Cancellation_Backend.log` | 實際檢查紀錄 |
| `Documentation/Warehouse/R07/660_R07_R06Cancellation_Frontend.log` | 實際檢查紀錄 |
| `Documentation/Warehouse/R07/660_R07_SQL_StaticChecks.log` | 實際檢查紀錄 |
| `Documentation/Warehouse/R07/660_R07_ServerSolution_Build.log` | 實際檢查紀錄 |
| `Documentation/Warehouse/R07/660_R07_StaticVerification.md` | Service／自我驗收與限制 |
| `Documentation/Warehouse/R07/660_R07_WebRazor_Build.log` | 實際檢查紀錄 |
| `GTec.Infrastructure/Sql/660_03_WarehouseOpening_DataCorrection.sql` | Test DB 增量修正，非 Posting SQL |
| `GTec.Infrastructure/Sql/660_R07_DayuanOpening_PostingVerification_ReadOnly_20261029.sql` | 批次限定唯讀驗證 |

## Diff Review

- PASS：無既有檔案修改或刪除，完整包以原始 ZIP 檔案集合加上本版新增檔建立。
- PASS：660_01／660_02／R05 Verification 原檔不動；無新 Schema／Migration。
- PASS：無 Vendor Discovery／Document Center／Project／其他 Warehouse 改動。
- PASS：Cancellation 原碼與後端21／前端6項檢查保留。
- PASS：SQL 及文件交付副本與完整包內檔案位元一致。
- N/A：未連 Test DB，SQL 成功執行／正式 Posting／Browser 數量待本機；未宣稱成功。
- N/A：原始完整 Solution 含 MAUI Android／iOS，Linux 平台 workloads 未備；Web／Razor 與伺服器 Solution Filter 實際通過。詳細 Build log 隨包附上。
