-- Run unchanged inside transaction before commit and again on the same connection after commit.
DECLARE @pid int=(SELECT p.Id FROM prd.Product p JOIN prd.ProductCategory c ON c.Id=p.ProductCategoryId JOIN prd.Brand b ON b.Id=p.ProductBrandId WHERE p.ProductName=N'PVC 自來水用塑膠管' AND c.CategoryCode=N'PIPE' AND b.BrandName=N'南亞' AND p.IsDeleted=0);
DECLARE @sid int=(SELECT Id FROM prd.ProductSku WHERE ProductId=@pid AND SkuName=@SkuName AND IsDeleted=0);
IF @pid IS NULL OR @sid IS NULL THROW 51000,'RESULT_MISSING',1;
IF (SELECT COUNT(*) FROM prd.ProductSku WHERE ProductId=@pid AND IsDeleted=0 AND IsDefault=1)<>1 THROW 51000,'DEFAULT_INVALID',1;
IF (SELECT COUNT(*) FROM prd.ProductAttributeValue WHERE ProductId=@pid AND ProductSkuId=@sid)<>5 THROW 51000,'FIVE_VALUES_REQUIRED',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductSpec_PlasticPipe WHERE ProductSkuId=@sid AND NominalDiameter=N'3/8' AND OuterDiameter IS NULL AND Thickness=2.5 AND Length=4) THROW 51000,'TYPED_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductSkuVendor sv JOIN org.Vendor v ON v.Id=sv.VendorId WHERE sv.ProductSkuId=@sid AND v.TaxIdNumber=N'22198499' AND sv.DefaultPurchasePrice IS NULL) THROW 51000,'VENDOR_LINK_INVALID',1;

IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId WHERE v.ProductId=@pid AND v.ProductSkuId=@sid AND a.AttributeCode=N'NOMINAL_DIAMETER_IN' AND v.ValueNumber=0.375 AND v.ValueText IS NULL AND v.ValueBoolean IS NULL AND v.ValueDate IS NULL) THROW 51000,'SPEC_VALUE_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca JOIN prd.ProductAttribute a ON a.Id=ca.ProductAttributeId JOIN prd.ProductCategory c ON c.Id=ca.ProductCategoryId WHERE c.CategoryCode=N'PIPE' AND a.AttributeCode=N'NOMINAL_DIAMETER_IN' AND ca.IsSkuAttribute=1 AND ca.IsRequired=0 AND ca.SortOrder=10) THROW 51000,'CATEGORY_MAPPING_INVALID',1;

IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId WHERE v.ProductId=@pid AND v.ProductSkuId=@sid AND a.AttributeCode=N'APPROX_INNER_DIAMETER_MM' AND v.ValueNumber=13 AND v.ValueText IS NULL AND v.ValueBoolean IS NULL AND v.ValueDate IS NULL) THROW 51000,'SPEC_VALUE_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca JOIN prd.ProductAttribute a ON a.Id=ca.ProductAttributeId JOIN prd.ProductCategory c ON c.Id=ca.ProductCategoryId WHERE c.CategoryCode=N'PIPE' AND a.AttributeCode=N'APPROX_INNER_DIAMETER_MM' AND ca.IsSkuAttribute=1 AND ca.IsRequired=0 AND ca.SortOrder=20) THROW 51000,'CATEGORY_MAPPING_INVALID',1;

IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId WHERE v.ProductId=@pid AND v.ProductSkuId=@sid AND a.AttributeCode=N'APPROX_WALL_THICKNESS_MM' AND v.ValueNumber=2.5 AND v.ValueText IS NULL AND v.ValueBoolean IS NULL AND v.ValueDate IS NULL) THROW 51000,'SPEC_VALUE_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca JOIN prd.ProductAttribute a ON a.Id=ca.ProductAttributeId JOIN prd.ProductCategory c ON c.Id=ca.ProductCategoryId WHERE c.CategoryCode=N'PIPE' AND a.AttributeCode=N'APPROX_WALL_THICKNESS_MM' AND ca.IsSkuAttribute=1 AND ca.IsRequired=0 AND ca.SortOrder=30) THROW 51000,'CATEGORY_MAPPING_INVALID',1;

IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId WHERE v.ProductId=@pid AND v.ProductSkuId=@sid AND a.AttributeCode=N'LENGTH_M' AND v.ValueNumber=4 AND v.ValueText IS NULL AND v.ValueBoolean IS NULL AND v.ValueDate IS NULL) THROW 51000,'SPEC_VALUE_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca JOIN prd.ProductAttribute a ON a.Id=ca.ProductAttributeId JOIN prd.ProductCategory c ON c.Id=ca.ProductCategoryId WHERE c.CategoryCode=N'PIPE' AND a.AttributeCode=N'LENGTH_M' AND ca.IsSkuAttribute=1 AND ca.IsRequired=0 AND ca.SortOrder=40) THROW 51000,'CATEGORY_MAPPING_INVALID',1;

IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId WHERE v.ProductId=@pid AND v.ProductSkuId=@sid AND a.AttributeCode=N'ENGINEERING_STANDARD' AND v.ValueText=N'CNS 4053-1' AND v.ValueNumber IS NULL AND v.ValueBoolean IS NULL AND v.ValueDate IS NULL) THROW 51000,'SPEC_VALUE_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca JOIN prd.ProductAttribute a ON a.Id=ca.ProductAttributeId JOIN prd.ProductCategory c ON c.Id=ca.ProductCategoryId WHERE c.CategoryCode=N'PIPE' AND a.AttributeCode=N'ENGINEERING_STANDARD' AND ca.IsSkuAttribute=1 AND ca.IsRequired=0 AND ca.SortOrder=50) THROW 51000,'CATEGORY_MAPPING_INVALID',1;

IF NOT EXISTS(SELECT 1 FROM prd.ProductInternalProfile WHERE ProductId=@pid AND IsPurchasable=1 AND IsStockItem=1 AND StandardCost IS NULL) OR NOT EXISTS(SELECT 1 FROM prd.ProductCommerceProfile WHERE ProductId=@pid AND IsSellable=0 AND IsPublished=0 AND ReferencePrice IS NULL) THROW 51000,'PROFILE_INVALID',1;
IF NOT EXISTS(SELECT 1 FROM org.Vendor WHERE TaxIdNumber=N'22198499' AND VendorName=N'百晨企業有限公司' AND ShortName=N'百晨' AND VendorCode IS NULL AND IsActive=1) THROW 51000,'VENDOR_INVALID',1;
SELECT * FROM prd.Product WHERE Id=@pid;
SELECT * FROM prd.ProductSku WHERE Id=@sid;
SELECT a.AttributeCode,v.ValueNumber,v.ValueText FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId WHERE v.ProductSkuId=@sid;
SELECT * FROM prd.ProductSpec_PlasticPipe WHERE ProductSkuId=@sid;
SELECT * FROM prd.ProductInternalProfile WHERE ProductId=@pid;
SELECT * FROM prd.ProductCommerceProfile WHERE ProductId=@pid;
SELECT sv.*,v.VendorName,v.ShortName,v.VendorCode,v.TaxIdNumber FROM prd.ProductSkuVendor sv JOIN org.Vendor v ON v.Id=sv.VendorId WHERE sv.ProductSkuId=@sid;
SELECT * FROM log.AuditLog WHERE JSON_VALUE(DataJson,'$.ExecutionId')=CONVERT(nvarchar(36),@Execution);
