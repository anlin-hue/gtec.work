# 661｜Excel 資料收集第一階段

日期：2026/10/30（台灣）。VERSION正式升為661。

## 開發起點

原R14暫存工作樹不存在，依既定授權從使用者最新提供的660 R14 Full ZIP恢復至661-work，沒有尋找或使用舊sandbox工作樹。
Baseline SHA-256：`2072d576122b324d18c04636231d4885db219191796d92c214fc8b48516faff5`。未使用ChangedFiles作Baseline。

## 完成範圍

入口：`/Inventory/OpeningExcelImport/Index`。
沿用既有OpeningExcelImportController、IOpeningExcelImportService／OpeningExcelImportService，增補收集Actions／方法；沒有新Controller、Service、獨立Web ViewModel、Entity或Test Project。
在既有Application合約檔增補必要傳輸／結果DTO，在既有Views/OpeningExcelImport內增加Index、SessionDetails與兩個UI Partial，沒有平行ExcelImportV2。

Batch Excel原本強制依賴Draft批次，所以661 collection改沿用Capture Import／Session／Draft實體，不改舊Batch匯入的Mapping／Preview／Confirm流程。舊方法本體與Batch CRUD原檔保持原樣。

## 保存對應

| 既有物件 | 本版用途 |
|---|---|
| InventoryCaptureSession | 每次上傳一個CAP Session；SourceType=Excel、PrimaryLocationSourceType=None，不綁Batch／Warehouse；保留既有Collecting生命週期 |
| CaptureImportBatch | Excel檔案處理紀錄；Status沿用Uploaded（顯示已收集）／Failed（無效）；DataJson保存全檔結果、列計數、重複來源與Header Error；Uploaded及Updated audit |
| CaptureImportFile | 原檔名、FileMasterId、SHA256、檔案大小；Session透過Import.SessionId連結 |
| FileMaster／既有Storage | 永久原始xlsx，不存Base64、不解析後刪除；沿用原本設定的Storage provider |
| InventoryCaptureDraft | 僅Success/Warning列；既有SessionId、SourceType=Excel、StatusCode=Draft、audit；SourceDataJson保存12欄原文與列號、ParsedQuantity、ValidationStatus、Issues |

收集結果狀態與Capture Session工作流程狀態分開：解析無效用既有CaptureImportBatch.Failed，沒有替CaptureSession新增Failed或ReadyToBatch代碼。
原始品牌等文字完整保留，lookup使用Trim與精確Code/Name比對，不做模糊或AI判斷。一般文字及非公式數字型規格按Excel原顯示保存（例如001）；公式只讀快取、不執行。未超出既有decimal(18,4)表示範圍才填Draft.Quantity，其他有效正數仍完整保存在原始／ParsedQuantity JSON，不捨入、不丟棄來源。
Header錯誤FileErrors與Row Error分開：整份Header無效時為Failed、0接受列，原檔與Header錯誤仍保存，不假造已解析Row計數。

## UI與範圍

依成熟Batch頁面Pattern收斂Layout/Tab/Tools/Sidebar、唯讀欄位、DataTable、Toast/Light Alert。Upload沿用專案已載入的Metronic file-upload/dropzone CSS與既有JS檔，不新增第三方Upload library或CSS。
_Breadcrumbs只加8行限定OpeningExcelImport新Actions的中文內容分支，未改其結構。共用Layout與R14 Sidebar控制腳本完全不變。
Table沿用既有colgroup寬度與anchor offset，不以壓縮文字塞viewport。

## 驗證與限制

最終Build：**0 Errors、69 Warnings**。JS syntax PASS。Static **51 PASS／0 FAIL**。實際Template/Parser focused **23 PASS／0 FAIL**。SQL外層及動態DDL合計7段ScriptDom語法解析PASS。
只執行一次性focused console工具直接呼叫既有Service，沒有Test Project、DOM fixture、Browser Automation、Chromium、Mock Framework或套件異動。
首輪Razor將@page輸出視為directive的錯誤已修正；來源Header、規格顯示格式與後端單檔數量檢查的靜態缺項亦已修正並完成最終Build。未藉此處理其他模組或既有Warnings。

## 交付前自我驗收

