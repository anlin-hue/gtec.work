# 658 Document Number Preview / Commit Logic Fix

日期：2026-10-12；正式版本 VERSION=658；交付修訂 **R02**。

本次依新命名規則重新封裝，時間標記為台灣時間 20261012-0925。R01 對應上一輪 Warehouse Foundation List Header Closure；R02 對應本輪 Document Number Preview／Commit Fix。修訂號只用於交付排序，並非正式升版。程式碼與上一輪文件取號修正交付完全相同。

## Baseline 與範圍

直接延續上一輪完成的 **658 Warehouse Foundation List Header Closure** 最新 `stock-ui-work`。最新工作樹與交付包仍在，未重新解壓、退回較早 ZIP 或套用舊 ChangedFiles。修改前保存逐檔對照副本。

本次只調整公司文件共用取號的 Preview／Commit 時機，以及正式 Create 原子交易的必要相依。原 Inventory Page Tab／Spacing／Sort／Paging／Breadcrumb／Location Filter／Bin Header 均未修改。

## Preview 舊／新流程

| 流程 | 舊 | 新 |
| --- | --- | --- |
| API | Documents/Documents/GenerateNumber（POST、原 Permission、AntiForgery） | Route／JSON documentCode／Permission／AntiForgery 不變 |
| Service | GenerateDocumentCodeAsync 開 Serializable Transaction、讀最大號、更新／建立 Sequence、SaveChanges、Commit | PreviewDocumentCodeAsync 只讀分類、Sequence、既有文件號碼，計算 Candidate |
| 持久化 | 按取號立即增加 CurrentNo，離開頁面仍已占號 | AsNoTracking 查詢；不更新／新增 Sequence、不 SaveChanges、不 Commit、不 Reservation |
| 相容入口 | GenerateDocumentCodeAsync 會占號 | 同名方法仍保留，但委派至只讀 Preview，避免舊 Caller 意外占號 |

Preview 和正式 Allocate 共用 `GetNextDocumentCodeAsync` 的計算規則；只有 allocate=true 分支可修改 Sequence，且僅由私有 AllocateDocumentCodeAsync 在 Serializable Create Transaction 內呼叫。Preview 不建立自己的交易，也不使用 Update Lock。

## 正式 Create

1. Controller 保留原分類權限與初版欄位／附件驗證，移除只屬於 Candidate DocumentCode 的 ModelState 驗證。
2. 開始 Serializable Transaction。
3. Service 無視前端 Candidate，依 DocumentType／CategoryId 在正式交易內產生 DocumentCode。
4. 先以參數化查詢 `UPDLOCK,HOLDLOCK` 鎖定 [com].[NumberingSequence] 的正式 DocType／Year=0 row；若不存在，既有唯一 (DocType, Year) index 的 key range 亦受保護。這是程式查詢，不是新 Schema／部署 SQL。
5. 鎖定後重新讀取正式文件最大流水號；保留既有基準 `max(CurrentNo, existingMax)+1`。
6. 將最終號碼指派 model／entity，更新或建立 Sequence，按原規則驗證分類、SOP／配套、唯一編號、上層關聯。
7. 在同一交易 SaveChanges Sequence 與 InternalDocumentMaster。
8. Controller 沿用 CreateInlineVersionAsync 建立初版／檔案資料庫 metadata／Current Version；全部共享同一 Scoped ApplicationDbContext，仍在外層交易內。
9. 全部完成才 Commit，Redirect Details 使用正式 id，從資料庫顯示最終 DocumentCode。

CreateAsync 單獨呼叫時自行持有 Serializable Transaction；有外層交易時只參與、不自行 Commit。Allocate 明確驗證目前交易必須 Serializable，不容許較低 Isolation。

初版 Service 原先只對 SOP_SUPPORT 開交易；本次只補「已有外層交易就參與，不再嵌套開交易」的判斷。其版本驗證、上傳、Audit、SetCurrent 等行為未重做。單獨新增版本的原交易行為維持。

## Rollback 與 Concurrent Users

主檔／Sequence 不再先 Commit 再呼叫初版；初版失敗時不再軟刪除補償，而是由外層交易 Dispose Rollback 所有資料庫寫入。錯誤後 Clear ChangeTracker，避免已回滾 Sequence／Entity 狀態在同一 Request 中被後續 SaveChanges 帶回。Service 自行持有交易失敗時則明確 Rollback。

A、B 都預覽 SOP-003 是允許的，不表示保留。

- A 正式 Create，取得 Sequence 更新鎖，計算並建立 SOP-003，Commit 才釋放鎖。
- B 正式 Create 等待同一 Sequence 鎖；取得後重新讀取已 Commit 的 CurrentNo 與文件最大號，因此建立 SOP-004。
- B 的前端 SOP-003 不參與 Unique 判斷或 Insert，不會因過期候選值而產生 Duplicate Error。
- A 若失敗 Rollback，B 可以取得 SOP-003。
- Sequence 尚不存在的第一筆正式 Create，同樣用 Serializable＋key range／unique index 保護，避免兩人各自從 1 建立。

