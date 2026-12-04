-- Batch 0001 / Step 01｜基礎主檔資料比對｜READ ONLY
-- v0.6｜由外部設定核對已授權 TEST 身分、加密與 SELECT 權限。
-- 牌價本未到時只比對現有主檔，百宸以名稱變體列候選，不據此認定可新增。
-- 檔內 RESULT 標記為獨立結果集；範圍限定指定主檔、必要關聯及中繼資料。
-- 排除聯絡資料、採購價格、操作者識別與完整來源 JSON。稅籍僅留遮罩或比較用雜湊。

-- RESULT: SchemaTables
SELECT s.name AS SchemaName,t.name AS TableName,HAS_PERMS_BY_NAME(s.name+N'.'+t.name,'OBJECT','SELECT') AS CanSelect, HAS_PERMS_BY_NAME(s.name+N'.'+t.name,'OBJECT','VIEW DEFINITION') AS CanViewDefinition
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE t.object_id IN (OBJECT_ID(N'org.Vendor',N'U'), OBJECT_ID(N'cmn.Unit',N'U'), OBJECT_ID(N'prd.Brand',N'U'), OBJECT_ID(N'prd.ProductType',N'U'), OBJECT_ID(N'prd.ProductCategory',N'U'), OBJECT_ID(N'prd.ProductAttribute',N'U'), OBJECT_ID(N'prd.CategoryAttribute',N'U'), OBJECT_ID(N'prd.Product',N'U'), OBJECT_ID(N'prd.ProductAlias',N'U'), OBJECT_ID(N'prd.ProductSku',N'U'), OBJECT_ID(N'prd.ProductAttributeValue',N'U'), OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'), OBJECT_ID(N'prd.ProductSkuVendor',N'U'), OBJECT_ID(N'prd.ProductUnitConversion',N'U')) ORDER BY s.name,t.name;

-- RESULT: SchemaVerification
SELECT OBJECT_SCHEMA_NAME(c.object_id) AS SchemaName,OBJECT_NAME(c.object_id) AS TableName,c.column_id AS Ordinal,c.name AS ColumnName,t.name AS SqlType,c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,c.is_computed,c.collation_name
FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id IN (OBJECT_ID(N'org.Vendor',N'U'), OBJECT_ID(N'cmn.Unit',N'U'), OBJECT_ID(N'prd.Brand',N'U'), OBJECT_ID(N'prd.ProductType',N'U'), OBJECT_ID(N'prd.ProductCategory',N'U'), OBJECT_ID(N'prd.ProductAttribute',N'U'), OBJECT_ID(N'prd.CategoryAttribute',N'U'), OBJECT_ID(N'prd.Product',N'U'), OBJECT_ID(N'prd.ProductAlias',N'U'), OBJECT_ID(N'prd.ProductSku',N'U'), OBJECT_ID(N'prd.ProductAttributeValue',N'U'), OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'), OBJECT_ID(N'prd.ProductSkuVendor',N'U'), OBJECT_ID(N'prd.ProductUnitConversion',N'U')) ORDER BY SchemaName,TableName,Ordinal;

-- RESULT: SchemaIndexes
SELECT OBJECT_SCHEMA_NAME(i.object_id) AS SchemaName,OBJECT_NAME(i.object_id) AS TableName,i.name AS IndexName,i.is_unique,i.is_primary_key,i.is_unique_constraint,i.is_disabled,i.type_desc,i.filter_definition,ic.index_column_id,ic.key_ordinal,ic.is_descending_key,ic.is_included_column,c.name AS ColumnName
FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.object_id IN (OBJECT_ID(N'org.Vendor',N'U'), OBJECT_ID(N'cmn.Unit',N'U'), OBJECT_ID(N'prd.Brand',N'U'), OBJECT_ID(N'prd.ProductType',N'U'), OBJECT_ID(N'prd.ProductCategory',N'U'), OBJECT_ID(N'prd.ProductAttribute',N'U'), OBJECT_ID(N'prd.CategoryAttribute',N'U'), OBJECT_ID(N'prd.Product',N'U'), OBJECT_ID(N'prd.ProductAlias',N'U'), OBJECT_ID(N'prd.ProductSku',N'U'), OBJECT_ID(N'prd.ProductAttributeValue',N'U'), OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'), OBJECT_ID(N'prd.ProductSkuVendor',N'U'), OBJECT_ID(N'prd.ProductUnitConversion',N'U')) AND i.index_id>0 ORDER BY SchemaName,TableName,IndexName,ic.index_column_id;

-- RESULT: SchemaForeignKeys
SELECT OBJECT_SCHEMA_NAME(f.parent_object_id) AS SchemaName,OBJECT_NAME(f.parent_object_id) AS TableName,f.name AS ForeignKeyName,fc.constraint_column_id,p.name AS ColumnName,OBJECT_SCHEMA_NAME(f.referenced_object_id) AS RefSchema,OBJECT_NAME(f.referenced_object_id) AS RefTable,r.name AS RefColumn,f.is_disabled,f.is_not_trusted,f.delete_referential_action_desc,f.update_referential_action_desc
FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id JOIN sys.columns p ON p.object_id=fc.parent_object_id AND p.column_id=fc.parent_column_id JOIN sys.columns r ON r.object_id=fc.referenced_object_id AND r.column_id=fc.referenced_column_id
WHERE f.parent_object_id IN (OBJECT_ID(N'org.Vendor',N'U'), OBJECT_ID(N'cmn.Unit',N'U'), OBJECT_ID(N'prd.Brand',N'U'), OBJECT_ID(N'prd.ProductType',N'U'), OBJECT_ID(N'prd.ProductCategory',N'U'), OBJECT_ID(N'prd.ProductAttribute',N'U'), OBJECT_ID(N'prd.CategoryAttribute',N'U'), OBJECT_ID(N'prd.Product',N'U'), OBJECT_ID(N'prd.ProductAlias',N'U'), OBJECT_ID(N'prd.ProductSku',N'U'), OBJECT_ID(N'prd.ProductAttributeValue',N'U'), OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'), OBJECT_ID(N'prd.ProductSkuVendor',N'U'), OBJECT_ID(N'prd.ProductUnitConversion',N'U')) ORDER BY SchemaName,TableName,ForeignKeyName,fc.constraint_column_id;

-- RESULT: SchemaChecks
SELECT OBJECT_SCHEMA_NAME(parent_object_id) AS SchemaName,OBJECT_NAME(parent_object_id) AS TableName,name AS CheckName,definition,is_disabled,is_not_trusted FROM sys.check_constraints WHERE parent_object_id IN (OBJECT_ID(N'org.Vendor',N'U'), OBJECT_ID(N'cmn.Unit',N'U'), OBJECT_ID(N'prd.Brand',N'U'), OBJECT_ID(N'prd.ProductType',N'U'), OBJECT_ID(N'prd.ProductCategory',N'U'), OBJECT_ID(N'prd.ProductAttribute',N'U'), OBJECT_ID(N'prd.CategoryAttribute',N'U'), OBJECT_ID(N'prd.Product',N'U'), OBJECT_ID(N'prd.ProductAlias',N'U'), OBJECT_ID(N'prd.ProductSku',N'U'), OBJECT_ID(N'prd.ProductAttributeValue',N'U'), OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'), OBJECT_ID(N'prd.ProductSkuVendor',N'U'), OBJECT_ID(N'prd.ProductUnitConversion',N'U')) ORDER BY SchemaName,TableName,CheckName;

-- RESULT: SchemaTriggers
SELECT OBJECT_SCHEMA_NAME(parent_id) AS SchemaName,OBJECT_NAME(parent_id) AS TableName,name AS TriggerName,is_disabled,is_instead_of_trigger FROM sys.triggers WHERE parent_id IN (OBJECT_ID(N'org.Vendor',N'U'), OBJECT_ID(N'cmn.Unit',N'U'), OBJECT_ID(N'prd.Brand',N'U'), OBJECT_ID(N'prd.ProductType',N'U'), OBJECT_ID(N'prd.ProductCategory',N'U'), OBJECT_ID(N'prd.ProductAttribute',N'U'), OBJECT_ID(N'prd.CategoryAttribute',N'U'), OBJECT_ID(N'prd.Product',N'U'), OBJECT_ID(N'prd.ProductAlias',N'U'), OBJECT_ID(N'prd.ProductSku',N'U'), OBJECT_ID(N'prd.ProductAttributeValue',N'U'), OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'), OBJECT_ID(N'prd.ProductSkuVendor',N'U'), OBJECT_ID(N'prd.ProductUnitConversion',N'U')) ORDER BY SchemaName,TableName,TriggerName;

-- RESULT: Vendor
SELECT Id, VendorName, VendorNameEn, ShortName, VendorCode, IsActive, CASE WHEN NULLIF(TRIM(TaxIdNumber),N'') IS NULL THEN NULL ELSE CONCAT(N'****',RIGHT(TRIM(TaxIdNumber),4)) END AS TaxIdNumberMasked
FROM org.Vendor ORDER BY Id;

-- RESULT: Unit
SELECT Id, UnitCode, UnitName, DisplaySymbol, Category, Aliases, IsActive, IsAutoCreated, SortOrder
FROM cmn.Unit ORDER BY Id;

-- RESULT: Brand
SELECT Id, BrandCode, BrandName, IsActive, SortOrder
FROM prd.Brand ORDER BY Id;

-- RESULT: ProductType
SELECT Id, TypeCode, TypeName, AllowsStock, AllowsAssetConversion, AllowsSerialTracking, AllowsBatchTracking, IsActive
FROM prd.ProductType ORDER BY Id;

-- RESULT: ProductCategory
SELECT Id, CategoryCode, CategoryName, ProductTypeId, ParentCategoryId, IsActive, SortOrder
FROM prd.ProductCategory ORDER BY Id;

-- RESULT: ProductAttribute
SELECT Id, AttributeCode, AttributeName, DataType, UnitId, AllowedValuesJson, IsActive, IsFilterable, IsComparable
FROM prd.ProductAttribute ORDER BY Id;

-- RESULT: CategoryAttribute
SELECT ProductCategoryId, ProductAttributeId, IsRequired, IsSkuAttribute, SortOrder
FROM prd.CategoryAttribute ORDER BY ProductCategoryId, ProductAttributeId;

-- RESULT: Product
SELECT Id, ProductCode, ProductName, ProductTypeId, ProductCategoryId, ProductBrandId, BaseUnitId, ModelNumber, ManufacturerPartNumber, SpecificationSummary, IsActive, IsDeleted, DeletedAt
FROM prd.Product ORDER BY Id;

-- RESULT: ProductAlias
SELECT Id, ProductId, AliasName, AliasType, IsActive
FROM prd.ProductAlias ORDER BY Id;

-- RESULT: ProductSku
SELECT Id, ProductId, SkuCode, SkuName, ManufacturerPartNumber, BaseUnitId, PurchaseUnitId, SalesUnitId, IsDefault, IsActive, IsDeleted, DeletedAt, CASE WHEN NULLIF(TRIM(Barcode),N'') IS NULL THEN NULL ELSE CONVERT(varchar(64),HASHBYTES('SHA2_256',TRIM(Barcode)),2) END AS BarcodeSHA256
FROM prd.ProductSku ORDER BY Id;

-- RESULT: ProductAttributeValue
SELECT Id, ProductId, ProductSkuId, ProductAttributeId, ValueText, ValueNumber, ValueBoolean, ValueDate
FROM prd.ProductAttributeValue ORDER BY Id;

-- RESULT: ProductSkuSourceAlias
SELECT Id, SourceHash, ProductSkuId, IsActive, ISJSON(SourceJson) AS SourceJsonValid, DATALENGTH(SourceJson) AS SourceJsonByteCount
FROM prd.ProductSkuSourceAlias ORDER BY Id;

-- RESULT: ProductSkuVendor
SELECT Id, ProductSkuId, VendorId, VendorProductCode, VendorProductName, PurchaseUnitId, IsPreferred, IsActive
FROM prd.ProductSkuVendor ORDER BY Id;

-- RESULT: ProductUnitConversion
SELECT Id, ProductSkuId, FromUnitId, ToUnitId, ConversionFactor, IsDefaultPurchaseConversion, IsDefaultSalesConversion, IsActive
FROM prd.ProductUnitConversion ORDER BY Id;

-- RESULT: RecordCounts
SELECT N'org.Vendor' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM org.Vendor
UNION ALL
SELECT N'cmn.Unit' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM cmn.Unit
UNION ALL
SELECT N'prd.Brand' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.Brand
UNION ALL
SELECT N'prd.ProductType' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductType
UNION ALL
SELECT N'prd.ProductCategory' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductCategory
UNION ALL
SELECT N'prd.ProductAttribute' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductAttribute
UNION ALL
SELECT N'prd.CategoryAttribute' AS TableName,COUNT_BIG(*) AS Total,CONVERT(bigint,NULL) AS Active,CONVERT(bigint,NULL) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.CategoryAttribute
UNION ALL
SELECT N'prd.Product' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 AND IsDeleted=0 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 AND IsDeleted=0 THEN 1 END) AS Inactive,COUNT_BIG(CASE WHEN IsDeleted=1 THEN 1 END) AS SoftDeleted FROM prd.Product
UNION ALL
SELECT N'prd.ProductAlias' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductAlias
UNION ALL
SELECT N'prd.ProductSku' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 AND IsDeleted=0 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 AND IsDeleted=0 THEN 1 END) AS Inactive,COUNT_BIG(CASE WHEN IsDeleted=1 THEN 1 END) AS SoftDeleted FROM prd.ProductSku
UNION ALL
SELECT N'prd.ProductAttributeValue' AS TableName,COUNT_BIG(*) AS Total,CONVERT(bigint,NULL) AS Active,CONVERT(bigint,NULL) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductAttributeValue
UNION ALL
SELECT N'prd.ProductSkuSourceAlias' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductSkuSourceAlias
UNION ALL
SELECT N'prd.ProductSkuVendor' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductSkuVendor
UNION ALL
SELECT N'prd.ProductUnitConversion' AS TableName,COUNT_BIG(*) AS Total,COUNT_BIG(CASE WHEN IsActive=1 THEN 1 END) AS Active,COUNT_BIG(CASE WHEN IsActive=0 THEN 1 END) AS Inactive,CONVERT(bigint,NULL) AS SoftDeleted FROM prd.ProductUnitConversion
ORDER BY TableName;

-- RESULT: VendorBC2025
WITH VendorKeys AS (
 SELECT Id,VendorName,ShortName,VendorCode,IsActive, NULLIF(TRIM(TaxIdNumber),N'') AS TaxKey
 FROM org.Vendor
), Candidates AS (
 SELECT Id,VendorName,ShortName,VendorCode,IsActive,TaxKey FROM VendorKeys
 WHERE REPLACE(REPLACE(CONCAT(VendorName,N' ',ShortName,N' ',VendorCode),N' ',N''),N'　',N'') LIKE N'%百宸%'
    OR REPLACE(REPLACE(CONCAT(VendorName,N' ',ShortName,N' ',VendorCode),N' ',N''),N'　',N'') LIKE N'%百晨%'
)
SELECT c.Id,c.VendorName,c.ShortName,c.VendorCode,c.IsActive,
 CASE WHEN c.TaxKey IS NOT NULL THEN CONCAT(N'****',RIGHT(c.TaxKey,4)) END AS TaxIdNumberMasked,
 (SELECT COUNT_BIG(*) FROM VendorKeys v WHERE v.TaxKey=c.TaxKey) AS SameTaxIdCount,
 CASE WHEN c.VendorName IN(N'百宸',N'百晨',N'百宸企業',N'百宸企業有限公司') OR c.ShortName IN(N'百宸',N'百晨',N'百宸企業',N'百宸企業有限公司') THEN N'EXACT_REQUESTED_VARIANT' ELSE N'CONTAINS_VARIANT' END AS MatchType
FROM Candidates c ORDER BY c.Id;

-- RESULT: VendorLinkedSku
SELECT v.Id AS VendorId,v.VendorCode,l.Id AS LinkId,l.IsActive AS LinkActive,l.VendorProductCode,s.Id AS SkuId,s.SkuCode,s.IsActive AS SkuActive,s.IsDeleted AS SkuDeleted,p.Id AS ProductId,p.ProductCode,p.IsDeleted AS ProductDeleted
FROM org.Vendor v JOIN prd.ProductSkuVendor l ON l.VendorId=v.Id LEFT JOIN prd.ProductSku s ON s.Id=l.ProductSkuId LEFT JOIN prd.Product p ON p.Id=s.ProductId
WHERE REPLACE(REPLACE(CONCAT(v.VendorName,N' ',v.ShortName,N' ',v.VendorCode),N' ',N''),N'　',N'') LIKE N'%百宸%'
   OR REPLACE(REPLACE(CONCAT(v.VendorName,N' ',v.ShortName,N' ',v.VendorCode),N' ',N''),N'　',N'') LIKE N'%百晨%'
ORDER BY v.Id,l.Id;

-- RESULT: DuplicateReview
WITH RawKeys AS (
 SELECT N'Vendor.VendorCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),VendorCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM org.Vendor
 UNION ALL
 SELECT N'Vendor.VendorName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),VendorName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM org.Vendor
 UNION ALL
 SELECT N'Vendor.ShortName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),ShortName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM org.Vendor
 UNION ALL
 SELECT N'Unit.UnitCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),UnitCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM cmn.Unit
 UNION ALL
 SELECT N'Unit.UnitName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),UnitName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM cmn.Unit
 UNION ALL
 SELECT N'Brand.BrandCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),BrandCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.Brand
 UNION ALL
 SELECT N'Brand.BrandName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),BrandName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.Brand
 UNION ALL
 SELECT N'ProductType.TypeCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),TypeCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductType
 UNION ALL
 SELECT N'ProductType.TypeName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),TypeName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductType
 UNION ALL
 SELECT N'Category.CategoryCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),CategoryCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductCategory
 UNION ALL
 SELECT N'Category.CategoryName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),CategoryName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductCategory
 UNION ALL
 SELECT N'Attribute.AttributeCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),AttributeCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductAttribute
 UNION ALL
 SELECT N'Attribute.AttributeName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),AttributeName) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductAttribute
 UNION ALL
 SELECT N'Product.ProductCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),ProductCode) AS KeyText,IsActive,IsDeleted AS IsDeleted FROM prd.Product
 UNION ALL
 SELECT N'Product.ProductName' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),ProductName) AS KeyText,IsActive,IsDeleted AS IsDeleted FROM prd.Product
 UNION ALL
 SELECT N'Sku.SkuCode' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),SkuCode) AS KeyText,IsActive,IsDeleted AS IsDeleted FROM prd.ProductSku
 UNION ALL
 SELECT N'Sku.SkuName' AS RuleCode,ProductId AS ScopeId,Id,CONVERT(nvarchar(500),SkuName) AS KeyText,IsActive,IsDeleted AS IsDeleted FROM prd.ProductSku
 UNION ALL
 SELECT N'Sku.ManufacturerPartNumber' AS RuleCode,ProductId AS ScopeId,Id,CONVERT(nvarchar(500),ManufacturerPartNumber) AS KeyText,IsActive,IsDeleted AS IsDeleted FROM prd.ProductSku
 UNION ALL
 SELECT N'SourceAlias.SourceHash' AS RuleCode,CONVERT(int,NULL) AS ScopeId,Id,CONVERT(nvarchar(500),SourceHash) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductSkuSourceAlias
 UNION ALL
 SELECT N'VendorSku.VendorProductCode' AS RuleCode,VendorId AS ScopeId,Id,CONVERT(nvarchar(500),VendorProductCode) AS KeyText,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM prd.ProductSkuVendor
 UNION ALL SELECT N'Vendor.TaxID',NULL,Id,CONVERT(varchar(64),HASHBYTES('SHA2_256',NULLIF(TRIM(TaxIdNumber),N'')),2),IsActive,NULL FROM org.Vendor
 UNION ALL SELECT N'Sku.Barcode',NULL,Id,CONVERT(varchar(64),HASHBYTES('SHA2_256',NULLIF(TRIM(Barcode),N'')),2),IsActive,IsDeleted FROM prd.ProductSku
 UNION ALL SELECT N'SkuVendor.Pair',VendorId,Id,CONVERT(nvarchar(500),ProductSkuId),IsActive,NULL FROM prd.ProductSkuVendor
 UNION ALL SELECT N'UnitConversion.Pair',ProductSkuId,Id,CONCAT(FromUnitId,N':',ToUnitId),IsActive,NULL FROM prd.ProductUnitConversion
), Normalized AS (
 SELECT RuleCode,ScopeId,Id,KeyText,IsActive,IsDeleted,
 CASE WHEN RuleCode IN(N'SourceAlias.SourceHash',N'Vendor.TaxID',N'Sku.Barcode',N'SkuVendor.Pair',N'UnitConversion.Pair')
 THEN NULLIF(TRIM(KeyText),N'') ELSE NULLIF(UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRIM(KeyText),N' ',N''),N'　',N''),NCHAR(9),N''),N'-',N''),N'－',N''),N'_',N'')),N'') END AS MatchingKey
 FROM RawKeys
), Grouped AS (
 SELECT RuleCode,ScopeId,Id,KeyText,IsActive,IsDeleted,MatchingKey,COUNT_BIG(*) OVER(PARTITION BY RuleCode,ScopeId,MatchingKey) AS CandidateCount FROM Normalized WHERE MatchingKey IS NOT NULL
)
SELECT RuleCode,ScopeId,Id,KeyText,IsActive,IsDeleted,MatchingKey,CandidateCount FROM Grouped WHERE CandidateCount>1 ORDER BY RuleCode,ScopeId,MatchingKey,Id;

