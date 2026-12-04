-- Batch 0001 / 單組候選來源核對；僅執行 SELECT。
-- 候選為 PDF 第8頁、印刷第6頁的 1½吋45°OL單放口接頭（灰色）。
-- 查詢含相似 PVC 彎頭與其關聯，保留軟刪與停用狀態，不全量匯出主檔。
SELECT p.Id,p.ProductCode,p.ProductName,p.ProductCategoryId,p.ProductTypeId,p.BaseUnitId,p.ProductBrandId,
       p.ModelNumber,p.ManufacturerPartNumber,p.IsActive,p.IsDeleted
FROM prd.Product AS p
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY p.Id;
SELECT a.*
FROM prd.ProductAlias AS a JOIN prd.Product AS p ON p.Id=a.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY a.ProductId;
SELECT s.*
FROM prd.ProductSku AS s JOIN prd.Product AS p ON p.Id=s.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY s.ProductId,s.Id;
SELECT v.Id,v.VendorCode,v.VendorName,v.ShortName,v.TaxIdNumber,v.VendorNameEn,
       v.Website,v.Phone,v.IsActive
FROM org.Vendor AS v
WHERE v.VendorName LIKE N'%百宸%' OR v.VendorName LIKE N'%百晨%'
 OR v.ShortName LIKE N'%百宸%' OR v.ShortName LIKE N'%百晨%'
 OR v.VendorNameEn LIKE N'%NAKOSIN%' OR v.Website LIKE N'%nakosin%'
 OR REPLACE(REPLACE(v.Phone,N'-',N''),N' ',N'') LIKE N'%29091617%'
ORDER BY v.Id;
SELECT c.*,t.TypeCode,t.TypeName,t.IsActive AS TypeIsActive,t.AllowsStock
FROM prd.ProductCategory AS c JOIN prd.ProductType AS t ON c.ProductTypeId=t.Id
WHERE c.CategoryCode=N'FIT-ELBOW';
SELECT Id,UnitCode,UnitName,DisplaySymbol,Aliases,IsActive FROM cmn.Unit
WHERE UnitCode IN(N'PCS',N'PIECE',N'INCH',N'DEG');
SELECT Id,BrandCode,BrandName,IsActive FROM prd.Brand WHERE BrandName=N'南亞';
SELECT a.*,ca.IsRequired,ca.IsSkuAttribute,ca.SortOrder AS CategorySortOrder,u.UnitCode,u.DisplaySymbol
FROM prd.CategoryAttribute AS ca JOIN prd.ProductAttribute AS a ON a.Id=ca.ProductAttributeId
LEFT JOIN cmn.Unit AS u ON u.Id=a.UnitId
WHERE ca.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
ORDER BY ca.SortOrder,a.Id;
SELECT a.* FROM prd.ProductAttributeValue AS a JOIN prd.Product AS p ON p.Id=a.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY a.ProductId,a.ProductSkuId,a.ProductAttributeId;
SELECT f.* FROM prd.ProductSpec_Fitting AS f
JOIN prd.ProductSku AS s ON s.Id=f.ProductSkuId JOIN prd.Product AS p ON p.Id=s.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY f.ProductSkuId;
SELECT v.* FROM prd.ProductSkuVendor AS v
JOIN prd.ProductSku AS s ON s.Id=v.ProductSkuId JOIN prd.Product AS p ON p.Id=s.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY v.Id;
SELECT i.* FROM prd.ProductInternalProfile AS i JOIN prd.Product AS p ON p.Id=i.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY i.ProductId;
SELECT i.* FROM prd.ProductCommerceProfile AS i JOIN prd.Product AS p ON p.Id=i.ProductId
WHERE p.ProductCategoryId=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'FIT-ELBOW')
 AND (p.ProductName LIKE N'%PVC%' OR p.ProductName LIKE N'%單放口%' OR p.ProductName LIKE N'%OL%')
ORDER BY i.ProductId;
SELECT sc.name AS SchemaName,t.name AS TableName,c.name AS ColumnName,ty.name AS DataType,
       c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,dc.definition AS DefaultDefinition
FROM sys.tables AS t JOIN sys.schemas AS sc ON sc.schema_id=t.schema_id
JOIN sys.columns AS c ON c.object_id=t.object_id JOIN sys.types AS ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints AS dc ON dc.object_id=c.default_object_id
WHERE (sc.name=N'prd' AND t.name IN(N'Product',N'ProductSku',N'ProductAttributeValue',N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_Fitting'))
 OR (sc.name=N'org' AND t.name=N'Vendor') OR (sc.name=N'audit' AND t.name LIKE N'%')
ORDER BY sc.name,t.name,c.column_id;
SELECT sc.name AS SchemaName,t.name AS TableName,i.name AS IndexName,i.is_unique,i.filter_definition,
       c.name AS ColumnName,ic.key_ordinal
FROM sys.tables AS t JOIN sys.schemas AS sc ON sc.schema_id=t.schema_id
JOIN sys.indexes AS i ON i.object_id=t.object_id
JOIN sys.index_columns AS ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns AS c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE (sc.name=N'prd' AND t.name IN(N'Product',N'ProductSku',N'ProductAttributeValue',N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_Fitting'))
 OR (sc.name=N'org' AND t.name=N'Vendor')
ORDER BY sc.name,t.name,i.index_id,ic.key_ordinal;
SELECT class_desc,name,CONVERT(nvarchar(4000),value) AS Value
FROM sys.extended_properties WHERE class=0 AND name LIKE N'%Environment%';

