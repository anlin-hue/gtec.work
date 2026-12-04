# 660 R08 — 套用與恢復操作

1. 停止 Visual Studio 正在執行的網站。
2. 下載 R08 ChangedFiles ZIP 到 D:\temp\GTec.Procurix；原「解壓縮複製.ps1」只需把 $ZipFileName 改成：

   `660_R08_Test.Procurix_OpeningValidationCookieFix_ChangedFiles_20261029.zip`

   R08異動包已包含根目錄VERSION=660及專案目錄；不需要修改Root判斷，也不會提供Web實體VERSION。
3. 執行原同步腳本，或使用R08完整專案包套用。保留正式區／測試區自己的連線設定。
4. 重新Build Web並啟動網站：

   ```powershell
   dotnet build .\GTec.Procurix.Web\GTec.Procurix.Web.csproj -p:RazorCompileOnBuild=true -m:1 -p:BuildInParallel=false
   ```
5. 若舊視窗仍是HTTP431：開Edge InPrivate視窗，登入同一個localhost網址；或在原視窗F12→Application／應用程式→Storage／Cookies→localhost，刪除名稱以`.AspNetCore.Mvc.CookieTempDataProvider`開頭的Cookie（包含C1、C2等分段）。不需刪登入Cookie或任何資料庫資料。已遭伺服器以431拒絕的Cookie，重新Build或按重新整理不會自動消失。
6. 開啟`/Inventory/OpeningBalances/Details?id=1`，依實際批次代碼`OB-DY-660-20261027`確認目標。畫面總數201是歷程保留，4筆Excluded不進正式庫存。
7. 「批次入庫操作」→「執行批次檢查」。檢查後應能返回明細頁；摘要顯示全批納入／排除／Blocking／Warning／PendingReview數量。原已成功執行660_03者，預期201總數、197納入、4排除、Blocking0、PendingReview0；成本未知Warning可保留。
8. 若Blocking或PendingReview不為0，先查看各頁明細的「狀態／檢查」與原因，不繞過Service。
9. 無阻擋且無待確認後，沿用「開始審核」→「確認明細，待正式入庫」→「正式入庫確認」→核對197筆→「確認正式入庫」。正式Posting後才執行既有唯讀Verification SQL。

這次修正不需要執行新SQL。不要因HTTP431重新Seed、重匯或刪除盤點資料；也不要重跑歷史660_01／660_02。
