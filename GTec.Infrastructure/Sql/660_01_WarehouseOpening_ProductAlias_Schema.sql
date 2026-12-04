-- 660_01 | ProductAlias schema only. Run before 660_02; never executes automatically.
-- Baseline: 659 R04 + 659_TestProcurixDb_SchemaOnly_20261027.sql.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GTec.660.ProductAlias.Schema',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
 IF @lock<0 THROW 51660,N'Cannot acquire ProductAlias schema lock.',1;
 IF OBJECT_ID(N'prd.Product',N'U') IS NULL THROW 51660,N'Expected prd.Product is missing.',1;
 IF OBJECT_ID(N'prd.ProductAlias',N'U') IS NULL
 BEGIN
  CREATE TABLE prd.ProductAlias
  (
   Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductAlias PRIMARY KEY,
   ProductId int NOT NULL,
   AliasName nvarchar(200) COLLATE Latin1_General_100_CI_AS_SC NOT NULL,
   AliasType nvarchar(30) NOT NULL CONSTRAINT DF_ProductAlias_Type DEFAULT N'Engineering',
   IsActive bit NOT NULL CONSTRAINT DF_ProductAlias_Active DEFAULT 1,
   CreatedAt datetime2(7) NOT NULL CONSTRAINT DF_ProductAlias_Created DEFAULT SYSUTCDATETIME(),
   UpdatedAt datetime2(7) NULL,
   CONSTRAINT FK_ProductAlias_Product FOREIGN KEY(ProductId) REFERENCES prd.Product(Id),
   CONSTRAINT CK_ProductAlias_Name CHECK(LEN(AliasName)>0 AND DATALENGTH(AliasName)=DATALENGTH(LTRIM(RTRIM(AliasName)))),
   CONSTRAINT CK_ProductAlias_Type CHECK(LEN(LTRIM(RTRIM(AliasType)))>0)
  );
  CREATE UNIQUE INDEX UX_ProductAlias_Product_Name ON prd.ProductAlias(ProductId,AliasName);
  CREATE INDEX IX_ProductAlias_Name_Active ON prd.ProductAlias(AliasName,IsActive);
 END;
 -- Refuse to silently reuse a differently shaped pre-existing object.
 IF (SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'prd.ProductAlias'))<>7
  THROW 51660,N'Incompatible ProductAlias column count.',1;
 IF EXISTS (
  SELECT 1 FROM (VALUES
   (N'Id',N'int',4,0,0),(N'ProductId',N'int',4,0,0),(N'AliasName',N'nvarchar',400,0,0),
   (N'AliasType',N'nvarchar',60,0,0),(N'IsActive',N'bit',1,0,0),
   (N'CreatedAt',N'datetime2',8,0,7),(N'UpdatedAt',N'datetime2',8,1,7)
  ) e(n,t,l,nullable,sc)
  LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'prd.ProductAlias') AND c.name=e.n
  WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id)<>e.t OR c.max_length<>e.l OR c.is_nullable<>e.nullable OR c.scale<>e.sc)
  THROW 51660,N'Incompatible ProductAlias column shape.',1;
 IF COLUMNPROPERTY(OBJECT_ID(N'prd.ProductAlias'),N'Id','IsIdentity')<>1
  OR (SELECT collation_name FROM sys.columns WHERE object_id=OBJECT_ID(N'prd.ProductAlias') AND name=N'AliasName')<>N'Latin1_General_100_CI_AS_SC'
  THROW 51660,N'Incompatible ProductAlias identity or case-insensitive collation.',1;
 IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id
  WHERE f.parent_object_id=OBJECT_ID(N'prd.ProductAlias') AND f.name=N'FK_ProductAlias_Product'
   AND f.referenced_object_id=OBJECT_ID(N'prd.Product') AND f.delete_referential_action=0 AND f.is_disabled=0 AND f.is_not_trusted=0
   AND COL_NAME(fc.parent_object_id,fc.parent_column_id)=N'ProductId' AND COL_NAME(fc.referenced_object_id,fc.referenced_column_id)=N'Id')
  THROW 51660,N'Incompatible ProductAlias FK.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'prd.ProductAlias') AND is_primary_key=1 AND name=N'PK_ProductAlias')
  THROW 51660,N'ProductAlias primary key missing.',1;
 IF EXISTS(SELECT 1 FROM (VALUES(N'UX_ProductAlias_Product_Name',1,N'ProductId',N'AliasName'),(N'IX_ProductAlias_Name_Active',0,N'AliasName',N'IsActive')) e(n,u,c1,c2)
  LEFT JOIN sys.indexes i ON i.object_id=OBJECT_ID(N'prd.ProductAlias') AND i.name=e.n
  WHERE i.index_id IS NULL OR i.is_unique<>e.u OR i.is_disabled=1 OR i.has_filter=1
   OR (SELECT COUNT(*) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)<>2
   OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=1 AND COL_NAME(ic.object_id,ic.column_id)=e.c1)
   OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=2 AND COL_NAME(ic.object_id,ic.column_id)=e.c2))
  THROW 51660,N'Incompatible ProductAlias indexes.',1;
 IF (SELECT COUNT(*) FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'prd.ProductAlias') AND name IN(N'CK_ProductAlias_Name',N'CK_ProductAlias_Type') AND is_disabled=0 AND is_not_trusted=0)<>2
  THROW 51660,N'ProductAlias validation constraints missing/disabled.',1;
 IF (SELECT COUNT(*) FROM sys.default_constraints WHERE parent_object_id=OBJECT_ID(N'prd.ProductAlias') AND name IN(N'DF_ProductAlias_Type',N'DF_ProductAlias_Active',N'DF_ProductAlias_Created'))<>3
  THROW 51660,N'ProductAlias defaults missing.',1;
 -- Verify definitions as well as names, so a same-named weaker constraint cannot pass.
 IF EXISTS(SELECT 1 FROM (VALUES
  (N'CK_ProductAlias_Name',N'lenaliasname>0anddatalengthaliasname=datalengthltrimrtrimaliasname'),
  (N'CK_ProductAlias_Type',N'lenltrimrtrimaliasType>0')
 ) e(n,expected) JOIN sys.check_constraints c ON c.parent_object_id=OBJECT_ID(N'prd.ProductAlias') AND c.name=e.n
 WHERE LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(c.definition,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N'')) COLLATE Latin1_General_100_CI_AS_SC<>e.expected COLLATE Latin1_General_100_CI_AS_SC)
  THROW 51660,N'ProductAlias validation constraint definition differs.',1;
 IF EXISTS(SELECT 1 FROM (VALUES(N'AliasType',N'n''engineering'''),(N'IsActive',N'1'),(N'CreatedAt',N'sysutcdatetime')) e(n,expected)
  JOIN sys.columns c ON c.object_id=OBJECT_ID(N'prd.ProductAlias') AND c.name=e.n
  LEFT JOIN sys.default_constraints d ON d.object_id=c.default_object_id
  WHERE d.object_id IS NULL OR LOWER(REPLACE(REPLACE(REPLACE(d.definition,N'(',N''),N')',N''),N' ',N'')) COLLATE Latin1_General_100_CI_AS_SC<>e.expected COLLATE Latin1_General_100_CI_AS_SC)
  THROW 51660,N'ProductAlias default definition differs.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns c ON c.object_id=i.object_id AND c.index_id=i.index_id
  WHERE i.object_id=OBJECT_ID(N'prd.ProductAlias') AND i.is_primary_key=1 AND c.key_ordinal=1 AND COL_NAME(c.object_id,c.column_id)=N'Id'
  AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=1)
  THROW 51660,N'ProductAlias primary key columns differ.',1;
 COMMIT;
 PRINT N'660_01 ProductAlias schema verified. No business data inserted.';
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
