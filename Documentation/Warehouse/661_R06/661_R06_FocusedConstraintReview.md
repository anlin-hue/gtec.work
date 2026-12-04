# 661 R06 Focused Constraint Compatibility Review

範圍僅 CollectAsync 本次寫入的五個 Entity，及 FileStorageAppService.UploadAsync 直接建立的 FileMaster。未巡檢其他 Workflow。

## 證據與限制

- 程式：OpeningExcelImportService.CollectAsync、FileStorageAppService.UploadAsync。
- Model / Configuration：InventoryCaptureSession、InventoryCaptureDraft、CaptureImportEntities、FileMaster 與其現有 EF Configuration。
- 既有正式編號 SQL：653_CaptureCore_Schema.sql（僅 Session / Draft 定義）、657_OfficeAiBatchAndHandwrittenImport_Production.sql（僅 ImportBatch / ImportFile 定義與其 CHECK / FK）、661_01_ExcelCollection_CaptureSupport.sql（上述表的既有 Excel 欄位與 Source CHECK）。均未修改、未執行。
- 使用者已確認最新 live DB 的 CK_CaptureImportFile_Pages 為 PageCount>=1 AND PageCount<=40；Batch Counts 允許 PageCount>=0。
- 最新 results(20261030-123700).zip 中，四個 Capture 表檔案為空、FileMaster 檔案為資料列，並非 DDL。未將資料匯出假稱最新 Schema 證明；本報告的 PASS 僅為可用正式 SQL / Configuration 與本次指定值的靜態相容性，不是 live DB drift 或 INSERT 成功實測。
- 設定的 Test DB 為本環境 localhost:1433，TCP 不可用，無法啟動依賴該 DB 的實際站台或執行 Collect。不建立 harness / mock / browser automation。

## 五個 Entity

|Entity|本次 INSERT / UPDATE 與限制核對|結果|
|---|---|---|
|InventoryCaptureSession|Id 不指定；R05 explicit ValueGeneratedOnAdd 保留，SQL int IDENTITY；RowVersion DB 產生。SessionCode CAP+日期+GUID 約45字元<=80，Name 檔名非空<=200；StatusCode=Collecting、SourceType=Excel（661_01）、PrimaryLocationSourceType=None 且三個 Primary 欄位NULL；NextCaptureOrder 初值1，最後為接受列數+1>0。IsNameManuallyEdited / IsDeleted=false，時間UTC及 actor 提供；ResponsibleUserId FK 使用已登入使用者，需目的DB該User存在。CurrentBin/ActiveCard/LegacyOpeningBatch=NULL，複合FK在可空成員NULL時不要求 LocationCard。SessionCode GUID 保持原唯一保護。|Structural PASS|
|FileMaster|沿用既有 UploadAsync；Id explicit generated-on-add；ModuleCode INVENTORY、ReferenceType CAPTURE_EXCEL、ReferenceId 新SessionId字串、FileCategory documents、OriginalFileName經Sanitize/Truncate、StoredFileName GUID.xlsx、FileExtension .xlsx、ContentType固定xlsx MIME、FileSizeBytes=1..10MB、BucketName及ObjectName由既有Provider產生，所有required文字均依既有Normalize/Truncate；Checksum 後續UPDATE為64位SHA256<=128。SourceType IMPORT、AccessScope PRIVATE、IsPublic false、IsDownloadable true、IsActive true、計數0、CreatedAt UTC、StorageLifecycle FORMAL、PromotedAt/LastAccessedAt UTC、其他選填NULL。Bucket/Object unique 使用GUID；檢查依現有FileMaster Configuration（未取得live DDL）。|Structural PASS|
|CaptureImportBatch|Id 由int Identity慣例，無Id assign；RowVersion DB產生。SourceType=Excel；Status=Uploaded或Failed均在CHECK；FileCount=1、PageCount=0、DraftCount初0、最後Accepted>=0，符合Counts；UploadedBy/UploadedAt、UpdatedBy/UpdatedAt提供。SessionId在Session第一次Save成功後設定，FK及ExcelSession unique每次新Session滿足。DataJson nvarchar(max)，ErrorCode=WORKBOOK_INVALID或NULL；既有簡短ErrorMessage與長度限制相容。Ai/Reviewed欄位NULL。|Structural PASS|
|CaptureImportFile|Id由int Identity慣例，無Id assign；RowVersion DB產生。BatchId為已Save的新ImportBatch；FileMasterId為已Save的FileMaster，兩個FK有有效來源。OriginalFilename非空<=200（欄長255）；固定xlsx MIME長78<=100；FileSize正且<=10MB；FileHash 64位SHA256；PageCount修成1，符合1..40。FileHash為非unique查詢索引，重複檔案不阻擋。|Structural PASS|
|InventoryCaptureDraft|僅Success/Warning建立，Error不建立。Id不指定，SQL int IDENTITY，Id不作dependent FK member，既有PK生成慣例；RowVersion DB產生；SessionId為已SaveSession；StatusCode=Draft、SourceType=Excel（661_01）；SortOrder/OriginalCaptureOrder由NextCaptureOrder連續正整數，Session+OriginalOrder唯一。CapturedBy/At、CreatedBy/At、UpdatedBy/At提供，ResponsibleUserId同登入UserFK。Warehouse/Location/Bin/LocationCard/Item/Unit全NULL，符合Location CHECK及可空FK；Quantity僅正數且可精確容納decimal(18,4)時寫入，否則NULL且原文在SourceDataJson，符合Quantity CHECK；IsExcluded/IsDeleted=false、ConvertedAt/By=NULL，符合Status/Exclusion/Delete/Converted；GPS全NULL符合GPS CHECK；SourceDataJson為nvarchar(max)，只更新DraftId來源資訊。|Structural PASS|

## 已定位修正

- 原因：Excel 將 Workbook 視為0頁，與既有 CaptureImportFile CHECK 不符。
- DB Rule：CK_CaptureImportFile_Pages，1<=PageCount<=40。
- 原程式值：CaptureImportFile.PageCount=0。
- 修正值：CaptureImportFile.PageCount=1（一份Workbook為一個來源處理單位）。
- CaptureImportBatch.PageCount=0 保留，對應 CK_CaptureImportBatch_Counts 合法。

Additional blocking mismatch found：未發現另一個可靜態證明同一次 Collect 必然阻擋的既有 Schema mismatch。依指令停止擴張核對。

## UI Structural Review

Content Column 保持 flex-1 / min-w-0 / max-w-full，增加唯一局部 overflow-x:hidden boundary。其內既有 Session Card 與 Scroller width100%、max-width100%；Scroller overflow-x:auto，1550px Table、sticky首尾、KTUI menu保留。既有bundle已確認flex-1/min-w-0/w-full/max-w-full存在；overflow-x-hidden utility不存在，故只在該View Content Column加單一style。不修改html/body/Layout/global CSS。

Structural PASS 不代表「實際整頁捲軸已消失」PASS。

## Actual UAT

- DB actual Collect：N/A — 本環境Test DB localhost:1433不可用，待使用者本機UAT；未寫入任何Session/FileMaster/ImportBatch/File/Draft，更未建立正式庫存。
- Browser actual test：N/A — 無可啟動且連到使用者DB的實際站台，待1920×1080 Browser UAT；未使用Browser Automation、mock或DOM fixture。
