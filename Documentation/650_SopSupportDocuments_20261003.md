# 650 SOP 配套文件交付說明

唯一 Baseline：649 完整包。資料依據：本次 `results(6).zip` 的必要資料表資料，以及相符的 649 Entity／EF Configuration。匯出為無欄名的資料列，沒有 DDL；Production SQL 會先檢查必要資料表、欄位、Identity、既有 FK／Unique Index，再異動。最新匯出中 SOP_ROOT 為 Id 21／SortOrder 60，IDOC_SOP CurrentNo 0；SQL 不硬編這些 Id，也不更改這些設定。

## 完成內容

| 項目 | 實作 |
|---|---|
| 文件類型 | `SOP_SUPPORT`，納入既有 InternalDocument 類型、分類驗證及維護範圍；既有角色／Policy 不擴權。 |
| 根分類 | `SOP_SUPPORT_ROOT`／SOP 配套文件，Parent NULL、啟用、CategoryLevel 1，排序為現有 SOP_ROOT SortOrder + 1；插入位衝突時停止，不移動其他分類。 |
| Sidebar | 資料庫根分類形成「標準作業程序」摺疊群組，下列「SOP 主文件」「SOP 配套文件」，沿用 KT Menu；目前根分類高亮及展開。 |
| 子類型 | `cmn.CodeList` 的 `SOP_SUPPORT_TYPE`，只新增 `COMIC_MANUAL`／漫畫教學手冊；使用既有 Localization Lookup 讀取翻譯，未來加 CodeList 資料即可增加選項。 |
| 編號 | `SOPS-001`，`com.NumberingSequence.DocType=IDOC_SOP_SUPPORT`，Prefix SOPS、Year 0、Padding 3。新設定 CurrentNo 0；不建立文件、不占用 SOPS-001，不重設其他流水。既有自動取號及唯一性檢查沿用；修訂不得更改配套編號或類型，軟刪編號也不重用。 |
| 主 SOP 關聯 | 沿用 `ParentInternalDocumentId`，一主多配套；新增／改綁只接受啟用、未刪除且 Draft／Published 的 SOP，不接受自己、配套、表單、其他類型或 Archived SOP。 |
| 主 SOP 歷史狀態 | 同一既有關聯可保留 Archived／Inactive／Soft Deleted SOP，顯示原主文件狀態；不自動傳播生命週期、不 Cascade Delete。管理者可改綁有效 SOP，不能清空 Parent。 |
| 配套類型儲存 | 新增 Master 的 nullable `SupportTypeCode nvarchar(50)`；只有 SOP_SUPPORT 存值且必填，其他類型 NULL。 |
| 適用版本 | 新增 Version 的 nullable `ApplicableParentVersionId int`，自參照版本 FK、NO ACTION、Index；只接受目前 Parent 的未刪除 Draft／Published 版本，既有 Archived 關聯可保留。每一配套版本各自選填，不存在 Master。 |
| 改綁處理 | 改綁時清除該配套所有版本原 ApplicableParentVersionId，保留附件與 VersionNo；父關聯、排序及清除動作與 Audit Log 一起保存，不自動建立版本。可在版本編輯中重新選適用版本。 |
| 排序 | 沿用 Master.SortOrder；新增排在相同 Parent 的最後一筆 + 10。主 SOP 區塊可單獨調整排序；不改編號／Status／Version，不建立排序關聯表。 |
| 主 SOP 明細 | 只新增配套文件區塊與快速新增入口；列出配套編號、名稱、類型、目前／適用版本、狀態、發布日期、排序及操作。沒有重構主 SOP 核心。 |
| 配套新增／編輯 | 使用原公司文件頁，動態顯示主 SOP／配套類型及內嵌版本的適用 SOP 版本；第一階段由啟用 CodeList 選項預設 COMIC_MANUAL。主 SOP 快速新增帶入 Parent。 |
| 配套清單 | 沿用既有 Data Table，新增主 SOP／SupportType／Status 篩選，保留編號名稱關鍵字；配套清單加類型、主 SOP、適用版本欄位，分頁及排序保留篩選值。 |
| 配套明細／歷史 | 原明細及版本功能沿用，新增配套資訊、主 SOP 狀態與有權限時的返回連結；目前版本及歷史顯示適用 SOP 版本，使用既有 Storage、Download 與 Viewer。 |
| 版本落差 | Current 配套適用版本與主 SOP CurrentVersionId 不同時顯示「需確認」；僅衍生提示，不改資料／狀態、不通知、不建待辦、不限制下載。NULL 適用版本不視為落差。 |
| PWA | 保留既有動態根分類、搜尋、附件操作，新增只讀 SOP／配套明細與關聯摘要、主文件連結、目前／適用版本、Status；不提供新增、改綁、排序或版本管理。 |
| 權限 | 關聯區塊逐份檢查配套 CanView；返回 Parent 另查 Parent CanView；下載／預覽沿用原 Policy 與該文件 CanDownload，沒有權限繼承。既有 AccessService 與角色框架未重写。 |
| 歷史附件預覽 | PWA Attachments 既有授權查詢僅對 SOP_SUPPORT 接受未刪除的歷史版本；原主 SOP／其他類型條件保持不變，不重做 Viewer 或 Storage。 |
| Audit | 使用既有 IAuditLogService，記錄 Parent／SortOrder 舊新值、改綁清除及版本適用值舊新值、TargetId、ActorUserId／UserName、UTC 時間；支援改綁與版本寫入序列化交易。 |
| Localization | 固定文字提供 fallback／zh-TW／en-US；COMIC_MANUAL Name 由 cmn.CodeListTranslation 提供中英文。 |

