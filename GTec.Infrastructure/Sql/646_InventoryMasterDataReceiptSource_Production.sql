-- 646 / SQL Server 2019+. Run in the intended 645 database in SSMS as ONE batch.
-- Baselines: uploaded 645 ZIP and results(5).zip (table rows only, NO catalog/DDL).
-- Hence live sys.* metadata is inspected and guarded before DDL. No EF history is stamped here.
-- Back up first; pause application writers during the upgrade. No Warehouse/Location/Product seed.
-- 21 AUTO rows in the uploaded Unit export.
-- Unit map is keyed by exact uploaded Id/code/name. No merge, delete, PK replacement or FK rewiring.
-- Dedicated count codes preserve distinctions (e.g. 箱 vs 盒, 雙 vs 對, 付 vs 套).
-- Location/stock status casing is deliberately retained to match existing 645 services and constraints.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0 THROW 51646, 'Run 646 outside an existing transaction.', 1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lockResult int;
 EXEC @lockResult=sys.sp_getapplock @Resource=N'GTec.Inventory.646',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=30000;
 IF @lockResult<0 THROW 51646,'Could not obtain upgrade lock.',1;
 IF OBJECT_ID(N'cmn.Unit',N'U') IS NULL OR OBJECT_ID(N'cmn.CodeList',N'U') IS NULL OR OBJECT_ID(N'inv.OpeningBalanceBatch',N'U') IS NULL
    THROW 51646,'Required 645 tables missing; do not replay migration history.',1;
 DECLARE @ExpectedColumns TABLE(TableName nvarchar(128),ColumnName sysname,TypeName sysname,MinBytes int NULL);
 INSERT @ExpectedColumns VALUES
 (N'cmn.Unit',N'Id',N'int',NULL),(N'cmn.Unit',N'UnitCode',N'nvarchar',40),(N'cmn.Unit',N'UnitName',N'nvarchar',100),
 (N'cmn.Unit',N'DisplaySymbol',N'nvarchar',100),(N'cmn.Unit',N'Aliases',N'nvarchar',2000),
 (N'cmn.Unit',N'OriginalValue',N'nvarchar',200),(N'cmn.Unit',N'CreatedSource',N'nvarchar',100),
 (N'cmn.Unit',N'IsAutoCreated',N'bit',NULL),(N'cmn.Unit',N'IsActive',N'bit',NULL),(N'cmn.Unit',N'UpdatedAt',N'datetime2',NULL),
 (N'cmn.CodeList',N'Id',N'int',NULL),(N'cmn.CodeList',N'CodeType',N'nvarchar',100),(N'cmn.CodeList',N'CodeGroup',N'nvarchar',100),
 (N'cmn.CodeList',N'Code',N'nvarchar',100),(N'cmn.CodeList',N'Name',N'nvarchar',200),(N'cmn.CodeList',N'Description',N'nvarchar',510),
 (N'cmn.CodeList',N'SortOrder',N'int',NULL),(N'cmn.CodeList',N'IsActive',N'bit',NULL),
 (N'cmn.CodeList',N'CreatedDate',N'datetime2',NULL),(N'cmn.CodeList',N'LastModifiedDate',N'datetime2',NULL),
 (N'inv.OpeningBalanceBatch',N'Id',N'int',NULL),(N'inv.OpeningBalanceBatch',N'WarehouseId',N'int',NULL),
 (N'inv.OpeningBalanceBatch',N'BatchType',N'nvarchar',40),(N'inv.OpeningBalanceBatch',N'Status',N'nvarchar',40);
 SELECT e.*,c.max_length AS ActualBytes,TYPE_NAME(c.user_type_id) AS ActualType
 FROM @ExpectedColumns e LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(e.TableName) AND c.name=e.ColumnName;
 IF EXISTS(SELECT 1 FROM @ExpectedColumns e LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(e.TableName) AND c.name=e.ColumnName
    WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id)<>e.TypeName OR (e.MinBytes IS NOT NULL AND c.max_length<>-1 AND c.max_length<e.MinBytes))
    THROW 51646,'Live schema differs from required 645 shape. Review column report.',1;
 -- Required unique keys protect runtime matching and rerunnable seeds.
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'cmn.Unit') AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
    AND (SELECT COUNT(*) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=1
    AND EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=1 AND COL_NAME(ic.object_id,ic.column_id)=N'UnitCode'))
    THROW 51646,'UnitCode unique index missing; review live schema.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'cmn.CodeList') AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
    AND (SELECT COUNT(*) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=2
    AND EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=1 AND COL_NAME(ic.object_id,ic.column_id)=N'CodeType')
    AND EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=2 AND COL_NAME(ic.object_id,ic.column_id)=N'Code'))
    THROW 51646,'CodeList (CodeType,Code) unique key missing; review live schema.',1;
 -- Keep DDL and data pre-check stable while normal application writers are paused.
 DECLARE @UnitRows bigint,@CodeRows bigint,@BatchRows bigint;
 SELECT @UnitRows=COUNT_BIG(*) FROM [cmn].[Unit] WITH(TABLOCKX,HOLDLOCK);
 SELECT @CodeRows=COUNT_BIG(*) FROM [cmn].[CodeList] WITH(TABLOCKX,HOLDLOCK);
 SELECT @BatchRows=COUNT_BIG(*) FROM [inv].[OpeningBalanceBatch] WITH(TABLOCKX,HOLDLOCK);
 PRINT '646 PRE-CHECK';
 SELECT * FROM [cmn].[Unit] ORDER BY [Id];
 SELECT * FROM [cmn].[Unit] WHERE [UnitCode] LIKE N'AUTO[_]%' ORDER BY [Id];
 SELECT [UnitCode],COUNT(*) AS DuplicateCount FROM [cmn].[Unit] GROUP BY [UnitCode] HAVING COUNT(*)>1;
 SELECT [UnitName],COUNT(*) AS DuplicateCount FROM [cmn].[Unit] GROUP BY [UnitName] HAVING COUNT(*)>1;
 SELECT * FROM [cmn].[CodeList] WHERE [CodeType] LIKE N'INV[_]%' ORDER BY [CodeType],[SortOrder],[Code];
 SELECT [BatchType],[Status],COUNT(*) AS BatchCount FROM [inv].[OpeningBalanceBatch] GROUP BY [BatchType],[Status];
 SELECT * FROM [inv].[OpeningBalanceBatch] WHERE [BatchType] COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'Supplemental');
 SELECT * FROM [inv].[OpeningBalanceBatch] WHERE [BatchType] COLLATE Latin1_General_100_BIN2 NOT IN
    (N'Initial',N'Supplemental',N'GENERAL',N'PURCHASE',N'INITIAL',N'SUPPLEMENTAL',N'RETURN',N'ADJUSTMENT');
 SELECT [WarehouseId],COUNT(*) AS PostedInitialCount FROM [inv].[OpeningBalanceBatch]
 WHERE [BatchType] COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'INITIAL') AND [Status]=N'Posted'
 GROUP BY [WarehouseId] HAVING COUNT(*)>1;
 SELECT OBJECT_SCHEMA_NAME(parent_object_id) AS SchemaName,OBJECT_NAME(parent_object_id) AS TableName,name,definition,is_disabled,is_not_trusted
 FROM sys.check_constraints WHERE OBJECT_SCHEMA_NAME(parent_object_id)=N'inv' OR parent_object_id=OBJECT_ID(N'cmn.Unit');
 SELECT OBJECT_SCHEMA_NAME(object_id) AS SchemaName,OBJECT_NAME(object_id) AS TableName,name,is_unique,filter_definition,is_disabled
 FROM sys.indexes WHERE (OBJECT_SCHEMA_NAME(object_id)=N'inv' OR object_id IN(OBJECT_ID(N'cmn.Unit'),OBJECT_ID(N'cmn.CodeList'))) AND is_unique=1;
 SELECT OBJECT_SCHEMA_NAME(parent_object_id) AS SchemaName,OBJECT_NAME(parent_object_id) AS TableName,name,COL_NAME(parent_object_id,parent_column_id) AS ColumnName,definition
 FROM sys.default_constraints WHERE OBJECT_SCHEMA_NAME(parent_object_id)=N'inv';
 SELECT fk.name,OBJECT_SCHEMA_NAME(fk.parent_object_id) AS RefSchema,OBJECT_NAME(fk.parent_object_id) AS RefTable,
    COL_NAME(fc.parent_object_id,fc.parent_column_id) AS RefColumn,COL_NAME(fc.referenced_object_id,fc.referenced_column_id) AS UnitColumn,
    fk.is_disabled,fk.is_not_trusted
 FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
 WHERE fk.referenced_object_id=OBJECT_ID(N'cmn.Unit');
 SELECT fk.name,OBJECT_SCHEMA_NAME(fk.parent_object_id) AS RefSchema,OBJECT_NAME(fk.parent_object_id) AS RefTable
 FROM sys.foreign_keys fk WHERE fk.referenced_object_id=OBJECT_ID(N'cmn.CodeList');
 IF EXISTS(SELECT 1 FROM sys.foreign_key_columns fc WHERE fc.referenced_object_id=OBJECT_ID(N'cmn.CodeList') AND COL_NAME(fc.referenced_object_id,fc.referenced_column_id)<>N'Id')
    THROW 51646,'CodeList has mutable code/type FK references; review before source key migration.',1;
 IF EXISTS(SELECT 1 FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=fk.object_id
    WHERE fk.referenced_object_id=OBJECT_ID(N'cmn.Unit') AND (COL_NAME(fc.referenced_object_id,fc.referenced_column_id)<>N'Id' OR fk.is_disabled=1 OR fk.is_not_trusted=1))
    THROW 51646,'Unit FK is disabled/untrusted or references a mutable code. Review FK report.',1;
 CREATE TABLE #UnitReferences(RefTable nvarchar(300),RefColumn sysname,UnitId int,RefCount bigint);
 DECLARE @refSchema sysname,@refTable sysname,@refColumn sysname,@refQualified nvarchar(300),@sql nvarchar(max);
 DECLARE unitRefs CURSOR LOCAL FAST_FORWARD FOR
 SELECT OBJECT_SCHEMA_NAME(fc.parent_object_id),OBJECT_NAME(fc.parent_object_id),COL_NAME(fc.parent_object_id,fc.parent_column_id)
 FROM sys.foreign_key_columns fc WHERE fc.referenced_object_id=OBJECT_ID(N'cmn.Unit');
 OPEN unitRefs;
 FETCH NEXT FROM unitRefs INTO @refSchema,@refTable,@refColumn;
 WHILE @@FETCH_STATUS=0
 BEGIN
    -- Fixed template: quote only catalog identifiers; values remain bound parameters.
    SET @refQualified=QUOTENAME(@refSchema)+N'.'+QUOTENAME(@refTable);
    SET @sql = N'INSERT INTO #UnitReferences (RefTable, RefColumn, UnitId, RefCount)
        SELECT @ReferenceTable, @ReferenceColumn, r.__UNIT_COLUMN__, COUNT_BIG(*)
        FROM __REFERENCE_TABLE__ AS r
        WHERE r.__UNIT_COLUMN__ IS NOT NULL
        GROUP BY r.__UNIT_COLUMN__;';
    SET @sql = REPLACE(@sql, N'__UNIT_COLUMN__', QUOTENAME(@refColumn));
    SET @sql = REPLACE(@sql, N'__REFERENCE_TABLE__', @refQualified);
    EXEC sys.sp_executesql @sql,
        N'@ReferenceTable nvarchar(300), @ReferenceColumn sysname',
        @ReferenceTable=@refQualified, @ReferenceColumn=@refColumn;
    FETCH NEXT FROM unitRefs INTO @refSchema,@refTable,@refColumn;
 END;
 CLOSE unitRefs; DEALLOCATE unitRefs;
 SELECT * FROM #UnitReferences ORDER BY RefTable,RefColumn,UnitId;
 DECLARE @UnitMap TABLE(Id int PRIMARY KEY,OldCode nvarchar(20),ExpectedName nvarchar(50),NewCode nvarchar(20));
 INSERT @UnitMap VALUES
