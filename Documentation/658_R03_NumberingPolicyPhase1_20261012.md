# 658 R03 Numbering Policy Phase 1

日期：2026-10-12；正式 VERSION=658；交付修訂 R03。

## 唯一 Baseline

本次完全採用使用者於 10:18 明確指定並上傳的 `658Test.Procurix_WarehouseFoundationListHeaderClosure_FromLatestWork_20261009(1).zip`。已確認 VERSION=658、3258 entries、CRC 無異常，解壓至獨立工作樹，所有異動逐檔對比此上傳包。

Baseline SHA256：8a06671296ed75731f18bdaa60dbb730db3758290afdbd141c21744ccb6df033

沒有沿用 DocumentNumberPreviewCommitFix 作為 Baseline，亦未套用其完整包；Documents 的既有修正只作為實作參考，整合進本次選定來源並改善 Upload Transaction 邊界。原倉儲 UI、Page Tab、Location Filter、Bin Header、Sort／Paging 等完全保留。

## 修改摘要及各模組

| 模組 | Preview | 正式 Create |
| --- | --- | --- |
| Documents | 新 PreviewDocumentCodeAsync／舊 GenerateDocumentCodeAsync 相容委派均只讀 | 一律忽略 Candidate；在 Serializable 內 UPDLOCK/HOLDLOCK 鎖 Sequence，max(正式最大,CurrentNo)+1；保存 Sequence、主檔、初版、檔案關聯，最後 Commit |
| Product | 原分類 Prefix＋D5 演算法抽成共用只讀計算 | Auto 重新產號後原 Validation、Product、Default SKU、Profiles 一起保存；Manual 原 Unique Validation |
| Announcement | 原 Category_D5 演算法抽成共用只讀計算 | Auto 重新產號；Manual 原 Code；正式主檔和準備附件 ReferenceId 同一交易保存 |
| Asset／General Asset | 既有 Company／Category／Year／Month／Padding；只讀 max(正式最大,LastSequence)+1 | Auto 重新生成 AssetNo、原 ComputerName 規則；更新 Sequence 與 Asset Insert 同一次 SaveChanges、同一交易；Manual 原 Unique／Sequence 同步 |
| Bid Project | 原 B/D 最大流水查詢只讀 | 僅新 BIDDING Create 重新計算 yyBxxx，B/D 共用流水；主檔／狀態／成員同交易。Bid→Formal B改D沿用原流水不變 |

Preview 不新增／更新 Sequence、不 SaveChanges／Commit、不 Reservation。Documents 分類可用性驗證、SOPS 設定衝突檢查及已刪除 SOP／SOPS 號碼不可重用規則保留。編碼 Prefix／Year=0／D3、Product D5、Announcement D5、資產999上限、Bid999上限均未改格式。

歷史已消耗 CurrentNo／LastSequence 不重設；若已有空號，預覽可能仍跳過它。本次禁止新 Preview 消耗號碼，不清理舊 Sequence。

## Auto／Manual 區分

ProductEditViewModel、HomeAnnouncementEditViewModel、AssetEditDto 新增 `AutoNumber` 布林 **表單意圖**，預設 false，不寫入 Entity 或 DB。

- 取號成功：Hidden AutoNumber=true。正式 Create 依 DB 再產號，Posted Candidate 不作為正式號碼。
- 使用者在 Code Input 手動修改：input event 把 AutoNumber=false。Create 保留其合法人工 Code，原 Unique Validation 不變。
- 不按取號直接輸入：維持 Manual。
- Edit Service／Controller 不讀取此旗標來 Allocate，不重新取號。
- 資產 Copy 既有流程清除原 AssetNo，本次預設 Auto=true；人工改碼仍可切換 Manual。

旗標只表示使用者選擇模式，不是 Reservation、權限或正式碼的信任憑證。Auto 模式無論前端 Candidate 為何都讀 DB 重算；Manual 模式仍受後端 validation、唯一限制保護。不用字串看起來像系統格式來猜 Auto／Manual。

## Transaction／Isolation／Concurrency

Documents 使用原 Serializable，正式讀 Sequence 加 UPDLOCK/HOLDLOCK（既有 DocType／Year unique row 或缺列 key range）。CreateAsync 可自持交易，或參與 Controller 的 Serializable 外層交易；私有 Allocate 明確要求 Serializable。

