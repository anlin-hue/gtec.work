# 417 備標 Agent 大型檔案與巢狀壓縮處理

## 處理流程

- 100 MB 以下：維持既有 MVC multipart 上傳。
- 超過 100 MB：瀏覽器先向系統取得 Cloud Storage V4 Signed PUT URL，再直接上傳至 `bid-agent/staging/{sessionId}/...`，避免大型檔案經 MVC Request Body 傳送。
- 單次原始檔案總量上限：5 GB。
- 上傳完成後，由系統從 staging object 下載並進入既有 Bid Agent 分析流程。
- staging object 在分析完成或失敗後清理。

## 巢狀壓縮

支援 ZIP / RAR / 7Z，並允許互相巢狀。來源路徑使用 `外層.zip > 內層.rar > 規格書.pdf` 保留，供後續 SourceReference 使用。

安全限制：

- 最多 5 層巢狀壓縮。
- 解壓後總容量最多 10 GB。
- 單一解壓檔案最多 2 GB。
- 最多 20,000 個可分析檔案。
- 阻擋 `..` 等路徑穿越。
- 密碼保護或損毀壓縮檔會回報錯誤，不會靜默略過。

## Cloud Storage CORS

大型檔案由瀏覽器直接 PUT 至 Cloud Storage，因此 Bucket 必須允許系統網站 Origin 的 `PUT` 與 `Content-Type` Header。正式／測試站請依各自網域設定 CORS；不建議使用 `*` 作為正式環境 Origin。

Signed URL 由目前執行身分產生；Cloud Run Service Account 必須具備物件寫入權限以及可用的 Signed URL 簽章能力。

## Local Development

LocalFileStorageService 不產生 Signed URL。100 MB 以下可維持一般 Local 上傳；超過 100 MB 的大型直傳功能請在使用 Google Cloud Storage 的測試／正式環境驗證。