-- RESULT: AliasReview
WITH U AS (
 SELECT N'UNIT' AS Entity,Id AS OwnerId,CONVERT(int,NULL) AS AliasId,CONVERT(nvarchar(500),UnitName) COLLATE DATABASE_DEFAULT AS TextValue,CONVERT(bit,0) AS IsAlias,IsActive,CONVERT(bit,NULL) AS IsDeleted FROM cmn.Unit
 UNION ALL SELECT N'UNIT',Id,NULL,CONVERT(nvarchar(500),UnitCode) COLLATE DATABASE_DEFAULT,0,IsActive,NULL FROM cmn.Unit
 UNION ALL SELECT N'UNIT',u.Id,NULL,CONVERT(nvarchar(500),a.value) COLLATE DATABASE_DEFAULT,1,u.IsActive,NULL FROM cmn.Unit u CROSS APPLY OPENJSON(CASE WHEN ISJSON(u.Aliases)=1 AND LEFT(TRIM(u.Aliases),1)=N'[' THEN u.Aliases ELSE N'[]' END) a WHERE a.type=1
 UNION ALL SELECT N'UNIT',u.Id,NULL,CONVERT(nvarchar(500),a.value) COLLATE DATABASE_DEFAULT,1,u.IsActive,NULL FROM cmn.Unit u CROSS APPLY STRING_SPLIT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(u.Aliases,N'，',N','),N'、',N','),N'；',N','),N';',N','),N'|',N','),NCHAR(13),N','),NCHAR(10),N','),N',') a WHERE ISNULL(ISJSON(u.Aliases),0)=0
 UNION ALL SELECT N'PRODUCT',Id,NULL,CONVERT(nvarchar(500),ProductName) COLLATE DATABASE_DEFAULT,0,IsActive,IsDeleted FROM prd.Product
 UNION ALL SELECT N'PRODUCT',a.ProductId,a.Id,CONVERT(nvarchar(500),a.AliasName) COLLATE DATABASE_DEFAULT,1,a.IsActive,p.IsDeleted FROM prd.ProductAlias a LEFT JOIN prd.Product p ON p.Id=a.ProductId
), K AS (
 SELECT Entity,OwnerId,AliasId,TextValue,IsAlias,IsActive,IsDeleted,NULLIF(UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(TRIM(TextValue),N' ',N''),N'　',N''),NCHAR(9),N''),N'-',N''),N'－',N''),N'_',N'')),N'') AS MatchKey FROM U
), Multi AS (
 SELECT Entity,MatchKey,COUNT(DISTINCT OwnerId) AS Owners FROM K WHERE MatchKey IS NOT NULL GROUP BY Entity,MatchKey HAVING COUNT(DISTINCT OwnerId)>1 AND MAX(CONVERT(int,IsAlias))=1
)
SELECT k.Entity,k.MatchKey,k.OwnerId,k.AliasId,k.TextValue,k.IsAlias,k.IsActive,k.IsDeleted,m.Owners
FROM K k JOIN Multi m ON m.Entity=k.Entity AND m.MatchKey=k.MatchKey
ORDER BY k.Entity,k.MatchKey,k.OwnerId,k.IsAlias,k.AliasId,k.TextValue;