Product／Announcement／Asset／Bid 的 max-based allocation 另使用共用 `NumberingCommitLock.AcquireAsync`：SQL Server 原生 sp_getapplock、Exclusive、LockOwner=Transaction，先取得鎖再讀 max，Commit／Rollback 自動釋放。全部使用 Serializable，不降低 Isolation。此鎖不建立資料表／欄位／序號保留記錄，不修改 Schema，未執行任何 SQL 工具。

為避免同一模組不同 Prefix／缺列 range 的鎖順序死結，本版鎖按模組序列化（Product、Announcement、共用 Asset、BidProject）；每個 scope 固定，SQL 參數化。鎖只在正式 Create 使用，Preview 不取得此鎖。等待超過15秒為一般交易錯誤，不占號；沒有把 Candidate Collision 推回使用者重新取號。

A／B 可預覽同一號；A 正式 Commit 後，B 等待完鎖、重讀 DB 取下一號。Unique Constraint／原 Unique Validation 仍保留作最後防護。

## Rollback／Storage Boundary

- Product：取得 transaction lock → Auto 計算（或 Manual）→ validation → Product／SKU／Profiles → Save／Commit。例外時 transaction Dispose 回滾；沒有獨立 Sequence Commit。
- Asset／General Asset：lock → Auto generate → validation → Sequence 更新／Asset Insert 同一次 Save → Commit。失敗明確 Rollback、Clear ChangeTracker，避免表單重繪的同一 Request 保存已回滾實體。未填購買日期用同一次捕捉的當日 Date 編號／同步 Year，不把日期補寫為購買日期。
- Documents：原權限／初版欄位驗證 → 既有 FileStorage Upload 準備 PRIVATE 檔案 → 開 DB transaction → 正式 Allocate＋Master → 原 Version Service 跳過第二次 Cloud Upload、建立初版 → AttachFile 接回正式 Version Reference／metadata → Commit。準備前失敗不產號；DB 或初版失敗 Sequence／Master／Version 回滾，呼叫既有 DeleteAsync 補償準備檔。
- Announcement：欄位／附件驗證 → 原 UploadAnnouncementFileAsync 準備附件 → 開短 DB transaction，Auto重算或Manual → 正式 Announcement／所有附件 ReferenceId 保存 → Commit；失敗回滾並刪除準備檔。附件實體路徑可能使用準備階段 Candidate Prefix，正式識別以 metadata 的 final announcement Id／頁面編號為準，不移動物件、不重新上傳。
- Bid Project：New BIDDING transaction → lock → B/D max＋1 → 原業務驗證／Entity／status／members。Controller 原 Agent workspace 正式化外層交易升為 Serializable；若該既有流程含外部轉檔，仍在原外層交易邊界，沒有擴張重做 Agent Storage；此項列 Follow-up。

外部 Storage 不屬 SQL Transaction；補償刪除若失敗，保留既有 FileMaster metadata 可追蹤，沒有新增 Cleanup 功能。正式 Number／Entity 不因附件準備失敗而部分提交。

Create 成功仍 Redirect 原正式 Details／既有 Entity Id，Details 從 DB 顯示 Final Number。沒有修改 Approval、Category、Permission、Version、Cloud Storage Service 或獨立自動取號模組。

## Localization

新增 SharedResource key `Numbering.PreviewHelp`（neutral／zh-TW／en-US），用於可手動編碼的頁面；Documents 使用 PreviewPlaceholder／PreviewHelp，成功文字明確為「已預覽候選編號，此號碼尚未保留」。原 KTUI Button／Input Addon／JS fetch 流程保留，只補 Hidden intent、成功設 Auto、人工輸入設 Manual。

## Static Check

Documents 6項、Product 4項、Announcement 4項、Asset 5項、Bid 4項共23項已以來源巡檢確認：Preview不寫Sequence、Auto Create重算、不信任候選、同一交易、Manual與Unique保留、SOP／B-D規則保留、Copy不沿用原AssetNo、Edit不重新取號。No DB Schema／Migration／Snapshot 異動。

資源 XML 可解析、Key不重複；修改後重新搜尋指定 Numbering 關鍵字並巡檢人工 Button／API，全專案 Audit 見 `658_R03_NumberingAuditSummary_20261012.md`。搜尋中的 SortOrder／RoundNo／VersionNo／BudgetVersion／附件序號等依規格排除。

