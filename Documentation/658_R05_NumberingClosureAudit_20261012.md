# 658 R05 Numbering Closure Audit — 2026-10-12

VERSION：658；REVISION：R05。本次僅更正前次 Closure 包重複版號，盤點結論及功能邏輯保持不變。延續已交付 R03 工作樹，逐檔核對與 R03 完整包一致後才開始。
R03 Build 已由使用者確認通過，功能驗收曾發現問題；R05 僅做靜態核對，尚待使用者 Visual Studio Build／Run／Test。沒有執行 SQL。

## 五組人工取號

| 模組 | Number Format | Preview | Sequence Storage | Allocation Timing | Transaction | Risk | R05 處理 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Documents | HR-REG／FIN-POL／PPT／FRM-category／GEN／SOP／SOPS + D3；Year=0 | 新只讀 Preview | com.NumberingSequence (DocType,Year)；最大正式號 | 正式 Create 重算 | Serializable＋UPDLOCK/HOLDLOCK；Sequence、主檔、初版同交易 | 歷史虛高由 R05 Reconciliation SQL 修正，尚未執行；外部檔案補償可能失敗 | 保留 R03，未重寫 |
| Product | CategoryCode-D5 | 原只讀計算共用 | ProductCode 最大值，無新增 Sequence | Auto Create 重算；Manual 唯一驗證 | Serializable＋Transaction app lock，Product／SKU／Profiles 一起保存 | 非本流程的手動 Edit／外部 DB 寫入仍受既有唯一保護 | 保留 R03，未重寫 |
| Announcement | CategoryCode_D5 | 原只讀計算共用 | AnnouncementCode 最大值 | Auto Create 重算；Manual 保留 | Serializable＋Transaction app lock；主檔／附件關聯同交易 | 上傳準備檔案在號碼交易外，清理失敗保留 metadata；實體路徑可採準備階段候選碼，正式關聯以 Id 為準 | 保留 R03，未重寫 |
| Asset (IT) | Company-Category-YYMonthCode-D3 | 只讀 max(正式最大,LastSequence)+1 | AssetNumberSequence (Company,Category,Year)＋Assets | Auto Create 重算；Manual 保留 | Serializable＋Asset 共用 Transaction app lock；Sequence＋Insert 一次 Save | 未填日期仍用當日編號、不補寫購買日期；上限999 | 保留 R03，未重寫 |
| General Asset | 同既有 Company／Category／年月規則 | 同上 | 同上 | 同上 | 與 IT 共用同一鎖，避免兩入口競爭 | 上限999、手動號仍 Unique Validation | 保留 R03，未重寫 |
| Bid Project | yyBxxx；B/D 共用最大流水 | 原 GetNextBidProjectNoAsync 只讀 | Projects 的 B/D 共用最大值 | 新 BIDDING Create 重算 | Serializable＋Transaction app lock；主檔／status／members 同交易 | 原 Agent workspace 正式化外層交易可能含外部檔案轉移，保持既有流程並列 Follow-up | 保留 R03，未重寫 |
| Purchase Request | PR-accountingCode-yyyyMMdd-D3，全公司每日共用 | 無人工取號 Button | 當日正式 RequestNo 最大值 | Create／Clone 內計算 | PurchaseRequestService Serializable＋Insert＋Commit | 有 Serializable；並行壓力／死結重試尚待操作驗證 | 只 Audit |
| Warehouse Bin | BIN-D4；Year=0 | 無人工取號 Button | INV_BIN NumberingSequence | CreateAsync 內遞增 | Serializable＋UPDLOCK/HOLDLOCK、Bin／Movement／Audit 同交易 | 已符合基本 Closure | 只 Audit |
| Capture Formal Receive | Prefix-Padding（INV_RECEIVE） | 無人工取號 Button | NumberingSequence | Receive posting 同交易內 | 現有正式 Transaction＋sequence update lock | 已有完整 Posting 邊界 | 只 Audit |
| Vendor Discovery | AGV-yyMMdd-D3 | 無人工取號 Button | 正式 SearchNo 最大值 | CreateDraftAsync | Serializable＋Insert＋Commit | 日期使用既有 Now／UTC 混用，併發／跨日另驗證 | 只 Audit |
| Purchase Order | PO-yyMMdd-D3 | 無人工取號 Button | 日內 PONo 最大值 | ProcurementCasesController 轉單 | Serializable，分供應商建單同交易 | 仍需 Phase2 檢查全部入口是否一致；未 Runtime Verify | 只 Audit |
| PAY | PAY-yyMMdd-D3 | 無人工取號 Button | DailyNumberingSequence；採購／電子請款共用 | NextAsync 自行提交，Caller 再 Insert | generator Serializable Commit；Entity Insert 在外 | **Potential Empty Number Risk**；新增失敗已消耗號碼 | 只 Audit，Phase 2 |
| Receipt | RCV-yyMMdd-D3 | 無人工取號 Button | ReceiptNo Max+1 | 收貨時計算 | 所查 ReceivePurchaseOrder 路徑未見 Serializable／Update Lock 對號碼保護 | **Concurrency Risk**；Phase2 補原子交易與鎖 | 只 Audit，Phase 2 |
| ISO Record | FormCode-FormName-Reference-yyyyMMdd-D3 | 無人工取號 Button | SourceDocument／Reference／Date 的 SequenceNo Max+1 | Normalize 時在 BeginTransaction 前計算 | 後續才開 default Transaction | **Concurrency Risk**；唯一檢查與計算都在交易前 | 只 Audit，Phase 2 |
| Project Budget | Manual BudgetNo；Clone 使用既有版本尾碼 | 無人工取號 Button | BudgetVersion 最大值屬版本，不是本次 Entity Number Sequence | Manual Create／Clone 版本流程 | 未見 Number Allocate 專屬交易 | VersionNo／BudgetVersion 排除本次，不改人工 BudgetNo／業務版本 | 只 Audit |