這是來源與交易設計的靜態確認，沒有執行併發 Runtime Test。SQL Server 的連線中斷／死結等執行期錯誤仍是一般交易錯誤；本次不新增分散式 reservation、鎖服務或改 Schema。

## 原規則保持

| Internal Document Type | Sequence Key | Prefix（原規則） |
| --- | --- | --- |
| REGULATION | IDOC_REG | HR-REG |
| FINANCE_POLICY | IDOC_FIN_POLICY | FIN-POL |
| PRESENTATION | IDOC_PPT | PPT |
| FORM | IDOC_FORM | FRM-{原 Category Token} |
| GENERAL | IDOC_GEN | GEN |
| SOP | IDOC_SOP | SOP |
| SOP_SUPPORT | IDOC_SOP_SUPPORT | SOPS |

Year=0、D3（超過三位不截斷）、分類 Token 演算法、SOP／SOPS 已刪除文件也納入最大號／不可重用、SOPS 設定衝突驗證全部保留。UpdateAsync、版本修訂、SOP 編號不可變規則均不變，不重新取號。

以前已消耗的 Sequence 值仍參與 max 基準，不重設 CurrentNo、不回補歷史空號、不 Cleanup。其他七種共用公司文件 Create 都由 Server 正式產號，前端手動或過期值亦只作 Candidate；ISO 文件、專案文件、Inventory 等獨立編碼機制未修改。

## 畫面提示

保留取號 Button、Input Addon、POST Route 與 JS 流程。新增頁只調整 localized Placeholder／Help，明確告知「預覽不占號，最終號碼於建立成功取得，可能不同」；編輯頁原 Placeholder／Help 不變。取號成功提示改為「已預覽候選編號，此號碼尚未保留」。

新增 Keys：Documents.Number.PreviewPlaceholder、Documents.Number.PreviewHelp。更新既有 Documents.Number.Success；neutral／zh-TW／en-US 同步。

## DB／Storage／Permission

無 Table／Column／Constraint／Index／Seed 變更，無 SQL 檔、Migration 或 Snapshot 異動，未執行 SQL。沿用既有 NumberingSequence entity mapping／唯一 index，無需新的 Schema。

Cloud Storage／Local Storage 程式完全不變，檔案上傳仍走原 Service。SQL Transaction 涵蓋資料庫 metadata，無法回滾已成功寫入外部儲存的物件；本次保留既有上傳失敗清理方式，不新增外部檔案 Cleanup。Transaction 因此涵蓋原初版上傳期間，同一文件類型的正式 Create 會等到完整建立 Commit 才取得下一號。

Permission、Category、Approval Workflow、文件格式／Prefix／年度／版本規則均未變更。

## 12 項靜態確認

1. Preview 只讀，不更新 NumberingSequence。
2. Preview 不 SaveChanges。
3. 預覽後離開不持久化號碼。
4. Create 在交易內重新讀取並計算。
5. 不信任前端 Candidate，包含 Candidate ModelState 不再阻擋 Create。
6. Sequence 和文件 Insert 在同一交易。
7. 主檔／初版任何資料庫步驟失敗，整體 Rollback。
8. 同一類型 Create 的 Sequence update／range lock 序列化分配，避免並行者使用同一候選值。
9. 不做 Reservation，允許相同 Preview。
10. Details 按正式文件 id 顯示資料庫最終碼。
11. SOP 原碼格式及修訂沿用原編號規則不變。
12. VERSION=658。

**未 Build、Run、Runtime Test、測試或部署。** 實際 Visual Studio 編譯與操作／併發驗收由使用者執行；未宣稱已 Build 通過。

## 修改檔案（10 個）

1. GTec.Application/Documents/IInternalDocumentService.cs
2. GTec.Infrastructure/Services/Documents/InternalDocumentService.cs
3. GTec.Infrastructure/Services/Documents/InternalDocumentVersionService.cs（僅 Create 參與外層交易判斷）
4. GTec.Procurix.Web/Areas/Documents/Controllers/DocumentsController.cs
5. GTec.Procurix.Web/Areas/Documents/Views/Documents/_DocumentFormPartial.cshtml（僅 Preview 提示）
6. GTec.Procurix.Web/Resources/SharedResource.resx
7. GTec.Procurix.Web/Resources/SharedResource.zh-TW.resx
8. GTec.Procurix.Web/Resources/SharedResource.en-US.resx
9. CHANGELOG.md
10. Documentation/658_DocumentNumberPreviewCommitFix_20261012.md（新增）

## 交付

- 658_R02_Test.Procurix_DocumentNumberPreviewCommitFix_20261012-0925.zip
- 658_R02_Test.Procurix_DocumentNumberPreviewCommitFix_ChangedFiles_20261012-0925.zip

兩包主名稱相同，只差 _ChangedFiles。ChangedFiles 包另含 VERSION=658，保留 Repo-relative hierarchy，不 Flatten。完整包延續目前約 34MB 完整累積成果，保留 ThemeReference／vendors／media／既有 TSQL／Migration／Snapshot，不重新整理舊成果。

完成後停止，等待 Visual Studio 驗收。
