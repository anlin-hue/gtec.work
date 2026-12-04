SET XACT_ABORT ON;
IF @@TRANCOUNT<>1 OR XACT_STATE()<>1 THROW 51000,'SINGLE_TRANSACTION_REQUIRED',1;
DECLARE @cat int=(SELECT Id FROM prd.ProductCategory WHERE CategoryCode=N'PIPE' AND IsActive=1);
DECLARE @brand int=(SELECT Id FROM prd.Brand WHERE BrandName=N'南亞' AND IsActive=1);
DECLARE @unit int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'M' AND IsActive=1);
IF @cat IS NULL OR @brand IS NULL OR @unit IS NULL THROW 51000,'MASTER_REQUIRED',1;

DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'GTec.Numbering.ProductSkuCrud',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @lock<0 THROW 51000,'NUMBER_LOCK_FAILED',1;
EXEC @lock=sys.sp_getapplock @Resource=N'GTec.Numbering.ProductSku',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @lock<0 THROW 51000,'NUMBER_LOCK_FAILED',1;
DECLARE @pid int=(SELECT Id FROM prd.Product WHERE ProductName=N'PVC 自來水用塑膠管' AND ProductCategoryId=@cat AND ProductBrandId=@brand AND IsDeleted=0 AND IsActive=1);
IF @pid IS NULL THROW 51000,'PRODUCT_REQUIRED',1;
DECLARE @sid int=(SELECT Id FROM prd.ProductSku WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid AND SkuName=@SkuName);
IF @sid IS NULL
BEGIN
 IF EXISTS(SELECT 1 FROM prd.ProductSku WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid) THROW 51000,'SKU_REVIEW_REQUIRED',1;
 DECLARE @code nvarchar(80)=(SELECT ProductCode+N'-00001' FROM prd.Product WHERE Id=@pid);
 INSERT prd.ProductSku(ProductId,SkuCode,SkuName,BaseUnitId,IsDefault) VALUES(@pid,@code,@SkuName,@unit,1);
 SET @sid=CONVERT(int,SCOPE_IDENTITY());
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetCode,TargetName,ActorUserName,NewValuesJson,DataJson)
 SELECT N'Create',N'ProductSku',CONVERT(nvarchar(100),@sid),@code,@SkuName,@Actor,
 (SELECT s.* FROM prd.ProductSku s WHERE s.Id=@sid FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;
IF EXISTS(SELECT 1 FROM prd.ProductSku WHERE Id=@sid AND(IsDeleted=1 OR IsActive=0 OR IsDefault=0 OR BaseUnitId<>@unit OR ManufacturerPartNumber IS NOT NULL))
 THROW 51000,'SKU_CONFLICT',1;

DECLARE @a_NOMINAL_DIAMETER_IN int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'NOMINAL_DIAMETER_IN' AND IsActive=1);
IF @a_NOMINAL_DIAMETER_IN IS NULL THROW 51000,'ATTRIBUTE_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttributeValue WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_NOMINAL_DIAMETER_IN AND
 (ISNULL(ValueNumber,-999)<>0.375 OR ValueText IS NOT NULL OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL))
 THROW 51000,'VALUE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_NOMINAL_DIAMETER_IN)
BEGIN
 INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueNumber) VALUES(@pid,@sid,@a_NOMINAL_DIAMETER_IN,0.375);
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetName,ActorUserName,NewValuesJson,DataJson)
 SELECT N'AttributeAdd',N'ProductSku',CONVERT(nvarchar(100),@sid),@SkuName,@Actor,
 (SELECT N'NOMINAL_DIAMETER_IN' AttributeCode,0.375 Value FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;

DECLARE @a_APPROX_INNER_DIAMETER_MM int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'APPROX_INNER_DIAMETER_MM' AND IsActive=1);
IF @a_APPROX_INNER_DIAMETER_MM IS NULL THROW 51000,'ATTRIBUTE_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttributeValue WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_APPROX_INNER_DIAMETER_MM AND
 (ISNULL(ValueNumber,-999)<>13 OR ValueText IS NOT NULL OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL))
 THROW 51000,'VALUE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_APPROX_INNER_DIAMETER_MM)