Documents GenerateDocumentCodeAsync 相容入口轉呼叫 PreviewDocumentCodeAsync，allocate=false 不追蹤、不寫序列。
AllocateDocumentCodeAsync 僅允許 Serializable Create 交易；先鎖 com.NumberingSequence，再讀主檔最大流水。
CreateAsync 覆寫 Candidate，序列與主檔由同一次 SaveChanges 寫入；Controller 初版／附件關聯加入同一外層交易，完成後 Commit。
Product／Announcement 的 AutoNumber 在 Create 鎖內重算，Manual Code 原有唯一驗證保留。
Asset／GeneralAsset 共用 Asset transaction app lock，Auto Create 重算後驗證，序列與 Insert 同次 Save；失敗 Rollback。
Bid 的新 BIDDING Create 在 Serializable＋app lock 內重算；GetNextBidProjectNoAsync 只讀 B/D 共用最大流水；轉正式仍保留原流水。
這些業務程式與 R03 byte-for-byte 相同，R05 未重新設計。併發正確性為靜態設計核對，未宣稱已做併發執行測試。

## 最新 DB 實際資料盤點

來源：2026-10-12 提供的 results.zip 與 results(1).zip。兩包檔案內容相同，使用其中的 com.NumberingSequence.txt、doc.InternalDocumentMaster.txt、doc.InternalDocumentCategory.txt、asset.AssetNumberSequence.txt、asset.Asset.txt、org.Company.txt、cmn.CodeList.txt。
這是實際資料匯出，不是只憑 Model 推算資料。現有 table／column 對照沿用 Infrastructure Configuration；未修改 Schema。

| Sequence | DocumentType | Prefix 規則 | CurrentNo | 正式最大流水 | ExpectedCurrentNo | 判定 |
| --- | --- | --- | ---: | ---: | ---: | --- |
| IDOC_REG | REGULATION | HR-REG | 4 | 2 | 2 | 虛高，需 4→2 |
| IDOC_FIN_POLICY | FINANCE_POLICY | FIN-POL | 1 | 1 | 1 | 一致 |
| IDOC_PPT | PRESENTATION | PPT | 1 | 1 | 1 | 一致 |
| IDOC_FORM | FORM | FRM-category，共用單一流水 | 12 | 12 | 12 | 一致 |
| IDOC_GEN | GENERAL | GEN | 2 | 2 | 2 | 一致 |
| IDOC_SOP | SOP | SOP | 2 | 0 | 0 | 虛高，需 2→0 |
| IDOC_SOP_SUPPORT | SOP_SUPPORT | SOPS | 0 | 0 | 0 | 一致 |

