# 660 Changed Files — From uploaded 659 R04

VERSION=660；所有路徑均為Repository-relative，無Flatten。

- `VERSION`
- `CHANGELOG.md`
- `GTec.Domain/Entities/Product.cs`
- `GTec.Domain/Entities/ProductAlias.cs`
- `GTec.Infrastructure/Persistence/ApplicationDbContext.cs`
- `GTec.Infrastructure/Persistence/Configurations/ProductAliasConfiguration.cs`
- `GTec.Procurix.Web/Areas/Product/Controllers/ProductsController.cs`
- `GTec.Procurix.Web/Areas/Pwa/Controllers/MaterialsController.cs`
- `GTec.Infrastructure/Sql/660_01_WarehouseOpening_ProductAlias_Schema.sql`
- `GTec.Infrastructure/Sql/660_02_WarehouseOpening_InitialData.sql`
- `Documentation/660_ExcelToDbMapping_20261027.csv`
- `Documentation/660_WarehouseOpening_ProductAlias_20261027.md`
- `Documentation/660_ChangedFiles_20261027.md`

新增2個C#檔、修改4個既有C#檔；沒有Controller／Service平行重建。SQL由使用者執行，程式待Visual Studio Build驗收。
