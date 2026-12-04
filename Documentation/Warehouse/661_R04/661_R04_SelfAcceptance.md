# 661 R04 Self Acceptance

日期：2026/10/30（台灣）；VERSION：661；Revision：R04。Baseline 為現有 R03 工作樹，未解壓、重建或退版。

本版僅 Storage DI 環境選擇、Excel Collection 共用技術錯誤回應與記錄、前端 TraceId。共用 ErrorLog 既有 best-effort 機制原樣；增加安全 handled JSON helper 與敏感字樣遮蔽，不逐一修改其他 Controller。

|項目|結果|證據／範圍|
|---|---|---|
|Baseline R03 / VERSION 661|PASS|延續原工作樹；R03 Full SHA256 18744da24be59ad7ea6887a66647553458f5d08fd33565574f9f59f4a7484a44|
|本機（含非 Development profile）使用既有 Local Provider|PASS|非 Cloud Run 以既有本機 Provider；無 GCP Credential 依賴|
|Cloud Run Test / Production 均強制既有 GCS Provider|PASS|K_SERVICE 存在即走 GCS；實際 bucket 沿用外部既有 Storage config，未實測|
|Cloud provider / bucket 與 prefix 配置保持原樣|PASS|既有 BucketName / EnvironmentPrefix，不新增 hard-code 或改部署設定|
|Local Root 沿用原實作|PASS|原檔不變；不新增路徑或 Provider|
|FileMaster metadata / Upload / Download 保留|PASS|既有 App Service 全檔 bytes 相同|
|Excel 上層不判斷環境、不繞過 abstraction|PASS|原 service bytes 相同；既有 transaction / Session / Staging 原樣|
|共用 handled helper 記錄原始 Exception 與 TraceId|PASS|不包裝/替換原 exception，不放 TempData 技術內容|
|Excel Collect / Template / Original / Errors 接回共用 Pipeline|PASS|四個 Collection handled technical 路徑；無 Controller INSERT|
|Handled Error → 原 PersistErrorLogAsync 呼叫路徑|PASS|沿用既有 middleware，無新增 middleware|
|Unhandled Error Pipeline 逐字不變|PASS|Unhandled logger / persistence / throw 原樣|
|ErrorLog Best-Effort 不覆蓋原始錯誤|PASS|既有獨立 scope；原錯誤 ILogger 先寫；落表失敗另記錄同 trace|
|同一 TraceId 回應與標準訊息|PASS|500 JSON 僅 success / message / traceId|
|Upload / Download 前端安全顯示 TraceId|PASS|不顯示 server message / StackTrace / 路徑 / bucket；不重複顯示 Alert|
|Validation 為 422 Inline，不寫 ErrorLog|PASS|既有檔名長度驗證前置；避免把下游 technical ArgumentException 當欄位錯誤|
|Header / Quantity / Warning 規則未改|PASS|Parser / Warning / Business Result bytes 原樣，無新增 ErrorLog 呼叫|
|ErrorLog Schema 現有欄位足夠|PASS|不新增 SQL / Migration / Table|
|ErrorLog 不記錄 Request body / Header / Cookie|PASS|僅既有 request context 與 exception|
|必要 secret redaction 補齊 API Key / Secret / Bearer|PASS|沿用現有 ErrorLog Sanitize；只擴充敏感字樣，不改 schema|
|Batch / UI / SQL / Template / Storage / Domain 範圍原樣|PASS|5 個必要既有檔；無新增正式程式/測試/框架；UI View 未改|
|Batch CRUD JS 與 Collection 下載前 handler 原樣|PASS|只修改 Excel Collection 失敗訊息處理|
|非 Collection 舊匯入 Controller 路徑原樣|PASS|未擴張到舊 Batch Import Controller Actions|
|JS syntax|PASS|node --check，exit 0|
|Web / Razor Build|PASS|一次正式 Build，0 Errors、143 Warnings；見 log|
|Changed Files Diff Review|PASS|5 個既有檔，無新增正式程式／DB／框架|
|Full / ChangedFiles 封裝|PASS|CRC、Root VERSION 661、GTec 目錄、內容一致與差異範圍|
|Local 上傳 / FileMaster / ErrorLog 寫入實測|N/A|本環境未連使用者 DB，待本機 UAT；上列 PASS 僅 source call path / routing 靜態證據|
|Cloud Run Test / Production Bucket 實測|N/A|無部署環境權限與 Credential，待 Test Site UAT 及 Production 環境確認；未宣稱實測 PASS|

無 FAIL。原定案實作均以靜態證據逐項核對；N/A 只適用環境實測，未跳過實作。

## 套用與環境核對

1. 停止網站，套用 Full 或 ChangedFiles，重新建置並啟動。ChangedFiles 不可作 Baseline。
2. 無新增 SQL / Migration，原 661_01 不修改、不必因 R04 重跑。
3. 本機不帶 Cloud Run 的 K_SERVICE，DI 使用既有 LocalFileStorageService；即使未使用 Development profile 也不要求 ADC。沿用原本程式工作目錄下 App_Data/LocalStorage/{既有 BucketName}/...，沒有新增 user-specific 路徑。
4. Cloud Run 自動提供 K_SERVICE，DI 使用既有 GoogleCloudStorageService；不允許因 Development 名稱改用 container 本機永久儲存。
5. Cloud Run Test / Production 均沿用既有有效 Storage:BucketName / EnvironmentPrefix 外部設定。本次不改 bucket 名稱或部署腳本；目前版內 appsettings.json 預設為 Test 組態，正式環境必須已有正確的 Production override（Storage__BucketName / Storage__EnvironmentPrefix 等既有配置來源）。本環境未讀取遠端部署設定，不能保證遠端 override 已配置，不宣稱 Production bucket 實測 PASS。

## 錯誤處理與 UAT

Collect / Template / Original / Errors 的 handled technical exception 由共用 TechnicalError helper 記 ILogger、登記原始 exception，回 500 JSON（success=false、message、traceId）。既有 middleware 使用獨立 scope 嘗試持久化至 log.ErrorLog，使用 HttpContext.TraceIdentifier；若落表失敗，再由既有 fallback logger 記錄 persistence failed 與同 TraceId，不改寫原始 response。前端只顯示「作業失敗，請稍後重試。錯誤追蹤碼：{TraceId}」。

既有 Batch Import Actions 與其他 Controller 不改；Global Unhandled Pipeline 原樣。Header / Quantity / Warning / Duplicate 結果原樣，不呼叫 technical helper。檔案限制仍為 422 Inline；既有檔名長度驗證前置，避免 broad ArgumentException catch 吞掉下游 technical exception。

UAT：本機上傳有效 xlsx，確認 Session、FileMaster、原始檔落本機與可下載；發生真正 technical error 時，比對 UI、Console/VS 與 ErrorLog 同 TraceId；DB 斷線時確認 ILogger persistence failure 及原始 exception 均存在，UI 不宣稱已落表。Cloud Test 再確認物件位於 Test bucket；Production 設定確認後再驗證 Production bucket。
