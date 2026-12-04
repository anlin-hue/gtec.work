-- Batch 0002 / Step 01 / READ ONLY
-- SPEC-v0.7.0-0002-01；來源 PDF 第6頁／印刷第4頁／W13。
-- 單組即時查核，不執行寫入；環境身份由外部連線執行器核對。
-- 寫入前須重新在同一交易中驗證必要自然鍵及授權雜湊。
SELECT p.Id,p.ProductCode,p.ProductName,p.ProductCategoryId,p.ProductTypeId,
       p.ProductBrandId,p.BaseUnitId,p.ModelNumber,p.ManufacturerPartNumber,
       p.SpecificationSummary,p.IsActive,p.IsDeleted
FROM prd.Product AS p
WHERE p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
     AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
 OR EXISTS(SELECT 1 FROM prd.ProductAlias AS a WHERE a.ProductId=p.Id
   AND (a.AliasName LIKE N'%W13%' OR a.AliasName LIKE N'%PVC%自來水%' OR a.AliasName LIKE N'%CNS%4053%'))
ORDER BY p.Id;
SELECT a.Id,a.ProductId,a.AliasName,a.AliasType,a.IsActive
FROM prd.ProductAlias AS a JOIN prd.Product AS p ON p.Id=a.ProductId
WHERE a.AliasName LIKE N'%W13%' OR a.AliasName LIKE N'%PVC%自來水%' OR a.AliasName LIKE N'%CNS%4053%'
 OR p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
ORDER BY a.ProductId,a.Id;
SELECT s.Id,s.ProductId,s.SkuCode,s.SkuName,s.ManufacturerPartNumber,
       s.BaseUnitId,s.PurchaseUnitId,s.SalesUnitId,s.IsDefault,s.IsActive,s.IsDeleted
FROM prd.ProductSku AS s JOIN prd.Product AS p ON p.Id=s.ProductId
WHERE p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
 OR s.ManufacturerPartNumber=N'W13' OR s.SkuName LIKE N'%W13%' OR s.SkuName LIKE N'%CNS%4053%'
ORDER BY s.ProductId,s.Id;
SELECT v.Id,v.VendorCode,v.VendorName,v.ShortName,v.VendorNameEn,v.TaxIdNumber,
       v.Address,v.Website,v.Phone,v.IsActive
FROM org.Vendor AS v
WHERE v.TaxIdNumber=N'22198499' OR v.VendorName LIKE N'%百晨%'
 OR v.ShortName LIKE N'%百晨%' OR v.VendorName LIKE N'%百宸%' OR v.ShortName LIKE N'%百宸%'
 OR v.VendorNameEn LIKE N'%NAKOSIN%' OR v.Website LIKE N'%nakosin%'
ORDER BY CASE WHEN v.TaxIdNumber=N'22198499' THEN 0 ELSE 1 END,v.Id;
SELECT c.*,t.TypeCode,t.TypeName,t.IsActive AS TypeIsActive,t.AllowsStock
FROM prd.ProductCategory AS c JOIN prd.ProductType AS t ON t.Id=c.ProductTypeId
WHERE c.CategoryCode=N'PIPE';
SELECT Id,UnitCode,UnitName,DisplaySymbol,Category,Aliases,IsActive
FROM cmn.Unit WHERE UnitCode IN(N'M',N'INCH',N'MM');
SELECT Id,BrandCode,BrandName,IsActive FROM prd.Brand WHERE BrandName=N'南亞';
SELECT a.*,u.UnitCode,u.DisplaySymbol
FROM prd.ProductAttribute AS a LEFT JOIN cmn.Unit AS u ON u.Id=a.UnitId
WHERE a.AttributeCode IN(N'PORT1_IN',N'LENGTH_M',N'SIZE_MM',N'MATERIAL',
 N'NOMINAL_DIAMETER_IN',N'APPROX_INNER_DIAMETER_MM',N'APPROX_WALL_THICKNESS_MM',N'ENGINEERING_STANDARD')
 OR a.AttributeName LIKE N'%公稱%' OR a.AttributeName LIKE N'%內徑%'
 OR a.AttributeName LIKE N'%壁厚%' OR a.AttributeName LIKE N'%厚度%'
 OR a.AttributeName LIKE N'%標準%'
ORDER BY a.Id;
SELECT ca.*,a.AttributeCode,a.AttributeName,a.DataType,a.IsActive
FROM prd.CategoryAttribute AS ca JOIN prd.ProductAttribute AS a ON a.Id=ca.ProductAttributeId
WHERE ca.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
ORDER BY ca.SortOrder,a.Id;
SELECT a.* FROM prd.ProductAttributeValue AS a
JOIN prd.Product AS p ON p.Id=a.ProductId
WHERE p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
ORDER BY a.ProductId,a.ProductSkuId,a.ProductAttributeId;
SELECT f.* FROM prd.ProductSpec_PlasticPipe AS f
JOIN prd.ProductSku AS s ON s.Id=f.ProductSkuId JOIN prd.Product AS p ON p.Id=s.ProductId
WHERE p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
 OR s.ManufacturerPartNumber=N'W13' OR s.SkuName LIKE N'%W13%' OR s.SkuName LIKE N'%CNS%4053%'
