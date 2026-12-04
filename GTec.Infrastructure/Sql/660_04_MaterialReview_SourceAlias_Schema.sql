-- 660_04 | R12 Material Review schema repair (no business data changes).
-- Select the intended database in SSMS before execution. No USE / fixed DB name.
-- Model: ProductSkuSourceAlias.cs, MaterialReviewConfiguration.cs, InventoryConfiguration.Audit.
-- Uploaded schema 2026-10-30: both tables absent; prd.ProductSku and inv.OpeningBalanceBatch present.
-- Run manually, then open MaterialReview. No Migration, no app-start execution.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT<>0 THROW 51664,N'660_04 requires no ambient transaction.',1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GTec.660.MaterialReview.Schema',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
 IF @lock<0 THROW 51664,N'Cannot acquire MaterialReview schema lock.',1;
 -- Existing parent tables must already match the referenced int primary keys.
 IF EXISTS(SELECT 1 FROM (VALUES(N'prd.ProductSku'),(N'inv.OpeningBalanceBatch')) e(n)
  LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(e.n,N'U') AND c.name=N'Id'
  WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id)<>N'int' OR c.is_nullable<>0
   OR NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
    WHERE i.object_id=c.object_id AND i.is_primary_key=1 AND i.is_disabled=0 AND ic.column_id=c.column_id AND ic.key_ordinal=1
     AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=1))
  THROW 51664,N'Expected ProductSku / OpeningBalanceBatch int primary key is missing or incompatible.',1;
 IF EXISTS(SELECT 1 FROM (VALUES(N'prd.ProductSkuSourceAlias'),(N'inv.OpeningMaterialDecision')) e(n)
  WHERE OBJECT_ID(e.n) IS NOT NULL AND OBJECT_ID(e.n,N'U') IS NULL)
  THROW 51664,N'A required table name is occupied by a different object type.',1;
 IF OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U') IS NULL
 BEGIN
  -- Dynamic DDL keeps incompatible pre-existing objects out of column-binding compilation.
  EXEC(N'CREATE TABLE [prd].[ProductSkuSourceAlias]
(
 [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ProductSkuSourceAlias] PRIMARY KEY,
 [SourceHash] nvarchar(64) NOT NULL,
 [SourceJson] nvarchar(max) NOT NULL,
 [ProductSkuId] int NOT NULL,
 [IsActive] bit NOT NULL,
 [RowVersion] rowversion NOT NULL,
 [CreatedAt] datetime2(7) NOT NULL CONSTRAINT [DF_ProductSkuSourceAlias_CreatedAt] DEFAULT SYSUTCDATETIME(),
 [CreatedBy] nvarchar(450) NULL,
 [UpdatedAt] datetime2(7) NULL,
 [UpdatedBy] nvarchar(450) NULL,
 CONSTRAINT [FK_ProductSkuSourceAlias_ProductSku_ProductSkuId] FOREIGN KEY ([ProductSkuId]) REFERENCES [prd].[ProductSku]([Id])
);
CREATE UNIQUE INDEX [IX_ProductSkuSourceAlias_SourceHash] ON [prd].[ProductSkuSourceAlias]([SourceHash]);
CREATE INDEX [IX_ProductSkuSourceAlias_ProductSkuId] ON [prd].[ProductSkuSourceAlias]([ProductSkuId]);');
 END;
 IF OBJECT_ID(N'inv.OpeningMaterialDecision',N'U') IS NULL
 BEGIN
  -- Dynamic DDL keeps incompatible pre-existing objects out of column-binding compilation.
  EXEC(N'CREATE TABLE [inv].[OpeningMaterialDecision]
(
 [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_OpeningMaterialDecision] PRIMARY KEY,
 [OpeningBalanceBatchId] int NULL,
 [SourceSkuId] int NULL,
 [MatchedSkuId] int NULL,
 [SourceKind] nvarchar(20) NOT NULL,
 [SourceReference] nvarchar(160) NOT NULL,
 [SourceHash] nvarchar(64) NOT NULL,
 [TargetHash] nvarchar(64) NULL,
 [SourceJson] nvarchar(max) NOT NULL,
 [Decision] nvarchar(30) NOT NULL,
 [CreatedAt] datetime2(7) NOT NULL,
 [CreatedBy] nvarchar(450) NULL,
 CONSTRAINT [FK_OpeningMaterialDecision_OpeningBalanceBatch_OpeningBalanceBatchId] FOREIGN KEY ([OpeningBalanceBatchId]) REFERENCES [inv].[OpeningBalanceBatch]([Id]),
 CONSTRAINT [FK_OpeningMaterialDecision_ProductSku_SourceSkuId] FOREIGN KEY ([SourceSkuId]) REFERENCES [prd].[ProductSku]([Id]),
 CONSTRAINT [FK_OpeningMaterialDecision_ProductSku_MatchedSkuId] FOREIGN KEY ([MatchedSkuId]) REFERENCES [prd].[ProductSku]([Id]),
 CONSTRAINT [CK_OpeningMaterialDecision_SourceKind] CHECK ([SourceKind] IN (N''Master'',N''Excel'',N''Image'',N''Draft'')),
 CONSTRAINT [CK_OpeningMaterialDecision_Decision] CHECK ([Decision] IN (N''UseExisting'',N''KeepCurrent'',N''SameMaterial'',N''NotDuplicate'',N''Cleanup'',N''AliasEnabled'',N''AliasDisabled''))
);
CREATE INDEX [IX_OpeningMaterialDecision_SourceKind_SourceReference_SourceHash] ON [inv].[OpeningMaterialDecision]([SourceKind],[SourceReference],[SourceHash]);
CREATE INDEX [IX_OpeningMaterialDecision_OpeningBalanceBatchId_CreatedAt] ON [inv].[OpeningMaterialDecision]([OpeningBalanceBatchId],[CreatedAt]);
CREATE INDEX [IX_OpeningMaterialDecision_SourceSkuId] ON [inv].[OpeningMaterialDecision]([SourceSkuId]);
CREATE INDEX [IX_OpeningMaterialDecision_MatchedSkuId] ON [inv].[OpeningMaterialDecision]([MatchedSkuId]);');
 END;
 -- Existing object guard: never silently accept or alter a differently shaped table.
 DECLARE @ExpectedColumns TABLE(ObjectName nvarchar(256),ColumnName sysname,TypeName sysname,MaxLength smallint,Nullable bit,Scale tinyint);
 INSERT INTO @ExpectedColumns VALUES
 (N'prd.ProductSkuSourceAlias',N'Id',N'int',4,0,0),
 (N'prd.ProductSkuSourceAlias',N'SourceHash',N'nvarchar',128,0,0),
 (N'prd.ProductSkuSourceAlias',N'SourceJson',N'nvarchar',-1,0,0),
 (N'prd.ProductSkuSourceAlias',N'ProductSkuId',N'int',4,0,0),
 (N'prd.ProductSkuSourceAlias',N'IsActive',N'bit',1,0,0),
 (N'prd.ProductSkuSourceAlias',N'RowVersion',N'timestamp',8,0,0),
 (N'prd.ProductSkuSourceAlias',N'CreatedAt',N'datetime2',8,0,7),
 (N'prd.ProductSkuSourceAlias',N'CreatedBy',N'nvarchar',900,1,0),
 (N'prd.ProductSkuSourceAlias',N'UpdatedAt',N'datetime2',8,1,7),
 (N'prd.ProductSkuSourceAlias',N'UpdatedBy',N'nvarchar',900,1,0),
 (N'inv.OpeningMaterialDecision',N'Id',N'int',4,0,0),
 (N'inv.OpeningMaterialDecision',N'OpeningBalanceBatchId',N'int',4,1,0),
 (N'inv.OpeningMaterialDecision',N'SourceSkuId',N'int',4,1,0),
 (N'inv.OpeningMaterialDecision',N'MatchedSkuId',N'int',4,1,0),
 (N'inv.OpeningMaterialDecision',N'SourceKind',N'nvarchar',40,0,0),
 (N'inv.OpeningMaterialDecision',N'SourceReference',N'nvarchar',320,0,0),
 (N'inv.OpeningMaterialDecision',N'SourceHash',N'nvarchar',128,0,0),
 (N'inv.OpeningMaterialDecision',N'TargetHash',N'nvarchar',128,1,0),
 (N'inv.OpeningMaterialDecision',N'SourceJson',N'nvarchar',-1,0,0),
 (N'inv.OpeningMaterialDecision',N'Decision',N'nvarchar',60,0,0),
 (N'inv.OpeningMaterialDecision',N'CreatedAt',N'datetime2',8,0,7),
 (N'inv.OpeningMaterialDecision',N'CreatedBy',N'nvarchar',900,1,0);
 IF EXISTS(SELECT 1 FROM @ExpectedColumns e LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(e.ObjectName,N'U') AND c.name=e.ColumnName
  WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id)<>e.TypeName OR c.max_length<>e.MaxLength OR c.is_nullable<>e.Nullable OR c.scale<>e.Scale OR c.is_computed<>0)
  THROW 51664,N'Existing MaterialReview column shape differs from the current model.',1;
 IF EXISTS(SELECT 1 FROM (VALUES(N'prd.ProductSkuSourceAlias',10),(N'inv.OpeningMaterialDecision',12)) e(n,cnt)
  WHERE (SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(e.n,N'U'))<>e.cnt)
  THROW 51664,N'Existing MaterialReview column count differs from the current model.',1;
 IF EXISTS(SELECT 1 FROM (VALUES(N'prd.ProductSkuSourceAlias'),(N'inv.OpeningMaterialDecision')) e(n)
  WHERE NOT EXISTS(SELECT 1 FROM sys.identity_columns c WHERE c.object_id=OBJECT_ID(e.n,N'U') AND c.name=N'Id'
   AND CONVERT(bigint,c.seed_value)=1 AND CONVERT(bigint,c.increment_value)=1))
  THROW 51664,N'Existing MaterialReview identity differs.',1;
 DECLARE @ExpectedIndexes TABLE(ObjectName nvarchar(256),IndexName sysname,IsUnique bit,IsPrimary bit,KeyColumns nvarchar(500));
 INSERT INTO @ExpectedIndexes VALUES
 (N'prd.ProductSkuSourceAlias',N'PK_ProductSkuSourceAlias',1,1,N'[Id]'),
 (N'prd.ProductSkuSourceAlias',N'IX_ProductSkuSourceAlias_SourceHash',1,0,N'[SourceHash]'),
 (N'prd.ProductSkuSourceAlias',N'IX_ProductSkuSourceAlias_ProductSkuId',0,0,N'[ProductSkuId]'),
 (N'inv.OpeningMaterialDecision',N'PK_OpeningMaterialDecision',1,1,N'[Id]'),
 (N'inv.OpeningMaterialDecision',N'IX_OpeningMaterialDecision_SourceKind_SourceReference_SourceHash',0,0,N'[SourceKind],[SourceReference],[SourceHash]'),
 (N'inv.OpeningMaterialDecision',N'IX_OpeningMaterialDecision_OpeningBalanceBatchId_CreatedAt',0,0,N'[OpeningBalanceBatchId],[CreatedAt]'),
 (N'inv.OpeningMaterialDecision',N'IX_OpeningMaterialDecision_SourceSkuId',0,0,N'[SourceSkuId]'),
 (N'inv.OpeningMaterialDecision',N'IX_OpeningMaterialDecision_MatchedSkuId',0,0,N'[MatchedSkuId]');
 IF EXISTS(SELECT 1 FROM @ExpectedIndexes e LEFT JOIN sys.indexes i ON i.object_id=OBJECT_ID(e.ObjectName,N'U') AND i.name=e.IndexName
  WHERE i.index_id IS NULL OR i.is_unique<>e.IsUnique OR i.is_primary_key<>e.IsPrimary OR i.is_disabled<>0 OR i.has_filter<>0
   OR COALESCE((SELECT STRING_AGG(CONVERT(nvarchar(max),QUOTENAME(c.name)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal)
    FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
    WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0),N'')<>e.KeyColumns
   OR EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND (ic.is_included_column=1 OR ic.is_descending_key=1)))
  THROW 51664,N'Existing MaterialReview PK / index differs, is filtered or disabled.',1;
 DECLARE @ExpectedFks TABLE(ObjectName nvarchar(256),FkName sysname,ColumnName sysname,ReferencedObject nvarchar(256));
 INSERT INTO @ExpectedFks VALUES
 (N'prd.ProductSkuSourceAlias',N'FK_ProductSkuSourceAlias_ProductSku_ProductSkuId',N'ProductSkuId',N'prd.ProductSku'),
 (N'inv.OpeningMaterialDecision',N'FK_OpeningMaterialDecision_OpeningBalanceBatch_OpeningBalanceBatchId',N'OpeningBalanceBatchId',N'inv.OpeningBalanceBatch'),
 (N'inv.OpeningMaterialDecision',N'FK_OpeningMaterialDecision_ProductSku_SourceSkuId',N'SourceSkuId',N'prd.ProductSku'),
 (N'inv.OpeningMaterialDecision',N'FK_OpeningMaterialDecision_ProductSku_MatchedSkuId',N'MatchedSkuId',N'prd.ProductSku');
 IF EXISTS(SELECT 1 FROM @ExpectedFks e LEFT JOIN sys.foreign_keys f ON f.parent_object_id=OBJECT_ID(e.ObjectName,N'U') AND f.name=e.FkName
  WHERE f.object_id IS NULL OR f.referenced_object_id<>OBJECT_ID(e.ReferencedObject,N'U') OR f.is_disabled<>0 OR f.is_not_trusted<>0
   OR f.delete_referential_action<>0 OR f.update_referential_action<>0
   OR (SELECT COUNT(*) FROM sys.foreign_key_columns k WHERE k.constraint_object_id=f.object_id)<>1
   OR NOT EXISTS(SELECT 1 FROM sys.foreign_key_columns k WHERE k.constraint_object_id=f.object_id
    AND COL_NAME(k.parent_object_id,k.parent_column_id)=e.ColumnName AND COL_NAME(k.referenced_object_id,k.referenced_column_id)=N'Id'))
  THROW 51664,N'Existing MaterialReview FK differs, is disabled or untrusted.',1;
 -- Compare against checks parsed by the same SQL Server engine: IN can be
 -- persisted as an equivalent OR expression in sys.check_constraints.
 CREATE TABLE #GTec66004ExpectedChecks
 (
  [SourceKind] nvarchar(20) NOT NULL CHECK ([SourceKind] IN (N'Master',N'Excel',N'Image',N'Draft')),
  [Decision] nvarchar(30) NOT NULL CHECK ([Decision] IN (N'UseExisting',N'KeepCurrent',N'SameMaterial',N'NotDuplicate',N'Cleanup',N'AliasEnabled',N'AliasDisabled'))
 );
 DECLARE @ExpectedChecks TABLE(CheckName sysname,Expected nvarchar(1000));
 INSERT INTO @ExpectedChecks
 SELECT CASE col.name WHEN N'SourceKind' THEN N'CK_OpeningMaterialDecision_SourceKind' ELSE N'CK_OpeningMaterialDecision_Decision' END,
  LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(c.definition,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),CHAR(9),N''),CHAR(13),N''),CHAR(10),N''))
 FROM tempdb.sys.check_constraints c JOIN tempdb.sys.columns col ON col.object_id=c.parent_object_id AND col.column_id=c.parent_column_id
 WHERE c.parent_object_id=OBJECT_ID(N'tempdb..#GTec66004ExpectedChecks');
 IF (SELECT COUNT(*) FROM @ExpectedChecks)<>2 THROW 51664,N'Cannot normalize the expected check definitions.',1;
 IF EXISTS(SELECT 1 FROM @ExpectedChecks e LEFT JOIN sys.check_constraints c ON c.parent_object_id=OBJECT_ID(N'inv.OpeningMaterialDecision',N'U') AND c.name=e.CheckName
  WHERE c.object_id IS NULL OR c.is_disabled<>0 OR c.is_not_trusted<>0
   OR LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(c.definition,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),CHAR(9),N''),CHAR(13),N''),CHAR(10),N'')) COLLATE Latin1_General_100_CI_AS_SC<>e.Expected COLLATE Latin1_General_100_CI_AS_SC)
  THROW 51664,N'Existing MaterialReview Check Constraint differs, is disabled or untrusted.',1;
 -- Only SourceAlias.CreatedAt has an EF-configured SQL default. Decision.CreatedAt is supplied by the service.
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.default_constraints d ON d.object_id=c.default_object_id
  WHERE c.object_id=OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U') AND c.name=N'CreatedAt'
   AND LOWER(REPLACE(REPLACE(REPLACE(d.definition,N'(',N''),N')',N''),N' ',N''))=N'sysutcdatetime')
  THROW 51664,N'ProductSkuSourceAlias.CreatedAt SQL default differs.',1;
 IF (SELECT COUNT(*) FROM sys.default_constraints WHERE parent_object_id=OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'))<>1
  OR EXISTS(SELECT 1 FROM sys.default_constraints WHERE parent_object_id=OBJECT_ID(N'inv.OpeningMaterialDecision',N'U'))
  THROW 51664,N'Existing MaterialReview SQL defaults differ from the configured model.',1;
 DROP TABLE #GTec66004ExpectedChecks;
 COMMIT TRANSACTION;
 SELECT DB_NAME() AS CurrentDatabase,N'660_04 schema verified' AS Result;
 SELECT s.name AS SchemaName,t.name AS TableName,COUNT(c.column_id) AS ColumnCount
 FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id JOIN sys.columns c ON c.object_id=t.object_id
 WHERE t.object_id IN(OBJECT_ID(N'prd.ProductSkuSourceAlias',N'U'),OBJECT_ID(N'inv.OpeningMaterialDecision',N'U'))
 GROUP BY s.name,t.name;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
