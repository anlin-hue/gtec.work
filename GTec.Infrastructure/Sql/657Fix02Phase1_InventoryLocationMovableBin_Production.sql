-- 657 Fix02 Phase 1 SQLFIX2 (2026-10-07). Baseline: 657Fix01 SQLFIX2. Run manually; NOT executed during authoring.
-- User-approved policy: ANY legacy LocationType=Bin => THROW and full ROLLBACK.
-- Run this structure script before the separate Dayuan seed. No EF migrations.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @LockResult int;
 EXEC @LockResult=sys.sp_getapplock @Resource=N'657Fix02Phase1.InventoryStructure', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000;
 IF @LockResult<0 THROW 51657, '657Fix02Phase1 could not acquire schema lock.', 1;

IF OBJECT_ID(N'inv.Warehouse',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.Warehouse; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.WarehouseLocation',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.WarehouseLocation; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.InventoryBalance',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.InventoryBalance; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.InventoryTransaction',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.InventoryTransaction; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.OpeningBalanceItem',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.OpeningBalanceItem; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.InventoryCaptureSession',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.InventoryCaptureSession; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.InventoryCaptureDraft',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.InventoryCaptureDraft; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.CaptureImportPage',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.CaptureImportPage; apply completed baseline first.',1;

IF OBJECT_ID(N'inv.CaptureImportRow',N'U') IS NULL THROW 51657, 'Missing prerequisite inv.CaptureImportRow; apply completed baseline first.',1;

IF OBJECT_ID(N'com.NumberingSequence',N'U') IS NULL OR OBJECT_ID(N'cmn.CodeList',N'U') IS NULL THROW 51657,'Missing baseline numbering/code-list tables.',1;

DECLARE @LocationCount bigint;
 SELECT @LocationCount=COUNT_BIG(*) FROM inv.WarehouseLocation WITH (TABLOCKX,HOLDLOCK);
 IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType=N'Bin')
  THROW 51657,'Legacy Bin locations detected. Phase1 stops without converting/deleting data; obtain an explicit migration/archive plan.',1;
 IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType COLLATE Latin1_General_100_BIN2 NOT IN(N'Zone',N'Rack',N'Level'))
  THROW 51657,'Unsupported legacy LocationType; no guessing or silent data conversion.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.triggers WHERE object_id=OBJECT_ID(N'inv.TR_WarehouseLocation_Hierarchy') AND parent_id=OBJECT_ID(N'inv.WarehouseLocation') AND is_disabled=0)
  THROW 51657,'Missing or disabled baseline warehouse hierarchy trigger.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.Warehouse') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.Warehouse.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.WarehouseLocation.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.InventoryBalance.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryTransaction') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.InventoryTransaction.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.OpeningBalanceItem') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.OpeningBalanceItem.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.InventoryCaptureSession.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.InventoryCaptureDraft.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportPage') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.CaptureImportPage.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportRow') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.CaptureImportRow.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'WarehouseId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.WarehouseLocation.WarehouseId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'ParentLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.WarehouseLocation.ParentLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'LocationType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51657,'Incompatible shape: inv.WarehouseLocation.LocationType.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'SegmentCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=60) THROW 51657,'Incompatible shape: inv.WarehouseLocation.SegmentCode.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'LocationCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=300) THROW 51657,'Incompatible shape: inv.WarehouseLocation.LocationCode.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'LocationName' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=300) THROW 51657,'Incompatible shape: inv.WarehouseLocation.LocationName.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseLocation') AND name=N'IsActive' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.WarehouseLocation.IsActive.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'ProductSkuId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.InventoryBalance.ProductSkuId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'WarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.InventoryBalance.WarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'InventoryLotId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.InventoryBalance.InventoryLotId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'InventoryStatus' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=60) THROW 51657,'Incompatible shape: inv.InventoryBalance.InventoryStatus.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: com.NumberingSequence.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'DocType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51657,'Incompatible shape: com.NumberingSequence.DocType.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'Prefix' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=40) THROW 51657,'Incompatible shape: com.NumberingSequence.Prefix.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'Year' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: com.NumberingSequence.Year.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'CurrentNo' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: com.NumberingSequence.CurrentNo.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'Padding' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: com.NumberingSequence.Padding.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'IsActive' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51657,'Incompatible shape: com.NumberingSequence.IsActive.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0 AND scale=7) THROW 51657,'Incompatible shape: com.NumberingSequence.CreatedAt.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'com.NumberingSequence') AND name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1 AND scale=7) THROW 51657,'Incompatible shape: com.NumberingSequence.UpdatedAt.',1;

IF OBJECT_ID(N'inv.WarehouseBin',N'U') IS NULL
 CREATE TABLE inv.WarehouseBin(
  Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_WarehouseBin PRIMARY KEY,
  BinCode nvarchar(80) NOT NULL, BinName nvarchar(150) NULL,
  CurrentWarehouseLocationId int NULL,
  Status nvarchar(20) NOT NULL CONSTRAINT DF_WarehouseBin_Status DEFAULT N'Unassigned',
  IsActive bit NOT NULL CONSTRAINT DF_WarehouseBin_IsActive DEFAULT 1,
  CreatedAt datetime2(7) NOT NULL CONSTRAINT DF_WarehouseBin_CreatedAt DEFAULT SYSUTCDATETIME(),
  CreatedBy nvarchar(450) NULL, UpdatedAt datetime2(7) NULL, UpdatedBy nvarchar(450) NULL,
  RowVersion rowversion NOT NULL
 );
 IF OBJECT_ID(N'inv.WarehouseBinMovement',N'U') IS NULL
 CREATE TABLE inv.WarehouseBinMovement(
  Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_WarehouseBinMovement PRIMARY KEY,
  BinId int NOT NULL, FromWarehouseLocationId int NULL, ToWarehouseLocationId int NULL,
  MovedAt datetime2(7) NOT NULL, MovedBy nvarchar(450) NULL,
  Reason nvarchar(1000) NOT NULL, Remark nvarchar(1000) NULL, OperationId nvarchar(64) NULL,
  CreatedAt datetime2(7) NOT NULL CONSTRAINT DF_WarehouseBinMovement_CreatedAt DEFAULT SYSUTCDATETIME(),
  CreatedBy nvarchar(450) NULL
 );

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.WarehouseBin.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'BinCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=160) THROW 51657,'Incompatible shape: inv.WarehouseBin.BinCode.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'BinName' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=300) THROW 51657,'Incompatible shape: inv.WarehouseBin.BinName.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'CurrentWarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.WarehouseBin.CurrentWarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'Status' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51657,'Incompatible shape: inv.WarehouseBin.Status.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IsActive' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.WarehouseBin.IsActive.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0 AND scale=7) THROW 51657,'Incompatible shape: inv.WarehouseBin.CreatedAt.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51657,'Incompatible shape: inv.WarehouseBin.CreatedBy.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1 AND scale=7) THROW 51657,'Incompatible shape: inv.WarehouseBin.UpdatedAt.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'UpdatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51657,'Incompatible shape: inv.WarehouseBin.UpdatedBy.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'RowVersion' AND TYPE_NAME(system_type_id)=N'timestamp' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.WarehouseBin.RowVersion.',1;

