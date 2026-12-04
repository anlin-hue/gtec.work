# 661 R07｜Excel Collection 實際驗證與交付

VERSION：661；Revision：R07；日期：2026/10/30（台灣）。沿用 R06 既有工作樹，未重新解壓或回退。

## 根因與修正

Excel Collection 的「上傳／解析中」停留問題：R06 後端在最新 Schema 下已能完成寫入，但前端成功時只 assign 同一路徑加上 `#excel-session-list`，瀏覽器僅做 fragment navigation，沒有重新取得清單，busy 表單也沒有重置。R07 在同一路徑／QueryString 時設定 anchor 後 reload；不同 URL 繼續正常導覽。實測已刷新清單、重置選檔並可連續再次上傳。

Horizontal overflow：真正來源為 Layout 的外層 flex row 與 `.kt-wrapper` 的 `min-width:auto`；內部 Table boundary 無法讓祖先 flex item 收縮。R06 在 1280 CSS px 實測為 1360 > 1265，1024 為 1940 > 1009。R07 由 Index 的 `ConstrainPageWidth` 明確啟用，僅為這兩層加現有 `min-w-0`。未啟用的其他頁面輸出原 class；沒有全站 overflow hidden、CSS 重建或其他模組調整。

另在既有 Controller、Collection Service、FileStorage App Service 加入本流程分段耗時；Storage 只在 `CAPTURE_EXCEL` 記錄，不更動 routing、provider、補償或 ErrorLog 行為。沒有額外 Backend constraint mismatch；R05 Identity 與 R06 File PageCount=1／Batch PageCount=0 均保留。

## 實際環境與測試檔

Work 隔離環境啟動 SQL Server 2025 Developer、建立隔離 `TestProcurixDb`，套用提供的最新 Schema Script 與 Collection 所需的原始 Unit／Brand／Category／Warehouse／Location／Bin 匯出資料。Schema 的 PK、Identity、Default、CHECK、FK、Index、RowVersion 及 Trigger 均沿用來源；五個實際寫入表沒有 Trigger，CHECK／FK 維持 enabled/trusted。沒有連使用者電腦、Cloud Run 或 Production。

ASP.NET Development HTTPS localhost + 真實 Chromium Browser；透過現有 Identity Register/UserManager 建立隔離測試使用者並賦予既有管理角色，再走正常 Login POST。未移除 Authorize、未自動登入或改正式權限。測試環境 SMTP 留空，未寄出信件。登入測試封鎖外部 CDN 時有兩個 `jQuery is not defined`，來源為共用登入驗證資源；未將其誤稱為 Collection 錯誤，也未擴張修改登入程式。

正式 Excel：`01_大園倉庫資材_661匯入格式(2).xlsx`（11738 bytes）；SHA-256：`32a8b20d5f0656d52f17da301a9b8a3ff28883c518b892e7460944e347695b59`。實際使用原檔 Browser Upload，沒有另造替代 Excel。

## 實際 Excel／DB 結果

最新完整驗證：SessionId=17、ImportBatchId=17、ImportFileId=17、FileMasterId=17。

- Total 98 = Success 0 + Warning 98 + Error 0。
- Accepted 98 = Success 0 + Warning 98；DB 實際 Draft 98，來源列皆為接受列。
- Warning 是 CATEGORY_UNKNOWN 57 次與 BIN_LOCATION_MISMATCH 69 次；同列多警告只計一列。沒有新增 Product/SKU matching 或格式推測。
- Session、FileMaster、ImportBatch、ImportFile、Draft 實際建立成功；原始檔存在且 SHA-256 與正式 Excel／DB 一致。
- 本檔 Error 為 0，未另造錯誤 Excel；Error 列不建立 Draft 的既有程式篩選保持不變。
- Collection ErrorLog 0；沒有 Identity／CHECK／FK／JSON／NOT NULL／Tracking／Storage Exception。
- 正式 OpeningBalanceBatch、InventoryTransaction、InventoryBalance 測前／測後皆 0，未建立正式庫存。
- 所有 debug Session 只在此隔離 DB，未清理任何使用者既有資料；測試環境可直接丟棄，不納入交付包。

## 實際時間

連續八次相同正式 Excel 的 Server Request 分別為 1976.0, 276.3, 203.5, 195.6, 271.2, 224.8, 209.8, 223.1 ms；第一筆為冷啟動。最後完整操作輪的 Browser POST 為 2006 ms、HTTP 200，Server response completion 1926.9 ms。沒有重現長時間後端卡住；可重現的永久 busy 原因是 fragment-only navigation，已修正。

