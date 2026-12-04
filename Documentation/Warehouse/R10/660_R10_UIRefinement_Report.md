# 660 R10｜建立入庫批次頁面：6 項 UI／互動微調

日期：2026/10/30（台灣）。VERSION 維持660。
沿用目前R09工作樹，未重新解壓、重建Baseline或重新分析需求。
直接參照完整包：`660_R09_Test.Procurix_OpeningBatchCreateUI_20261030.zip`。
SHA-256：`ec099560001f9cdfe2f5f555d0ec809324bb1b0c19ffc1cace408725a99cf5ee`。

## 實作結果

| 定案項目 | 實作與靜態驗收 |
|---|---|
| 預覽編號 | 編號唯讀，右側新增「預覽編號」button。未選倉庫時停用。呼叫原BatchPreview端點，不占號、不建立Draft。正式取號Service與唯一保護完全未修改。 |
| 來源onchange | 尚為自動名稱時立即依目前倉庫、來源、日期更新，再以原後端預覽校正；沒有倉庫時顯示來源＋日期。沿用NameCustomized旗標，使用者自訂文字不覆寫。 |
| 倉庫focus／click | 唯讀輸入欄focus即觸發原Warehouse Drawer；click可開啟。移除開啟用途icon，選取結果維持Code / Name。避免pointer focus與後續原生click重複切換Drawer。 |
| 清除icon | 倉庫右側使用原ki-cross及kt-btn-icon樣式。click preventDefault及stopPropagation，清除WarehouseId／文字，清空編號預覽並更新自動名稱；自訂名稱保留。不觸發Drawer。 |
| Sidebar純導覽 | 基本資料／執行只更新Active及捲動到對應區塊，沒有Validation／POST／自動儲存／Create Draft。移除Controller先前為Sidebar自動建立後返回Edit的特殊導向。表單儲存仍由明確「儲存草稿」按鈕觸發。 |
| Tools回清單 | 新增原ki-abstract-14清單icon連到OpeningBalances.Index。沿用共用Layout既有分組機制，Sidebar Toggle插在清單icon左側，因此清單固定最右；Layout本體未修改。 |

## Changed Files List

- `GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Edit.cshtml`
- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/_Toolbar.cshtml`
- `GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js`

沒有新增Controller／Service／ViewModel／View／JS架構或Test Project；只修改以上4個既有檔案。既有取號Service、Model、Schema、Seed、Domain Code、Posting、Ledger／Balance、Product／SKU、Asset、Excel Import、PWA及共用Layout／Drawer原檔均與R09一致。其他倉儲頁面的檔案沒有修改。

Controller變更只移除舊Sidebar自動建立後回Edit的分支；CreateBatchAsync／UpdateBatchAsync呼叫及表單成功後至Details的正常流程保留。

## Build Result

6項完成後統一執行最終Web／Razor Build：**0 Errors、76 Warnings，Build succeeded**。
指令：`dotnet build GTec.Procurix.Web/GTec.Procurix.Web.csproj --no-restore -m:1 -p:BuildInParallel=false -p:RazorCompileOnBuild=true --nologo`。
JavaScript另以`node --check`檢查語法，通過。
Warnings為既有套件audit、nullable／obsolete、資源等，本版不擴張修正或更新套件。

## Static Verification／Diff Review

19項靜態檢查通過，0 FAIL。僅4個既有程式檔與R09有差異，其餘R09 Baseline檔案逐位元相同；差異全文已審查。這些為原始碼／語法／範圍驗證，不宣稱為真實瀏覽器或資料庫互動測試。

ZIP內`Documentation/Warehouse/R10/`包含本報告、Changed Files List、Build log、Static Verification JSON、完整Diff。

## 本機套用

1. 停止網站。
2. 套用Full ZIP或ChangedFiles ZIP；既有同步腳本只需更換ZIP檔名。
3. 在Visual Studio建置並重新啟動網站，開啟`/Inventory/OpeningBalances/Edit`。
4. 本版無SQL／Migration，無需重新匯入盤點資料。

操作核對：未選倉庫時預覽按鈕停用；focus倉庫開Drawer；選取後可預覽；變更來源更新預設名稱；手改名稱後不覆寫；清除倉庫不開Drawer；Sidebar執行只定位、不建立Draft；Tools最右回清單。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／理由 |
|---|---|---|
| 延續R09工作樹、最小修改 | PASS | 4個既有程式檔，未重建架構、未新增測試專案 |
| 6項定案需求實作與靜態對應 | PASS | 19項Static Verification，0 FAIL |
| Web／Razor Build | PASS | 0 Errors、76 Warnings |
| JavaScript語法 | PASS | node --check通過 |
| Changed Files Diff Review | PASS | 4檔差異已審查，其他Baseline bytes相同 |
| Full／ChangedFiles封裝 | PASS | CRC、內容一致、根VERSION、GTec專案目錄與範圍核對通過 |
| DB／Seed／正式取號異動 | N/A | 本次禁止修改，相關檔案原樣，無新增SQL |
| 真實站台／SQL Server操作 | N/A | 本輪依要求做Build／Static／Diff，未連使用者DB啟動站台，未宣稱實測PASS |
| Posting／部署 | N/A | 不在本次範圍，未執行 |