IF (SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBin'))<>11 THROW 51657,'Unexpected columns in inv.WarehouseBin; review instead of guessing.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.Id.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'FromWarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.FromWarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'ToWarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.ToWarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'MovedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0 AND scale=7) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.MovedAt.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'MovedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.MovedBy.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'Reason' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=2000) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.Reason.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'Remark' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.Remark.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'OperationId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=128) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.OperationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0 AND scale=7) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.CreatedAt.',1;

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51657,'Incompatible shape: inv.WarehouseBinMovement.CreatedBy.',1;

IF (SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement'))<>11 THROW 51657,'Unexpected columns in inv.WarehouseBinMovement; review instead of guessing.',1;

-- The existing table must have an Id primary key, not merely a compatible-looking column.
IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.WarehouseBin') AND i.is_primary_key=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.object_id,c.column_id)),N',') WITHIN GROUP(ORDER BY c.key_ordinal) FROM sys.index_columns c WHERE c.object_id=i.object_id AND c.index_id=i.index_id AND c.key_ordinal>0)=N'Id')
 THROW 51657,'WarehouseBin primary key must be Id.',1;
IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND i.is_primary_key=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.object_id,c.column_id)),N',') WITHIN GROUP(ORDER BY c.key_ordinal) FROM sys.index_columns c WHERE c.object_id=i.object_id AND c.index_id=i.index_id AND c.key_ordinal>0)=N'Id')
 THROW 51657,'WarehouseBinMovement primary key must be Id.',1;

IF COL_LENGTH(N'inv.InventoryBalance',N'BinId') IS NULL EXEC(N'ALTER TABLE inv.InventoryBalance ADD BinId int NULL;');

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.InventoryBalance.BinId.',1;

IF COL_LENGTH(N'inv.InventoryTransaction',N'BinId') IS NULL EXEC(N'ALTER TABLE inv.InventoryTransaction ADD BinId int NULL;');

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryTransaction') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.InventoryTransaction.BinId.',1;

IF COL_LENGTH(N'inv.OpeningBalanceItem',N'BinId') IS NULL EXEC(N'ALTER TABLE inv.OpeningBalanceItem ADD BinId int NULL;');

IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.OpeningBalanceItem') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51657,'Incompatible shape: inv.OpeningBalanceItem.BinId.',1;

-- Model-authoritative nullable Bin field: safely add when an earlier upgrade did not create it.
IF COL_LENGTH(N'inv.InventoryCaptureSession',N'CurrentBinId') IS NULL
BEGIN
 EXEC(N'ALTER TABLE inv.InventoryCaptureSession ADD [CurrentBinId] int NULL;');
 PRINT 'SQLFIX2 added missing inv.InventoryCaptureSession.CurrentBinId (int NULL).';
END;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'CurrentBinId' AND TYPE_NAME(system_type_id)=N'int' AND max_length=4 AND is_nullable=1 AND is_computed=0)
BEGIN
 SELECT OBJECT_SCHEMA_NAME(c.object_id) AS SchemaName,OBJECT_NAME(c.object_id) AS TableName,c.name AS ColumnName,
  TYPE_NAME(c.user_type_id) AS DeclaredType,TYPE_NAME(c.system_type_id) AS SystemType,c.max_length,c.is_nullable,c.is_computed
 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND c.name=N'CurrentBinId';
 THROW 51657,'Incompatible existing column inv.InventoryCaptureSession.CurrentBinId; expected non-computed int NULL. Actual definition was returned; no forced ALTER.',1;
END;

-- Model-authoritative nullable Bin field: safely add when an earlier upgrade did not create it.
IF COL_LENGTH(N'inv.InventoryCaptureDraft',N'BinId') IS NULL
BEGIN
 EXEC(N'ALTER TABLE inv.InventoryCaptureDraft ADD [BinId] int NULL;');
 PRINT 'SQLFIX2 added missing inv.InventoryCaptureDraft.BinId (int NULL).';
END;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND max_length=4 AND is_nullable=1 AND is_computed=0)
BEGIN
 SELECT OBJECT_SCHEMA_NAME(c.object_id) AS SchemaName,OBJECT_NAME(c.object_id) AS TableName,c.name AS ColumnName,
  TYPE_NAME(c.user_type_id) AS DeclaredType,TYPE_NAME(c.system_type_id) AS SystemType,c.max_length,c.is_nullable,c.is_computed
 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND c.name=N'BinId';
 THROW 51657,'Incompatible existing column inv.InventoryCaptureDraft.BinId; expected non-computed int NULL. Actual definition was returned; no forced ALTER.',1;
END;

-- Model-authoritative nullable Bin field: safely add when an earlier upgrade did not create it.
IF COL_LENGTH(N'inv.CaptureImportPage',N'BinId') IS NULL
BEGIN
 EXEC(N'ALTER TABLE inv.CaptureImportPage ADD [BinId] int NULL;');
 PRINT 'SQLFIX2 added missing inv.CaptureImportPage.BinId (int NULL).';
END;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportPage') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND max_length=4 AND is_nullable=1 AND is_computed=0)
BEGIN
 SELECT OBJECT_SCHEMA_NAME(c.object_id) AS SchemaName,OBJECT_NAME(c.object_id) AS TableName,c.name AS ColumnName,
  TYPE_NAME(c.user_type_id) AS DeclaredType,TYPE_NAME(c.system_type_id) AS SystemType,c.max_length,c.is_nullable,c.is_computed
 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'inv.CaptureImportPage') AND c.name=N'BinId';
 THROW 51657,'Incompatible existing column inv.CaptureImportPage.BinId; expected non-computed int NULL. Actual definition was returned; no forced ALTER.',1;
END;

-- Model-authoritative nullable Bin field: safely add when an earlier upgrade did not create it.
IF COL_LENGTH(N'inv.CaptureImportRow',N'BinId') IS NULL
BEGIN
 EXEC(N'ALTER TABLE inv.CaptureImportRow ADD [BinId] int NULL;');
 PRINT 'SQLFIX2 added missing inv.CaptureImportRow.BinId (int NULL).';
