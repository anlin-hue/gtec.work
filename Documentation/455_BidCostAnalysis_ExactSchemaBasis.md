# 455 工程投標成本分析：實際結構基準

本版不再從欄位名稱推測 Schema；以 453 可運作的 MVC/Domain Model 與使用者提供的完整 DB 匯出為基準。

## ProjectWorkflowForm 既有版本欄位

- `Id`
- `ProjectId`
- `FormTypeCode`
- `FormNo`
- `VersionNo`
- `IsCurrent`
- `ReferencedQuotationAuthorizationFormId`
- `StatusCode`
- `SubmittedAt / SubmittedById`
- `ApprovedAt / ApprovedById`

工程投標成本分析使用 `FormTypeCode = BID_COST_ANALYSIS`，既有資料已有 `VersionNo`，因此不新增另一張 Version Table。

## 454/455 新增欄位

- `ReferencedBidCostAnalysisFormId`
- `SignatureGeneratedAt`
- `SignaturePdfFileMasterId`
- `ApprovedPdfFileMasterId`
- `VoidedAt / VoidedById`
- `VoidReason / VoidType`
- `PreviousVersionId`
- `VersionSource`

## BOQ Snapshot

`prj.ProjectBidBoqItem` 既有資料以 `ProjectId` 為主；455 增加 nullable `ProjectWorkflowFormId`，使 V01/V02 各自保留 BOQ Snapshot。

既有資料回填順序：

1. 優先從 `prj.ProjectBidCostItemBoqItem.ProjectWorkflowFormId` 推導。
2. 無 Mapping 的既有 BOQ，掛到該 Project 目前/最新的 `BID_COST_ANALYSIS` 版本。

## 454 SQL 錯誤原因

454 把 `ALTER TABLE ... ADD VersionSource` 與後續 `UPDATE ... VersionSource` 放在同一 Batch。SQL Server 會先編譯 Batch，因此新欄位尚未成為可解析欄位時就出現 `Invalid column name 'VersionSource'`。

455 使用 `GO` 分 Batch，並可安全重複執行。
