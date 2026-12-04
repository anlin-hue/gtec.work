# 600 Vendor Discovery Web Search Provider Migration

## 目的

將既有 Vendor Discovery 的 Web Search 實際執行路徑移入 599 建立的 Multi-Provider Search Framework，同時維持既有 DeepSeek Responses API、Prompt、Raw Response、Parser、Candidate、Execution、Token / Cost 記錄流程。

## 本版範圍

- 新增 `WebSearchProvider : ISupplierSearchProvider`，Adapter Code 為 `WebSearchProvider`。
- `WEB` Search Source 現在由 `ISupplierSearchPipeline` / Provider Router 實際執行，不再由 `VendorDiscoveryWorker` 直接建立 Web Search HTTP Request。
- Vendor Discovery Worker 明確只指定 `SourceCodes = ["WEB"]`，600 不會提前執行 GCIS / TEEMA / TMBA / TPCA 等來源。
- 沿用既有 Vendor Discovery Prompt 與 DeepSeek Responses API `web_search` tool，避免搜尋品質因遷移而改變。
- Web Search Provider 讀取 597 AI Provider Management 中的 DeepSeek 設定：Model、Base URL、Enabled、Supports Web Search、Timeout、API Key 設定路徑。
- 若 AI Provider 管理資料尚未初始化，仍可 fallback 到既有 `DeepSeek:*` / `DEEPSEEK_API_KEY` 設定。
- Search Source 管理中的 `WEB` 若停用，Pipeline 不會建立 WEB 執行項目，Vendor Discovery 會明確回報來源未啟用。
- Provider result 擴充 AI Provider / Model / HTTP Status / Content-Type / Raw Response，供 Worker 延續既有 Parser 與 Execution audit。
- 實際使用 Model 會回寫 `VendorSearchExecution.DeepSeekModel`（欄位名稱為既有 legacy schema）及目前 Search snapshot 顯示欄位。
- Provider HTTP 失敗仍會保留 Raw Response / HTTP Status，並寫入既有 AI Usage Log。

## 本版刻意不做

- 不啟用 GCIS 或公協會 Provider。
- 不做跨 Provider Candidate Merge / Deduplicate。
- 不改既有 Candidate / Evidence 資料表。
- 不切換 Vendor Discovery 的 AI Provider routing；600 仍以 DeepSeek 作為既有 Web Search AI 執行器，確保與 599 前行為一致。OpenAI / Gemini 管理設定保留供後續版本接入。
- JSON Repair 與 Semantic Specification Review 維持既有 DeepSeek 邏輯。

## 資料庫

本版不新增 Table、Column、Index 或 Migration。
