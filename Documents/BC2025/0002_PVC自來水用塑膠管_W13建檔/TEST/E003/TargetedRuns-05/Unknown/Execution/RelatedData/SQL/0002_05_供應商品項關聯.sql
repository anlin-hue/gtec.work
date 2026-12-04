SET XACT_ABORT ON;
IF @@TRANCOUNT<>1 OR XACT_STATE()<>1 THROW 51000,'SINGLE_TRANSACTION_REQUIRED',1;
DECLARE @cat int=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE' AND IsActive=1);
DECLARE @brand int=(SELECT Id FROM prd.Brand WHERE BrandName=N'南亞' AND IsActive=1);
DECLARE @unit int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'M' AND IsActive=1);
IF @cat IS NULL OR @brand IS NULL OR @unit IS NULL THROW 51000,'MASTER_REQUIRED',1;

DECLARE @sid int=(SELECT s.Id FROM prd.ProductSku s JOIN prd.Product p ON p.Id=s.ProductId WHERE p.ProductName=N'PVC 自來水用塑膠管' AND p.ProductCategoryId=@cat AND p.ProductBrandId=@brand AND p.IsDeleted=0 AND s.SkuName=@SkuName AND s.IsDeleted=0);
DECLARE @vid int=(SELECT Id FROM org.Vendor WHERE TaxIdNumber=N'22198499' AND VendorName=N'百晨企業有限公司' AND IsActive=1);
IF @sid IS NULL OR @vid IS NULL THROW 51000,'SKU_VENDOR_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductSkuVendor WITH(UPDLOCK,HOLDLOCK) WHERE ProductSkuId=@sid AND VendorId=@vid AND
 (PurchaseUnitId<>@unit OR IsActive=0 OR DefaultPurchasePrice IS NOT NULL OR VendorProductCode IS NOT NULL)) THROW 51000,'SKU_VENDOR_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductSkuVendor WITH(UPDLOCK,HOLDLOCK) WHERE ProductSkuId=@sid AND VendorId=@vid)
BEGIN
 INSERT prd.ProductSkuVendor(ProductSkuId,VendorId,PurchaseUnitId) VALUES(@sid,@vid,@unit);
 INSERT log.AuditLog(Action,TargetType,TargetId,ActorUserName,NewValuesJson,DataJson)
 SELECT N'VendorAdd',N'ProductSku',CONVERT(nvarchar(100),@sid),@Actor,
 (SELECT @vid VendorId,@unit PurchaseUnitId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;
