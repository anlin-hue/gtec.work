# 659 R01 — SOP Support Relationship and Batch Upload

VERSION：659；Revision：R01；日期：2026-10-12。

唯一延續來源：658 R08 最新完整成果
`658_R08_Test.Procurix_SidebarModuleNavigationHoldFix_20261012.zip`。
本版保留 R08 Sidebar Hold，不退回早期 Baseline。

## 修改摘要及參考來源

一次完成主 SOP 配套展開、Create/Edit Form Layout、批次上傳、Support Type Seed。
使用標準 KTUI Table/Form/Card/Select/三點操作，沒有新增 CSS 或 UI 套件。

實際參考路徑：

- `GTec.Procurix.Web/Areas/Iso/Views/Documents/Index.cshtml`：Related Forms、展開/收合、主從列；未複製其獨立 Expand 欄。
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Index.cshtml`：既有 Related Forms、KTUI 三點選單、查詢及分頁。
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/_DocumentFormPartial.cshtml`：kt-form-item / flex-col / gap-2.5、Label、Select、Validation。
- `GTec.Procurix.Web/Areas/Iso/Views/Documents/_DocumentReadonlyPartial.cshtml`：成熟垂直 Form Pattern。
- `ThemeReference/metronic-9.5.0/demo1/account/home/settings-enterprise.html`：KTUI Menu / Input / Select。
- `GTec.Infrastructure/Services/Documents/InternalDocumentService.cs`：正式取號與 Entity 建立。
- `GTec.Infrastructure/Services/Documents/InternalDocumentVersionService.cs`：初版、Current、Attachment、適用版本及 Audit。
- `GTec.Infrastructure/Services/Storage/FileStorageAppService.cs`：GUID Object Naming、檔名安全處理、Upload/Delete。

## 主 SOP / 配套關係

正式關係是 `InternalDocumentMaster.ParentInternalDocumentId` 自我 FK；配套
`DocumentType=SOP_SUPPORT`、父文件 `DocumentType=SOP`。不比對編號或名稱猜關係。
適用版本是配套 Current Version 的 `InternalDocumentVersion.ApplicableParentVersionId`，
指向該 Parent 的版本；顯示其 `VersionNo`，不拿 Parent Current Version 覆蓋。

`GetSopSupportForParentsAsync` 接收目前頁面全部 Parent Id，一次投影查詢全部 Child；
另一次讀取在地化 CodeList。View/Download 判斷使用原 AccessService 相同 predicate，
沒有逐一 Parent/Child 呼叫查詢；清單資料讀取避免 N+1。
只顯示既有 AccessService 允許查看的 Active、非 Soft Deleted 配套。

Expand 在 SOP 文件編號欄；主 SOP 清單不再輸出獨立50px Expand欄。
沒有可查看 Child 就不顯示 Icon 或空 Child Area。
Child 顯示編號、名稱、類型、適用版本、目前版本、狀態。
三點選單沿用 Details / Edit / Versions / Download / Delete 正式 route；
Controller/Service 最終授權保持。Edit/Delete 套用 ManagementScope，
Download 同時要求既有 Documents.Download 與資料層 CanDownload。

每筆主 SOP 的三點選單均在 Create Permission/ManagementScope 允許時提供批次入口；
已有 Child 的展開区亦提供入口。無配套的第一次上傳不需空 Accordion。
獨立 SOP Support Index/Create/Edit/Details/Version Management 保留。

主清單既有 Filter/Keyword/Sort/Paging 共用原 Query，只有相同排序值增加 Id 決定順序。
成功返回用 `expandSop` 找到 Parent 所在分頁，並以既有 Toggle 展開、定位，沒有特殊動畫。
從主清單進入會保留原 Keyword/分類/日期/狀態/PageSize/Sort；從配套總清單開始則返回主 SOP 清單。

## Form Layout / 個別修改

Create/Edit 繼續共用 `_DocumentFormPartial`。頂部三欄順序不變：
主 SOP → 配套類型 → 適用 SOP 版本；每欄使用 kt-form-item，Label 上、Select 下。
原欄位名稱、Dynamic Parent→Version Binding、Required、Validation 保留。