匯出共 13 筆文件主檔；PRESENTATION 1、FORM 8、FINANCE_POLICY 1、GENERAL 2、REGULATION 1；SOP／SOP_SUPPORT 皆 0。
REGULATION 正式號 HR-REG-002，不歸零，而回到 2。SOP 現在預覽 SOP-003 是 max(舊 CurrentNo=2,正式最大=0)+1 的結果，並不表示新 Preview 仍占號。
完成 reconciliation 後、若無其他正式新增，SOP 下次候選為 SOP-001；REG 為 HR-REG-003。未執行前狀態不會自行改變。
SOP／SOPS 的 soft-deleted 主檔也計入，避免重用已發出號碼。其他五類依目前 allocator 的 DeletedAt IS NULL 規則。
Versions、CurrentVersionNo、Revision 不參與任何文件序列最大值；SOPS 不混入 SOP。
FORM 目前序列 Prefix 是 FRM-FORM-ROOT，但正式文件含 FRM-HR、FRM-ADM、FRM-FORM-ROOT 的歷史分類碼。
現有 category code 正規化為移除 _FORM/-FORM、ADMIN→ADM、非英數轉 '-'、長度最多12；FORM 共用 IDOC_FORM，不依分類另開序列。
Reconciliation 接受上述既有 FRM-* 正式碼並取最後流水；不因目前分類名稱與舊 Prefix 不同而遺漏歷史正式碼。

## Reconciliation SQL

GTec.Infrastructure/Sql/658_R05_DocumentsNumberingSequence_Reconciliation_20261012.sql。
只處理七個 IDOC_* 的 Year=0 existing rows；INV_BIN、INV_RECEIVE、DailyNumberingSequence、AssetNumberSequence 不修改。
Before／Audit／FormalCodeEvidence／After 都會輸出 DB_NAME()；執行時動態重算，雙向同步偏高／偏低 counter，只改不同值與 UpdatedAt。
以 sequence-before-master 的 UPDLOCK/HOLDLOCK 保護同一交易內讀取與更新，與正式 Create 的鎖定順序一致。
缺少序列、非法數字、不可辨識 prefix、負 counter、不符 D3／Active 設定則列 BLOCK 並 THROW；TRY/CATCH rollback 全批。
不新增 missing row、不改 prefix/padding/year，不修改主檔。不硬編碼 4→2 或 2→0，因此其他資料庫必須以當下資料為準，可重跑。
SQL 屬資料修復 Query，非 Schema Query、非 Seed Query，本次沒有 Schema／Seed 檔案。

## Asset counter audit：不回退

| CompanyId | CategoryId / Code | Year | LastSequence | 正式碼最大 | 正式碼筆數 | 判定 |
| ---: | --- | ---: | ---: | ---: | ---: | --- |
| 1 | 120 / NOTEBOOK | 2025 | 18 | 18 | 18 | 一致 |
| 1 | 120 / NOTEBOOK | 2026 | 17 | 17 | 17 | 一致 |
| 1 | 121 / DESKTOP | 2025 | 2 | 2 | 2 | 一致 |
| 1 | 121 / DESKTOP | 2026 | 12 | 12 | 11 | 最大值一致，筆數不等於流水 |
| 1 | 122 / MONITOR | 2025 | 22 | 21 | 21 | 虛高1；原因無法證實，不回退 |
| 1 | 122 / MONITOR | 2026 | 21 | 21 | 20 | 最大值一致，筆數不等於流水 |
| 1 | 125 / NETWORK | 2026 | 1 | 0 | 0 | counter有值、無匹配正式碼；不回退 |

正式最大值依 CompanyId＋CategoryId＋既有 GTC-category-YY[A-L]-D3 格式，跨月份使用同一年度流水，與現有 allocator 範圍一致。
取號前綴來自 org.Company／cmn.CodeList 與 AssetNumberingRules；資料盤點沒有證據區分舊 Preview、移除或人工維護造成的差額。
Product／Announcement／Bid 直接取正式 Entity Max，沒有 NumberingSequence Table，不新增統一序列表。

## Announcement 附件閉環

實際位置：GTec.Procurix.Web/Areas/Portal/Controllers/HomeAnnouncementsController.cs：Create、UploadAnnouncementFileAsync、BuildAnnouncementAttachmentPrefix、Download、ApplyAttachmentChangesAsync；
GTec.Infrastructure/Services/Storage/FileStorageAppService.cs：UploadAsync／DownloadAsync／DeleteAsync／CreateDownloadLog；
GTec.Procurix.Web/Controllers/HomeController.cs；Areas/Pwa/Controllers/HomeController.cs、AttachmentsController.cs。

