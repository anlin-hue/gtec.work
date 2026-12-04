# OpenAI 動態請採購 Lab

## 設定

S01 Lab 使用伺服器端 OpenAI API Key，不將 Key 傳到瀏覽器、資料庫、Session 或 Log。

建議在執行環境設定：

- `OPENAI_API_KEY`
- `OpenAI__LabModel`（選填，預設 `gpt-5.6-terra`）

也可使用 ASP.NET Core Configuration 的 `OpenAI:ApiKey` / `OpenAI:LabModel`。

## 安全邊界

「建立最新 Lab」只會讀取目前有效的成本中心、廠商、單位、幣別及系統內定義的 Scenario 能力。
不會新增、修改、刪除任何請購、採購案件、詢價、採購單、驗收、請款、付款或合約正式資料。

Lab 不寫入資料庫、不建立版本、不建立 Run 快照；使用者需要留存時使用「列印／另存 PDF」。

## OpenAI API

- Endpoint: Responses API `/v1/responses`
- `store: false`
- Structured Outputs (`text.format.type = json_schema`, `strict = true`)
- S01 固定輸出 15 Step

## Master Data 原則

AI 不得自行捏造成本中心、廠商、單位或幣別；必須從 ASP.NET Core 查詢 SQL Server 後提供的有效候選資料中選擇。
品項名稱、規格、測試金額、測試日期等非主檔測試內容可由 AI 合理產生。

## T-SQL

此功能無資料庫 Schema 異動，因此沒有新增 T-SQL。若後續需要撰寫 T-SQL，`LineNo` 必須以 `[LineNo]` 使用，避免與 SQL 關鍵字／語法解析衝突。


## API Key 設定

本機測試可在 `GTec.Procurix.Web/appsettings.json` 設定：

```json
"OpenAI": {
  "ApiKey": "<your-openai-api-key>",
  "LabModel": "gpt-5.6-terra"
}
```

Cloud Run 正式／測試環境建議使用 Google Secret Manager，不要把金鑰寫入映像檔或 Git：

- Secret Manager Secret 名稱：`openai-api-key`
- Cloud Run 環境變數名稱：`OPENAI_API_KEY`
- 程式設定 Key：`OpenAI:ApiKey`（僅供 appsettings 本機回退）

程式優先讀取 `OPENAI_API_KEY`；未設定或為空白時，才回退讀取 `OpenAI:ApiKey`。
