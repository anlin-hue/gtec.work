-- 648: run against the completed 647 database before deploying the 648 application.
-- Pause application writers while running. Owns one transaction; reruns insert only missing translations.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 PRINT '648 PRE-CHECK';
 DECLARE @lockResult int;
 EXEC @lockResult=sys.sp_getapplock @Resource=N'GTec.Procurix.648.Localization',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
 IF @lockResult<0 THROW 51648,'Unable to acquire localization upgrade lock.',1;
 IF OBJECT_ID(N'cmn.CodeList',N'U') IS NULL OR OBJECT_ID(N'cmn.Unit',N'U') IS NULL
    THROW 51648,'Expected 647 cmn.CodeList and cmn.Unit tables are missing.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'cmn.CodeList') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int')
    OR NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'cmn.Unit') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int')
    THROW 51648,'Master primary key type conflicts with the int convention.',1;
 DECLARE @MasterRows bigint;
 SELECT @MasterRows=COUNT_BIG(*) FROM [cmn].[CodeList] WITH(TABLOCKX,HOLDLOCK);
 SELECT @MasterRows=COUNT_BIG(*) FROM [cmn].[Unit] WITH(TABLOCKX,HOLDLOCK);
 IF EXISTS(SELECT 1 FROM [cmn].[CodeList] WHERE Name IS NULL OR LEN(LTRIM(RTRIM(Name)))=0)
    OR EXISTS(SELECT 1 FROM [cmn].[Unit] WHERE UnitName IS NULL OR LEN(LTRIM(RTRIM(UnitName)))=0)
    THROW 51648,'A master display name is empty; review before seeding translations.',1;
 DECLARE @Expected TABLE(TableName sysname,ColumnName sysname,TypeName sysname,MaxLength smallint,Scale tinyint,Nullable bit,IsIdentity bit);
 INSERT @Expected VALUES
(N'CodeListTranslation',N'Id',N'int',4,0,0,1),
(N'CodeListTranslation',N'CodeListId',N'int',4,0,0,0),
(N'CodeListTranslation',N'Culture',N'nvarchar',40,0,0,0),
(N'CodeListTranslation',N'Name',N'nvarchar',200,0,0,0),
(N'CodeListTranslation',N'Description',N'nvarchar',510,0,1,0),
(N'CodeListTranslation',N'CreatedAt',N'datetime2',8,7,0,0),
(N'CodeListTranslation',N'UpdatedAt',N'datetime2',8,7,1,0);
 IF OBJECT_ID(N'cmn.CodeListTranslation') IS NOT NULL AND OBJECT_ID(N'cmn.CodeListTranslation',N'U') IS NULL
    THROW 51648,'cmn.CodeListTranslation is not a user table.',1;
 IF OBJECT_ID(N'cmn.CodeListTranslation',N'U') IS NULL
 BEGIN
    EXEC sys.sp_executesql N'CREATE TABLE [cmn].[CodeListTranslation] ([Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_CodeListTranslation] PRIMARY KEY, [CodeListId] int NOT NULL, [Culture] nvarchar(20) NOT NULL,[Name] nvarchar(100) NOT NULL,[Description] nvarchar(255) NULL, [CreatedAt] datetime2(7) NOT NULL CONSTRAINT [DF_CodeListTranslation_CreatedAt] DEFAULT(SYSUTCDATETIME()), [UpdatedAt] datetime2(7) NULL, CONSTRAINT [FK_CodeListTranslation_CodeList] FOREIGN KEY([CodeListId]) REFERENCES [cmn].[CodeList]([Id])); CREATE UNIQUE INDEX [UX_CodeListTranslation_CodeListId_Culture] ON [cmn].[CodeListTranslation]([CodeListId],[Culture]);';
    PRINT 'Created cmn.CodeListTranslation';
 END;
 INSERT @Expected VALUES