-- RESULT: UnitAliasFormatReview
SELECT Id,UnitCode,
 CASE WHEN ISJSON(Aliases)=1 AND LEFT(TRIM(Aliases),1)<>N'[' THEN N'JSON_NON_ARRAY' ELSE N'ARRAY_NON_STRING_ITEM' END AS Issue
FROM cmn.Unit u
WHERE (ISJSON(Aliases)=1 AND LEFT(TRIM(Aliases),1)<>N'[')
   OR EXISTS (SELECT 1 FROM OPENJSON(CASE WHEN ISJSON(u.Aliases)=1 AND LEFT(TRIM(u.Aliases),1)=N'[' THEN u.Aliases ELSE N'[]' END) j WHERE j.type<>1)
ORDER BY Id;

-- RESULT: SkuSpecificationReview
WITH Specs AS (
 SELECT ProductSkuId,COUNT_BIG(*) AS SpecRows,
 STRING_AGG(CONVERT(nvarchar(max),CONCAT(ProductAttributeId,N':',COALESCE(CONVERT(varchar(64),HASHBYTES('SHA2_256',UPPER(NULLIF(TRIM(ValueText),N''))),2),N'~'),N':',COALESCE(CONVERT(nvarchar(50),ValueNumber),N'~'),N':',COALESCE(CONVERT(nvarchar(10),ValueBoolean),N'~'),N':',COALESCE(CONVERT(nvarchar(40),ValueDate,126),N'~'))),N'|') WITHIN GROUP (ORDER BY ProductAttributeId,Id) AS Signature
 FROM prd.ProductAttributeValue
 WHERE ProductSkuId IS NOT NULL AND (NULLIF(TRIM(ValueText),N'') IS NOT NULL OR ValueNumber IS NOT NULL OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL)
 GROUP BY ProductSkuId
), SpecClusters AS (
 SELECT s.Id,s.ProductId,s.SkuCode,s.SkuName,s.BaseUnitId,s.IsActive,s.IsDeleted,x.SpecRows,
 CONVERT(varchar(64),HASHBYTES('SHA2_256',x.Signature),2) AS SpecSHA256,
 COUNT_BIG(*) OVER(PARTITION BY s.ProductId,s.BaseUnitId,HASHBYTES('SHA2_256',x.Signature)) AS CandidateCount
 FROM prd.ProductSku s JOIN Specs x ON x.ProductSkuId=s.Id
)
SELECT Id,ProductId,SkuCode,SkuName,BaseUnitId,IsActive,IsDeleted,SpecRows,SpecSHA256,CandidateCount
FROM SpecClusters WHERE CandidateCount>1 ORDER BY ProductId,SpecSHA256,Id;