END;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportRow') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND max_length=4 AND is_nullable=1 AND is_computed=0)
BEGIN
 SELECT OBJECT_SCHEMA_NAME(c.object_id) AS SchemaName,OBJECT_NAME(c.object_id) AS TableName,c.name AS ColumnName,
  TYPE_NAME(c.user_type_id) AS DeclaredType,TYPE_NAME(c.system_type_id) AS SystemType,c.max_length,c.is_nullable,c.is_computed
 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'inv.CaptureImportRow') AND c.name=N'BinId';
 THROW 51657,'Incompatible existing column inv.CaptureImportRow.BinId; expected non-computed int NULL. Actual definition was returned; no forced ALTER.',1;
END;

IF EXISTS(SELECT 1 FROM sys.foreign_key_columns fc JOIN sys.columns c ON c.object_id=fc.parent_object_id AND c.column_id=fc.parent_column_id
 WHERE fc.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND c.name LIKE N'%Bin%'
 AND NOT (OBJECT_SCHEMA_NAME(fc.parent_object_id)=N'inv' AND OBJECT_NAME(fc.parent_object_id) IN(N'InventoryCaptureSession',N'InventoryCaptureDraft',N'CaptureImportPage',N'CaptureImportRow')))
 THROW 51657,'Unrecognized Bin-as-Location FK. Review all references before replacing constraints.',1;

-- SQLFIX2: batch-scoped mapping; no session temporary table survives Test/Production switching.
DECLARE @LocationCodes TABLE(Id int NOT NULL PRIMARY KEY, OldCode nvarchar(150) NOT NULL, NewCode nvarchar(150) NOT NULL);
 INSERT @LocationCodes
 SELECT l.Id,l.LocationCode,w.WarehouseCode+N'-'+l.SegmentCode FROM inv.WarehouseLocation l JOIN inv.Warehouse w ON w.Id=l.WarehouseId
 WHERE l.LocationType=N'Zone' AND l.ParentLocationId IS NULL AND LEN(l.SegmentCode)>0 AND l.SegmentCode COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^A-Z]%';
 INSERT @LocationCodes
 SELECT l.Id,l.LocationCode,p.NewCode+N'-R'+CASE WHEN l.SegmentCode LIKE N'R[0-9][0-9]' AND LEN(l.SegmentCode)=3 THEN SUBSTRING(l.SegmentCode,2,2) ELSE l.SegmentCode END
 FROM inv.WarehouseLocation l JOIN inv.WarehouseLocation parent ON parent.Id=l.ParentLocationId AND parent.WarehouseId=l.WarehouseId AND parent.LocationType=N'Zone'
 JOIN @LocationCodes p ON p.Id=parent.Id WHERE l.LocationType=N'Rack' AND ((l.SegmentCode LIKE N'[0-9][0-9]' AND LEN(l.SegmentCode)=2) OR (l.SegmentCode COLLATE Latin1_General_100_BIN2 LIKE N'R[0-9][0-9]' AND LEN(l.SegmentCode)=3));
 INSERT @LocationCodes
 SELECT l.Id,l.LocationCode,p.NewCode+N'-'+l.SegmentCode
 FROM inv.WarehouseLocation l JOIN inv.WarehouseLocation parent ON parent.Id=l.ParentLocationId AND parent.WarehouseId=l.WarehouseId AND parent.LocationType=N'Rack'
 JOIN @LocationCodes p ON p.Id=parent.Id WHERE l.LocationType=N'Level' AND l.SegmentCode COLLATE Latin1_General_100_BIN2 LIKE N'L[0-9][0-9]' AND LEN(l.SegmentCode)=3;
 IF (SELECT COUNT_BIG(*) FROM @LocationCodes)<>@LocationCount THROW 51657,'Invalid parent chain or segment code; location conversion stopped.',1;
 IF EXISTS(SELECT 1 FROM @LocationCodes GROUP BY NewCode HAVING COUNT(*)>1) THROW 51657,'Canonical LocationCode collision; no automatic merge.',1;
 IF EXISTS(SELECT 1 FROM @LocationCodes m JOIN inv.WarehouseLocation l ON l.Id=m.Id JOIN inv.Warehouse w ON w.Id=l.WarehouseId LEFT JOIN inv.WarehouseLocation p ON p.Id=l.ParentLocationId
 WHERE m.OldCode<>m.NewCode AND NOT (
  (l.LocationType=N'Rack' AND l.LocationCode=p.LocationCode+N'-'+l.SegmentCode)
  OR (l.LocationType=N'Level' AND (l.LocationCode=p.LocationCode+N'-'+l.SegmentCode+N'-000' OR l.LocationCode=p.LocationCode+N'-'+l.SegmentCode))))
 THROW 51657,'Unrecognized legacy LocationCode; no guessing or silent rewrite.',1;
 -- A mixed old/new hierarchy can collide during UPDATE despite an unambiguous final map.
 IF EXISTS(SELECT 1 FROM @LocationCodes m JOIN inv.WarehouseLocation l ON l.LocationCode=m.NewCode AND l.Id<>m.Id)
 THROW 51657,'Existing code occupies a canonical target; resolve manually.',1;
 IF EXISTS(SELECT 1 FROM inv.InventoryBalance b JOIN inv.WarehouseLocation l ON l.Id=b.WarehouseLocationId WHERE l.LocationType<>N'Level')
  OR EXISTS(SELECT 1 FROM inv.InventoryTransaction b JOIN inv.WarehouseLocation l ON l.Id=b.WarehouseLocationId WHERE l.LocationType<>N'Level')
  OR EXISTS(SELECT 1 FROM inv.OpeningBalanceItem b JOIN inv.WarehouseLocation l ON l.Id=b.WarehouseLocationId WHERE l.LocationType<>N'Level')
 THROW 51657,'Formal stock/source history references a non-Level location. Resolve explicitly before Phase1.',1;
 DISABLE TRIGGER inv.TR_WarehouseLocation_Hierarchy ON inv.WarehouseLocation;
 UPDATE l SET LocationCode=m.NewCode, UpdatedAt=SYSUTCDATETIME(), UpdatedBy=N'657Fix02Phase1'
 FROM inv.WarehouseLocation l JOIN @LocationCodes m ON m.Id=l.Id WHERE m.OldCode<>m.NewCode;