BEGIN
 INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueNumber) VALUES(@pid,@sid,@a_APPROX_INNER_DIAMETER_MM,13);
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetName,ActorUserName,NewValuesJson,DataJson)
 SELECT N'AttributeAdd',N'ProductSku',CONVERT(nvarchar(100),@sid),@SkuName,@Actor,
 (SELECT N'APPROX_INNER_DIAMETER_MM' AttributeCode,13 Value FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;

DECLARE @a_APPROX_WALL_THICKNESS_MM int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'APPROX_WALL_THICKNESS_MM' AND IsActive=1);
IF @a_APPROX_WALL_THICKNESS_MM IS NULL THROW 51000,'ATTRIBUTE_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttributeValue WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_APPROX_WALL_THICKNESS_MM AND
 (ISNULL(ValueNumber,-999)<>2.5 OR ValueText IS NOT NULL OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL))
 THROW 51000,'VALUE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_APPROX_WALL_THICKNESS_MM)
BEGIN
 INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueNumber) VALUES(@pid,@sid,@a_APPROX_WALL_THICKNESS_MM,2.5);
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetName,ActorUserName,NewValuesJson,DataJson)
 SELECT N'AttributeAdd',N'ProductSku',CONVERT(nvarchar(100),@sid),@SkuName,@Actor,
 (SELECT N'APPROX_WALL_THICKNESS_MM' AttributeCode,2.5 Value FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;

DECLARE @a_LENGTH_M int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'LENGTH_M' AND IsActive=1);
IF @a_LENGTH_M IS NULL THROW 51000,'ATTRIBUTE_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttributeValue WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_LENGTH_M AND
 (ISNULL(ValueNumber,-999)<>4 OR ValueText IS NOT NULL OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL))
 THROW 51000,'VALUE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_LENGTH_M)
BEGIN
 INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueNumber) VALUES(@pid,@sid,@a_LENGTH_M,4);
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetName,ActorUserName,NewValuesJson,DataJson)
 SELECT N'AttributeAdd',N'ProductSku',CONVERT(nvarchar(100),@sid),@SkuName,@Actor,
 (SELECT N'LENGTH_M' AttributeCode,4 Value FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;

DECLARE @a_ENGINEERING_STANDARD int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'ENGINEERING_STANDARD' AND IsActive=1);
IF @a_ENGINEERING_STANDARD IS NULL THROW 51000,'ATTRIBUTE_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttributeValue WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_ENGINEERING_STANDARD AND
 (ISNULL(ValueText,N'')<>N'CNS 4053-1' OR ValueNumber IS NOT NULL OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL))
 THROW 51000,'VALUE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue WITH(UPDLOCK,HOLDLOCK) WHERE ProductId=@pid AND ProductSkuId=@sid AND ProductAttributeId=@a_ENGINEERING_STANDARD)
BEGIN
 INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueText) VALUES(@pid,@sid,@a_ENGINEERING_STANDARD,N'CNS 4053-1');
 INSERT log.AuditLog(Action,TargetType,TargetId,TargetName,ActorUserName,NewValuesJson,DataJson)
 SELECT N'AttributeAdd',N'ProductSku',CONVERT(nvarchar(100),@sid),@SkuName,@Actor,
 (SELECT N'ENGINEERING_STANDARD' AttributeCode,N'CNS 4053-1' Value FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT N'0002' BatchId,@Execution ExecutionId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
END;

IF EXISTS(SELECT 1 FROM prd.ProductSpec_PlasticPipe WHERE ProductSkuId=@sid AND (NominalDiameter<>N'3/8' OR OuterDiameter IS NOT NULL OR ISNULL(Thickness,-1)<>2.5 OR ISNULL(Length,-1)<>4)) THROW 51000,'TYPED_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductSpec_PlasticPipe WHERE ProductSkuId=@sid)
 INSERT prd.ProductSpec_PlasticPipe(ProductSkuId,NominalDiameter,OuterDiameter,Thickness,Length) VALUES(@sid,N'3/8',NULL,2.5,4);