(N'UnitTranslation',N'Id',N'int',4,0,0,1),
(N'UnitTranslation',N'UnitId',N'int',4,0,0,0),
(N'UnitTranslation',N'Culture',N'nvarchar',40,0,0,0),
(N'UnitTranslation',N'UnitName',N'nvarchar',100,0,0,0),
(N'UnitTranslation',N'DisplaySymbol',N'nvarchar',100,0,1,0),
(N'UnitTranslation',N'Description',N'nvarchar',510,0,1,0),
(N'UnitTranslation',N'CreatedAt',N'datetime2',8,7,0,0),
(N'UnitTranslation',N'UpdatedAt',N'datetime2',8,7,1,0);
 IF OBJECT_ID(N'cmn.UnitTranslation') IS NOT NULL AND OBJECT_ID(N'cmn.UnitTranslation',N'U') IS NULL
    THROW 51648,'cmn.UnitTranslation is not a user table.',1;
 IF OBJECT_ID(N'cmn.UnitTranslation',N'U') IS NULL
 BEGIN
    EXEC sys.sp_executesql N'CREATE TABLE [cmn].[UnitTranslation] ([Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_UnitTranslation] PRIMARY KEY, [UnitId] int NOT NULL, [Culture] nvarchar(20) NOT NULL,[UnitName] nvarchar(50) NOT NULL,[DisplaySymbol] nvarchar(50) NULL,[Description] nvarchar(255) NULL, [CreatedAt] datetime2(7) NOT NULL CONSTRAINT [DF_UnitTranslation_CreatedAt] DEFAULT(SYSUTCDATETIME()), [UpdatedAt] datetime2(7) NULL, CONSTRAINT [FK_UnitTranslation_Unit] FOREIGN KEY([UnitId]) REFERENCES [cmn].[Unit]([Id])); CREATE UNIQUE INDEX [UX_UnitTranslation_UnitId_Culture] ON [cmn].[UnitTranslation]([UnitId],[Culture]);';
    PRINT 'Created cmn.UnitTranslation';
 END;
 IF EXISTS(SELECT 1 FROM sys.tables WHERE object_id IN(OBJECT_ID(N'cmn.CodeListTranslation'),OBJECT_ID(N'cmn.UnitTranslation'))
    AND (temporal_type<>0 OR is_memory_optimized=1))
    THROW 51648,'Unsupported temporal or memory-optimized translation table.',1;
 -- Compare catalog metadata, not formatted CHECK definition strings.
 SELECT e.TableName,e.ColumnName,e.TypeName AS ExpectedType,TYPE_NAME(c.system_type_id) AS ActualType,
        e.MaxLength AS ExpectedLength,c.max_length AS ActualLength,e.Nullable AS ExpectedNullable,c.is_nullable AS ActualNullable
 FROM @Expected e LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'cmn.'+e.TableName) AND c.name=e.ColumnName;
 IF EXISTS(SELECT 1 FROM @Expected e LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'cmn.'+e.TableName) AND c.name=e.ColumnName
    WHERE c.column_id IS NULL OR TYPE_NAME(c.system_type_id)<>e.TypeName OR c.max_length<>e.MaxLength OR c.scale<>e.Scale
       OR c.is_nullable<>e.Nullable OR c.is_identity<>e.IsIdentity OR c.is_computed=1 OR c.user_type_id<>c.system_type_id)
    THROW 51648,'Translation column structure conflicts with 648. No existing structure will be overwritten.',1;
 IF EXISTS(SELECT 1 FROM sys.columns c WHERE c.object_id IN(OBJECT_ID(N'cmn.CodeListTranslation'),OBJECT_ID(N'cmn.UnitTranslation'))
    AND NOT EXISTS(SELECT 1 FROM @Expected e WHERE c.object_id=OBJECT_ID(N'cmn.'+e.TableName) AND c.name=e.ColumnName))
    THROW 51648,'Unexpected translation columns require review.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
      WHERE i.object_id=OBJECT_ID(N'cmn.CodeListTranslation') AND i.is_primary_key=1 AND i.is_disabled=0 AND ic.key_ordinal=1
      AND COL_NAME(ic.object_id,ic.column_id)=N'Id' AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=1)
    THROW 51648,'CodeListTranslation primary key conflicts with 648.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'cmn.CodeListTranslation') AND i.name=N'UX_CodeListTranslation_CodeListId_Culture'
    AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0 AND i.type=2
    AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=2
    AND EXISTS(SELECT 1 FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal=1 AND COL_NAME(k.object_id,k.column_id)=N'CodeListId')
    AND EXISTS(SELECT 1 FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal=2 AND COL_NAME(k.object_id,k.column_id)=N'Culture'))
    THROW 51648,'CodeListTranslation unique index conflicts with 648.',1;
 IF (SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'cmn.CodeListTranslation'))<>1
    OR NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
      WHERE fk.parent_object_id=OBJECT_ID(N'cmn.CodeListTranslation') AND fk.referenced_object_id=OBJECT_ID(N'cmn.CodeList')
        AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0 AND fk.update_referential_action=0
        AND COL_NAME(fc.parent_object_id,fc.parent_column_id)=N'CodeListId' AND COL_NAME(fc.referenced_object_id,fc.referenced_column_id)=N'Id'
        AND (SELECT COUNT(*) FROM sys.foreign_key_columns x WHERE x.constraint_object_id=fk.object_id)=1)
    THROW 51648,'CodeListTranslation foreign key conflicts with 648.',1;
 IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'cmn.CodeListTranslation'))
    OR EXISTS(SELECT 1 FROM sys.triggers WHERE parent_id=OBJECT_ID(N'cmn.CodeListTranslation') AND is_disabled=0)
    OR (SELECT COUNT(*) FROM sys.indexes WHERE object_id=OBJECT_ID(N'cmn.CodeListTranslation') AND is_unique=1)<>2
    THROW 51648,'CodeListTranslation has unexpected constraints, triggers or unique indexes; review first.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
      WHERE i.object_id=OBJECT_ID(N'cmn.UnitTranslation') AND i.is_primary_key=1 AND i.is_disabled=0 AND ic.key_ordinal=1
      AND COL_NAME(ic.object_id,ic.column_id)=N'Id' AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=1)
    THROW 51648,'UnitTranslation primary key conflicts with 648.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'cmn.UnitTranslation') AND i.name=N'UX_UnitTranslation_UnitId_Culture'
    AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0 AND i.type=2
    AND (SELECT COUNT(*) FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=2
    AND EXISTS(SELECT 1 FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal=1 AND COL_NAME(k.object_id,k.column_id)=N'UnitId')
    AND EXISTS(SELECT 1 FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal=2 AND COL_NAME(k.object_id,k.column_id)=N'Culture'))
    THROW 51648,'UnitTranslation unique index conflicts with 648.',1;
 IF (SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'cmn.UnitTranslation'))<>1
    OR NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
      WHERE fk.parent_object_id=OBJECT_ID(N'cmn.UnitTranslation') AND fk.referenced_object_id=OBJECT_ID(N'cmn.Unit')
        AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0 AND fk.update_referential_action=0
        AND COL_NAME(fc.parent_object_id,fc.parent_column_id)=N'UnitId' AND COL_NAME(fc.referenced_object_id,fc.referenced_column_id)=N'Id'
        AND (SELECT COUNT(*) FROM sys.foreign_key_columns x WHERE x.constraint_object_id=fk.object_id)=1)
    THROW 51648,'UnitTranslation foreign key conflicts with 648.',1;
 IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'cmn.UnitTranslation'))
    OR EXISTS(SELECT 1 FROM sys.triggers WHERE parent_id=OBJECT_ID(N'cmn.UnitTranslation') AND is_disabled=0)
    OR (SELECT COUNT(*) FROM sys.indexes WHERE object_id=OBJECT_ID(N'cmn.UnitTranslation') AND is_unique=1)<>2
    THROW 51648,'UnitTranslation has unexpected constraints, triggers or unique indexes; review first.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.default_constraints d JOIN sys.columns c ON c.object_id=d.parent_object_id AND c.column_id=d.parent_column_id
    WHERE d.parent_object_id=OBJECT_ID(N'cmn.CodeListTranslation') AND c.name=N'CreatedAt'
    AND UPPER(REPLACE(REPLACE(REPLACE(d.definition,N'(',N''),N')',N''),N' ',N''))=N'SYSUTCDATETIME')
    THROW 51648,'CodeListTranslation CreatedAt default conflicts with 648.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.default_constraints d JOIN sys.columns c ON c.object_id=d.parent_object_id AND c.column_id=d.parent_column_id
    WHERE d.parent_object_id=OBJECT_ID(N'cmn.UnitTranslation') AND c.name=N'CreatedAt'
    AND UPPER(REPLACE(REPLACE(REPLACE(d.definition,N'(',N''),N')',N''),N' ',N''))=N'SYSUTCDATETIME')
    THROW 51648,'UnitTranslation CreatedAt default conflicts with 648.',1;
 EXEC sys.sp_executesql N'
 INSERT [cmn].[CodeListTranslation]([CodeListId],[Culture],[Name],[Description],[CreatedAt])
 SELECT c.Id,N''zh-TW'',c.Name,c.Description,SYSUTCDATETIME() FROM [cmn].[CodeList] c
 WHERE NOT EXISTS(SELECT 1 FROM [cmn].[CodeListTranslation] t WITH(UPDLOCK,HOLDLOCK) WHERE t.CodeListId=c.Id AND t.Culture=N''zh-TW'');
 SELECT @@ROWCOUNT AS CodeListZhTwInserted;
 INSERT [cmn].[UnitTranslation]([UnitId],[Culture],[UnitName],[DisplaySymbol],[CreatedAt])
 SELECT u.Id,N''zh-TW'',u.UnitName,u.DisplaySymbol,SYSUTCDATETIME() FROM [cmn].[Unit] u
 WHERE NOT EXISTS(SELECT 1 FROM [cmn].[UnitTranslation] t WITH(UPDLOCK,HOLDLOCK) WHERE t.UnitId=u.Id AND t.Culture=N''zh-TW'');
 SELECT @@ROWCOUNT AS UnitZhTwInserted;
 DECLARE @Sources TABLE(Code nvarchar(50),ExpectedName nvarchar(100),English nvarchar(100));
 INSERT @Sources VALUES
 (N''GENERAL'',N''一般入庫'',N''General Receipt''),(N''PURCHASE'',N''採購入庫'',N''Purchase Receipt''),
 (N''INITIAL'',N''期初批次'',N''Initial Receipt''),(N''SUPPLEMENTAL'',N''一般補登'',N''Supplemental Receipt''),
 (N''RETURN'',N''退料入庫'',N''Return Receipt''),(N''ADJUSTMENT'',N''其他調整'',N''Other Adjustment'');
 INSERT [cmn].[CodeListTranslation]([CodeListId],[Culture],[Name],[CreatedAt])
 SELECT c.Id,N''en-US'',s.English,SYSUTCDATETIME() FROM [cmn].[CodeList] c JOIN @Sources s ON s.Code=c.Code
 WHERE c.CodeType=N''INV_RECEIPT_SOURCE_TYPE'' AND c.Name=s.ExpectedName
   AND NOT EXISTS(SELECT 1 FROM [cmn].[CodeListTranslation] t WITH(UPDLOCK,HOLDLOCK) WHERE t.CodeListId=c.Id AND t.Culture=N''en-US'');
 SELECT @@ROWCOUNT AS ReceiptSourceEnglishInserted;
 DECLARE @Units TABLE(Code nvarchar(20),ExpectedName nvarchar(50),English nvarchar(50),Symbol nvarchar(50));
 INSERT @Units VALUES (N''PCS'',N''個'',N''Piece'',N''pc''),(N''SET'',N''套'',N''Set'',N''set''),
 (N''M'',N''公尺'',N''Metre'',N''m''),(N''KG'',N''公斤'',N''Kilogram'',N''kg''),(N''M2'',N''平方公尺'',N''Square Metre'',N''m²''),(N''M3'',N''立方公尺'',N''Cubic Metre'',N''m³'');
 INSERT [cmn].[UnitTranslation]([UnitId],[Culture],[UnitName],[DisplaySymbol],[CreatedAt])
 SELECT u.Id,N''en-US'',s.English,s.Symbol,SYSUTCDATETIME() FROM [cmn].[Unit] u JOIN @Units s ON s.Code=u.UnitCode
 WHERE u.UnitName=s.ExpectedName AND NOT EXISTS(SELECT 1 FROM [cmn].[UnitTranslation] t WITH(UPDLOCK,HOLDLOCK) WHERE t.UnitId=u.Id AND t.Culture=N''en-US'');
 SELECT @@ROWCOUNT AS UnitEnglishInserted;
 IF EXISTS(SELECT 1 FROM [cmn].[CodeList] c WHERE NOT EXISTS(SELECT 1 FROM [cmn].[CodeListTranslation] t WHERE t.CodeListId=c.Id AND t.Culture=N''zh-TW''))
    OR EXISTS(SELECT 1 FROM [cmn].[Unit] u WHERE NOT EXISTS(SELECT 1 FROM [cmn].[UnitTranslation] t WHERE t.UnitId=u.Id AND t.Culture=N''zh-TW''))
    THROW 51648,''zh-TW translation coverage post-check failed.'',1;
 SELECT N''CodeListTranslation'' AS TranslationTable,Culture,COUNT_BIG(*) AS TranslationCount FROM [cmn].[CodeListTranslation] GROUP BY Culture;
 SELECT N''UnitTranslation'' AS TranslationTable,Culture,COUNT_BIG(*) AS TranslationCount FROM [cmn].[UnitTranslation] GROUP BY Culture;
';
 COMMIT TRANSACTION;
 PRINT '648 COMMITTED: translation tables and insert-only seeds are ready.';
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 PRINT '648 STOPPED; transaction rolled back. Resolve the reported conflict before retrying.';
 THROW;
END CATCH;