(20,N'AUTO_001D9C64F7F1',N'座',N'SEAT_COUNT'),
(21,N'AUTO_BD73499CE772',N'支',N'ROD_COUNT'),
(22,N'AUTO_201AF5FC3A9C',N'處',N'SITE_COUNT'),
(23,N'AUTO_76C9AE3D0CB1',N'環',N'RING_COUNT'),
(24,N'AUTO_FEA666807A24',N'樘',N'FRAME_COUNT'),
(25,N'AUTO_0F66DC544AAB',N'株',N'PLANT_COUNT'),
(26,N'AUTO_F2CB95FE3372',N'具',N'IMPLEMENT_COUNT'),
(27,N'AUTO_702DFF992262',N'箱',N'CARTON'),
(28,N'AUTO_70FFE8A909C2',N'盞',N'LIGHT_COUNT'),
(30,N'AUTO_E7149CDF6166',N'處月',N'SITE_MONTH'),
(31,N'AUTO_1625179BADC0',N'月',N'MONTH'),
(32,N'AUTO_E0CE2334B50C',N'面',N'FACE_COUNT'),
(33,N'AUTO_7A44650D94E0',N'人時',N'MAN_HOUR'),
(34,N'AUTO_094A14694A14',N'頂',N'TOP_COUNT'),
(35,N'AUTO_FF2EEBBCEABC',N'付',N'FU_COUNT'),
(36,N'AUTO_B85E4D26DD06',N'雙',N'DOUBLE_COUNT'),
(37,N'AUTO_F5582D626FEC',N'人月',N'MAN_MONTH'),
(38,N'AUTO_092E4D5A181E',N'根',N'STEM_COUNT'),
(39,N'AUTO_7C0025557708',N'件',N'ITEM_COUNT'),
(40,N'AUTO_172FB7E67B9B',N'次',N'OCCURRENCE'),
(41,N'AUTO_B96706168567',N'孔',N'HOLE_COUNT');
 SELECT m.*,u.UnitCode AS ActualCode,u.UnitName AS ActualName,r.RefCount
 FROM @UnitMap m LEFT JOIN [cmn].[Unit] u ON u.Id=m.Id LEFT JOIN
 (SELECT UnitId,SUM(RefCount) RefCount FROM #UnitReferences GROUP BY UnitId) r ON r.UnitId=m.Id;
 -- Any mapped existing row must still carry the exact expected identity/meaning, or already be cleaned.
 IF EXISTS(SELECT 1 FROM @UnitMap m JOIN [cmn].[Unit] u ON u.Id=m.Id
    WHERE u.UnitName COLLATE Latin1_General_100_BIN2<>m.ExpectedName COLLATE Latin1_General_100_BIN2
      OR u.UnitCode COLLATE Latin1_General_100_BIN2 NOT IN(m.OldCode,m.NewCode))
    THROW 51646,'Unit baseline changed. Review exact mapping; no UnitId will be merged.',1;
 IF EXISTS(SELECT 1 FROM [cmn].[Unit] u WHERE u.UnitCode LIKE N'AUTO[_]%'
    AND NOT EXISTS(SELECT 1 FROM @UnitMap m WHERE m.Id=u.Id AND m.OldCode COLLATE Latin1_General_100_BIN2=u.UnitCode COLLATE Latin1_General_100_BIN2))
    THROW 51646,'Unmapped AUTO unit. Add a reviewed mapping before retrying.',1;
 SELECT m.*,u.Id AS ConflictingUnitId,u.UnitCode,u.UnitName FROM @UnitMap m JOIN [cmn].[Unit] u ON u.UnitCode=m.NewCode AND u.Id<>m.Id;
 IF EXISTS(SELECT 1 FROM @UnitMap m JOIN [cmn].[Unit] u ON u.UnitCode=m.NewCode AND u.Id<>m.Id)
    THROW 51646,'Target UnitCode belongs to another UnitId. No merge is allowed.',1;
 IF EXISTS(SELECT 1 FROM [cmn].[Unit] GROUP BY UnitCode HAVING COUNT(*)>1)
    THROW 51646,'Duplicate UnitCode; review before cleanup.',1;
 -- Compare tokenized names/symbols/aliases across different UnitIds; never use substring matches.
 CREATE TABLE #UnitTokens(UnitId int,Token nvarchar(1000));
 INSERT #UnitTokens SELECT Id,UPPER(REPLACE(LTRIM(RTRIM(UnitName)),N' ',N'')) FROM [cmn].[Unit];
 INSERT #UnitTokens SELECT Id,UPPER(REPLACE(LTRIM(RTRIM(DisplaySymbol)),N' ',N'')) FROM [cmn].[Unit] WHERE NULLIF(DisplaySymbol,N'') IS NOT NULL;
 INSERT #UnitTokens SELECT u.Id,UPPER(REPLACE(LTRIM(RTRIM(a.value)),N' ',N'')) FROM [cmn].[Unit] u
 CROSS APPLY STRING_SPLIT(REPLACE(REPLACE(REPLACE(REPLACE(COALESCE(u.Aliases,N''),N';',N'|'),N',',N'|'),NCHAR(10),N'|'),NCHAR(13),N'|'),N'|') a WHERE LTRIM(RTRIM(a.value))<>N'';
 SELECT Token,COUNT(DISTINCT UnitId) AS UnitCount FROM #UnitTokens GROUP BY Token HAVING COUNT(DISTINCT UnitId)>1;
 IF EXISTS(SELECT 1 FROM #UnitTokens GROUP BY Token HAVING COUNT(DISTINCT UnitId)>1)
    THROW 51646,'Unit name/symbol/alias is ambiguous. Review identities before retrying.',1;
 -- The proposed code must also not impersonate another unit's display/alias.
 IF EXISTS(SELECT 1 FROM @UnitMap m JOIN #UnitTokens t ON t.Token=m.NewCode AND t.UnitId<>m.Id)
    THROW 51646,'Proposed UnitCode conflicts with another unit alias.',1;
 IF EXISTS(SELECT 1 FROM @UnitMap m JOIN [cmn].[Unit] u ON u.Id=m.Id
    WHERE u.UnitCode=m.OldCode AND LEN(COALESCE(u.Aliases,N''))+LEN(m.OldCode)+LEN(m.NewCode)+2>1000)
    THROW 51646,'Unit aliases would exceed 1000 characters. Preserve provenance manually.',1;
 IF EXISTS(SELECT 1 FROM [inv].[OpeningBalanceBatch] WHERE [BatchType] IS NULL OR [BatchType] COLLATE Latin1_General_100_BIN2 NOT IN
    (N'Initial',N'Supplemental',N'GENERAL',N'PURCHASE',N'INITIAL',N'SUPPLEMENTAL',N'RETURN',N'ADJUSTMENT'))
    THROW 51646,'Unknown BatchType. No guessed conversion is allowed.',1;
 IF EXISTS(SELECT 1 FROM [inv].[OpeningBalanceBatch] WHERE BatchType COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'INITIAL') AND Status=N'Posted' GROUP BY WarehouseId HAVING COUNT(*)>1)
    THROW 51646,'Duplicate posted INITIAL batch in one warehouse.',1;
 IF EXISTS(SELECT 1 FROM [cmn].[CodeList] WHERE CodeType LIKE N'INV[_]%' GROUP BY CodeType,Code HAVING COUNT(*)>1)
    THROW 51646,'Duplicate Inventory CodeList key.',1;
 -- Guard the exact DDL targets. Unexpected extra BatchType dependencies must be reviewed, not dropped.
 DECLARE @BatchObject int=OBJECT_ID(N'inv.OpeningBalanceBatch'),@typeCheck nvarchar(max),@typeDefault sysname;
 SELECT @typeCheck=definition FROM sys.check_constraints WHERE parent_object_id=@BatchObject AND name=N'CK_OpeningBalanceBatch_Type';
 IF @typeCheck IS NULL THROW 51646,'Expected BatchType check missing; inspect live catalog.',1;
 -- SQL Server can reorder IN values when expanding them into OR predicates.
 -- Compare the field/operator/code set, never the full catalog string order.
 DECLARE @normalizedCheck nvarchar(max)=UPPER(@typeCheck);
 SET @normalizedCheck=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
    @normalizedCheck,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),NCHAR(9),N''),NCHAR(10),N''),NCHAR(13),N'');
 -- Strip only a Unicode literal PREFIX. A global N-quote replacement corrupts RETURN.
 SET @normalizedCheck=REPLACE(REPLACE(REPLACE(@normalizedCheck,
    N'=N''',N'='''),N'INN''',N'IN'''),N',N''',N',''');
 SET @normalizedCheck=REPLACE(@normalizedCheck,N'COLLATELATIN1_GENERAL_100_BIN2',N'');
 DECLARE @CheckTerms TABLE(Term nvarchar(max));
 IF LEFT(@normalizedCheck,11)=N'BATCHTYPEIN'
    INSERT @CheckTerms SELECT N'BATCHTYPE='+value FROM STRING_SPLIT(SUBSTRING(@normalizedCheck,12,LEN(@normalizedCheck)),N',');
 ELSE
    INSERT @CheckTerms SELECT value FROM STRING_SPLIT(REPLACE(@normalizedCheck,N'OR',N'|'),N'|');
 SELECT @typeCheck AS ActualBatchTypeCheck,@normalizedCheck AS NormalizedBatchTypeCheck;
 IF EXISTS(SELECT 1 FROM @CheckTerms WHERE Term COLLATE Latin1_General_100_BIN2 NOT IN
    (N'BATCHTYPE=''GENERAL''',N'BATCHTYPE=''PURCHASE''',N'BATCHTYPE=''INITIAL''',
     N'BATCHTYPE=''SUPPLEMENTAL''',N'BATCHTYPE=''RETURN''',N'BATCHTYPE=''ADJUSTMENT'''))
    OR (SELECT COUNT(DISTINCT Term) FROM @CheckTerms) NOT IN(2,6)
    OR ((SELECT COUNT(DISTINCT Term) FROM @CheckTerms)=2 AND EXISTS(SELECT 1 FROM @CheckTerms
        WHERE Term NOT IN(N'BATCHTYPE=''INITIAL''',N'BATCHTYPE=''SUPPLEMENTAL''')))
    THROW 51646,'BatchType check has an unknown field/operator/code set; review reported definition.',1;
 IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=@BatchObject AND name<>N'CK_OpeningBalanceBatch_Type' AND definition LIKE N'%BatchType%')
    THROW 51646,'Additional BatchType check dependency requires manual review.',1;
 DECLARE @initialFilter nvarchar(max);
 SELECT @initialFilter=filter_definition FROM sys.indexes WHERE object_id=@BatchObject AND name=N'IX_OpeningBalanceBatch_WarehouseId' AND is_unique=1 AND is_disabled=0 AND has_filter=1 AND type=2;
 IF @initialFilter IS NULL THROW 51646,'Expected posted INITIAL index missing or incompatible.',1;
 DECLARE @normalizedFilter nvarchar(max)=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@initialFilter,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),N'N''',N''''));
 IF @normalizedFilter NOT IN(N'BATCHTYPE=''INITIAL''ANDSTATUS=''POSTED''',N'STATUS=''POSTED''ANDBATCHTYPE=''INITIAL''')
    THROW 51646,'Unexpected posted INITIAL filter; review catalog before overwrite.',1;
 IF (SELECT COUNT(*) FROM sys.index_columns ic JOIN sys.indexes i ON ic.object_id=i.object_id AND ic.index_id=i.index_id
    WHERE i.object_id=@BatchObject AND i.name=N'IX_OpeningBalanceBatch_WarehouseId' AND ic.key_ordinal>0)<>1
    OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic JOIN sys.indexes i ON ic.object_id=i.object_id AND ic.index_id=i.index_id
    WHERE i.object_id=@BatchObject AND i.name=N'IX_OpeningBalanceBatch_WarehouseId' AND ic.key_ordinal=1 AND COL_NAME(ic.object_id,ic.column_id)=N'WarehouseId')
    THROW 51646,'INITIAL unique index key is incompatible.',1;
 IF EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=@BatchObject AND name<>N'IX_OpeningBalanceBatch_WarehouseId' AND filter_definition LIKE N'%BatchType%')
    THROW 51646,'Additional BatchType filtered index requires manual review.',1;
 SELECT @typeDefault=name FROM sys.default_constraints WHERE parent_object_id=@BatchObject AND COL_NAME(parent_object_id,parent_column_id)=N'BatchType';
 IF @typeDefault IS NOT NULL AND EXISTS(SELECT 1 FROM sys.default_constraints WHERE parent_object_id=@BatchObject AND name=@typeDefault
    AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(definition,N'(',N''),N')',N''),N' ',N''),N'N''',N''''),NCHAR(13),N'')) NOT IN(N'''INITIAL''',N'''GENERAL'''))
    THROW 51646,'Unknown BatchType default; review before overwrite.',1;
 IF EXISTS(SELECT 1 FROM sys.objects WHERE schema_id=SCHEMA_ID(N'inv') AND name=N'DF_OpeningBalanceBatch_BatchType' AND (parent_object_id<>@BatchObject OR type<>N'D'))
    THROW 51646,'Default constraint name is used by another object.',1;
 DECLARE @Seed TABLE(CodeType nvarchar(50),Code nvarchar(50),Name nvarchar(100),SortOrder int,PRIMARY KEY(CodeType,Code));
 INSERT @Seed VALUES
(N'INV_RECEIPT_SOURCE_TYPE',N'GENERAL',N'一般入庫',1),
(N'INV_RECEIPT_SOURCE_TYPE',N'PURCHASE',N'採購入庫',2),
(N'INV_RECEIPT_SOURCE_TYPE',N'INITIAL',N'期初批次',3),
(N'INV_RECEIPT_SOURCE_TYPE',N'SUPPLEMENTAL',N'一般補登',4),
(N'INV_RECEIPT_SOURCE_TYPE',N'RETURN',N'退料入庫',5),
(N'INV_RECEIPT_SOURCE_TYPE',N'ADJUSTMENT',N'其他調整',6),
(N'INV_LOCATION_TYPE',N'Zone',N'區',1),
(N'INV_LOCATION_TYPE',N'Rack',N'架',2),
(N'INV_LOCATION_TYPE',N'Level',N'層',3),
(N'INV_LOCATION_TYPE',N'Bin',N'格',4),
(N'INV_INVENTORY_STATUS',N'Available',N'可用',1),
(N'INV_INVENTORY_STATUS',N'PendingInspection',N'待驗',2),
(N'INV_INVENTORY_STATUS',N'Damaged',N'損壞',3),
(N'INV_INVENTORY_STATUS',N'Scrap',N'報廢',4),
(N'INV_OPENING_BATCH_STATUS',N'Draft',N'草稿',1),
(N'INV_OPENING_BATCH_STATUS',N'Reviewing',N'審核中',2),
(N'INV_OPENING_BATCH_STATUS',N'ReadyToPost',N'待正式入庫',3),
(N'INV_OPENING_BATCH_STATUS',N'Posted',N'已正式入庫',4),
(N'INV_OPENING_BATCH_STATUS',N'Reversed',N'已沖銷',5),
(N'INV_OPENING_BATCH_STATUS',N'Cancelled',N'已取消',6),
(N'INV_OPENING_ITEM_STATUS',N'Draft',N'草稿',1),
(N'INV_OPENING_ITEM_STATUS',N'PendingReview',N'待確認',2),
(N'INV_OPENING_ITEM_STATUS',N'Confirmed',N'已確認',3),
(N'INV_OPENING_ITEM_STATUS',N'Excluded',N'已排除',4),
(N'INV_OPENING_ITEM_STATUS',N'Posted',N'已正式入庫',5),
(N'INV_VALIDATION_STATUS',N'Valid',N'通過',1),
(N'INV_VALIDATION_STATUS',N'Warning',N'警示',2),
(N'INV_VALIDATION_STATUS',N'Blocking',N'阻擋',3),
(N'INV_AI_ANALYSIS_STATUS',N'Pending',N'待處理',1),
(N'INV_AI_ANALYSIS_STATUS',N'Completed',N'已完成',2),
(N'INV_AI_ANALYSIS_STATUS',N'Failed',N'失敗',3),
(N'INV_TRANSACTION_TYPE',N'OpeningBalance',N'批次入庫',1),
(N'INV_TRANSACTION_TYPE',N'Reversal',N'沖銷',2),
(N'INV_TRANSACTION_TYPE',N'Adjustment',N'調整',3);
 -- Stop for unknown legacy master keys rather than silently maintain two source lists.
 IF EXISTS(SELECT 1 FROM [cmn].[CodeList] WHERE CodeType=N'INV_OPENING_BATCH_TYPE' AND Code COLLATE Latin1_General_100_BIN2 NOT IN(N'Initial',N'Supplemental',N'INITIAL',N'SUPPLEMENTAL'))
    THROW 51646,'Unknown legacy batch source CodeList value.',1;
 IF EXISTS(SELECT 1 FROM [cmn].[CodeList] WHERE CodeType=N'INV_OPENING_BATCH_TYPE' GROUP BY UPPER(Code) HAVING COUNT(*)>1)
    THROW 51646,'Multiple legacy source rows normalize to one code; review before migration.',1;
 -- Existing human entries retain name, description, sort and active flag. Inactive required keys need a deliberate decision.
 SELECT c.* FROM [cmn].[CodeList] c JOIN @Seed s ON s.CodeType=c.CodeType AND s.Code=c.Code WHERE c.IsActive=0;
 IF EXISTS(SELECT 1 FROM [cmn].[CodeList] c JOIN @Seed s ON s.CodeType=c.CodeType AND s.Code=c.Code WHERE c.IsActive=0)
    THROW 51646,'A required CodeList key is inactive. Review before enabling manually.',1;
 PRINT '646 APPLY: UnitId and provenance retained';
 UPDATE u SET UnitCode=m.NewCode,
    Aliases=CONCAT(CASE WHEN NULLIF(u.Aliases,N'') IS NULL THEN u.UnitName ELSE u.Aliases END,N'|',m.OldCode,N'|',m.NewCode),
    UpdatedAt=SYSUTCDATETIME()
 FROM [cmn].[Unit] u JOIN @UnitMap m ON m.Id=u.Id WHERE u.UnitCode COLLATE Latin1_General_100_BIN2=m.OldCode COLLATE Latin1_General_100_BIN2;
 -- IsAutoCreated remains historical provenance. Name/OriginalValue/CreatedSource and FK values are untouched.
 -- Convert legacy source master IN PLACE when no target already exists, preserving CodeList.Id.
 UPDATE c SET CodeType=N'INV_RECEIPT_SOURCE_TYPE',Code=CASE WHEN c.Code COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'INITIAL') THEN N'INITIAL' ELSE N'SUPPLEMENTAL' END,
    Name=CASE WHEN c.Code COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'INITIAL') THEN N'期初批次' ELSE N'一般補登' END,
    Description=N'646 inventory master seed',LastModifiedDate=SYSUTCDATETIME()
 FROM [cmn].[CodeList] c WHERE c.CodeType=N'INV_OPENING_BATCH_TYPE' AND NOT EXISTS
    (SELECT 1 FROM [cmn].[CodeList] target WHERE target.CodeType=N'INV_RECEIPT_SOURCE_TYPE' AND target.Code=CASE WHEN c.Code COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'INITIAL') THEN N'INITIAL' ELSE N'SUPPLEMENTAL' END);
 -- Target exists: retain legacy row as inactive history; no DELETE/Id merge.
 UPDATE [cmn].[CodeList] SET IsActive=0,LastModifiedDate=SYSUTCDATETIME() WHERE CodeType=N'INV_OPENING_BATCH_TYPE' AND IsActive=1;
 INSERT [cmn].[CodeList](CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedDate)
 SELECT s.CodeType,N'INVENTORY',s.Code,s.Name,N'646 inventory master seed',s.SortOrder,1,SYSUTCDATETIME() FROM @Seed s
 WHERE NOT EXISTS(SELECT 1 FROM [cmn].[CodeList] c WHERE c.CodeType=s.CodeType AND c.Code=s.Code);
 -- Only known system seed descriptions are updated; unrelated manual names and ordering are preserved.
 UPDATE c SET Name=s.Name,SortOrder=s.SortOrder,LastModifiedDate=SYSUTCDATETIME() FROM [cmn].[CodeList] c JOIN @Seed s ON s.CodeType=c.CodeType AND s.Code=c.Code
 WHERE c.Description IN(N'636 inventory core',N'646 inventory master seed') AND (c.Name COLLATE Latin1_General_100_BIN2<>s.Name COLLATE Latin1_General_100_BIN2 OR c.SortOrder<>s.SortOrder);
 ALTER TABLE [inv].[OpeningBalanceBatch] DROP CONSTRAINT [CK_OpeningBalanceBatch_Type];
 DROP INDEX [IX_OpeningBalanceBatch_WarehouseId] ON [inv].[OpeningBalanceBatch];
 UPDATE [inv].[OpeningBalanceBatch] SET BatchType=CASE BatchType COLLATE Latin1_General_100_BIN2 WHEN N'Initial' THEN N'INITIAL' WHEN N'Supplemental' THEN N'SUPPLEMENTAL' END
 WHERE BatchType COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'Supplemental');
 ALTER TABLE [inv].[OpeningBalanceBatch] WITH CHECK ADD CONSTRAINT [CK_OpeningBalanceBatch_Type]
    CHECK ([BatchType] COLLATE Latin1_General_100_BIN2 IN(N'GENERAL',N'PURCHASE',N'INITIAL',N'SUPPLEMENTAL',N'RETURN',N'ADJUSTMENT'));
 ALTER TABLE [inv].[OpeningBalanceBatch] CHECK CONSTRAINT [CK_OpeningBalanceBatch_Type];
 CREATE UNIQUE INDEX [IX_OpeningBalanceBatch_WarehouseId] ON [inv].[OpeningBalanceBatch]([WarehouseId]) WHERE [BatchType]=N'INITIAL' AND [Status]=N'Posted';
 IF @typeDefault IS NOT NULL
 BEGIN
    SET @sql=N'ALTER TABLE [inv].[OpeningBalanceBatch] DROP CONSTRAINT '+QUOTENAME(@typeDefault)+N';'; EXEC sys.sp_executesql @sql;
 END;
 ALTER TABLE [inv].[OpeningBalanceBatch] ADD CONSTRAINT [DF_OpeningBalanceBatch_BatchType] DEFAULT(N'GENERAL') FOR [BatchType];
 PRINT '646 POST-CHECK (before COMMIT; any failure rolls back the complete upgrade)';
 SELECT * FROM [cmn].[Unit] WHERE UnitCode LIKE N'AUTO[_]%';
 SELECT UnitCode,COUNT(*) AS DuplicateCount FROM [cmn].[Unit] GROUP BY UnitCode HAVING COUNT(*)>1;
 SELECT * FROM [inv].[OpeningBalanceBatch] WHERE BatchType COLLATE Latin1_General_100_BIN2 IN(N'Initial',N'Supplemental');
 SELECT s.* FROM @Seed s WHERE NOT EXISTS(SELECT 1 FROM [cmn].[CodeList] c WHERE c.CodeType=s.CodeType AND c.Code=s.Code AND c.IsActive=1);
 SELECT * FROM [cmn].[CodeList] WHERE CodeType=N'INV_RECEIPT_SOURCE_TYPE' ORDER BY SortOrder,Code;
 SELECT * FROM [inv].[OpeningBalanceBatch] WHERE BatchType COLLATE Latin1_General_100_BIN2 NOT IN(N'GENERAL',N'PURCHASE',N'INITIAL',N'SUPPLEMENTAL',N'RETURN',N'ADJUSTMENT');
 SELECT WarehouseId,COUNT(*) AS PostedInitialCount FROM [inv].[OpeningBalanceBatch] WHERE BatchType=N'INITIAL' AND Status=N'Posted' GROUP BY WarehouseId HAVING COUNT(*)>1;
 IF EXISTS(SELECT 1 FROM [cmn].[Unit] WHERE UnitCode LIKE N'AUTO[_]%')
    OR EXISTS(SELECT 1 FROM [cmn].[Unit] GROUP BY UnitCode HAVING COUNT(*)>1)
    OR EXISTS(SELECT 1 FROM @Seed s WHERE NOT EXISTS(SELECT 1 FROM [cmn].[CodeList] c WHERE c.CodeType=s.CodeType AND c.Code=s.Code AND c.IsActive=1))
    OR EXISTS(SELECT 1 FROM [inv].[OpeningBalanceBatch] WHERE BatchType COLLATE Latin1_General_100_BIN2 NOT IN(N'GENERAL',N'PURCHASE',N'INITIAL',N'SUPPLEMENTAL',N'RETURN',N'ADJUSTMENT'))
    THROW 51646,'Post-check failed; all changes will be rolled back.',1;
 IF @UnitRows<>(SELECT COUNT_BIG(*) FROM [cmn].[Unit]) OR @BatchRows<>(SELECT COUNT_BIG(*) FROM [inv].[OpeningBalanceBatch])
    THROW 51646,'Unit or batch count changed unexpectedly.',1;
 SELECT N'cmn.Unit' AS TableName,COUNT_BIG(*) AS [RowCount] FROM [cmn].[Unit]
 UNION ALL SELECT N'cmn.CodeList',COUNT_BIG(*) FROM [cmn].[CodeList]
 UNION ALL SELECT N'inv.OpeningBalanceBatch',COUNT_BIG(*) FROM [inv].[OpeningBalanceBatch];
 SELECT name,definition,is_disabled,is_not_trusted FROM sys.check_constraints WHERE parent_object_id=@BatchObject;
 SELECT name,filter_definition,is_unique,is_disabled FROM sys.indexes WHERE object_id=@BatchObject AND is_unique=1;
 SELECT name,definition FROM sys.default_constraints WHERE parent_object_id=@BatchObject;
 DROP TABLE #UnitReferences; DROP TABLE #UnitTokens;
 COMMIT TRANSACTION;
 PRINT '646 COMMITTED successfully. Keep the result grids with the database backup record.';
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 IF OBJECT_ID(N'tempdb..#UnitReferences') IS NOT NULL DROP TABLE #UnitReferences;
 IF OBJECT_ID(N'tempdb..#UnitTokens') IS NOT NULL DROP TABLE #UnitTokens;
 PRINT '646 STOPPED; transaction rolled back. Resolve the reported conflict before retrying.';
 THROW;
END CATCH;
