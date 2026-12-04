# 645 PDF Preview Shared Storage

唯一基準：使用者提供的 `644Test.Procurix_WarehouseUIAndPreview_From643_20261002 (2)(1).zip`。
基準 SHA-256：`4a45f30a6987ba57f0ea8bd77e308ef14a355b8723dbd0e6dfefd2bc42a0e42e`。

## 修改

- `PdfPreviewStore`：不再使用 MemoryCache／本機 Temp。保留 SaveAsync／SaveBytesAsync 介面及 32 字元 Guid Token；查詢改為非同步 GetAuthorizedAsync。
- `PdfViewerController`：Index／Content／Download 非同步查詢共享資料；Content／Download 使用 Storage MemoryStream，MVC 負責釋放，保持 seekable Range 與下載檔名。
- `Program.cs`：PdfPreviewStore 改 Scoped，配合既有 Scoped Storage。
- `PdfPreviewActionFilter`：只更新共享儲存說明；攔截與呼叫方式不變。
- `GoogleCloudStorageService`：DownloadAsync 把 SDK 404 轉為標準 FileNotFoundException，失敗時釋放 MemoryStream，取消時傳遞取消。PdfPreviewStore 不依賴 Google SDK。
- VERSION／CHANGELOG 及本文件／異動清單。

## 儲存與中繼資料

沿用現有 ICloudStorageService，物件名稱依既有 EnvironmentPrefix 置前慣例：
`{EnvironmentPrefix}/pdf-preview/{yyyy/MM/dd}/{token}.pdf`。未設定 prefix 時為 `pdf-preview/...`，不硬寫環境名稱。
Bucket 取自既有 Storage 設定。

Token Metadata 使用現有 `doc.FileMaster`：

| Metadata | 既有欄位 |
| --- | --- |
| Token | ReferenceId |
| 模組／用途 | ModuleCode、ReferenceType = PDF_PREVIEW |
| FileName | OriginalFileName |
| ContentType | ContentType = application/pdf |
| OwnerUserId | CreatedById |
| CreatedAt／ExpiresAt | 同名欄位，UTC |
| ObjectName／BucketName | 同名欄位 |
| Lifecycle | TEMP，IsPublic=false、AccessScope=PRIVATE |

查詢限定用途、Token、Bucket、EnvironmentPrefix、有效 TEMP；不依賴 Instance Cache。
沒有新增或修改 Entity／EF Mapping／DB Schema／Migration／SQL／套件。
FileMaster 沿用既有欄位限制（檔名最多 255 字元），下載保留儲存的原始檔名。

為避免提交 PDF 呼叫端其他追蹤中的資料，FileMaster 寫入／清理使用獨立 DI scope 的 DbContext。
先提交 TEMP 中繼資料，再上傳 PDF；兩者成功後才返回 Token。若上傳失敗，嘗試刪除可能產生的物件；TEMP 紀錄保留供到期重試清理。Instance 在上傳中被中止，也有持久清理紀錄，避免無主物件。

## 授權／回應

保留 [Authorize]，Token 使用 Guid N 格式驗證，Owner 與登入者 Id 使用 Ordinal 精確比對。缺失 Owner 不建立 Preview，亦不允許繞過授權。
沒有 Public URL 或 Signed URL Redirect。
Viewer、Content、Download 都設定 private/no-store 與 nosniff。
Content／Download 維持 application/pdf 與 enableRangeProcessing=true。
不存在／無效／過期／非 Owner／已刪除物件為 404；共享資料庫或 Storage 暫時故障為 503，完整技術錯誤僅寫 Log。
Index 檢查中繼資料及授權；實體物件不存在於 Content／Download 讀取時回傳 404。

## 過期／清理

絕對有效期為建立後兩小時，不再 Sliding。讀取時檢查，下載完成前再次檢查。
- Owner 存取過期 Preview：嘗試刪除 Storage Object，成功後 FileMaster 改 DELETED。
- 建立 Preview：清理同 Bucket／EnvironmentPrefix 下最早到期的最多 20 筆 PDF_PREVIEW TEMP。
- 未再存取的 Preview：後續建立會限量清理；也可由既有 Admin/TemporaryStorage 的 ClearExpired 清除，無新 Scheduler。
- PDF Preview 自身清理失敗時保留 TEMP 紀錄並記 Log，後續可重試；過期資料不會因清理失敗而重新可讀。

兩小時是存取截止；實體刪除在上述清理動作執行時發生，非保證兩小時整即刪除。無任何後續流量時，使用既有暫存管理清理。

## Local／Cloud Run

LocalFileStorageService 與 GoogleCloudStorageService 的既有 DI 選擇保持不變。Local 檔案位於現有 App_Data/LocalStorage，不使用 Path.GetTempPath；中繼資料仍使用既有 DB。
Cloud Run 所有 Instance 必須共用 DB、Bucket 與 EnvironmentPrefix。有效 Token／物件均持久保存，可跨 Instance／restart／redeploy 讀取；前提是資料未過期或被管理者清除，設定保持一致。
645 上線前只在舊 MemoryCache 的 Token 無法還原，須從原 PDF 功能重新產生。

## 使用者驗證項目（本次未執行）

1. Visual Studio 全 Solution 編譯與啟動，確認 DI Scoped 沒有生命週期錯誤。
2. 使用原 PDF FileContentResult、FileStreamResult、SaveBytesAsync 入口，檢查 Preview、翻頁、列印與原始檔名下載。
3. Content Range Request、206／Content-Range、完整 PDF 顯示、no-store／nosniff。
4. 另一使用者、缺失登入、無效 Token、已刪除 Object 的拒絕行為。
5. 超過 ExpiresAt 後 404，Viewer 存取及新建時清理；既有暫存管理可看到 PDF_PREVIEW TEMP 並清除。
6. Cloud Run 多 Instance、scale out、restart、redeploy 後，用同一有效 URL 讀取並下載。確認連至相同 DB／Bucket／EnvironmentPrefix。
7. 模擬 Storage 不可用，Viewer 顯示安全的 503 且 Log 保留原因；不存在物件才為 404。
8. 模擬上傳失敗及程序中止，確認 TEMP 記錄可由清理機制處理；PDF 呼叫端其他資料未被 Preview Store 意外 SaveChanges。
9. 回歸 644 倉儲 UI；本版相關 UI／Inventory／Sidebar／PWA／PDF.js 檔案逐位元保留。

未執行 Build、Runtime Test、Cloud Run 操作或 SQL／Migration。交付核對只包含版本、檔案差異、ZIP CRC、644＋異動＝完整 645。