-- RESULT: SkuSpecCoverage
SELECT s.Id,s.ProductId,s.SkuCode,s.IsActive,s.IsDeleted,
 CASE WHEN NULLIF(TRIM(s.ManufacturerPartNumber),N'') IS NULL THEN CONVERT(bit,0) ELSE CONVERT(bit,1) END AS HasManufacturerPartNumber
FROM prd.ProductSku s
WHERE NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue v WHERE v.ProductSkuId=s.Id AND (NULLIF(TRIM(v.ValueText),N'') IS NOT NULL OR v.ValueNumber IS NOT NULL OR v.ValueBoolean IS NOT NULL OR v.ValueDate IS NOT NULL))
ORDER BY s.ProductId,s.Id;

-- RESULT: DefaultSkuReview
SELECT p.Id AS ProductId,p.ProductCode,p.IsActive AS ProductIsActive,COUNT_BIG(s.Id) AS LiveActiveSkuCount,COUNT_BIG(CASE WHEN s.IsDefault=1 THEN 1 END) AS LiveActiveDefaultCount
FROM prd.Product p JOIN prd.ProductSku s ON s.ProductId=p.Id AND s.IsDeleted=0 AND s.IsActive=1
WHERE p.IsDeleted=0
GROUP BY p.Id,p.ProductCode,p.IsActive
HAVING COUNT_BIG(CASE WHEN s.IsDefault=1 THEN 1 END)<>1
ORDER BY p.Id;