| 項目 | 結果 | 證據／範圍 |
|---|---|---|
| VERSION 661 | PASS | root VERSION與建置輸出的Web/VERSION均661，沿用csproj Link，未新增第二份原始VERSION |
| Sidebar名稱與入口 | PASS | 正規Resource三語系及既有WarehouseNavigation，直接進Excel資料收集、不先選Batch |
| Page Layout／Tab／Tools／Sidebar | PASS | 既有KTUI/Metronic Layout，單一Tab仍保留，Tools只放頁面工具；Sidebar純anchor |
| Form一組一列／Footer | PASS | 單檔Upload一組一列，Submit在Footer，Cancel最右 |
| Inline Validation／Validation Summary | PASS | Client/Server檢查檔案；Field Inline，多項Server錯誤才顯示Light Destructive摘要 |
| Upload UI | PASS | 沿用已載入.file-upload/.dropzone樣式，檔名大小／Replace／Remove／明確Upload／Loading，不選檔即送出 |
| Template Download | PASS | 實際同一ClosedXML方法輸出；2 Sheet、12 Header、必填選填說明，無正式ID/SKU/Batch/Warehouse欄 |
| Session建立 | PASS | 一個Excel一次建立一個InventoryCaptureSession，CaptureImportBatch與File連結原始來源；靜態核對 |
| 原始檔保存／SHA256 | PASS | 既有Storage/FileMaster永久保存原始bytes，Checksum及CaptureImportFile.FileHash；focused確認解析不改原始bytes |
| Duplicate Warning | PASS | SHA256查既有Excel來源，保留時間／人員／狀態，非唯一Hash索引，不Blocking；靜態核對 |
| Header Mapping | PASS | Trim後依Name、不猜位置；可調順序／缺選填，缺必填或任何重複Header Failed，額外欄不寫Staging；focused |
| 空白列／數量／必填 | PASS | 空白忽略；任意欄有資料就計列，缺品名/單位、無效/非正數量Blocking；focused |
| Warning最低範圍 | PASS | Brand/Unit/分類/Location/Bin未知與箱位關係不一致，精確查詢，保留原文不新增主檔；靜態核對 |
| 不做Matching或規格推測 | PASS | 無Product/SKU/AI/Alias Matching，不因未配對Product/SKU或工程用語產生Warning，不推測規格格式 |
| Partial Success與統計 | PASS | 只將非Error列寫Draft；Total=Success+Warning+Error、Accepted=Success+Warning，Warning一列只計一次；Parser/DTO focused＋寫入路徑靜態 |
| Staging | PASS | 沿用InventoryCaptureDraft；SourceDataJson保存12欄原文、列號、解析數量、ValidationStatus/Issues，SessionId/SourceType用既有欄 |
| Error Result／下載 | PASS | Error不建Draft，Import DataJson保留原始列/Header及錯誤；下載列號/原文/ErrorCode/ErrorMessage，大內容分段不超Excel cell限制 |
| Session DataTable／Return Anchor | PASS | 清單與明細分頁/大小/搜尋篩選保留多值QueryString、帶table anchor；首尾sticky/橫向捲動/三點Menu |
| Badge／Toast／Light Alert／Empty State | PASS | 狀態Badge、一次性結果Toast、持續提醒Light、Blocking不Close、空白狀態含範本/首次上傳 |
| Session Details | PASS | 相同Layout、四組Sidebar、readonly一組一列、來源Modal、原始檔與錯誤檔下載 |
| Responsive與CSS範圍 | PASS | 沿用既有utility/橫向Scroller；不新增CSS檔；只用成熟Table colgroup欄寬與anchor offset，實際瀏覽器UAT待本機 |
| 未建立Batch／未寫Transaction／Balance | PASS | collection方法沒有呼叫Foundation建立/Posting，也不新增正式主檔；舊Batch Excel方法逐字保留 |
| 必要SQL與模型一致 | PASS | 4 nullable欄位、2來源Check擴Excel、2必要索引；既有PK/FK沿用，SQL7段語法PASS |
| Build | PASS | 最終Web/Razor Build succeeded，0 Errors、69 Warnings；未修其他既有Warning |
| JS syntax | PASS | node --check通過 |
| Static Verification | PASS | 51 PASS、0 FAIL |
| Focused Verification | PASS | 23 PASS、0 FAIL；實際既有Service Template/Parser與DTO，非DB/站台實測 |
| Diff Review | PASS | 14既有檔異動（含VERSION）、5新增檔（4 View/Partial+1 SQL）；其餘3360個R14檔案原樣 |
| Full／ChangedFiles封裝 | PASS | CRC／bytes／路徑／根VERSION=661／GTec專案目錄通過 |

| EF Migration／新增正式主檔／Posting實際執行 | N/A | 明確不在本版範圍，沒有執行 |

**本機驗證待辦（不宣稱實測PASS，也不以N/A跳過）：**

- 661_01實際套用到目標DB：待本機執行。
- Storage原檔保存、下載、重複檔Warning、DB Partial Success整合：待本機驗證。
- 正式站台Upload、權限、Modal、Page Sidebar與Responsive操作：待Test Site UAT。

上述功能PASS是明列的靜態／focused驗收範圍；本環境沒有連接使用者DB、Cloud Storage或部署站台。

## 套用順序與結案範圍

請先依`661_SQLExecutionGuide.md`選定DB執行661_01，再套用Full或相對660 R14的ChangedFiles、重新建置並啟動。
本版完成資料收集與Staging前置，不代表已完成待整理工作台、主檔Matching、ReadyToBatch、轉批次或正式入庫。