**未 Build、Run、Runtime Test、測試、部署或執行 SQL。** C#／Razor 編譯與併發／Storage 操作仍由使用者 Visual Studio 驗收，不宣稱已 Build 通過。

## Phase2

PAY Potential Empty Number Risk、Receipt／ISO Concurrency Risk 已列入獨立 Audit，未修改。原自動 Numbering 參考模組（PR、Bin、Receive、Vendor Discovery、PO、PAY、Receipt、ISO、Budget）來源逐檔保持不變。沒有新增 Reservation Table、Temporary Number Table、Migration、TSQL 或調整 Snapshot。

沒有發現需要新增 Schema 的 Phase1 Blocking；Phase2 與 Bid Agent 外部轉檔長交易另案處理。歷史 Sequence 空號亦未處理。

## 修改檔案

1. CHANGELOG.md
2. Documentation/658_R03_NumberingAuditSummary_20261012.md
3. Documentation/658_R03_NumberingPolicyPhase1_20261012.md
4. GTec.Application/Documents/IInternalDocumentService.cs
5. GTec.Application/GeneralAssets/Dtos/AssetEditDto.cs
6. GTec.Infrastructure/Services/Common/NumberingCommitLock.cs
7. GTec.Infrastructure/Services/Documents/InternalDocumentService.cs
8. GTec.Infrastructure/Services/Documents/InternalDocumentVersionService.cs
9. GTec.Infrastructure/Services/GeneralAssets/AssetService.cs
10. GTec.Infrastructure/Services/GeneralAssets/GeneralAssetService.cs
11. GTec.Infrastructure/Services/Project/ProjectService.cs
12. GTec.Procurix.Web/Areas/Documents/Controllers/DocumentsController.cs
13. GTec.Procurix.Web/Areas/Documents/Views/Documents/_DocumentFormPartial.cshtml
14. GTec.Procurix.Web/Areas/GeneralAssets/Views/Assets/_AssetFormPartial.cshtml
15. GTec.Procurix.Web/Areas/GeneralAssets/Views/Assets/_AssetFormScriptsPartial.cshtml
16. GTec.Procurix.Web/Areas/GeneralAssets/Views/GeneralAssets/_AssetFormPartial.cshtml
17. GTec.Procurix.Web/Areas/GeneralAssets/Views/GeneralAssets/_AssetFormScriptsPartial.cshtml
18. GTec.Procurix.Web/Areas/Portal/Controllers/HomeAnnouncementsController.cs
19. GTec.Procurix.Web/Areas/Portal/Models/HomeAnnouncementViewModels.cs
20. GTec.Procurix.Web/Areas/Portal/Views/HomeAnnouncements/_HomeAnnouncementFormPartial.cshtml
21. GTec.Procurix.Web/Areas/Product/Controllers/ProductsController.cs
22. GTec.Procurix.Web/Areas/Product/Models/ProductViewModels.cs
23. GTec.Procurix.Web/Areas/Product/Views/Products/_Form.cshtml
24. GTec.Procurix.Web/Areas/Project/Controllers/ProjectsController.cs
25. GTec.Procurix.Web/Resources/SharedResource.en-US.resx
26. GTec.Procurix.Web/Resources/SharedResource.resx
27. GTec.Procurix.Web/Resources/SharedResource.zh-TW.resx

ChangedFiles 另含未改動的 VERSION=658，保留 Repository-relative Path，不 Flatten。

## 交付

- 658_R03_Test.Procurix_NumberingPolicyPhase1_20261012-1018.zip
- 658_R03_Test.Procurix_NumberingPolicyPhase1_ChangedFiles_20261012-1018.zip

1018 為本次使用者確認 Baseline 的台灣時間標記；主名稱相同，只差 _ChangedFiles。完整包保留 ThemeReference／vendor／media、完整 Source／Razor／JS／CSS／RESX、既有 Migration／Snapshot、Documentation／scripts／必要 TSQL；排除 git／vs／bin／obj／LocalStorage／Runtime Cache Log，不做專案 Cleanup。

Phase1 完成後停止，等待使用者 Visual Studio 驗收，不開始 Phase2 或 659。
