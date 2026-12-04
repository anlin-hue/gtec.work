# Bid Agent 大型標案上傳（419）

## 路由策略
- <= 100 MB：既有 MVC multipart 上傳。
- > 100 MB 且 `IWebHostEnvironment.IsDevelopment()`：瀏覽器以 raw `application/octet-stream` POST 到 `UploadLargeLocal`，伺服器以 1 MB buffer 串流寫入 OS temp。
- > 100 MB 且非 Development：沿用 Cloud Storage Signed URL 直傳。

## 限制
- 單次原始檔案總量：5 GB。
- 解壓後總量：10 GB。
- 解壓檔案數：20,000。
- 巢狀 ZIP/RAR/7Z：5 層。

## Local 測試
Local 不需要 Cloud Storage Signed URL Provider。大型檔案暫存在：
`Path.GetTempPath()/gtec-bid-agent-upload/{sessionId}`

分析開始後檔案移入分析 temp；成功或失敗結束時清除 session/temp。

## Cloud
非 Development 環境維持 Signed URL 直傳。Bucket CORS / Signed URL Provider 設定仍依 417 文件。