DECLARE @ConstraintName sysname, @Sql nvarchar(max);
 DECLARE LocationTypeChecks CURSOR LOCAL FAST_FORWARD FOR
 SELECT DISTINCT cc.name FROM sys.check_constraints cc
 WHERE cc.parent_object_id=OBJECT_ID(N'inv.WarehouseLocation')
 AND (cc.name=N'CK_WarehouseLocation_Type' OR (cc.definition LIKE N'%LocationType%' AND cc.definition LIKE N'%''Bin''%'));
 OPEN LocationTypeChecks; FETCH NEXT FROM LocationTypeChecks INTO @ConstraintName;
 WHILE @@FETCH_STATUS=0 BEGIN
  SET @Sql=N'ALTER TABLE inv.WarehouseLocation DROP CONSTRAINT '+QUOTENAME(@ConstraintName); EXEC sys.sp_executesql @Sql;
  FETCH NEXT FROM LocationTypeChecks INTO @ConstraintName;
 END;
 CLOSE LocationTypeChecks; DEALLOCATE LocationTypeChecks;
 ALTER TABLE inv.WarehouseLocation WITH CHECK ADD CONSTRAINT CK_WarehouseLocation_Type CHECK ([LocationType] IN(N'Zone',N'Rack',N'Level'));

EXEC(N'CREATE OR ALTER TRIGGER inv.TR_WarehouseLocation_Hierarchy ON inv.WarehouseLocation AFTER INSERT, UPDATE AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted i LEFT JOIN inv.Warehouse w ON w.Id=i.WarehouseId LEFT JOIN inv.WarehouseLocation p ON p.Id=i.ParentLocationId
  WHERE w.Id IS NULL OR i.LocationType NOT IN(N''Zone'',N''Rack'',N''Level'') OR
  (i.LocationType=N''Zone'' AND (i.ParentLocationId IS NOT NULL OR i.LocationCode<>w.WarehouseCode+N''-''+i.SegmentCode OR LEN(i.SegmentCode)=0 OR i.SegmentCode COLLATE Latin1_General_100_BIN2 LIKE N''%[^A-Z]%'')) OR
  (i.LocationType=N''Rack'' AND (p.Id IS NULL OR p.WarehouseId<>i.WarehouseId OR p.LocationType<>N''Zone'' OR
    NOT ((LEN(i.SegmentCode)=2 AND i.SegmentCode LIKE N''[0-9][0-9]'') OR (LEN(i.SegmentCode)=3 AND i.SegmentCode COLLATE Latin1_General_100_BIN2 LIKE N''R[0-9][0-9]'')) OR
    i.LocationCode<>p.LocationCode+N''-R''+CASE WHEN LEN(i.SegmentCode)=3 THEN SUBSTRING(i.SegmentCode,2,2) ELSE i.SegmentCode END)) OR
  (i.LocationType=N''Level'' AND (p.Id IS NULL OR p.WarehouseId<>i.WarehouseId OR p.LocationType<>N''Rack'' OR LEN(i.SegmentCode)<>3 OR i.SegmentCode COLLATE Latin1_General_100_BIN2 NOT LIKE N''L[0-9][0-9]'' OR i.LocationCode<>p.LocationCode+N''-''+i.SegmentCode)))
  THROW 51657,''Invalid Zone/Rack/Level hierarchy or canonical LocationCode.'',1;
 IF EXISTS(SELECT 1 FROM inserted i JOIN deleted d ON d.Id=i.Id WHERE i.WarehouseId<>d.WarehouseId OR ISNULL(i.ParentLocationId,0)<>ISNULL(d.ParentLocationId,0) OR i.LocationType<>d.LocationType OR i.SegmentCode<>d.SegmentCode OR i.LocationCode<>d.LocationCode)
  THROW 51657,''Location identity is immutable. Create a new location instead.'',1;
END');
ENABLE TRIGGER inv.TR_WarehouseLocation_Hierarchy ON inv.WarehouseLocation;

DECLARE @BinLinks TABLE(TableName sysname, ColumnName sysname);
 INSERT @BinLinks VALUES(N'InventoryBalance',N'BinId'),(N'InventoryTransaction',N'BinId'),(N'OpeningBalanceItem',N'BinId'),
 (N'InventoryCaptureSession',N'CurrentBinId'),(N'InventoryCaptureDraft',N'BinId'),(N'CaptureImportPage',N'BinId'),(N'CaptureImportRow',N'BinId');
 DECLARE @TableName sysname, @ColumnName sysname, @ObjectId int, @FkId int, @TargetId int, @HasValues bit;
 DECLARE BinLinks CURSOR LOCAL FAST_FORWARD FOR SELECT TableName,ColumnName FROM @BinLinks;
 OPEN BinLinks; FETCH NEXT FROM BinLinks INTO @TableName,@ColumnName;
 WHILE @@FETCH_STATUS=0 BEGIN
  SET @ObjectId=OBJECT_ID(N'inv.'+@TableName);
  DECLARE BinFks CURSOR LOCAL FAST_FORWARD FOR
   SELECT DISTINCT fk.object_id,fk.name,fk.referenced_object_id FROM sys.foreign_keys fk JOIN sys.foreign_key_columns c ON c.constraint_object_id=fk.object_id
   WHERE fk.parent_object_id=@ObjectId AND COL_NAME(c.parent_object_id,c.parent_column_id)=@ColumnName;
  OPEN BinFks; FETCH NEXT FROM BinFks INTO @FkId,@ConstraintName,@TargetId;
  WHILE @@FETCH_STATUS=0 BEGIN
   IF @TargetId=OBJECT_ID(N'inv.WarehouseLocation') BEGIN
    IF (SELECT COUNT(*) FROM sys.foreign_key_columns WHERE constraint_object_id=@FkId) NOT IN(1,2)
      OR EXISTS(SELECT 1 FROM sys.foreign_key_columns WHERE constraint_object_id=@FkId AND
        NOT ((COL_NAME(parent_object_id,parent_column_id)=@ColumnName AND COL_NAME(referenced_object_id,referenced_column_id)=N'Id')
          OR (COL_NAME(parent_object_id,parent_column_id)=N'WarehouseId' AND COL_NAME(referenced_object_id,referenced_column_id)=N'WarehouseId')))
     THROW 51657,'Unexpected old Bin FK shape.',1;
    SET @HasValues=0;
    SET @Sql=N'SELECT @HasValues=CASE WHEN EXISTS(SELECT 1 FROM inv.'+QUOTENAME(@TableName)+N' WITH (TABLOCKX,HOLDLOCK) WHERE '+QUOTENAME(@ColumnName)+N' IS NOT NULL) THEN 1 ELSE 0 END;';
    EXEC sys.sp_executesql @Sql,N'@HasValues bit OUTPUT',@HasValues OUTPUT;
    IF @HasValues=1 THROW 51657,'Old Bin FK has values; explicit migration required. Values must never be reinterpreted as new Bin IDs.',1;
    SET @Sql=N'ALTER TABLE inv.'+QUOTENAME(@TableName)+N' DROP CONSTRAINT '+QUOTENAME(@ConstraintName);EXEC sys.sp_executesql @Sql;
   END ELSE IF @TargetId<>OBJECT_ID(N'inv.WarehouseBin') THROW 51657,'Unexpected Bin FK target.',1;
   FETCH NEXT FROM BinFks INTO @FkId,@ConstraintName,@TargetId;
  END;
  CLOSE BinFks; DEALLOCATE BinFks;
  -- A missing FK on an old capture/import column with values is equally ambiguous.
  IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id
    WHERE f.parent_object_id=@ObjectId AND f.referenced_object_id=OBJECT_ID(N'inv.WarehouseBin') AND COL_NAME(c.parent_object_id,c.parent_column_id)=@ColumnName) BEGIN
   SET @HasValues=0;
   SET @Sql=N'SELECT @HasValues=CASE WHEN EXISTS(SELECT 1 FROM inv.'+QUOTENAME(@TableName)+N' WITH (TABLOCKX,HOLDLOCK) WHERE '+QUOTENAME(@ColumnName)+N' IS NOT NULL) THEN 1 ELSE 0 END;';
   EXEC sys.sp_executesql @Sql,N'@HasValues bit OUTPUT',@HasValues OUTPUT;
   IF @HasValues=1 THROW 51657,'Bin values without a verified new FK require manual review.',1;
   SET @Sql=N'ALTER TABLE inv.'+QUOTENAME(@TableName)+N' WITH CHECK ADD CONSTRAINT '+QUOTENAME(N'FK_'+@TableName+N'_WarehouseBin_'+@ColumnName)+N' FOREIGN KEY ('+QUOTENAME(@ColumnName)+N') REFERENCES inv.WarehouseBin(Id);';
   EXEC sys.sp_executesql @Sql;
  END;
  IF (SELECT COUNT(DISTINCT f.object_id) FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id WHERE f.parent_object_id=@ObjectId AND COL_NAME(c.parent_object_id,c.parent_column_id)=@ColumnName)<>1
   THROW 51657,'Expected exactly one Bin FK.',1;
  IF EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id WHERE f.parent_object_id=@ObjectId AND COL_NAME(c.parent_object_id,c.parent_column_id)=@ColumnName AND
   (f.referenced_object_id<>OBJECT_ID(N'inv.WarehouseBin') OR f.delete_referential_action<>0 OR f.update_referential_action<>0 OR f.is_disabled=1 OR f.is_not_trusted=1 OR COL_NAME(c.referenced_object_id,c.referenced_column_id)<>N'Id' OR (SELECT COUNT(*) FROM sys.foreign_key_columns WHERE constraint_object_id=f.object_id)<>1))
   THROW 51657,'Incompatible new Bin FK: expected trusted single-column NoAction.',1;
  FETCH NEXT FROM BinLinks INTO @TableName,@ColumnName;
 END;
 CLOSE BinLinks; DEALLOCATE BinLinks;

