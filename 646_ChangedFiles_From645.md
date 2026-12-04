# 646 新增／修改檔案

基準：本次 645 ZIP。Root VERSION=646；ChangedFiles 檔名／目錄符合提供的覆蓋 Script。SQL 已修正 RowCount 並新增 Schema／Data 分離 Query。

| 類型 | 檔案 |
|---|---|
| 新增 | 646_ChangedFiles_From645.md |
| 修改 | CHANGELOG.md |
| 新增 | Documentation/Warehouse/646_InventoryMasterDataAndReceiptSource.md |
| 修改 | GTec.Application/Inventory/IInventoryFoundationService.cs |
| 修改 | GTec.Application/Masters/IUnitMasterService.cs |
| 修改 | GTec.Domain/Entities/OpeningBalanceBatch.cs |
| 修改 | GTec.Domain/Inventory/InventoryCodes.cs |
| 修改 | GTec.Infrastructure/GTec.Infrastructure.csproj |
| 新增 | GTec.Infrastructure/Migrations/20261003000000_InventoryMasterDataReceiptSource646.cs |
| 修改 | GTec.Infrastructure/Persistence/Configurations/InventoryCoreConfigurations.cs |
| 修改 | GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs |
| 修改 | GTec.Infrastructure/Services/Inventory/InventoryOperationPolicy.cs |
| 修改 | GTec.Infrastructure/Services/Masters/UnitMasterService.cs |
| 修改 | GTec.Infrastructure/Sql/20261001_170000_636_InventoryOpeningBalanceCore.sql |
| 新增 | GTec.Infrastructure/Sql/646_InventoryMasterDataReceiptSource_Data.sql |
| 新增 | GTec.Infrastructure/Sql/646_InventoryMasterDataReceiptSource_Production.sql |
| 新增 | GTec.Infrastructure/Sql/646_InventoryMasterDataReceiptSource_Schema.sql |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs |
| 新增 | GTec.Procurix.Web/Areas/Inventory/Models/InventoryCodeDisplay.cs |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Models/InventoryFoundationViewModel.cs |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Models/OpeningBalanceViewModels.cs |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Models/OpeningPresentation.cs |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Create.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Test.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Details.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Edit.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Trace.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Preview.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningImageImport/Index.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/OpeningImageImport/Preview.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/Preview/Feature.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/Preview/_ReceiveSources.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Inventory/Views/_ViewImports.cshtml |
| 新增 | GTec.Procurix.Web/Areas/Inventory/Views/_ViewStart.cshtml |
| 修改 | GTec.Procurix.Web/Areas/Project/Controllers/ProjectsController.cs |
| 修改 | GTec.Procurix.Web/Program.cs |
| 修改 | VERSION |