ORDER BY f.ProductSkuId;
SELECT v.* FROM prd.ProductSkuVendor AS v
JOIN prd.ProductSku AS s ON s.Id=v.ProductSkuId JOIN prd.Product AS p ON p.Id=s.ProductId
JOIN org.Vendor AS vendor ON vendor.Id=v.VendorId
WHERE vendor.TaxIdNumber=N'22198499' OR p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
ORDER BY v.Id;
SELECT i.* FROM prd.ProductInternalProfile AS i JOIN prd.Product AS p ON p.Id=i.ProductId
WHERE p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
ORDER BY i.ProductId;
SELECT i.* FROM prd.ProductCommerceProfile AS i JOIN prd.Product AS p ON p.Id=i.ProductId
WHERE p.ProductName=N'PVC 自來水用塑膠管'
 OR (p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE')
  AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%塑膠%' OR p.ProductName LIKE N'%自來水%'))
ORDER BY i.ProductId;
SELECT sc.name AS SchemaName,t.name AS TableName,c.name AS ColumnName,ty.name AS DataType,
 c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,dc.definition AS DefaultDefinition
FROM sys.tables AS t JOIN sys.schemas AS sc ON sc.schema_id=t.schema_id
JOIN sys.columns AS c ON c.object_id=t.object_id JOIN sys.types AS ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints AS dc ON dc.object_id=c.default_object_id
WHERE (sc.name=N'prd' AND t.name IN(N'Product',N'ProductSku',N'ProductAttribute',N'CategoryAttribute',
 N'ProductAttributeValue',N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_PlasticPipe'))
 OR (sc.name=N'org' AND t.name=N'Vendor') OR (sc.name=N'log' AND t.name=N'AuditLog')
ORDER BY sc.name,t.name,c.column_id;
SELECT sc.name AS SchemaName,t.name AS TableName,i.name AS IndexName,i.is_unique,i.filter_definition,
 c.name AS ColumnName,ic.key_ordinal
FROM sys.tables AS t JOIN sys.schemas AS sc ON sc.schema_id=t.schema_id
JOIN sys.indexes AS i ON i.object_id=t.object_id
JOIN sys.index_columns AS ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns AS c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE (sc.name=N'prd' AND t.name IN(N'Product',N'ProductSku',N'ProductAttribute',N'CategoryAttribute',
 N'ProductAttributeValue',N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_PlasticPipe'))
 OR (sc.name=N'org' AND t.name=N'Vendor') OR (sc.name=N'log' AND t.name=N'AuditLog')
ORDER BY sc.name,t.name,i.index_id,ic.key_ordinal;
SELECT fk.name AS ConstraintName,ps.name AS ParentSchema,pt.name AS ParentTable,pc.name AS ParentColumn,
 rs.name AS ReferencedSchema,rt.name AS ReferencedTable,rc.name AS ReferencedColumn,
 fk.delete_referential_action_desc,fk.is_disabled,fk.is_not_trusted
FROM sys.foreign_keys AS fk
JOIN sys.foreign_key_columns AS fc ON fc.constraint_object_id=fk.object_id
JOIN sys.tables AS pt ON pt.object_id=fc.parent_object_id JOIN sys.schemas AS ps ON ps.schema_id=pt.schema_id
JOIN sys.columns AS pc ON pc.object_id=pt.object_id AND pc.column_id=fc.parent_column_id
JOIN sys.tables AS rt ON rt.object_id=fc.referenced_object_id JOIN sys.schemas AS rs ON rs.schema_id=rt.schema_id
JOIN sys.columns AS rc ON rc.object_id=rt.object_id AND rc.column_id=fc.referenced_column_id
WHERE (ps.name=N'prd' AND pt.name IN(N'Product',N'ProductSku',N'ProductAttribute',N'CategoryAttribute',
 N'ProductAttributeValue',N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_PlasticPipe'))
 OR (ps.name=N'org' AND pt.name=N'Vendor') OR (ps.name=N'log' AND pt.name=N'AuditLog')
ORDER BY ps.name,pt.name,fk.name,fc.constraint_column_id;
SELECT sc.name AS SchemaName,t.name AS TableName,ck.name AS ConstraintName,ck.definition,ck.is_disabled,ck.is_not_trusted
FROM sys.check_constraints AS ck JOIN sys.tables AS t ON t.object_id=ck.parent_object_id
JOIN sys.schemas AS sc ON sc.schema_id=t.schema_id
WHERE (sc.name=N'prd' AND t.name IN(N'Product',N'ProductSku',N'ProductAttribute',N'CategoryAttribute',N'ProductAttributeValue',
 N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_PlasticPipe'))
 OR (sc.name=N'org' AND t.name=N'Vendor') OR (sc.name=N'log' AND t.name=N'AuditLog')
ORDER BY sc.name,t.name,ck.name;
SELECT class_desc,name,CONVERT(nvarchar(4000),value) AS Value FROM sys.extended_properties
WHERE class=0 AND name LIKE N'%Environment%';

