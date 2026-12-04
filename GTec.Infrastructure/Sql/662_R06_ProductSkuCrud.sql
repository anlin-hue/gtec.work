-- 662 R06: existing master schema only; no role/user grants, seed data, migrations or history rewrites.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF OBJECT_ID(N'prd.ProductSkuVendor',N'U') IS NULL OR OBJECT_ID(N'auth.Permission',N'U') IS NULL
    THROW 51662, 'Required existing product/permission schema missing.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF COL_LENGTH(N'prd.ProductSkuVendor',N'Remark') IS NULL
        ALTER TABLE prd.ProductSkuVendor ADD Remark nvarchar(1000) NULL;
    IF COL_LENGTH(N'prd.ProductAttribute',N'AllowedValuesJson') IS NULL
        ALTER TABLE prd.ProductAttribute ADD AllowedValuesJson nvarchar(max) NULL;
    IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE name=N'CK_ProductAttribute_AllowedValuesJson' AND parent_object_id=OBJECT_ID(N'prd.ProductAttribute'))
        EXEC(N'ALTER TABLE prd.ProductAttribute ADD CONSTRAINT CK_ProductAttribute_AllowedValuesJson
        CHECK (AllowedValuesJson IS NULL OR ISJSON(AllowedValuesJson)=1)');
    DECLARE @Permission TABLE(Code nvarchar(150), Name nvarchar(200), Seq int);
    INSERT @Permission VALUES
      (N'Product.Products.Edit',N'產品基本資料編輯',6620),
      (N'Product.Products.Status',N'產品狀態管理',6621),
      (N'Product.Skus.Edit',N'品項基本資料編輯',6622),
      (N'Product.Skus.Status',N'品項狀態與預設管理',6623),
      (N'Product.Skus.Transfer',N'品項產品移轉',6624),
      (N'Product.Skus.Photos.Manage',N'品項照片管理',6625),
      (N'Product.Skus.Vendors.Manage',N'品項供應商關聯管理',6626);
    INSERT auth.Permission(ModuleCode,PermissionCode,PermissionName,Description,SortOrder,IsSystemPermission,IsActive,CreatedAt)
    SELECT N'PRODUCT',p.Code,p.Name,N'662 R06 Desktop Product/SKU management',p.Seq,1,1,SYSUTCDATETIME()
    FROM @Permission p WHERE NOT EXISTS(SELECT 1 FROM auth.Permission x WITH(UPDLOCK,HOLDLOCK) WHERE x.PermissionCode=p.Code);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