IF OBJECT_ID(N'inv.FK_WarehouseBin_WarehouseLocation_CurrentWarehouseLocationId',N'F') IS NULL EXEC(N'ALTER TABLE inv.WarehouseBin WITH CHECK ADD CONSTRAINT FK_WarehouseBin_WarehouseLocation_CurrentWarehouseLocationId FOREIGN KEY(CurrentWarehouseLocationId) REFERENCES inv.WarehouseLocation(Id);');

IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id WHERE f.object_id=OBJECT_ID(N'inv.FK_WarehouseBin_WarehouseLocation_CurrentWarehouseLocationId') AND f.parent_object_id=OBJECT_ID(N'inv.WarehouseBin') AND f.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND f.is_disabled=0 AND f.is_not_trusted=0 AND f.delete_referential_action=0 AND f.update_referential_action=0 AND COL_NAME(c.parent_object_id,c.parent_column_id)=N'CurrentWarehouseLocationId' AND COL_NAME(c.referenced_object_id,c.referenced_column_id)=N'Id' AND (SELECT COUNT(*) FROM sys.foreign_key_columns WHERE constraint_object_id=f.object_id)=1) THROW 51657,'Incompatible FK FK_WarehouseBin_WarehouseLocation_CurrentWarehouseLocationId.',1;

IF OBJECT_ID(N'inv.FK_WarehouseBinMovement_WarehouseBin_BinId',N'F') IS NULL EXEC(N'ALTER TABLE inv.WarehouseBinMovement WITH CHECK ADD CONSTRAINT FK_WarehouseBinMovement_WarehouseBin_BinId FOREIGN KEY(BinId) REFERENCES inv.WarehouseBin(Id);');

IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id WHERE f.object_id=OBJECT_ID(N'inv.FK_WarehouseBinMovement_WarehouseBin_BinId') AND f.parent_object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND f.referenced_object_id=OBJECT_ID(N'inv.WarehouseBin') AND f.is_disabled=0 AND f.is_not_trusted=0 AND f.delete_referential_action=0 AND f.update_referential_action=0 AND COL_NAME(c.parent_object_id,c.parent_column_id)=N'BinId' AND COL_NAME(c.referenced_object_id,c.referenced_column_id)=N'Id' AND (SELECT COUNT(*) FROM sys.foreign_key_columns WHERE constraint_object_id=f.object_id)=1) THROW 51657,'Incompatible FK FK_WarehouseBinMovement_WarehouseBin_BinId.',1;

IF OBJECT_ID(N'inv.FK_WarehouseBinMovement_WarehouseLocation_FromWarehouseLocationId',N'F') IS NULL EXEC(N'ALTER TABLE inv.WarehouseBinMovement WITH CHECK ADD CONSTRAINT FK_WarehouseBinMovement_WarehouseLocation_FromWarehouseLocationId FOREIGN KEY(FromWarehouseLocationId) REFERENCES inv.WarehouseLocation(Id);');

IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id WHERE f.object_id=OBJECT_ID(N'inv.FK_WarehouseBinMovement_WarehouseLocation_FromWarehouseLocationId') AND f.parent_object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND f.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND f.is_disabled=0 AND f.is_not_trusted=0 AND f.delete_referential_action=0 AND f.update_referential_action=0 AND COL_NAME(c.parent_object_id,c.parent_column_id)=N'FromWarehouseLocationId' AND COL_NAME(c.referenced_object_id,c.referenced_column_id)=N'Id' AND (SELECT COUNT(*) FROM sys.foreign_key_columns WHERE constraint_object_id=f.object_id)=1) THROW 51657,'Incompatible FK FK_WarehouseBinMovement_WarehouseLocation_FromWarehouseLocationId.',1;

