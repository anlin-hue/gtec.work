-- Batch 0002 / SPEC-v0.7.0-0002-02. Caller owns the single Serializable transaction.
-- Required parameters: @Actor nvarchar(450), @Execution uniqueidentifier.
SET XACT_ABORT ON;
IF @@TRANCOUNT<>1 OR XACT_STATE()<>1 THROW 51000,'SINGLE_TRANSACTION_REQUIRED',1;
IF NULLIF(@Actor,N'') IS NULL THROW 51000,'ACTOR_REQUIRED',1;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'BC2025.0002',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @lock<0 THROW 51000,'BATCH_LOCK_UNAVAILABLE',1;
DECLARE @cat int=(SELECT Id FROM prd.ProductCategory WITH(UPDLOCK,HOLDLOCK) WHERE CategoryCode=N'PIPE' AND IsActive=1);
IF @cat IS NULL THROW 51000,'CATEGORY_REQUIRED',1;
IF EXISTS(SELECT 1 FROM org.Vendor WITH(UPDLOCK,HOLDLOCK) WHERE (TaxIdNumber=N'22198499' OR VendorName=N'百晨企業有限公司' OR ShortName=N'百晨' OR Website LIKE N'%nakosin%') AND
 (ISNULL(TaxIdNumber,N'')<>N'22198499' OR VendorName<>N'百晨企業有限公司' OR ShortName<>N'百晨' OR VendorCode IS NOT NULL OR IsActive<>1 OR ISNULL(VendorNameEn,N'')<>N'NAKOSIN ENTERPRISE CO., LTD.' OR ISNULL(Website,N'')<>N'https://www.nakosin.com.tw'))
 THROW 51000,'VENDOR_IDENTITY_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM org.Vendor WITH(UPDLOCK,HOLDLOCK) WHERE TaxIdNumber=N'22198499')
 INSERT org.Vendor(VendorName,ShortName,VendorCode,TaxIdNumber,VendorNameEn,Website)
 VALUES(N'百晨企業有限公司',N'百晨',NULL,N'22198499',N'NAKOSIN ENTERPRISE CO., LTD.',N'https://www.nakosin.com.tw');

DECLARE @u0 int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'INCH' AND IsActive=1);
IF @u0 IS NULL THROW 51000,'UNIT_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE (AttributeCode=N'NOMINAL_DIAMETER_IN' OR AttributeName=N'公稱管徑') AND
 (AttributeCode<>N'NOMINAL_DIAMETER_IN' OR AttributeName<>N'公稱管徑' OR DataType<>N'Number' OR ISNULL(UnitId,-1)<>ISNULL(@u0,-1) OR IsActive<>1 OR AllowedValuesJson IS NOT NULL))
 THROW 51000,'ATTRIBUTE_CONFLICT_NOMINAL_DIAMETER_IN',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE AttributeCode=N'NOMINAL_DIAMETER_IN')
 INSERT prd.ProductAttribute(AttributeCode,AttributeName,DataType,UnitId,SortOrder)
 VALUES(N'NOMINAL_DIAMETER_IN',N'公稱管徑',N'Number',@u0,10);
DECLARE @a0 int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'NOMINAL_DIAMETER_IN');
IF EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a0 AND (IsSkuAttribute<>1 OR IsRequired<>0 OR SortOrder<>10))
 THROW 51000,'CATEGORY_ATTRIBUTE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a0)
 INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsSkuAttribute,IsRequired,SortOrder) VALUES(@cat,@a0,1,0,10);

DECLARE @u1 int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'MM' AND IsActive=1);
IF @u1 IS NULL THROW 51000,'UNIT_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE (AttributeCode=N'APPROX_INNER_DIAMETER_MM' OR AttributeName=N'近似內徑') AND
 (AttributeCode<>N'APPROX_INNER_DIAMETER_MM' OR AttributeName<>N'近似內徑' OR DataType<>N'Number' OR ISNULL(UnitId,-1)<>ISNULL(@u1,-1) OR IsActive<>1 OR AllowedValuesJson IS NOT NULL))
 THROW 51000,'ATTRIBUTE_CONFLICT_APPROX_INNER_DIAMETER_MM',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE AttributeCode=N'APPROX_INNER_DIAMETER_MM')
 INSERT prd.ProductAttribute(AttributeCode,AttributeName,DataType,UnitId,SortOrder)
 VALUES(N'APPROX_INNER_DIAMETER_MM',N'近似內徑',N'Number',@u1,20);