`GetForEditAsync` 預帶目前版本的 ApplicableParentVersionId。
無新檔案的 SOP Support Edit 會在既有 Serializable 更新交易內，驗證選定版本屬於
Parent，再更新目前版本的 ApplicableParentVersionId 並寫 Audit。
有新檔案時沿用新版本建立流程。版本選項能保留原本已封存的既有選項；換 Parent
仍依原流程清除原版本關聯。沒有新建 Batch Edit / Inline Edit / Quick Edit。

## 批次上傳

正式 route：`/Documents/Documents/BatchSupportUpload`（GET/POST）。

入口：主 SOP 三點／Child 展開區、SOP Support 清單 Header。
從已知 Parent 進入直接預帶、鎖定；從配套總清單進入先選 Parent、按開始本批，
後續頁只顯示 readonly Parent。Data Protection token 綁定 Parent Id 及 User Id，
POST 不接受只靠 hidden input 任意更換 Parent。沒有 Reservation 或 Batch Entity。

Multiple File Input + 基本檔案清單，顯示檔名/大小/驗證狀態；無可編輯 Preview Grid。
Client/Server 均限制1至20檔；伺服器再次驗證 Parent 可用與可查看、有效適用版本、
Active GENERAL、可管理分類、檔數、名稱、大小、同批及同 Parent 重複。
Controller Policy + Command Service `IAuthorizationService` + ManagementScope 共同保護。

預設：每檔一筆 SOP_SUPPORT；名稱取檔名去副檔名後 Trim；
Applicable Version 預帶 Parent CurrentVersionId，整批套用選定值；Support Type 固定 GENERAL。
沒有 Client DocumentCode / StartNo / EndNo。初版使用共用單筆預設：1.0、Published、Current，
主檔最終狀態由既有 SetCurrentAsync 決定，CreatedBy/At、版本、Attachment、Audit 正常建立。

名稱比較：Trim + `StringComparer.OrdinalIgnoreCase`。
同批 `教學.pdf`、`教學.docx`、` 教學.PDF` 整批阻擋。
同 Parent 的 Draft/Published/Archived（含停用但未刪除）都納入；Soft Deleted 排除。
不同 Parent 可以同名；不產生 `(1)` / `(2)` 或改名。錯誤會列出重複名稱。

### 既有上傳規則的實際巡檢結果

目前單筆 SOP Upload 沒有副檔名白名單或業務層單檔最大值，檔案由共用
FileStorageAppService 驗證內容與正數大小，安全命名後儲存。
本版沒有自訂另一套 extension allow-list。批次使用相同 Storage Service；
大小沿用注入 FormOptions.MultipartBodyLengthLimit（既有 multipart per-file 限制），
整個 request 仍受現有 Web Server/Proxy request limits 保護，未提高限制。
部署環境可能先因總 request 大小拒絕請求，未以靜態檢查宣稱大檔上傳可成功。

### 共用、交易及併發

`DocumentInitialUpload` 抽出原 Controller 的 Prepare/初版建立程式，單筆與批次共用。
批次共用 `_documents.CreateAsync`、`_versions.CreateAsync/AttachFileAsync`，
沒有另一套 Entity/Numbering/Version 產生器。

1. 全批唯讀驗證，未通過不 Upload/不取號。
2. 逐檔 Prepare 到既有 Storage，記錄每個成功 Object/FileMaster。
3. Begin Serializable；先鎖既有 IDOC_SOP_SUPPORT / Year=0 row/key range，
   使用與單筆相同 UPDLOCK/HOLDLOCK，然後再次驗證 Parent/Version/同名。
4. 逐筆呼叫既有 Create 正式 Allocate；序號、所有文件、初版、Attachment 關聯、Audit 同交易。
5. 全部成功 Commit。任何 DB/版本/取號失敗，交易 Dispose/Rollback；序號不另 Commit。

多人批次/單筆 SOPS Create 共用同一 Sequence Lock；後進者讀最新 counter/max，
不信任 Candidate；正常有效批次依既有規則連續取號。不同使用者不需重新 Preview。
没有長時間用 DB Transaction 包住 Storage Upload。