IF OBJECT_ID(N'inv.FK_WarehouseBinMovement_WarehouseLocation_ToWarehouseLocationId',N'F') IS NULL EXEC(N'ALTER TABLE inv.WarehouseBinMovement WITH CHECK ADD CONSTRAINT FK_WarehouseBinMovement_WarehouseLocation_ToWarehouseLocationId FOREIGN KEY(ToWarehouseLocationId) REFERENCES inv.WarehouseLocation(Id);');

IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id WHERE f.object_id=OBJECT_ID(N'inv.FK_WarehouseBinMovement_WarehouseLocation_ToWarehouseLocationId') AND f.parent_object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND f.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND f.is_disabled=0 AND f.is_not_trusted=0 AND f.delete_referential_action=0 AND f.update_referential_action=0 AND COL_NAME(c.parent_object_id,c.parent_column_id)=N'ToWarehouseLocationId' AND COL_NAME(c.referenced_object_id,c.referenced_column_id)=N'Id' AND (SELECT COUNT(*) FROM sys.foreign_key_columns WHERE constraint_object_id=f.object_id)=1) THROW 51657,'Incompatible FK FK_WarehouseBinMovement_WarehouseLocation_ToWarehouseLocationId.',1;

IF EXISTS(SELECT 1 FROM sys.foreign_keys f WHERE f.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation')
 AND f.parent_object_id IN(OBJECT_ID(N'inv.InventoryBalance'),OBJECT_ID(N'inv.InventoryTransaction'),OBJECT_ID(N'inv.OpeningBalanceItem'),OBJECT_ID(N'inv.InventoryCaptureSession'),OBJECT_ID(N'inv.InventoryCaptureDraft'),OBJECT_ID(N'inv.CaptureImportPage'),OBJECT_ID(N'inv.CaptureImportRow'),OBJECT_ID(N'inv.WarehouseBin'),OBJECT_ID(N'inv.WarehouseBinMovement'))
 AND (f.delete_referential_action<>0 OR f.update_referential_action<>0 OR f.is_disabled=1 OR f.is_not_trusted=1))
 THROW 51657,'Existing location FK is cascading/untrusted/disabled; review before proceeding.',1;

IF OBJECT_ID(N'inv.CK_WarehouseBin_Status',N'C') IS NOT NULL ALTER TABLE inv.WarehouseBin DROP CONSTRAINT CK_WarehouseBin_Status;
EXEC(N'ALTER TABLE inv.WarehouseBin WITH CHECK ADD CONSTRAINT CK_WarehouseBin_Status CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN (N''Unassigned'',N''Active'',N''InTransit'',N''Retired''));');

IF OBJECT_ID(N'inv.CK_WarehouseBin_Code',N'C') IS NOT NULL ALTER TABLE inv.WarehouseBin DROP CONSTRAINT CK_WarehouseBin_Code;
EXEC(N'ALTER TABLE inv.WarehouseBin WITH CHECK ADD CONSTRAINT CK_WarehouseBin_Code CHECK (LEN(LTRIM(RTRIM([BinCode])))>0);');

IF OBJECT_ID(N'inv.CK_WarehouseBin_State',N'C') IS NOT NULL ALTER TABLE inv.WarehouseBin DROP CONSTRAINT CK_WarehouseBin_State;
EXEC(N'ALTER TABLE inv.WarehouseBin WITH CHECK ADD CONSTRAINT CK_WarehouseBin_State CHECK (([Status]<>N''Unassigned'' OR [CurrentWarehouseLocationId] IS NULL) AND ([Status]<>N''Active'' OR [CurrentWarehouseLocationId] IS NOT NULL) AND (([Status]=N''Retired'' AND [IsActive]=0) OR ([Status]<>N''Retired'' AND [IsActive]=1)));');

IF OBJECT_ID(N'inv.CK_WarehouseBinMovement_Reason',N'C') IS NOT NULL ALTER TABLE inv.WarehouseBinMovement DROP CONSTRAINT CK_WarehouseBinMovement_Reason;
EXEC(N'ALTER TABLE inv.WarehouseBinMovement WITH CHECK ADD CONSTRAINT CK_WarehouseBinMovement_Reason CHECK (LEN(LTRIM(RTRIM([Reason])))>0);');

IF OBJECT_ID(N'inv.CK_WarehouseBinMovement_Locations',N'C') IS NOT NULL ALTER TABLE inv.WarehouseBinMovement DROP CONSTRAINT CK_WarehouseBinMovement_Locations;
EXEC(N'ALTER TABLE inv.WarehouseBinMovement WITH CHECK ADD CONSTRAINT CK_WarehouseBinMovement_Locations CHECK (([FromWarehouseLocationId] IS NULL AND [ToWarehouseLocationId] IS NOT NULL) OR ([FromWarehouseLocationId] IS NOT NULL AND [ToWarehouseLocationId] IS NULL) OR ([FromWarehouseLocationId] IS NOT NULL AND [ToWarehouseLocationId] IS NOT NULL AND [FromWarehouseLocationId]<>[ToWarehouseLocationId]));');

