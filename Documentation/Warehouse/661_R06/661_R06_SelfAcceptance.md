# 661 R06 Self Acceptance

日期：2026/10/30（台灣）；VERSION：661；Revision：R06；Baseline：現有 R05 工作樹。R06 未使用 Recovery，未重建、未退版。

|項目|結果|證據／範圍|
|---|---|---|
|VERSION 661 / Revision R06 / Baseline R05|PASS（靜態／結構）|現有 R05 工作樹續作，R06 未使用 Recovery；R05 Full SHA256 a33c9105003c5269e1f3c94c8203e62fd57b3d912f588a6999b6f8fb8bcdfe46|
|僅 Excel ImportFile PageCount 改 1|PASS（靜態／結構）|該 service 只改此一數值；其他 Import Flow / Parser 不變|
|ImportBatch PageCount 0 保留|PASS（靜態／結構）|對應 CK_CaptureImportBatch_Counts 的 PageCount>=0|
|CK_CaptureImportFile_Pages 相容|PASS（靜態／結構）|1>=1 且 1<=40；未改 DB constraint|
|Session Identity Fix 保留|PASS（靜態／結構）|整份 R05 Configuration bytes 不變|
|CollectAsync InventoryCaptureSession constraint compatibility|PASS（靜態／結構）|Focused Constraint Review 詳列本次寫入值、NOT NULL / CHECK / FK / Generated；對可用正式 SQL / EF Configuration 靜態核對通過，非 live DB 證明|
|CollectAsync FileMaster constraint compatibility|PASS（靜態／結構）|Focused Constraint Review 詳列本次寫入值、NOT NULL / CHECK / FK / Generated；對可用正式 SQL / EF Configuration 靜態核對通過，非 live DB 證明|
|CollectAsync CaptureImportBatch constraint compatibility|PASS（靜態／結構）|Focused Constraint Review 詳列本次寫入值、NOT NULL / CHECK / FK / Generated；對可用正式 SQL / EF Configuration 靜態核對通過，非 live DB 證明|
|CollectAsync CaptureImportFile constraint compatibility|PASS（靜態／結構）|Focused Constraint Review 詳列本次寫入值、NOT NULL / CHECK / FK / Generated；對可用正式 SQL / EF Configuration 靜態核對通過，非 live DB 證明|
|CollectAsync InventoryCaptureDraft constraint compatibility|PASS（靜態／結構）|Focused Constraint Review 詳列本次寫入值、NOT NULL / CHECK / FK / Generated；對可用正式 SQL / EF Configuration 靜態核對通過，非 live DB 證明|
|Content Column overflow boundary — Structural PASS|PASS（靜態／結構）|只在 Sidebar 右側 Content Column 建立局部邊界；不是 Browser 實測 PASS|
|Table internal horizontal scroller — Structural PASS|PASS（靜態／結構）|既有 scroller width100% / max100% / overflow auto；table1550px|
|Utility bundle 存在；未依賴新增 class|PASS（靜態／結構）|overflow-x-hidden class 未編入 bundle，依授權使用單一局部 inline style，不重建 CSS|
|Index 除局部 boundary 外逐字相同|PASS（靜態／結構）|Upload / Dropzone / Alert / 表頭10欄 / 1550px / sticky / menu / badge / Search / PageSize / Paging / QueryString / Anchor / 空資料 全部原樣|
|無 global overflow hidden / Layout / CSS 修改|PASS（靜態／結構）|全站 html / body / Layout / CSS bytes 原樣；無100vw|
|無 SQL / Migration / Storage / ErrorLog / Batch / PWA 異動|PASS（靜態／結構）|比對 R05 Full 所有既有檔；無新增正式程式或測試架構|
|Upload UI preserved|PASS|對應markup與R05逐字一致；本輪僅新增Content Column boundary|
|10-column Table preserved|PASS|對應markup與R05逐字一致；本輪僅新增Content Column boundary|
|Search preserved|PASS|對應markup與R05逐字一致；本輪僅新增Content Column boundary|
|Paging / Page Size preserved|PASS|對應markup與R05逐字一致；本輪僅新增Content Column boundary|
|Sticky / KTUI Menu / Badge preserved|PASS|對應markup與R05逐字一致；本輪僅新增Content Column boundary|
|QueryString / Return Anchor / Empty Table / Search No Result preserved|PASS|對應markup與R05逐字一致；本輪僅新增Content Column boundary|
|一次正式 Web / Razor Build|PASS|0 Errors、150 Warnings；只執行一次正式Build|
|Changed Files Diff Review|PASS|只兩個既有檔、各一處變更；R05 Identity / R04 ErrorLog與Storage / SQL / Layout原樣|
|封裝|PASS|CRC、Full與Changed內容一致、Root VERSION 661與GTec目錄、差異範圍檢查|
|Browser actual test|N/A - 待使用者 Browser UAT|本環境Test DB localhost:1433不可用，無可啟動且連到使用者DB的實際站台；未以mock或browser automation代替|
|DB actual Collect test|N/A - 待使用者 DB UAT|未連使用者DB、未執行Collect；五Entity靜態相容性審查詳見Focused Constraint Review|

無可靜態確認的FAIL。本版「overflow修正」驗收僅Structural PASS，不宣稱Browser底部水平捲軸已經實測消失。DB寫入成功亦未宣稱PASS。

## Findings

CaptureImportFile.PageCount=0與CK_CaptureImportFile_Pages(1..40)直接衝突，改為1。CaptureImportBatch.PageCount=0符合Counts CHECK，保持原樣。Focused Review沒有發現其他可靜態證明必定阻擋同一次Collect的mismatch，因此未擴張修改。

最新results包只有資料列，未假稱完整live Schema；已比對既有正式編號SQL / EF Configuration及使用者確認的PageCount constraint。詳細欄位與限制逐項見FocusedConstraintReview。

## 套用與使用者UAT

1. 停止網站，套用Full或ChangedFiles，重新建置啟動。ChangedFiles不可作Baseline。
2. 無SQL、Migration或DB變更，不需重跑661_01或653/654等SQL。
3. 同一份661 Excel重新上傳，確認無IDENTITY_INSERT與CK_CaptureImportFile_Pages，完成Session / FileMaster / ImportBatch / ImportFile / Draft，回Session List。沒有正式Batch Inventory / Transaction / Balance操作。若發生下一個technical error，依R04 TraceId查ErrorLog。
4. 1920×1080核對Page底部不出現整頁水平捲軸，只有Session Table內捲動；首尾sticky與Menu、Search、Paging均正常。局部boundary不得影響上方Upload互動。
