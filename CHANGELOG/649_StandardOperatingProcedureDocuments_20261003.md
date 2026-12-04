# 649 公司文件中心：標準作業程序

唯一 Baseline：使用者提供的 648Test.Procurix_GlobalLocalizationFramework_From647_20261003.zip。
資料參照：使用者提供的 results.zip（資料列匯出，非完整 DDL），對照既有 Entity、EF Configuration 與公司文件建表 SQL；正式 SQL 加入必要 schema guard。
VERSION：649。

## 完成項目

- 增加 SOP 文件類型、中文顯示名稱、doc_sop 相容映射；公司文件與分類服務沿用共用 DocumentTypes 驗證。
- 新增 SOP_ROOT 根分類資料 Query。ParentCategoryId=NULL、CategoryLevel=1、IsActive=1，建立時排序 MAX(現有未刪除根分類 SortOrder)+10；依附件現況為 60。Id 使用既有 IDENTITY，不硬編。
- 原動態 Site Sidebar／Page Navigator、清單、分類選項、新增／編輯、明細及 PWA 根分類卡片與篩選直接使用新增根分類；不另建 SOP 頁面或導覽框架。
- SOP 取號共用 IDOC_SOP，前綴 SOP、Year=0、三位數（超過 999 延伸位數），沿用 Serializable transaction、現存編號最大值及 NumberingSequence；保留其他類型行為。
- 整版 SQL 只在不存在時新增 CurrentNo=0 的 SOP 序列規則；不取號、不建立 SOP-001 文件，不更新任何既有序列。
- SOP 存檔檢查 SOP-001 格式與正流水號。重複編號檢查沿用既有機制，SOP 同時排除已軟刪除文件編號的重用；原 DocumentCode 唯一索引不變。
- SOP 編輯沿用原編號與類型：編號唯讀、類型選項固定，服務端同樣阻止變更；版本修訂新增到原文件主檔。
- 原 InternalDocumentMaster／InternalDocumentVersion 管理版本號、發布／生效日期、異動摘要與版本附件；保留歷史版本查看／下載、Draft／Published／Archived 與使用者手動版本號，僅沿用原建議版本號能力。
- 補上編輯目前 SOP 版本號／日期時，同步主檔 CurrentVersionNo／CurrentPublishDate／CurrentEffectiveDate，供清單及明細顯示。設定目前版本仍沿用既有 SetCurrentAsync。
- 附件沿用 FileStorageAppService GUID 檔名與每筆版本的 FileMasterId、documents/internal/sop 儲存前綴；新增版本不覆寫舊版本檔案，保留原置換檔案與相關紀錄功能。
- 存取、下載、版本管理 Authorization Policy 及角色範圍不變。管理 SOP 依既有不限類型管理範圍（SYSTEM_ADMINISTRATOR／Admin）且需相應功能 Policy；人事／財務限定編輯者未擴權。
- 接入 648 SharedResource，新增 zh-TW／en-US 類型、SOP 編號說明與驗證訊息；Web 使用共用 ILocalizedMessages 顯示新的穩定錯誤 Key。SOP_ROOT 顯示翻譯只套用原中文標準名稱，保留自訂分類名稱及穩定 Code。
- 不新增資料表，不改既有 DB schema，不另建版本機制；以明確的 data-only SQL 更新分類及序列設定，不重播 EF 歷史 migrations。

## 執行順序

1. 在完成 648 的目標資料庫執行 `20261003_061824_649_StandardOperatingProcedureDocuments.sql`，看到 `649 SOP COMMITTED` 後部署 649 完整包或解壓覆蓋 ChangedFiles 包。
2. 若只要先加入類別，可先執行 `20261003_061823_649_AddStandardOperatingProcedureCategory.sql`；成功會顯示 `649 CATEGORY COMMITTED` 並 SELECT 分類資料。之後仍可執行整版 SQL，分類不重複新增；反向執行順序亦相容。
3. SQL 使用同一交易鎖、TRY/CATCH、transaction、必要 schema guard。停用／軟刪除／重複根分類、名稱／類型／層級／排序衝突或不合規序列，SELECT／THROW 51649 回報，不直接覆寫。
4. 已存在的 SOP_ROOT 須仍排在其他現有根分類後；若之後另增排序更後面的根分類，重跑本版 Query 會回報排序衝突，不偷偷移動分類。
5. 資料庫 Query 不建立文件、不上傳附件；部署後由具備原管理權限的使用者在 SOP 分類新增文件、取號並管理版本。

## 未執行驗證

依指示未 Build、未啟動應用程式、未連線資料庫、未執行 T-SQL 或實際功能測試。
已完成必要檔案靜態檢閱、SQL 語法解析、資源 XML／Key 一致性、648 相對異動及 ZIP 路徑／VERSION 核對；這不等同於 SQL Server 或應用程式實測。

## 修改檔案

- `GTec.Application/Documents/InternalDocumentConstants.cs`
- `GTec.Infrastructure/Services/Documents/InternalDocumentService.cs`
- `GTec.Infrastructure/Services/Documents/InternalDocumentVersionService.cs`
- `GTec.Procurix.Web/Areas/Documents/Controllers/DocumentsController.cs`
- `GTec.Procurix.Web/Areas/Documents/Views/Categories/Delete.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Categories/Details.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Categories/Index.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Categories/_CategoryFormPartial.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Categories/_CategoryReadonlyPartial.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Create.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Delete.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Edit.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/Index.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/_DocumentFormPartial.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Documents/_DocumentReadonlyPartial.cshtml`
- `GTec.Procurix.Web/Areas/Documents/Views/Shared/_InternalDocumentsNavigator.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Views/CompanyDocuments/Empty.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Views/CompanyDocuments/Index.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Views/CompanyDocuments/Overview.cshtml`
- `GTec.Procurix.Web/Areas/Pwa/Views/CompanyDocuments/_DocumentItems.cshtml`
- `GTec.Procurix.Web/Resources/SharedResource.en-US.resx`
- `GTec.Procurix.Web/Resources/SharedResource.resx`
- `GTec.Procurix.Web/Resources/SharedResource.zh-TW.resx`
- `GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml`
- `GTec.Procurix.Web/_ViewImports.cshtml`
- `VERSION`

## 新增檔案

- `GTec.Infrastructure/Sql/20261003_061823_649_AddStandardOperatingProcedureCategory.sql`
- `GTec.Infrastructure/Sql/20261003_061824_649_StandardOperatingProcedureDocuments.sql`
- `GTec.Procurix.Web/Localization/InternalDocumentDisplay.cs`
- `CHANGELOG/649_StandardOperatingProcedureDocuments_20261003.md`

## 封裝

完整包保留 648 全部檔案。ChangedFiles 僅放相對 648 的修改／新增檔案，Root 包含 VERSION 及 GTec.Application/、GTec.Infrastructure/、GTec.Procurix.Web/、CHANGELOG/，保留 Repository 相對路徑。兩份 SQL 同時放入 GTec.Infrastructure/Sql/ 與獨立交付。
