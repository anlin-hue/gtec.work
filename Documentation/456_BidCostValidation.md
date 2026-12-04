# 456 備標成本分析雙重驗算

流程：DeepSeek 主分析 → Unit 正規化 → BOQ Mapping → 完全重複 Cost Item 去重 → System Validation → Gemini Cross Validation → Workspace。

System Validation 為 deterministic，不使用 AI 費用：
- 重複成本項目
- 同一 BOQ 被多成本項目引用
- Quantity 與 BOQ 加總不一致
- 可計價 BOQ Mapping Coverage

Gemini 僅接收結構化摘要，不接收完整 1GB+ 標案壓縮檔。Gemini 失敗不會使主分析失敗。

Gemini API Key：
- Local 建議使用 User Secrets：Gemini:ApiKey
- Cloud Run 使用 Secret Manager secret `GEMINI_API_KEY`，部署時注入 `Gemini__ApiKey`
- 不要把真實 Key commit 至 appsettings 或 Git。
