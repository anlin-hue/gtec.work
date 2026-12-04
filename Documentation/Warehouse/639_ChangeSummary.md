# 639 修改摘要

Baseline：638。版本：639。主題：期初盤點 Excel 智慧匯入。

- 主要功能：Upload Modal、單一 Worksheet／Header 選擇、標題別名預選 Mapping、人工 Mapping、逐列 Preview、Valid / Warning / Error、確認匯入 Draft 與結果摘要。
- 預設只匯入 Valid；Warning 可明確勾選包含（成本空白等），Error 不匯入。
- 匯入只呼叫原核心驗證與 Draft CreateItemAsync；638 PostAsync、Ledger、Balance、637 No-Opening Policy 未改。
- Excel Library：沿用 ClosedXML 0.105.1，沒有新增 NuGet 套件。支援 .xlsx；.xls 先另存 .xlsx。
- Schema：新增 inv.OpeningBalanceExcelImport。int PK，Restrict FK 至 OpeningBalanceBatch；3 個 Index（SessionKey 唯一、BatchId + CreatedAt、ExpiresAt）、RowVersion。
- SQL：請先執行 `20261001_213300_639_OpeningBalanceExcelImport.sql`。只建 Schema，不新增 fixtures／正式庫存。沒有 EF Migration。
- 重複提交：Session 綁定使用者、Mapping Revision；Serializable、RowVersion；同次確認只完成一次，明細與完成狀態同一交易。明確重傳可取得新 Session。
- 來源資訊：Session 保存檔名、Worksheet、CreatedBy、ImportedAt、結果統計；明細 SourceDescription 記錄 Session／檔名／原始列／來源欄位，CreatedBy 保存匯入者。
- 最小相容性調整：CreateItemAsync 可借用外層交易；空批次有 Session 時改用取消保留來源；638／637 測試的九個原核心表計數及 fixture 加入新 Session 相容性，沒有改 Policy 行為。
- Build / SQL 執行 / 實際測試：依指示未執行，沒有 PASS / FAIL 宣稱。請依 `639_VisualStudio_Verification.md` 驗證。
- 新增／修改檔案詳見 `639_ChangedFiles.txt`。未刪除 638 檔案，未改 appsettings、原庫存 FK／Index、Product／Purchase／Project。

異動包提供需求命名 ChangesOnly，另提供完全相同內容的 ChangedFiles 檔名版本，相容既有 PowerShell 辨識。

## 2026-10-01 編譯錯誤修正

修正 OpeningExcelImportService.UploadAsync 的 CS0136：匯入 Session 區域變數改名為 importSession，避免與 Excel 列號 row 的範圍衝突。CS0006 為 Infrastructure 未成功產生 DLL 的連帶錯誤。此修正沒有新增資料庫變更；639 原有 T-SQL 仍須執行，已成功執行者無須因本修正再次執行。依原指示未執行 Build 或實際測試，請在 Visual Studio 重新建置確認。