## Schema 與 Migration

只新增兩個 nullable 欄位：

- `doc.InternalDocumentMaster.SupportTypeCode`：nvarchar(50)。
- `doc.InternalDocumentVersion.ApplicableParentVersionId`：int，FK → 同表 Id，NO ACTION；`IX_InternalDocumentVersion_ApplicableParentVersionId`。

`ParentInternalDocumentId` 與 `SortOrder` 直接沿用。既有 DocumentCode Unique Index 與 Parent FK 先檢查，沒有重建。沒有建立任何配套 Master／Version／Relation／Audit／Storage／Permission 平行表。

Migration：`20261003140000_SopSupportDocuments650`。沿用既有 646／648 手寫 Migration Pattern，嵌入同一份 Production SQL；不使用 Build 或自動 scaffold。Down 會明確要求人工審核，避免丟失配套關聯、歷史及流水。

## 650 SQL 修正

先前 SQL 將實際 `CategoryLevel` 誤寫為 `Level`，造成訊息 207。已修正分類一致性檢查與 INSERT 欄位，並補上 CategoryLevel 的前置結構檢查。版本仍為 650，SQL、Migration 內嵌內容、完整包及異動包同步更新。

請重新執行本次修正版完整 Production SQL，不需手動插入分類或重新執行 649。腳本依既有資料冪等檢查，不會重設流水。

## 650 DTO 編譯修正

補回 649 原有 `InternalDocumentEditDto.SortOrder` 的 int 屬性。先前整理清單 DTO 時誤刪編輯 DTO 的同名屬性，導致 InternalDocumentService／SopSupport 的 CS0117／CS1061，進而造成 Web 的 CS0006。清單 DTO 的 SortOrder 保留；明細 DTO 沿用繼承，編輯 DTO 獨立保留自己的 SortOrder。

此修正不變更 DB／SQL，已同步完整包與 ChangedFiles，版本仍為 650。若已成功執行 CategoryLevel 修正版 SQL，不需再執行 SQL。

## 正式區執行順序

1. 使用已完成的 649 正式區及應用程式作為升級基礎。
2. 執行 **唯一一份** `650_SopSupportDocuments_Production.sql`。
3. SQL 成功完成後，部署完整包或將 ChangedFiles 以 Repository 相對路徑覆蓋到 649，確認 VERSION=650。
4. 重啟應用程式後使用新入口。沒有另外一份需要先執行的分類 SQL，也不需要重新執行 649 SQL。

若依既有程序執行 EF Migration，650 Migration 內嵌相同腳本：SQL／Migration 先後執行皆為冪等，不新增第二筆設定、不重設 CurrentNo。直接執行 Production SQL 不會替 EF 寫 Migration History；後续 EF 仍會依自身 History 決定是否執行，內嵌腳本可再次執行。

SQL 具備部署鎖、TRY／CATCH、交易、Rollback、Schema-qualified 名稱、Identity 新增、衝突 THROW。Post-check 回傳分類、CodeList／翻譯、Sequence、Schema、FK／Index，以及錯誤 Parent、缺類型／Parent、適用版本錯誤與保留歷史 Parent 狀態。尚無 SOP_SUPPORT 時異常檢查為 0 筆屬正常。最後歷史 Parent 狀態清單為資訊提示，Archived／Inactive／Soft Deleted 的既有關聯本身不是錯誤。

## 驗證範圍

已做靜態檢查：異動 C# 語法解析、資源與 csproj XML 解析、新 Localization key 唯一性及兩語言一致、T-SQL 靜態解析、服務／DTO／Route／既有 Policy 對照、Repository 相對路徑與 ZIP Root／VERSION／異動內容比對。

依要求**未執行 Build、Razor 編譯、單元／整合／UI／PWA 功能測試、EF Migration、資料庫 SQL 實際執行或正式區部署**。靜態解析不等同編譯或 SQL Server 執行驗證；實际数据库关键结构差异将由 SQL 前置检查明确停止。649 既有存取權限判斷與附件操作機制直接沿用，沒有另做權限框架。