-- RESULT: CodeReview
WITH Findings AS (
 SELECT N'PRODUCT_CODE' AS Issue,p.Id AS EntityId,p.Id AS ProductId,p.ProductCode AS Code,c.CategoryCode AS ParentCode,p.IsActive,p.IsDeleted
 FROM prd.Product p LEFT JOIN prd.ProductCategory c ON c.Id=p.ProductCategoryId
 WHERE NULLIF(TRIM(c.CategoryCode),N'') IS NULL OR LEN(p.ProductCode)<>LEN(TRIM(c.CategoryCode))+6
    OR LEFT(p.ProductCode,LEN(TRIM(c.CategoryCode))+1) COLLATE Latin1_General_100_BIN2 <> CONCAT(UPPER(TRIM(c.CategoryCode)),N'-') COLLATE Latin1_General_100_BIN2
    OR DATALENGTH(CONVERT(nvarchar(max),p.ProductCode))<>2*(LEN(TRIM(c.CategoryCode))+6) OR RIGHT(p.ProductCode,5) COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9]%'
    OR TRY_CONVERT(int,RIGHT(p.ProductCode,5)) NOT BETWEEN 1 AND 99999
 UNION ALL
 SELECT N'SKU_CODE',s.Id,s.ProductId,s.SkuCode,p.ProductCode,s.IsActive,s.IsDeleted
 FROM prd.ProductSku s LEFT JOIN prd.Product p ON p.Id=s.ProductId
 WHERE p.Id IS NULL OR LEN(s.SkuCode)<>LEN(p.ProductCode)+6
    OR LEFT(s.SkuCode,LEN(p.ProductCode)+1) COLLATE Latin1_General_100_BIN2 <> CONCAT(p.ProductCode,N'-') COLLATE Latin1_General_100_BIN2
    OR DATALENGTH(CONVERT(nvarchar(max),s.SkuCode))<>2*(LEN(p.ProductCode)+6) OR RIGHT(s.SkuCode,5) COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9]%'
    OR TRY_CONVERT(int,RIGHT(s.SkuCode,5)) NOT BETWEEN 1 AND 99999
)
SELECT Issue,EntityId,ProductId,Code,ParentCode,IsActive,IsDeleted FROM Findings ORDER BY Issue,EntityId;