本次 lookup 是一次預載五類主檔，沒有逐 Excel 列 DB query／SaveChanges；Workbook 只掃 Contents 範圍，SHA-256 一次。既有重複檔案提示會逐筆解析歷史上傳人，但在本次重複測試量下仍約 0.20–0.28 秒，未為此另做重構。

以下為最後一輪真實階段紀錄；Controller、Collect、Parse、Storage 各自從方法／作業起點計時，不能把不同起點的 elapsed 直接相加。ImportFile 與 Draft 在同一次 SaveChanges 完成，因此完成點相同。ActivityId 串接同一 request：

- `ExcelCollection Stage=RequestReceived ElapsedMs=0 TraceId=0HNPMHC60O01D:00000071 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=FileBuffered ElapsedMs=0.4657 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=Sha256Completed ElapsedMs=0.8732 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=WorkbookOpened ElapsedMs=440.05 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=HeaderParsed ElapsedMs=460.2742 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=RowsParsed ElapsedMs=469.1271 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=ParseCompleted ElapsedMs=478.3644 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=LookupPreloadCompleted ElapsedMs=556.2906 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=ValidationCompleted ElapsedMs=559.3589 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=SessionInsertCompleted ElapsedMs=779.2371 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=ImportBatchCompleted ElapsedMs=825.8972 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=SourceFileSaved ElapsedMs=7.5473 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=FileMasterCompleted ElapsedMs=109.455 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=ImportFileCompleted ElapsedMs=1573.0029 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=DraftInsertCompleted ElapsedMs=1573.071 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=TransactionCommitted ElapsedMs=1916.3328 ActivityId=884135be89d4688fbd8a274781f523bd`
- `ExcelCollection Stage=ResponseReturned ElapsedMs=1926.9233 TraceId=0HNPMHC60O01D:00000071 ActivityId=884135be89d4688fbd8a274781f523bd`

## Browser 實測

| CSS viewport width | html.scrollWidth | html.clientWidth | 結果 |
| --- | --- | --- | --- |
| 1920 | 1905 | 1905 | PASS |
| 1536 | 1521 | 1521 | PASS |
| 1280 | 1265 | 1265 | PASS |
| 1024 | 1009 | 1009 | PASS |
| 1440 | 1425 | 1425 | PASS |

1920×1080 及縮小視窗皆未出現 Page 水平捲軸。測試保留原生 scrollbar（沒有 headless hide-scrollbars）。1920 的 clientWidth 為 1905 是正常垂直 scrollbar 所占寬度。

Session scroller clientWidth=958、scrollWidth=1550，實際 scrollLeft=500；sticky 首欄 left 與末欄 right 捲動前後相同。Table 1550px、十欄及原欄寬保持原樣。

已用 Browser 操作成功：上傳後新清單／Toast、Sidebar Toggle 狀態、Search、無結果文字、Page Size 10、下一頁／上一頁、QueryString 與 anchor、三點 Menu、進入 Session Details 與實際結果。沒有無效的搜尋無結果 Next 連結。

## Build／Diff／驗收

最終 Web／Razor Build succeeded，0 Errors、76 Warnings、48.93 秒；警告為既有 NuGet audit、nullable、資源重複等，未擴張套件修復。JS `node --check` 通過。

六個正式檔案差異詳見 ChangedFilesList 與完整 unified diff。其餘 R06 ZIP 成員逐位元相同；Program、Entity Mapping、SQL、Seed、Domain、Posting、Ledger／Balance、其他 Import／Image／PWA 均未改。沒有新增 Test Project、Controller／Service／ViewModel 架構。Layout 僅提供此 Index opt-in 的兩個 min-width 修正，Storage 僅增加本流程 timing。

Self Acceptance：Excel actual E2E PASS；五個 Entity Schema/實寫 PASS；98 列統計與原檔 checksum PASS；返回刷新 PASS；Browser overflow PASS；Table內捲／sticky PASS；Search／PageSize／Paging／Menu PASS；Build PASS；JS syntax PASS；Diff Review PASS。無 FAIL。沒有以 Static PASS 取代 DB／Browser 實測。

## 套用

停止網站，套用 Full 或 ChangedFiles 至目前 R06 專案，重新建置並啟動。VERSION 維持 661；本版沒有 SQL／Migration，不需改 DB。ChangedFiles 根目錄有 VERSION 與 GTec 專案目錄，不作為 Baseline。
