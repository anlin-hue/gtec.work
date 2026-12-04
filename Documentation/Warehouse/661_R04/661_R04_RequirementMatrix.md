# 661 R04 Requirement-to-Changed-File Matrix

|需求|結果|既有檔案／證據|
|---|---|---|
|Baseline R03 / VERSION 661|PASS|GTec.Procurix.Web/Program.cs：延續原工作樹；R03 Full SHA256 18744da24be59ad7ea6887a66647553458f5d08fd33565574f9f59f4a7484a44|
|本機（含非 Development profile）使用既有 Local Provider|PASS|GTec.Procurix.Web/Program.cs：非 Cloud Run 以既有本機 Provider；無 GCP Credential 依賴|
|Cloud Run Test / Production 均強制既有 GCS Provider|PASS|GTec.Procurix.Web/Program.cs：K_SERVICE 存在即走 GCS；實際 bucket 沿用外部既有 Storage config，未實測|
|Cloud provider / bucket 與 prefix 配置保持原樣|PASS|GTec.Procurix.Web/Program.cs：既有 BucketName / EnvironmentPrefix，不新增 hard-code 或改部署設定|
|Local Root 沿用原實作|PASS|GTec.Infrastructure/Services/Storage/LocalFileStorageService.cs：原檔不變；不新增路徑或 Provider|
|FileMaster metadata / Upload / Download 保留|PASS|GTec.Infrastructure/Services/Storage/FileStorageAppService.cs：既有 App Service 全檔 bytes 相同|
|Excel 上層不判斷環境、不繞過 abstraction|PASS|GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs：原 service bytes 相同；既有 transaction / Session / Staging 原樣|
|共用 handled helper 記錄原始 Exception 與 TraceId|PASS|GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs：不包裝/替換原 exception，不放 TempData 技術內容|
|Excel Collect / Template / Original / Errors 接回共用 Pipeline|PASS|GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs, GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs, GTec.Procurix.Web/Program.cs：四個 Collection handled technical 路徑；無 Controller INSERT|
|Handled Error → 原 PersistErrorLogAsync 呼叫路徑|PASS|GTec.Procurix.Web/Program.cs, GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs：沿用既有 middleware，無新增 middleware|
|Unhandled Error Pipeline 逐字不變|PASS|GTec.Procurix.Web/Program.cs：Unhandled logger / persistence / throw 原樣|
|ErrorLog Best-Effort 不覆蓋原始錯誤|PASS|GTec.Procurix.Web/Program.cs：既有獨立 scope；原錯誤 ILogger 先寫；落表失敗另記錄同 trace|
|同一 TraceId 回應與標準訊息|PASS|GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs：500 JSON 僅 success / message / traceId|
|Upload / Download 前端安全顯示 TraceId|PASS|GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js：不顯示 server message / StackTrace / 路徑 / bucket；不重複顯示 Alert|
|Validation 為 422 Inline，不寫 ErrorLog|PASS|GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs：既有檔名長度驗證前置；避免把下游 technical ArgumentException 當欄位錯誤|
|Header / Quantity / Warning 規則未改|PASS|GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs：Parser / Warning / Business Result bytes 原樣，無新增 ErrorLog 呼叫|
|ErrorLog Schema 現有欄位足夠|PASS|GTec.Infrastructure/Persistence/Configurations/ErrorLogConfiguration.cs：不新增 SQL / Migration / Table|
|ErrorLog 不記錄 Request body / Header / Cookie|PASS|GTec.Procurix.Web/Program.cs, GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs：僅既有 request context 與 exception|
|必要 secret redaction 補齊 API Key / Secret / Bearer|PASS|GTec.Infrastructure/Services/Common/ErrorLogService.cs：沿用現有 ErrorLog Sanitize；只擴充敏感字樣，不改 schema|
|Batch / UI / SQL / Template / Storage / Domain 範圍原樣|PASS|GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs, GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs, GTec.Infrastructure/Services/Common/ErrorLogService.cs, GTec.Procurix.Web/Program.cs, GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js：5 個必要既有檔；無新增正式程式/測試/框架；UI View 未改|
|Batch CRUD JS 與 Collection 下載前 handler 原樣|PASS|GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js：只修改 Excel Collection 失敗訊息處理|
|非 Collection 舊匯入 Controller 路徑原樣|PASS|GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs：未擴張到舊 Batch Import Controller Actions|