DECLARE OldBalanceIndexes CURSOR LOCAL FAST_FORWARD FOR
 SELECT i.name FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryBalance') AND i.is_unique=1 AND i.is_primary_key=0
 AND i.name NOT IN(N'UX_InventoryBalance_Loose',N'UX_InventoryBalance_Bin');
 OPEN OldBalanceIndexes; FETCH NEXT FROM OldBalanceIndexes INTO @ConstraintName;
 WHILE @@FETCH_STATUS=0 BEGIN
  IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryBalance') AND i.name=@ConstraintName AND i.is_unique_constraint=0 AND i.has_filter=0 AND i.is_disabled=0
    AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ProductSkuId,WarehouseLocationId,InventoryLotId,InventoryStatus')
   THROW 51657,'Unexpected balance unique key; preserve existing dimensions and review.',1;
  SET @Sql=N'DROP INDEX '+QUOTENAME(@ConstraintName)+N' ON inv.InventoryBalance;';EXEC sys.sp_executesql @Sql;
  FETCH NEXT FROM OldBalanceIndexes INTO @ConstraintName;
 END;
 CLOSE OldBalanceIndexes;DEALLOCATE OldBalanceIndexes;
 EXEC(N'IF EXISTS(SELECT 1 FROM inv.InventoryBalance GROUP BY ProductSkuId,WarehouseLocationId,BinId,InventoryLotId,InventoryStatus HAVING COUNT(*)>1) THROW 51657,''Duplicate balance dimensions; no automatic merge.'',1;');

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IX_WarehouseBin_BinCode') EXEC(N'CREATE UNIQUE INDEX IX_WarehouseBin_BinCode ON inv.WarehouseBin(BinCode);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IX_WarehouseBin_BinCode' AND is_unique=1 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinCode') THROW 51657,'Incompatible index IX_WarehouseBin_BinCode.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IX_WarehouseBin_CurrentWarehouseLocationId') EXEC(N'CREATE INDEX IX_WarehouseBin_CurrentWarehouseLocationId ON inv.WarehouseBin(CurrentWarehouseLocationId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IX_WarehouseBin_CurrentWarehouseLocationId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'CurrentWarehouseLocationId') THROW 51657,'Incompatible index IX_WarehouseBin_CurrentWarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IX_WarehouseBin_Status') EXEC(N'CREATE INDEX IX_WarehouseBin_Status ON inv.WarehouseBin(Status);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.WarehouseBin') AND name=N'IX_WarehouseBin_Status' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'Status') THROW 51657,'Incompatible index IX_WarehouseBin_Status.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'IX_WarehouseBinMovement_BinId_MovedAt') EXEC(N'CREATE INDEX IX_WarehouseBinMovement_BinId_MovedAt ON inv.WarehouseBinMovement(BinId,MovedAt DESC);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'IX_WarehouseBinMovement_BinId_MovedAt' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId,MovedAt') THROW 51657,'Incompatible index IX_WarehouseBinMovement_BinId_MovedAt.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns c ON c.object_id=i.object_id AND c.index_id=i.index_id WHERE i.object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND i.name=N'IX_WarehouseBinMovement_BinId_MovedAt' AND COL_NAME(c.object_id,c.column_id)=N'MovedAt' AND c.is_descending_key=1) THROW 51657,'History index must order MovedAt DESC.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'IX_WarehouseBinMovement_FromWarehouseLocationId') EXEC(N'CREATE INDEX IX_WarehouseBinMovement_FromWarehouseLocationId ON inv.WarehouseBinMovement(FromWarehouseLocationId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'IX_WarehouseBinMovement_FromWarehouseLocationId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'FromWarehouseLocationId') THROW 51657,'Incompatible index IX_WarehouseBinMovement_FromWarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'IX_WarehouseBinMovement_ToWarehouseLocationId') EXEC(N'CREATE INDEX IX_WarehouseBinMovement_ToWarehouseLocationId ON inv.WarehouseBinMovement(ToWarehouseLocationId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.WarehouseBinMovement') AND name=N'IX_WarehouseBinMovement_ToWarehouseLocationId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ToWarehouseLocationId') THROW 51657,'Incompatible index IX_WarehouseBinMovement_ToWarehouseLocationId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'IX_InventoryBalance_BinId') EXEC(N'CREATE INDEX IX_InventoryBalance_BinId ON inv.InventoryBalance(BinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'IX_InventoryBalance_BinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId') THROW 51657,'Incompatible index IX_InventoryBalance_BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryTransaction') AND name=N'IX_InventoryTransaction_BinId') EXEC(N'CREATE INDEX IX_InventoryTransaction_BinId ON inv.InventoryTransaction(BinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.InventoryTransaction') AND name=N'IX_InventoryTransaction_BinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId') THROW 51657,'Incompatible index IX_InventoryTransaction_BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.OpeningBalanceItem') AND name=N'IX_OpeningBalanceItem_BinId') EXEC(N'CREATE INDEX IX_OpeningBalanceItem_BinId ON inv.OpeningBalanceItem(BinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.OpeningBalanceItem') AND name=N'IX_OpeningBalanceItem_BinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId') THROW 51657,'Incompatible index IX_OpeningBalanceItem_BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_BinId') EXEC(N'CREATE INDEX IX_InventoryCaptureDraft_BinId ON inv.InventoryCaptureDraft(BinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_BinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId') THROW 51657,'Incompatible index IX_InventoryCaptureDraft_BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportPage') AND name=N'IX_CaptureImportPage_BinId') EXEC(N'CREATE INDEX IX_CaptureImportPage_BinId ON inv.CaptureImportPage(BinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.CaptureImportPage') AND name=N'IX_CaptureImportPage_BinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId') THROW 51657,'Incompatible index IX_CaptureImportPage_BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportRow') AND name=N'IX_CaptureImportRow_BinId') EXEC(N'CREATE INDEX IX_CaptureImportRow_BinId ON inv.CaptureImportRow(BinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.CaptureImportRow') AND name=N'IX_CaptureImportRow_BinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'BinId') THROW 51657,'Incompatible index IX_CaptureImportRow_BinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_CurrentBinId') EXEC(N'CREATE INDEX IX_InventoryCaptureSession_CurrentBinId ON inv.InventoryCaptureSession(CurrentBinId);');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_CurrentBinId' AND is_unique=0 AND is_disabled=0 AND has_filter=0 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'CurrentBinId') THROW 51657,'Incompatible index IX_InventoryCaptureSession_CurrentBinId.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'UX_InventoryBalance_Loose') EXEC(N'CREATE UNIQUE INDEX UX_InventoryBalance_Loose ON inv.InventoryBalance(ProductSkuId,WarehouseLocationId,InventoryLotId,InventoryStatus) WHERE [BinId] IS NULL;');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'UX_InventoryBalance_Loose' AND is_unique=1 AND is_disabled=0 AND has_filter=1 AND REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(LOWER(filter_definition),N'[',N''),N']',N''),N' ',N''),N'(',N''),N')',N'')=N'binidisnull' AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ProductSkuId,WarehouseLocationId,InventoryLotId,InventoryStatus') THROW 51657,'Incompatible index UX_InventoryBalance_Loose.',1;

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'UX_InventoryBalance_Bin') EXEC(N'CREATE UNIQUE INDEX UX_InventoryBalance_Bin ON inv.InventoryBalance(ProductSkuId,WarehouseLocationId,BinId,InventoryLotId,InventoryStatus) WHERE [BinId] IS NOT NULL;');

IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE object_id=OBJECT_ID(N'inv.InventoryBalance') AND name=N'UX_InventoryBalance_Bin' AND is_unique=1 AND is_disabled=0 AND has_filter=1 AND REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(LOWER(filter_definition),N'[',N''),N']',N''),N' ',N''),N'(',N''),N')',N'')=N'binidisnotnull' AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ProductSkuId,WarehouseLocationId,BinId,InventoryLotId,InventoryStatus') THROW 51657,'Incompatible index UX_InventoryBalance_Bin.',1;