DECLARE @a1 int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'APPROX_INNER_DIAMETER_MM');
IF EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a1 AND (IsSkuAttribute<>1 OR IsRequired<>0 OR SortOrder<>20))
 THROW 51000,'CATEGORY_ATTRIBUTE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a1)
 INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsSkuAttribute,IsRequired,SortOrder) VALUES(@cat,@a1,1,0,20);

DECLARE @u2 int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'MM' AND IsActive=1);
IF @u2 IS NULL THROW 51000,'UNIT_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE (AttributeCode=N'APPROX_WALL_THICKNESS_MM' OR AttributeName=N'近似壁厚') AND
 (AttributeCode<>N'APPROX_WALL_THICKNESS_MM' OR AttributeName<>N'近似壁厚' OR DataType<>N'Number' OR ISNULL(UnitId,-1)<>ISNULL(@u2,-1) OR IsActive<>1 OR AllowedValuesJson IS NOT NULL))
 THROW 51000,'ATTRIBUTE_CONFLICT_APPROX_WALL_THICKNESS_MM',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE AttributeCode=N'APPROX_WALL_THICKNESS_MM')
 INSERT prd.ProductAttribute(AttributeCode,AttributeName,DataType,UnitId,SortOrder)
 VALUES(N'APPROX_WALL_THICKNESS_MM',N'近似壁厚',N'Number',@u2,30);
DECLARE @a2 int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'APPROX_WALL_THICKNESS_MM');
IF EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a2 AND (IsSkuAttribute<>1 OR IsRequired<>0 OR SortOrder<>30))
 THROW 51000,'CATEGORY_ATTRIBUTE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a2)
 INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsSkuAttribute,IsRequired,SortOrder) VALUES(@cat,@a2,1,0,30);

DECLARE @u3 int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'M' AND IsActive=1);
IF @u3 IS NULL THROW 51000,'UNIT_REQUIRED',1;
IF EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE (AttributeCode=N'LENGTH_M' OR AttributeName=N'長度') AND
 (AttributeCode<>N'LENGTH_M' OR AttributeName<>N'長度' OR DataType<>N'Number' OR ISNULL(UnitId,-1)<>ISNULL(@u3,-1) OR IsActive<>1 OR AllowedValuesJson IS NOT NULL))
 THROW 51000,'ATTRIBUTE_CONFLICT_LENGTH_M',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttribute WHERE AttributeCode=N'LENGTH_M') THROW 51000,'LENGTH_M_REQUIRED',1;
DECLARE @a3 int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'LENGTH_M');
IF EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a3 AND (IsSkuAttribute<>1 OR IsRequired<>0 OR SortOrder<>40))
 THROW 51000,'CATEGORY_ATTRIBUTE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a3)
 INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsSkuAttribute,IsRequired,SortOrder) VALUES(@cat,@a3,1,0,40);

DECLARE @u4 int=NULL;

IF EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE (AttributeCode=N'ENGINEERING_STANDARD' OR AttributeName=N'工程標準') AND
 (AttributeCode<>N'ENGINEERING_STANDARD' OR AttributeName<>N'工程標準' OR DataType<>N'Text' OR ISNULL(UnitId,-1)<>ISNULL(@u4,-1) OR IsActive<>1 OR AllowedValuesJson IS NOT NULL))
 THROW 51000,'ATTRIBUTE_CONFLICT_ENGINEERING_STANDARD',1;
IF NOT EXISTS(SELECT 1 FROM prd.ProductAttribute WITH(UPDLOCK,HOLDLOCK) WHERE AttributeCode=N'ENGINEERING_STANDARD')
 INSERT prd.ProductAttribute(AttributeCode,AttributeName,DataType,UnitId,SortOrder)
 VALUES(N'ENGINEERING_STANDARD',N'工程標準',N'Text',@u4,50);
DECLARE @a4 int=(SELECT Id FROM prd.ProductAttribute WHERE AttributeCode=N'ENGINEERING_STANDARD');
IF EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a4 AND (IsSkuAttribute<>1 OR IsRequired<>0 OR SortOrder<>50))
 THROW 51000,'CATEGORY_ATTRIBUTE_CONFLICT',1;
IF NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute WITH(UPDLOCK,HOLDLOCK) WHERE ProductCategoryId=@cat AND ProductAttributeId=@a4)
 INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsSkuAttribute,IsRequired,SortOrder) VALUES(@cat,@a4,1,0,50);