| 檢查 | 實際依據 | 結論 |
| --- | --- | --- |
| 正式 Entity 關聯 | Create 在最終 Id 產生後改 FileMaster.ReferenceId=announcement.Id.ToString()，同交易 Save/Commit | 正確 |
| Web/PWA 清單與授權 | ModuleCode=HOME、ReferenceType=HOME_ANNOUNCEMENT、FileCategory、ReferenceId；PWA 再查正式公告發布狀態 | 不依 Candidate path |
| 下載 | Controller 找 FileMasterId，storage 用已保存 ObjectName | 不按 Final Code 重建路徑 |
| 替換／刪除 | 先按正式 ReferenceId 驗證附件歸屬，再 DeleteAsync(existing.ObjectName) | 正確 |
| 失敗補償 Cleanup | prepared FileUploadResultDto.ObjectName；刪除失敗保留 metadata／log | 不重新推導 Prefix |
| Audit | FileDownloadLog 保存 FileMasterId＋ObjectName，metadata保存正式 ReferenceId | 可以追溯 |

準備上傳的 home/announcements/<candidate>/ 技術資料夾可與最終 AnnouncementCode 不同，但正式關聯與讀寫依上述實際 ObjectName／Id。
全 Solution 未找到用 Final Code 重新推導此公告附件路徑的 cleanup 規則。現有清理仍可能失敗並留下檔案，這是既有補償限制，未做 Runtime 測試。
本次不搬檔、不改 Storage Architecture、不改附件 Permission。

## 最後全 Solution 掃描

Owned GTec.* C#／Razor／JS；排除 Migrations、vendor/media、bin/obj 與 ThemeReference。以下為 literal occurrences／命中檔案數，不代表人工功能數。

| Keyword | Occurrences | Files |
| --- | ---: | ---: |
| `GenerateNumber` | 14 | 10 |
| `GenerateCode` | 2 | 2 |
| `GetNext` | 19 | 10 |
| `NextAsync` | 12 | 8 |
| `NumberingSequence` | 28 | 9 |
| `DailyNumberingSequence` | 10 | 4 |
| `CurrentNo` | 19 | 8 |
| `LastSequence` | 12 | 5 |
| `SequenceNo` | 54 | 21 |
| `DocumentCode` | 308 | 73 |
| `ProductCode` | 98 | 22 |
| `AnnouncementCode` | 64 | 9 |
| `AssetNo` | 259 | 66 |
| `ProjectNo` | 618 | 171 |
| `Serializable` | 69 | 27 |
| `UPDLOCK` | 11 | 7 |
| `HOLDLOCK` | 11 | 7 |
| `sp_getapplock` | 3 | 3 |

人工 API：Documents/GenerateNumber、Products/GenerateProductCode、HomeAnnouncements/GenerateCode、Assets/GenerateNumber、GeneralAssets/GenerateNumber、Projects/GetNextBidProjectNo。
服務相容入口一併查核，IT／GeneralAsset 是同一組兩入口。未發現第六組需定義的新人工「取號」流程。
Copy／Edit／修訂／Bid→Formal 維持 R03 規則。BIN lookup 是查詢，BudgetVersion／RoundNo 等業務版本不當成文件取號。

## Phase 2 Remaining Risk List（只 Audit）

1. PAY：GTec.Procurix.Web/Infrastructure/Numbering/DailyDocumentNumberGenerator.cs NextAsync 仍自行 Serializable Save/Commit；採購／ElectronicForms caller 再建立正式請款。Potential Empty Number Risk。
2. Receipt：Areas/Procurement/Controllers/ProcurementCasesController.cs ReceivePurchaseOrder 仍採當日 Max+1，未見同等 Serializable／UPDLOCK／HOLDLOCK／Unique Retry 對號碼保護。Concurrency Risk。
3. ISO：GTec.Infrastructure/Services/Iso/IsoRecordArchiveService.cs NormalizeModelAsync 在 BeginTransaction 前計算 Max+1。Concurrency Risk。
4. PR／WarehouseBin／FormalReceive／VendorDiscovery／PO 已有各自正式交易；完整併發與跨日驗收仍待另案。VendorDiscovery 既有日期來源差異保留。
5. Bid Agent formalization 原流程可能含外部檔案轉移，交易耗時仍為 follow-up；本次不重設流程。
6. ProjectBudget 人工 BudgetNo、版本／Clone 尾碼維持，未新增統一 Counter。

上述檔案與 R03 相同，Phase 2 未開始。沒有新增 DB 欄位／Migration／Snapshot，SQL 未執行。
