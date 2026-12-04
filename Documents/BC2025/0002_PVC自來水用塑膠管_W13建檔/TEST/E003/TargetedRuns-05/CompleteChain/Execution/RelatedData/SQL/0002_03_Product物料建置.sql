SET XACT_ABORT ON;
IF @@TRANCOUNT<>1 OR XACT_STATE()<>1 THROW 51000,'SINGLE_TRANSACTION_REQUIRED',1;
DECLARE @cat int=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE' AND IsActive=1);
DECLARE @brand int=(SELECT Id FROM prd.Brand WHERE BrandName=N'南亞' AND IsActive=1);
DECLARE @unit int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'M' AND IsActive=1);
IF @cat IS NULL OR @brand IS NULL OR @unit IS NULL THROW 51000,'MASTER_REQUIRED',1;

DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'GTec.Numbering.Product',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @lock<0 THROW 51000,'NUMBER_LOCK_FAILED',1;
DECLARE @type int,@stock bit;
SELECT @type=t.Id,@stock=t.AllowsStock FROM prd.ProductCategory c JOIN prd.ProductType t ON t.Id=c.ProductTypeId WHERE c.Id=@cat AND t.TypeCode=N'MATERIAL' AND t.IsActive=1;
IF @type IS NULL THROW 51000,'TYPE_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.Product WITH(UPDLOCK,HOLDLOCK) WHERE ProductName=N'PVC 自來水用塑膠管' AND
 (IsDeleted=1 OR IsActive=0 OR ProductCategoryId<>@cat OR ISNULL(ProductBrandId,-1)<>@brand OR BaseUnitId<>@unit OR ISNULL(ModelNumber,N'')<>N''))
 THROW 51000,'PRODUCT_CONFLICT',1;
DECLARE @pid int=(SELECT Id FROM prd.Product WITH(UPDLOCK,HOLDLOCK) WHERE ProductName=N'PVC 自來水用塑膠管' AND ProductCategoryId=@cat AND ProductBrandId=@brand AND ISNULL(ModelNumber,N'')=N'');
IF @pid IS NULL
BEGIN
 DECLARE @next int=ISNULL((SELECT MAX(TRY_CONVERT(int,SUBSTRING(ProductCode,6,100))) FROM prd.Product WITH(UPDLOCK,HOLDLOCK) WHERE ProductCode LIKE N'PIPE-%'),0)+1;
 DECLARE @code nvarchar(50)=N'PIPE-'+CASE WHEN @next<100000 THEN RIGHT(N'00000'+CONVERT(nvarchar(10),@next),5) ELSE CONVERT(nvarchar(10),@next) END;
 INSERT prd.Product(ProductCode,ProductName,ProductTypeId,ProductCategoryId,ProductBrandId,BaseUnitId,CreatedBy)
 VALUES(@code,N'PVC 自來水用塑膠管',@type,@cat,@brand,@unit,@Actor);
 SET @pid=CONVERT(int,SCOPE_IDENTITY());
 INSERT prd.ProductInternalProfile(ProductId,IsPurchasable,IsStockItem) VALUES(@pid,1,@stock);
 INSERT prd.ProductCommerceProfile(ProductId) VALUES(@pid);
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetCode,TargetName,ActorUserName,Summary,NewValuesJson,DataJson)
 SELECT N'Create',N'Product',CONVERT(nvarchar(100),@pid),@code,N'PVC 自來水用塑膠管',@Actor,N'BC2025 Batch 0002',
 (SELECT p.* FROM prd.Product p WHERE p.Id=@pid FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;
IF NOT EXISTS(SELECT 1 FROM prd.ProductInternalProfile WHERE ProductId=@pid AND IsPurchasable=1 AND IsStockItem=@stock AND StandardCost IS NULL)
 OR NOT EXISTS(SELECT 1 FROM prd.ProductCommerceProfile WHERE ProductId=@pid AND IsSellable=0 AND IsPublished=0 AND ReferencePrice IS NULL)
 THROW 51000,'PROFILE_CONFLICT',1;
