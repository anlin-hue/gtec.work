SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
IF OBJECT_ID(N'prd.ProductSku', N'U') IS NULL OR OBJECT_ID(N'prd.Product', N'U') IS NULL
    OR COL_LENGTH(N'prd.ProductSku', N'IsDeleted') IS NULL OR COL_LENGTH(N'prd.Product', N'IsDeleted') IS NULL
    THROW 66432, 'R32 requires the R29 Product and ProductSku soft-delete columns.', 1;
DECLARE @object int = OBJECT_ID(N'prd.ProductSku');
DECLARE @index int = (SELECT index_id FROM sys.indexes WHERE object_id=@object AND name=N'IX_ProductSku_ProductId_IsDefault'
                      AND is_unique=1 AND has_filter=1 AND is_disabled=0 AND type=2);
IF @index IS NULL OR (SELECT COUNT(*) FROM sys.index_columns WHERE object_id=@object AND index_id=@index AND key_ordinal>0)<>2
    OR NOT EXISTS(SELECT 1 FROM sys.index_columns WHERE object_id=@object AND index_id=@index AND key_ordinal=1 AND COL_NAME(object_id,column_id)='ProductId')
    OR NOT EXISTS(SELECT 1 FROM sys.index_columns WHERE object_id=@object AND index_id=@index AND key_ordinal=2 AND COL_NAME(object_id,column_id)='IsDefault')
    THROW 66433, 'R32 default SKU index is missing or has incompatible keys.', 1;

DECLARE @filter nvarchar(max) = (SELECT REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(filter_definition,'[',''),']',''),'(',''),')',''),' ','')
    FROM sys.indexes WHERE object_id=@object AND index_id=@index);
IF @filter = N'IsDefault=1'
    CREATE UNIQUE NONCLUSTERED INDEX IX_ProductSku_ProductId_IsDefault
    ON prd.ProductSku (ProductId, IsDefault)
    WHERE IsDefault=1 AND IsDeleted=0
    WITH (DROP_EXISTING = ON);
ELSE IF @filter <> N'IsDefault=1ANDIsDeleted=0'
    THROW 66433, 'R32 default SKU index has an incompatible filter.', 1;
IF OBJECT_ID(N'auth.Permission', N'U') IS NULL
    THROW 66435, 'R32 requires the existing permission registry.', 1;
IF NOT EXISTS (SELECT 1 FROM auth.Permission WITH (UPDLOCK, HOLDLOCK) WHERE PermissionCode=N'Product.Skus.Delete')
    INSERT auth.Permission (ModuleCode, PermissionCode, PermissionName, Description, SortOrder, IsSystemPermission, IsActive, CreatedAt)
    VALUES (N'PRODUCT', N'Product.Skus.Delete', N'品項刪除與復原', N'664 R32 SKU lifecycle management', 6627, 1, 1, SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM auth.Permission WHERE PermissionCode=N'Product.Skus.Delete' AND ModuleCode=N'PRODUCT')
    THROW 66435, 'SKU delete/restore permission is not registered under PRODUCT.', 1;
IF EXISTS (SELECT 1 FROM prd.Product p JOIN prd.ProductSku s ON s.ProductId=p.Id
           WHERE p.IsDeleted=1 AND (s.IsDeleted=0 OR s.DeletedAt>p.DeletedAt
              OR (s.DeletedAt=p.DeletedAt AND s.DeletedBy<>p.DeletedBy)))
    THROW 66434, 'R32: Product deletion state or group metadata is inconsistent.', 1;
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
