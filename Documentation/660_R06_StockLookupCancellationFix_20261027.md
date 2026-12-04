# 660 R06 — Stock Lookup Cancellation Fix

日期2026-10-27。VERSION=660，Revision=R06。唯一Baseline是目前已完成660 R05，開始時已核對全部3310個檔案與R05 ZIP逐位元一致。

## 問題與修正

使用者兩份堆疊分別來自Suggestions→SuggestAsync，以及DesktopRows→SearchCoreAsync，最後均在StockLookupAccess.RequireAsync的ct.ThrowIfCancellationRequested()中斷。前端在輸入、Enter、切Tab／刷新時會取消舊請求，但權限helper主動把已取消狀態拋出，且兩個查詢Endpoint未明確處理RequestAborted。

1. StockLookupAccess移除主動ThrowIfCancellationRequested。仍然每次檢查User與Inventory.StockLookup.Use；無權限照常UnauthorizedAccessException。沒有因ct取消直接允許存取。
2. Suggestions及DesktopRows在實際HTTP Request已取消時，直接回499；在查詢途中取消，僅在action token與HttpContext.RequestAborted都為已取消時處理OperationCanceledException並回499。TaskCanceledException亦由該base exception涵蓋。
3. 非RequestAborted的取消、UnauthorizedAccessException及真正查詢例外不被此catch吞掉。既有InvalidOperation／storage錯誤、ModelState與ID驗證不放寬；未把取消當200空資料，也沒有取消權限檢查。
4. Query Service與EF仍收到原CancellationToken，沒有改CancellationToken.None、沒有移除舊請求abort或讓無用查詢持續跑完。
5. 前端Suggestion完成後釋放request controller參照，保留已顯示選項；之後關閉選項不會再abort已完成請求。finally只釋放同一個request，舊請求不能清掉新請求參照。
6. DataTable load完成後也釋放同一request參照；舊load的finally不能提前關閉較新load的Loading。保留AbortError忽略、stale request防護、真錯誤提示及最新結果呈現。

已取消的HTTP連線不一定能收到499 response；499代表伺服器端將該Action判為client canceled，前端主動abort時仍會是fetch AbortError。它不是搜尋無資料，也不代表Posting失敗。

## 修改檔案

- GTec.Procurix.Web/Authorization/StockLookupAccess.cs
- GTec.Procurix.Web/Areas/Inventory/Controllers/StockLookupController.cs
- GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js
- Tests/StockLookupCancellation660/StockLookupCancellation660.csproj
- Tests/StockLookupCancellation660/Program.cs
- Tests/StockLookupCancellation660/frontend-cancellation-check.cjs
- CHANGELOG.md、Documentation/660_R06_*；VERSION內容不變，仍660。

只有3個正式程式檔變動。沒有改StockLookupService、Query matching、R04零庫存搜尋、R05 HasStock、Review／Posting、權限政策、SQL／Seed、Domain、Migration／Snapshot、Sidebar或其他模組。

## 驗證結果

實際安裝的.NET SDK10.0.100編譯Web／相依專案／Razor及新增測試專案成功：24 Warning、0 Error。警告為沿用依賴的NuGet稽核警告，沒有修改PackageReference。未啟動ASP.NET Host、未連SQL Server、未執行Posting或部署。

21個C#單元檢查直接呼叫正式Controller／StockLookupAccess，Service與Authorization使用測試替身：

- Suggestions／Keyword Rows／Selected Rows三路徑：已取消不查詢、途中Request取消回499、非Request取消仍拋出、權限失敗仍拋出、正常JSON與原Query分流皆通過。
- 已取消token下，StockLookupAccess仍呼叫Authorization；Allowed=false拒絕，Allowed=true正常授權。
- Controller Inventory.StockLookup.Use policy metadata保留。

6個Node檢查擷取並執行正式suggest／closeSuggestions／load／refresh函式，用受控Promise與fetch替身：完成候選保留到關閉、關閉不abort完成請求、取消執行中候選不報錯、舊候選不清掉新參照、真正錯誤可見、舊load不干擾新Loading與新結果、完成後refresh不abort舊請求。

另保留R04的48個前端State／參數案例、192個可見性guard與4個Empty案例，及R05的7個庫存顯示fixture，均通過；正式JS的node --check通過。這些函式／endpoint單元檢查不是使用者localhost的Browser或EF／SQL Server整合測試。

## 偵錯器的限制

本版直接移除了使用者兩份堆疊中StockLookupAccess那個主動throw來源，也補上後續query的預期取消邊界處理，交付不以調整Visual Studio設定代替程式修正。

.NET／EF在取消進行中的I/O時仍可能以OperationCanceledException或TaskCanceledException通知；Controller的catch負責正常處理。若IDE設為「擲回即中斷」，它仍可能在EF或framework內、catch執行之前先暫停。任何catch都不能保證IDE不攔截first-chance exception；本版不藉移除EF取消保護來承諾完全不會拋取消例外。

## 本機驗收

套用R06 ChangedFiles或完整包後重新Build並啟動本機Test環境；重新載入綜合查詢以取得asp-append-version更新的JS。

1. 三Tab快速連續輸入、刪字、按Enter、切換Tab及點候選；最新查詢正常完成，舊結果不得覆蓋新結果。
2. Enter／候選／Filter Apply仍共用原executeSearch；selectedId／Q／Page／URL邏輯不變。
3. RequestAborted不顯示一般查詢錯誤；最新真正500／權限失敗仍不能被當成功或空資料。
4. 確認Loading結束與表格結果；本版未連入使用者localhost。

## 交付前自我驗收

| 項目 | 結果 |
| --- | --- |
| 唯一R05 Baseline／VERSION660／R06 | PASS，起始全檔比對與交付diff |
| Suggestions及DesktopRows預期取消處理 | PASS，實際Controller單元檢查 |
| 權限不繞過、非預期例外不吞 | PASS，正式Access與Controller替身單元檢查 |
| Query cancellation仍保留 | PASS，原ct傳入Service／EF，Service與R05同位元 |
| 已完成request釋放／不干擾新Loading | PASS，正式JS函式受控非同步檢查 |
| Enter／候選／Filter／Query State不回歸 | PASS，48案例與原函式檢查 |
| R04可見性與R05零庫存顯示 | PASS，192＋4＋7案例及Service同位元 |
| .NET／Razor／測試專案Build | PASS，24 Warning、0 Error |
| JS語法 | PASS |
| DB／Schema／SQL／Posting異動 | PASS，無異動與執行 |
| Browser Runtime | N/A－需由使用者localhost環境驗收 |
| ZIP完整性／Repo相對路徑 | PASS，打包時CRC、VERSION、完整與異動同檔位元核對 |

R05原有5 Blocking／12 PendingReview依然保留；本次不處理資料或Posting。無新增SQL、不需要重跑Seed。未發現尚未解決的本版靜態Blocking Issue。