-- RESULT: RelationshipReview
WITH Findings AS (
 SELECT N'CATEGORY_TYPE' AS RuleCode,N'prd.ProductCategory' AS TargetName,c.Id AS EntityId,c.ProductTypeId AS RelatedId FROM prd.ProductCategory c LEFT JOIN prd.ProductType t ON t.Id=c.ProductTypeId WHERE c.IsActive=1 AND (t.Id IS NULL OR t.IsActive=0)
 UNION ALL SELECT N'CATEGORY_PARENT',N'prd.ProductCategory',c.Id,c.ParentCategoryId FROM prd.ProductCategory c LEFT JOIN prd.ProductCategory p ON p.Id=c.ParentCategoryId WHERE c.IsActive=1 AND c.ParentCategoryId IS NOT NULL AND (p.Id IS NULL OR p.IsActive=0 OR p.Id=c.Id OR p.ProductTypeId<>c.ProductTypeId)
 UNION ALL SELECT N'PRODUCT_CATEGORY_TYPE',N'prd.Product',p.Id,p.ProductCategoryId FROM prd.Product p LEFT JOIN prd.ProductCategory c ON c.Id=p.ProductCategoryId LEFT JOIN prd.ProductType t ON t.Id=p.ProductTypeId WHERE p.IsDeleted=0 AND p.IsActive=1 AND (c.Id IS NULL OR c.IsActive=0 OR t.Id IS NULL OR t.IsActive=0 OR p.ProductTypeId<>c.ProductTypeId)
 UNION ALL SELECT N'CATEGORY_ATTRIBUTE',N'prd.CategoryAttribute',x.ProductCategoryId,x.ProductAttributeId FROM prd.CategoryAttribute x LEFT JOIN prd.ProductCategory c ON c.Id=x.ProductCategoryId LEFT JOIN prd.ProductAttribute a ON a.Id=x.ProductAttributeId WHERE c.Id IS NULL OR a.Id IS NULL OR (c.IsActive=1 AND a.IsActive=0)
 UNION ALL SELECT N'ATTRIBUTE_UNIT',N'prd.ProductAttribute',a.Id,a.UnitId FROM prd.ProductAttribute a LEFT JOIN cmn.Unit u ON u.Id=a.UnitId WHERE a.IsActive=1 AND a.UnitId IS NOT NULL AND (u.Id IS NULL OR u.IsActive=0)
 UNION ALL SELECT N'PRODUCT_BASE_UNIT',N'prd.Product',p.Id,p.BaseUnitId FROM prd.Product p LEFT JOIN cmn.Unit u ON u.Id=p.BaseUnitId WHERE p.IsDeleted=0 AND p.IsActive=1 AND (u.Id IS NULL OR u.IsActive=0)
 UNION ALL SELECT N'PRODUCT_BRAND',N'prd.Product',p.Id,p.ProductBrandId FROM prd.Product p LEFT JOIN prd.Brand b ON b.Id=p.ProductBrandId WHERE p.IsDeleted=0 AND p.IsActive=1 AND p.ProductBrandId IS NOT NULL AND (b.Id IS NULL OR b.IsActive=0)
 UNION ALL SELECT N'SKU_PARENT',N'prd.ProductSku',s.Id,s.ProductId FROM prd.ProductSku s LEFT JOIN prd.Product p ON p.Id=s.ProductId WHERE s.IsDeleted=0 AND (p.Id IS NULL OR p.IsDeleted=1 OR (s.IsActive=1 AND p.IsActive=0))
 UNION ALL SELECT CONCAT(N'SKU_UNIT_',x.UnitKind),N'prd.ProductSku',s.Id,x.UnitId FROM prd.ProductSku s CROSS APPLY (VALUES (N'BASE',s.BaseUnitId),(N'PURCHASE',s.PurchaseUnitId),(N'SALES',s.SalesUnitId)) x(UnitKind,UnitId) LEFT JOIN cmn.Unit u ON u.Id=x.UnitId WHERE s.IsDeleted=0 AND s.IsActive=1 AND (x.UnitKind=N'BASE' OR x.UnitId IS NOT NULL) AND (u.Id IS NULL OR u.IsActive=0)
 UNION ALL SELECT N'ATTRIBUTE_VALUE_PARENT',N'prd.ProductAttributeValue',v.Id,v.ProductSkuId FROM prd.ProductAttributeValue v LEFT JOIN prd.ProductSku s ON s.Id=v.ProductSkuId WHERE v.ProductSkuId IS NOT NULL AND (s.Id IS NULL OR s.ProductId<>v.ProductId)
 UNION ALL SELECT N'ALIAS_PARENT',N'prd.ProductAlias',a.Id,a.ProductId FROM prd.ProductAlias a LEFT JOIN prd.Product p ON p.Id=a.ProductId WHERE a.IsActive=1 AND (p.Id IS NULL OR p.IsDeleted=1 OR p.IsActive=0)
 UNION ALL SELECT N'SOURCE_ALIAS_PARENT',N'prd.ProductSkuSourceAlias',a.Id,a.ProductSkuId FROM prd.ProductSkuSourceAlias a LEFT JOIN prd.ProductSku s ON s.Id=a.ProductSkuId WHERE a.IsActive=1 AND (s.Id IS NULL OR s.IsDeleted=1 OR s.IsActive=0 OR ISJSON(a.SourceJson)=0)
 UNION ALL SELECT N'SKU_VENDOR',N'prd.ProductSkuVendor',l.Id,l.VendorId FROM prd.ProductSkuVendor l LEFT JOIN org.Vendor v ON v.Id=l.VendorId LEFT JOIN prd.ProductSku s ON s.Id=l.ProductSkuId LEFT JOIN cmn.Unit u ON u.Id=l.PurchaseUnitId WHERE l.IsActive=1 AND (v.Id IS NULL OR v.IsActive=0 OR s.Id IS NULL OR s.IsActive=0 OR s.IsDeleted=1 OR (l.PurchaseUnitId IS NOT NULL AND (u.Id IS NULL OR u.IsActive=0)))
 UNION ALL SELECT N'UNIT_CONVERSION',N'prd.ProductUnitConversion',x.Id,x.ProductSkuId FROM prd.ProductUnitConversion x LEFT JOIN prd.ProductSku s ON s.Id=x.ProductSkuId LEFT JOIN cmn.Unit f ON f.Id=x.FromUnitId LEFT JOIN cmn.Unit t ON t.Id=x.ToUnitId WHERE x.IsActive=1 AND (x.ConversionFactor<=0 OR (x.FromUnitId=x.ToUnitId AND x.ConversionFactor<>1) OR s.Id IS NULL OR s.IsDeleted=1 OR s.IsActive=0 OR f.Id IS NULL OR f.IsActive=0 OR t.Id IS NULL OR t.IsActive=0)
)
SELECT RuleCode,TargetName,EntityId,RelatedId FROM Findings ORDER BY RuleCode,TargetName,EntityId,RelatedId;

-- RESULT: ConversionConflictReview
WITH Conflicts AS (
 SELECT a.ProductSkuId,a.Id AS ForwardId,b.Id AS ReverseId,a.FromUnitId,a.ToUnitId,a.ConversionFactor,b.ConversionFactor AS ReverseFactor
 FROM prd.ProductUnitConversion a JOIN prd.ProductUnitConversion b ON a.ProductSkuId=b.ProductSkuId AND a.FromUnitId=b.ToUnitId AND a.ToUnitId=b.FromUnitId AND a.Id<b.Id
 WHERE a.IsActive=1 AND b.IsActive=1 AND a.FromUnitId<>a.ToUnitId 
 AND ABS(CONVERT(float,a.ConversionFactor)*CONVERT(float,b.ConversionFactor)-1.0)>0.001
)
SELECT ProductSkuId,ForwardId,ReverseId,FromUnitId,ToUnitId,ConversionFactor,ReverseFactor FROM Conflicts ORDER BY ProductSkuId,ForwardId,ReverseId;