## 新增檔案

- `Documentation/650_SopSupportDocuments_20261003.md`
- `GTec.Infrastructure/Migrations/20261003140000_SopSupportDocuments650.cs`
- `GTec.Infrastructure/Services/Documents/InternalDocumentService.SopSupport.cs`
- `GTec.Infrastructure/Sql/650_SopSupportDocuments_Production.sql`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/_SopSupportMetadata.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/_SopSupportPanel.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Views/CompanyDocuments/Details.cshtml`

## 修改檔案

- `GTec.Application/Documents/Dtos/InternalDocumentDtos.cs`
- `GTec.Application/Documents/Dtos/InternalDocumentVersionDtos.cs`
- `GTec.Application/Documents/IInternalDocumentService.cs`
- `GTec.Application/Documents/InternalDocumentConstants.cs`
- `GTec.Domain/Entities/InternalDocumentMaster.cs`
- `GTec.Domain/Entities/InternalDocumentVersion.cs`
- `GTec.Infrastructure/GTec.Infrastructure.csproj`
- `GTec.Infrastructure/Persistence/Configurations/InternalDocumentMasterConfiguration.cs`
- `GTec.Infrastructure/Persistence/Configurations/InternalDocumentVersionConfiguration.cs`
- `GTec.Infrastructure/Services/Documents/InternalDocumentService.cs`
- `GTec.Infrastructure/Services/Documents/InternalDocumentVersionService.cs`
- `GTec.Procurix.Web/Areas/Documents/Controllers/DocumentVersionsController.cs`
- `GTec.Procurix.Web/Areas/Documents/Controllers/DocumentsController.cs`
- `GTec.Procurix.Web/Areas/Documents/Views/DocumentVersions/Details.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/DocumentVersions/Index.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/DocumentVersions/_VersionFormPartial.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Details.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Index.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/_DocumentFormPartial.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Controllers/AttachmentsController.cs`
- `GTec.Procurix.Web/Areas/Pwa/Controllers/CompanyDocumentsController.cs`
- `GTec.Procurix.Web/Areas/Pwa/Views/CompanyDocuments/_DocumentItems.cshtml`
- `GTec.Procurix.Web/Localization/InternalDocumentDisplay.cs`
- `GTec.Procurix.Web/Resources/SharedResource.en-US.resx`
- `GTec.Procurix.Web/Resources/SharedResource.resx`
- `GTec.Procurix.Web/Resources/SharedResource.zh-TW.resx`
- `GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml`
- `VERSION`

## 新增 Localization Keys

- `Documents.Type.SOP_SUPPORT`
- `Documents.SopSupport.Main`
- `Documents.SopSupport.Parent`
- `Documents.SopSupport.Type`
- `Documents.SopSupport.Applicable`
- `Documents.SopSupport.ParentCurrent`
- `Documents.SopSupport.NeedsReview`
- `Documents.SopSupport.Add`
- `Documents.SopSupport.Back`
- `Documents.SopSupport.Sort`
- `Documents.SopSupport.Document`
- `Documents.SopSupport.Current`
- `Documents.SopSupport.Status`
- `Documents.SopSupport.Status.Draft`
- `Documents.SopSupport.Status.Published`
- `Documents.SopSupport.Status.Archived`
- `Documents.SopSupport.Parent.Deleted`
- `Documents.SopSupport.Parent.Inactive`
- `Documents.SopSupport.Parent.Archived`
- `Documents.SopSupport.PublishDate`
- `Documents.SopSupport.Actions`
- `Documents.SopSupport.View`
- `Documents.SopSupport.History`
- `Documents.SopSupport.Download`
- `Documents.SopSupport.Preview`
- `Documents.SopSupport.ComicManual`
- `Documents.SopSupport.SequenceConflict`
- `Documents.SopSupport.InvalidCode`
- `Documents.SopSupport.ImmutableCode`
- `Documents.SopSupport.RequiredType`
- `Documents.SopSupport.RequiredParent`
- `Documents.SopSupport.InvalidParent`
- `Documents.SopSupport.InvalidApplicableVersion`

## 封裝

- 完整包：`650Test.Procurix_SopSupportDocuments_From649_20261003.zip`。
- 異動包：`650Test.Procurix_SopSupportDocuments_ChangedFiles_From649_20261003.zip`。
- 兩包 Root 均有 `VERSION`，內容為 `650`。
- ChangedFiles Root：`VERSION`、`GTec.Application/`、`GTec.Domain/`、`GTec.Infrastructure/`、`GTec.Procurix.Web/`、`Documentation/`。
- 只含相對 649 的新增／修改檔，保留 Repository 路徑，不攤平；Migration／SQL 在 GTec.Infrastructure 原路徑，說明在 Documentation。
- SQL 與說明也單獨交付，內容與 ZIP 內相同。