### Storage 補償及限制

失敗後先清除 rolled-back EF tracking，再逐個 Delete 本批準備成功的 Object。
不因一個 Delete 失敗而停止其餘清理，失敗 Object/Exception 寫 ILogger Error Log，
UI 明確顯示可能殘留、需管理者查閱紀錄；不回報文件成功或 Storage 已全部清除。

FileUploadRequestDto 增加預設false的 ReportCompensationFailure，只有新批次啟用。
這讓當前失敗的 Upload（可能已有部分Object，但未回傳 FileMaster）也嘗試補償；
補償失敗拋 typed exception，批次會明確回報。其他模組原上傳行為不變。
正常 Delete 的 FileMaster 依既有服務 Soft Delete，不 Hard Delete。

Storage 與 SQL 不具跨系統 ACID；採 SQL 原子建立＋Storage 補償，不宣稱分散式交易。
Cleanup 或 process crash/commit結果不明等故障不能以靜態檢查保证零殘留；
不新增 Batch Retry History/Background Cleanup/Schema，依本版範圍記錄與回報。

## Seed / Localization

最新可讀資料 `results(2).zip` 的 `cmn.CodeList.txt`：
Id264、SOP_SUPPORT_TYPE、COMIC_MANUAL、漫畫教學手冊、SortOrder10、Active。
此匯出是資料內容；欄位定義另依 R08 Entity/Configuration及原650 SQL核對，
沒有將資料匯出誤稱完整 DDL。

Seed-only SQL：`GTec.Infrastructure/Sql/659_R01_SopSupportType_Seed_20261012.sql`。
執行前輸出原 Type 與引用數量；已知 COMIC_MANUAL 無 COMIC 時原 Id 改 Code，
有 COMIC 時將旧 Code 停用，文件（含 Soft Deleted）安全 Mapping 至 COMIC。
旧 Code 的名稱若與已確認意義不同即停止；不刪 CodeList/Translation/文件。
其他自訂 Code 保留。不改序號、不建立文件、不修改版本歷史。

正式5 Code：GENERAL（預設）、MANUAL、COMIC、FORM_TEMPLATE、REFERENCE。
CodeList + zh-TW/en-US Translation 可重跑 Update/Insert，防重複，TRY/CATCH交易回滾。
GENERAL 排序10。程式没有额外 startup Seed runner；部署以正式编号 T-SQL补齐。
SQL 尚未執行；使用者自行先執行再驗收。

Resources：SharedResource.resx / zh-TW / en-US。
新增 `Documents.SopBatch.*`、`Documents.SopType.{五Code}`；
既有 `Documents.SopSupport.*` 的欄位/狀態/操作文字繼續沿用。

## DB / 靜態狀態

DB Schema：No。Migration：No。Snapshot：No。SQL execution：No。
No Build / Run / Runtime Test / Deploy。VERSION=659。
尚待使用者 Visual Studio Build/Run/功能、併發與故障補償驗收。
未發現必須新增 Table/Column 的阻擋；不能以靜態確認代替上述驗收。

靜態範圍：interface/implementation/DI/Controller route、Razor欄位與DOM，
JS syntax、Resources XML/Key、FK查询、permission、sequence ownership、
transaction/compensation scope、ZIP relative paths、與R08逐檔比對。
Sidebar Hold、Warehouse、Stock Lookup、其他取號、Migration/Snapshot bytes保持。

## 交付檔案

- Full：`659_R01_Test.Procurix_SopSupportRelationshipAndBatchUpload_20261012.zip`
- ChangedFiles：`659_R01_Test.Procurix_SopSupportRelationshipAndBatchUpload_ChangedFiles_20261012.zip`
- Seed SQL 另提供同一實體檔案下載，不另造 SQLFix 名稱。

完整異動清單見同版 `659_R01_ChangedFiles_20261012.md`，ChangedFiles 保留
Repository-relative path、VERSION659，無 Flatten。完整包沿用 R08 Compact 結構，
保留 ThemeReference/vendor/media/既有 Migration/Snapshot，排除既有排除的 runtime/build/git資料。

交付後停止，不進入659 R02。
