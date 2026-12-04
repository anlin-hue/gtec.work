SET NOCOUNT ON;
IF OBJECT_ID(N'prd.Product', N'U') IS NULL OR OBJECT_ID(N'prd.ProductSku', N'U') IS NULL
    THROW 66401, 'Product tables are missing.', 1;

SELECT OBJECT_SCHEMA_NAME(c.object_id) AS SchemaName, OBJECT_NAME(c.object_id) AS TableName,
       c.name AS ColumnName, TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.scale, c.is_nullable, d.definition AS DefaultValue
FROM sys.columns c LEFT JOIN sys.default_constraints d ON d.object_id=c.default_object_id
WHERE c.object_id IN (OBJECT_ID(N'prd.Product'), OBJECT_ID(N'prd.ProductSku'))
  AND c.name IN ('IsDeleted','DeletedAt','DeletedBy')
ORDER BY c.object_id, c.name;
SELECT OBJECT_NAME(parent_object_id) AS TableName, name, is_disabled, is_not_trusted, definition
FROM sys.check_constraints WHERE name IN ('CK_Product_SoftDeleteState','CK_ProductSku_SoftDeleteState');
SELECT OBJECT_NAME(i.object_id) AS TableName, i.name, i.is_disabled, c.key_ordinal, COL_NAME(c.object_id,c.column_id) AS ColumnName
FROM sys.indexes i JOIN sys.index_columns c ON c.object_id=i.object_id AND c.index_id=i.index_id
WHERE i.object_id IN (OBJECT_ID(N'prd.Product'), OBJECT_ID(N'prd.ProductSku'))
  AND i.name IN ('IX_Product_SoftDelete','IX_ProductSku_SoftDelete')
ORDER BY i.object_id, c.key_ordinal;

SELECT 'Product' AS Entity, IsDeleted, COUNT_BIG(*) AS Rows FROM prd.Product GROUP BY IsDeleted
UNION ALL
SELECT 'ProductSku', IsDeleted, COUNT_BIG(*) FROM prd.ProductSku GROUP BY IsDeleted;

IF EXISTS(SELECT 1 FROM prd.ProductSku s JOIN prd.Product p ON p.Id=s.ProductId
          WHERE s.IsDeleted<>p.IsDeleted OR s.DeletedAt<>p.DeletedAt OR s.DeletedBy<>p.DeletedBy)
    THROW 66405, 'Product and SKU delete state is inconsistent.', 1;