EXEC(N'CREATE OR ALTER TRIGGER inv.TR_OpeningBalanceItem_ProtectPosted ON inv.OpeningBalanceItem AFTER INSERT, UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(SELECT 1 FROM deleted WHERE Status=N''Posted'')
        THROW 51636, ''Posted opening items cannot be changed or deleted.'', 1;
    IF EXISTS(SELECT 1 FROM inserted i JOIN inv.OpeningBalanceBatch b ON b.Id=i.OpeningBalanceBatchId WHERE b.Status IN(N''Posted'',N''Reversed'',N''Cancelled''))
       OR EXISTS(SELECT 1 FROM deleted d JOIN inv.OpeningBalanceBatch b ON b.Id=d.OpeningBalanceBatchId WHERE b.Status IN(N''Posted'',N''Reversed'',N''Cancelled''))
        THROW 51636, ''Terminal batches cannot have opening items added, changed or deleted.'', 1;
    IF EXISTS(SELECT 1 FROM inserted i JOIN inv.WarehouseLocation l ON l.Id=i.WarehouseLocationId WHERE i.Status IN(N''Confirmed'',N''Posted'') AND l.LocationType<>N''Level'')
        THROW 51636, ''Confirmed stock must reference a Level location.'', 1;
END');

EXEC(N'CREATE OR ALTER TRIGGER inv.TR_InventoryTransaction_Source ON inv.InventoryTransaction AFTER INSERT AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(SELECT 1 FROM inserted i LEFT JOIN inv.OpeningBalanceItem o ON o.Id=i.OpeningBalanceItemId
        WHERE i.TransactionType=N''OpeningBalance'' AND (o.Id IS NULL OR i.OpeningBalanceBatchId IS NULL OR i.OpeningBalanceBatchId<>o.OpeningBalanceBatchId
          OR i.ProductSkuId<>o.ProductSkuId OR i.WarehouseLocationId<>o.WarehouseLocationId OR ISNULL(i.BinId,0)<>ISNULL(o.BinId,0) OR o.InventoryLotId IS NULL OR i.InventoryLotId<>o.InventoryLotId OR o.Status NOT IN(N''Confirmed'',N''Posted'') OR i.Quantity<=0 OR i.Quantity<>CASE i.InventoryStatus WHEN N''Available'' THEN o.AvailableQuantity WHEN N''PendingInspection'' THEN o.PendingInspectionQuantity WHEN N''Damaged'' THEN o.DamagedQuantity ELSE o.ScrapQuantity END))
        THROW 51636, ''Opening transaction must match its source item.'', 1;
    IF EXISTS(SELECT 1 FROM inserted i LEFT JOIN inv.InventoryTransaction s ON s.Id=i.ReversalOfTransactionId WHERE i.TransactionType=N''Reversal'' AND
        (s.Id IS NULL OR s.TransactionType=N''Reversal'' OR i.Quantity<>-s.Quantity OR i.ProductSkuId<>s.ProductSkuId OR i.WarehouseLocationId<>s.WarehouseLocationId OR ISNULL(i.BinId,0)<>ISNULL(s.BinId,0) OR i.InventoryLotId<>s.InventoryLotId OR i.InventoryStatus<>s.InventoryStatus))
        THROW 51636, ''Reversal must exactly offset its source transaction dimensions and quantity.'', 1;
END');

-- Generic company-wide numbering: Year=0 means no yearly reset (same convention as document rules).
 IF EXISTS(SELECT 1 FROM com.NumberingSequence WITH (UPDLOCK,HOLDLOCK) WHERE DocType=N'INV_BIN' AND (Year<>0 OR Prefix IS NULL OR Prefix<>N'BIN' OR Padding<>4 OR CurrentNo<0 OR IsActive<>1))
  THROW 51657,'Incompatible existing INV_BIN sequence; do not reset or guess the next number.',1;
 IF (SELECT COUNT(*) FROM com.NumberingSequence WITH (UPDLOCK,HOLDLOCK) WHERE DocType=N'INV_BIN')>1
  THROW 51657,'Multiple INV_BIN numbering rules.',1;
 IF NOT EXISTS(SELECT 1 FROM com.NumberingSequence WITH (UPDLOCK,HOLDLOCK) WHERE DocType=N'INV_BIN' AND Year=0)
 BEGIN
  -- Existing containers without a sequence may have manual/legacy codes. Require explicit reconciliation.
  EXEC(N'IF EXISTS(SELECT 1 FROM inv.WarehouseBin) THROW 51657,''Bins already exist without INV_BIN sequence; explicit numbering reconciliation required.'',1;');
  INSERT com.NumberingSequence(DocType,Prefix,Year,CurrentNo,Padding,IsActive,CreatedAt)
   VALUES(N'INV_BIN',N'BIN',0,0,4,1,SYSUTCDATETIME());
 END;
 -- Sequence remains at its existing value on rerun; never decrease it or skip a collision silently.
 EXEC(N'IF EXISTS(SELECT 1 FROM inv.WarehouseBin b CROSS JOIN com.NumberingSequence n WHERE n.DocType=N''INV_BIN'' AND n.Year=0 AND
  (b.BinCode NOT LIKE N''BIN-%'' OR TRY_CONVERT(int,SUBSTRING(b.BinCode,5,76)) IS NULL OR TRY_CONVERT(int,SUBSTRING(b.BinCode,5,76))<1 OR TRY_CONVERT(int,SUBSTRING(b.BinCode,5,76))>n.CurrentNo))
  THROW 51657,''Bin codes/sequence disagree; explicit numbering reconciliation required.'',1;');
 UPDATE cmn.CodeList SET IsActive=0 WHERE CodeType=N'INV_LOCATION_TYPE' AND Code=N'Bin' AND IsActive<>0;
 DECLARE @Statuses TABLE(Code nvarchar(20), Name nvarchar(100), SortOrder int);
 INSERT @Statuses VALUES(N'Unassigned',N'未配置',1),(N'Active',N'已配置',2),(N'InTransit',N'搬移中',3),(N'Retired',N'已退役',4);
 INSERT cmn.CodeList(CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedDate)
 SELECT N'INV_BIN_STATUS',N'INVENTORY',s.Code,s.Name,N'657 Fix02 Phase1',s.SortOrder,1,SYSUTCDATETIME()
 FROM @Statuses s WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeList c WITH (UPDLOCK,HOLDLOCK) WHERE c.CodeType=N'INV_BIN_STATUS' AND c.Code=s.Code);
 SELECT Id,OldCode,NewCode FROM @LocationCodes WHERE OldCode<>NewCode ORDER BY Id;
 COMMIT TRANSACTION;
 PRINT '657 Fix02 Phase1 structure complete. Dayuan locations require the separate seed script.';
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
