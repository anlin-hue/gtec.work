-- 653 scoped upgrade from the complete 652 baseline. SQL Server 2019+.
-- No business data deletion or backfill; legacy capture queues continue using their original batch IDs.
-- Stop writers during schema upgrade. This script owns its transaction; reruns are safe.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0 THROW 51653, 'Run 653 outside an existing transaction.', 1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lockResult int;
 EXEC @lockResult=sys.sp_getapplock @Resource=N'GTec.Inventory.Capture.653',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=30000;
 IF @lockResult<0 THROW 51653, 'Cannot acquire 653 upgrade lock.', 1;
 IF OBJECT_ID(N'auth.Permission',N'U') IS NULL THROW 51653, '652 prerequisite auth.Permission missing.', 1;
 IF OBJECT_ID(N'cmn.CodeList',N'U') IS NULL THROW 51653, '652 prerequisite cmn.CodeList missing.', 1;
 IF OBJECT_ID(N'cmn.CodeListTranslation',N'U') IS NULL THROW 51653, '652 prerequisite cmn.CodeListTranslation missing.', 1;
 IF OBJECT_ID(N'cmn.Unit',N'U') IS NULL THROW 51653, '652 prerequisite cmn.Unit missing.', 1;
 IF OBJECT_ID(N'dbo.AspNetUsers',N'U') IS NULL THROW 51653, '652 prerequisite dbo.AspNetUsers missing.', 1;
 IF OBJECT_ID(N'doc.FileMaster',N'U') IS NULL THROW 51653, '652 prerequisite doc.FileMaster missing.', 1;
 IF OBJECT_ID(N'inv.InventoryTransaction',N'U') IS NULL THROW 51653, '652 prerequisite inv.InventoryTransaction missing.', 1;
 IF OBJECT_ID(N'inv.OpeningBalanceBatch',N'U') IS NULL THROW 51653, '652 prerequisite inv.OpeningBalanceBatch missing.', 1;
 IF OBJECT_ID(N'inv.OpeningBalanceItem',N'U') IS NULL THROW 51653, '652 prerequisite inv.OpeningBalanceItem missing.', 1;
 IF OBJECT_ID(N'inv.Warehouse',N'U') IS NULL THROW 51653, '652 prerequisite inv.Warehouse missing.', 1;
 IF OBJECT_ID(N'inv.WarehouseLocation',N'U') IS NULL THROW 51653, '652 prerequisite inv.WarehouseLocation missing.', 1;
 IF OBJECT_ID(N'prd.ProductSku',N'U') IS NULL THROW 51653, '652 prerequisite prd.ProductSku missing.', 1;
 IF OBJECT_ID(N'inv.InventoryCaptureSession',N'U') IS NULL
 CREATE TABLE [inv].[InventoryCaptureSession] (
  [Id] int IDENTITY(1,1) NOT NULL,
  CONSTRAINT [PK_InventoryCaptureSession] PRIMARY KEY ([Id]),
  [SessionCode] nvarchar(80) NOT NULL,
  [Name] nvarchar(200) NOT NULL,
  [IsNameManuallyEdited] bit NOT NULL CONSTRAINT [DF_InventoryCaptureSession_IsNameManuallyEdited] DEFAULT (0),
  [StatusCode] nvarchar(20) NOT NULL,
  [SourceType] nvarchar(30) NOT NULL,
  [PrimaryLocationSourceType] nvarchar(20) NOT NULL,
  [PrimaryWarehouseLocationId] int NULL,
  [PrimaryLocationCardId] int NULL,
  [PrimaryLocationNote] nvarchar(1000) NULL,
  [ResponsibleUserId] nvarchar(450) NULL,
  [LegacyOpeningBatchId] int NULL,
  [NextCaptureOrder] int NOT NULL CONSTRAINT [DF_InventoryCaptureSession_NextCaptureOrder] DEFAULT (1),
  [CreatedBy] nvarchar(450) NULL,
  [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_InventoryCaptureSession_CreatedAt] DEFAULT (SYSUTCDATETIME()),
  [UpdatedBy] nvarchar(450) NULL,
  [UpdatedAt] datetime2 NULL,
  [CompletedBy] nvarchar(450) NULL,
  [ArchivedBy] nvarchar(450) NULL,
  [ReopenedBy] nvarchar(450) NULL,
  [CompletedAt] datetime2 NULL,
  [ArchivedAt] datetime2 NULL,
  [ReopenedAt] datetime2 NULL,
  [ReopenReason] nvarchar(1000) NULL,
  [IsDeleted] bit NOT NULL CONSTRAINT [DF_InventoryCaptureSession_IsDeleted] DEFAULT (0),
  [DeletedAt] datetime2 NULL,
  [DeletedBy] nvarchar(450) NULL,
  [RowVersion] rowversion NOT NULL
 );
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.Id.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'SessionCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=160) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.SessionCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'Name' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=400) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.Name.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IsNameManuallyEdited' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.IsNameManuallyEdited.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'StatusCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.StatusCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'SourceType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=60) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.SourceType.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'PrimaryLocationSourceType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.PrimaryLocationSourceType.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'PrimaryWarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.PrimaryWarehouseLocationId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'PrimaryLocationCardId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.PrimaryLocationCardId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'PrimaryLocationNote' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.PrimaryLocationNote.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'ResponsibleUserId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.ResponsibleUserId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'LegacyOpeningBatchId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.LegacyOpeningBatchId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'NextCaptureOrder' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.NextCaptureOrder.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.CreatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.CreatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'UpdatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.UpdatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.UpdatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'CompletedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.CompletedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'ArchivedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.ArchivedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'ReopenedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.ReopenedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'CompletedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.CompletedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'ArchivedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.ArchivedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'ReopenedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.ReopenedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'ReopenReason' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.ReopenReason.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IsDeleted' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.IsDeleted.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'DeletedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.DeletedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'DeletedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.DeletedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'RowVersion' AND TYPE_NAME(system_type_id)=N'timestamp' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureSession.RowVersion.', 1;
 IF OBJECT_ID(N'inv.InventoryCaptureDraft',N'U') IS NULL
 CREATE TABLE [inv].[InventoryCaptureDraft] (
  [Id] int IDENTITY(1,1) NOT NULL,
  CONSTRAINT [PK_InventoryCaptureDraft] PRIMARY KEY ([Id]),
  [SessionId] int NOT NULL,
  [StatusCode] nvarchar(20) NOT NULL,
  [PreviousStatusCode] nvarchar(20) NULL,
  [DeletedFromStatusCode] nvarchar(20) NULL,
  [SortOrder] int NOT NULL,
  [OriginalCaptureOrder] int NOT NULL,
  [ResponsibleUserId] nvarchar(450) NULL,
  [ItemId] int NULL,
  [WarehouseId] int NULL,
  [WarehouseLocationId] int NULL,
  [BinId] int NULL,
  [Quantity] decimal(18,4) NULL,
  [UnitId] int NULL,
  [Specification] nvarchar(1000) NULL,
  [Note] nvarchar(2000) NULL,
  [CapturedBy] nvarchar(450) NOT NULL,
  [CapturedAt] datetime2 NOT NULL,
  [Latitude] decimal(10,7) NULL,
  [Longitude] decimal(10,7) NULL,
  [GpsAccuracy] decimal(12,3) NULL,
  [SourceType] nvarchar(30) NOT NULL,
  [IsExcluded] bit NOT NULL CONSTRAINT [DF_InventoryCaptureDraft_IsExcluded] DEFAULT (0),
  [ExcludedReason] nvarchar(1000) NULL,
  [ExcludedBy] nvarchar(450) NULL,
  [ExcludedAt] datetime2 NULL,
  [IsDeleted] bit NOT NULL CONSTRAINT [DF_InventoryCaptureDraft_IsDeleted] DEFAULT (0),
  [DeletedAt] datetime2 NULL,
  [DeletedBy] nvarchar(450) NULL,
  [ConvertedAt] datetime2 NULL,
  [ConvertedBy] nvarchar(450) NULL,
  [CreatedBy] nvarchar(450) NULL,
  [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_InventoryCaptureDraft_CreatedAt] DEFAULT (SYSUTCDATETIME()),
  [UpdatedBy] nvarchar(450) NULL,
  [UpdatedAt] datetime2 NULL,
  [RowVersion] rowversion NOT NULL,
  CONSTRAINT [AK_InventoryCaptureDraft_SessionId_Id] UNIQUE ([SessionId],[Id])
 );
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.Id.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'SessionId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.SessionId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'StatusCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.StatusCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'PreviousStatusCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=40) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.PreviousStatusCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'DeletedFromStatusCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=40) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.DeletedFromStatusCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'SortOrder' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.SortOrder.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'OriginalCaptureOrder' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.OriginalCaptureOrder.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ResponsibleUserId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ResponsibleUserId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ItemId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ItemId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'WarehouseId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.WarehouseId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'WarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.WarehouseLocationId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'BinId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.BinId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Quantity' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.Quantity.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'UnitId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.UnitId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Specification' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.Specification.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Note' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=4000) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.Note.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'CapturedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.CapturedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'CapturedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.CapturedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Latitude' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.Latitude.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'Longitude' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.Longitude.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'GpsAccuracy' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.GpsAccuracy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'SourceType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=60) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.SourceType.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IsExcluded' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.IsExcluded.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ExcludedReason' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ExcludedReason.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ExcludedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ExcludedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ExcludedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ExcludedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IsDeleted' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.IsDeleted.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'DeletedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.DeletedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'DeletedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.DeletedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ConvertedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ConvertedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'ConvertedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.ConvertedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.CreatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.CreatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'UpdatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.UpdatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.UpdatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'RowVersion' AND TYPE_NAME(system_type_id)=N'timestamp' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureDraft.RowVersion.', 1;
 IF OBJECT_ID(N'inv.InventoryCapturePhoto',N'U') IS NULL
 CREATE TABLE [inv].[InventoryCapturePhoto] (
  [Id] int IDENTITY(1,1) NOT NULL,
  CONSTRAINT [PK_InventoryCapturePhoto] PRIMARY KEY ([Id]),
  [SessionId] int NULL,
  [DraftId] int NULL,
  [FileMasterId] int NOT NULL,
  [PhotoType] nvarchar(30) NOT NULL,
  [OriginalStoragePath] nvarchar(1000) NOT NULL,
  [ProcessedStoragePath] nvarchar(1000) NULL,
  [OriginalFilename] nvarchar(255) NOT NULL,
  [ContentType] nvarchar(100) NOT NULL,
  [FileSize] bigint NOT NULL,
  [FileHash] nvarchar(64) NULL,
  [ClientUploadId] nvarchar(64) NULL,
  [CapturedAt] datetime2 NULL,
  [Latitude] decimal(10,7) NULL,
  [Longitude] decimal(10,7) NULL,
  [GpsAccuracy] decimal(12,3) NULL,
  [ExifJson] nvarchar(max) NULL,
  [SortOrder] int NOT NULL,
  [IsPrimary] bit NOT NULL CONSTRAINT [DF_InventoryCapturePhoto_IsPrimary] DEFAULT (0),
  [CreatedBy] nvarchar(450) NOT NULL,
  [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_InventoryCapturePhoto_CreatedAt] DEFAULT (SYSUTCDATETIME())
 );
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.Id.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'SessionId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.SessionId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'DraftId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.DraftId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'FileMasterId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.FileMasterId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'PhotoType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=60) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.PhotoType.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'OriginalStoragePath' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.OriginalStoragePath.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'ProcessedStoragePath' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.ProcessedStoragePath.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'OriginalFilename' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=510) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.OriginalFilename.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'ContentType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=200) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.ContentType.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'FileSize' AND TYPE_NAME(system_type_id)=N'bigint' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.FileSize.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'FileHash' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=128) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.FileHash.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'ClientUploadId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=128) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.ClientUploadId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'CapturedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.CapturedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'Latitude' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.Latitude.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'Longitude' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.Longitude.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'GpsAccuracy' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.GpsAccuracy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'ExifJson' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=-1) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.ExifJson.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'SortOrder' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.SortOrder.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IsPrimary' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.IsPrimary.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.CreatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCapturePhoto.CreatedAt.', 1;
 IF OBJECT_ID(N'inv.InventoryCaptureLocationCard',N'U') IS NULL
 CREATE TABLE [inv].[InventoryCaptureLocationCard] (
  [Id] int IDENTITY(1,1) NOT NULL,
  CONSTRAINT [PK_InventoryCaptureLocationCard] PRIMARY KEY ([Id]),
  [SessionId] int NOT NULL,
  [PhotoId] int NOT NULL,
  [Note] nvarchar(1000) NULL,
  [StartSequence] int NOT NULL,
  [SegmentOrder] int NOT NULL,
  [SuggestedWarehouseLocationId] int NULL,
  [ConfirmedWarehouseLocationId] int NULL,
  [CreatedBy] nvarchar(450) NULL,
  [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_InventoryCaptureLocationCard_CreatedAt] DEFAULT (SYSUTCDATETIME()),
  [UpdatedBy] nvarchar(450) NULL,
  [UpdatedAt] datetime2 NULL,
  [RowVersion] rowversion NOT NULL,
  CONSTRAINT [AK_InventoryCaptureLocationCard_SessionId_Id] UNIQUE ([SessionId],[Id])
 );
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.Id.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'SessionId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.SessionId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'PhotoId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.PhotoId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'Note' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=2000) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.Note.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'StartSequence' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.StartSequence.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'SegmentOrder' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.SegmentOrder.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'SuggestedWarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.SuggestedWarehouseLocationId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'ConfirmedWarehouseLocationId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.ConfirmedWarehouseLocationId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.CreatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.CreatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'UpdatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=900) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.UpdatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.UpdatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'RowVersion' AND TYPE_NAME(system_type_id)=N'timestamp' AND is_nullable=0) THROW 51653, '653 existing table shape differs: InventoryCaptureLocationCard.RowVersion.', 1;
 IF OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink',N'U') IS NULL
 CREATE TABLE [inv].[CaptureDraftFormalReceiveLink] (
  [Id] int IDENTITY(1,1) NOT NULL,
  CONSTRAINT [PK_CaptureDraftFormalReceiveLink] PRIMARY KEY ([Id]),
  [DraftId] int NOT NULL,
  [OpeningBalanceItemId] int NOT NULL,
  [InventoryTransactionId] int NULL,
  [SourceType] nvarchar(30) NOT NULL,
  [Quantity] decimal(18,4) NOT NULL,
  [OperationId] nvarchar(64) NOT NULL,
  [CreatedBy] nvarchar(450) NOT NULL,
  [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_CaptureDraftFormalReceiveLink_CreatedAt] DEFAULT (SYSUTCDATETIME())
 );
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.Id.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'DraftId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.DraftId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'OpeningBalanceItemId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.OpeningBalanceItemId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'InventoryTransactionId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.InventoryTransactionId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'SourceType' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=60) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.SourceType.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'Quantity' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=0) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.Quantity.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'OperationId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=128) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.OperationId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=900) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.CreatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'CreatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51653, '653 existing table shape differs: CaptureDraftFormalReceiveLink.CreatedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_SessionCode_0')
 CREATE UNIQUE INDEX [IX_InventoryCaptureSession_SessionCode_0] ON [inv].[InventoryCaptureSession] ([SessionCode]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_StatusCode_UpdatedAt_1')
 CREATE INDEX [IX_InventoryCaptureSession_StatusCode_UpdatedAt_1] ON [inv].[InventoryCaptureSession] ([StatusCode],[UpdatedAt]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_ResponsibleUserId_StatusCode_2')
 CREATE INDEX [IX_InventoryCaptureSession_ResponsibleUserId_StatusCode_2] ON [inv].[InventoryCaptureSession] ([ResponsibleUserId],[StatusCode]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_CreatedAt_3')
 CREATE INDEX [IX_InventoryCaptureSession_CreatedAt_3] ON [inv].[InventoryCaptureSession] ([CreatedAt]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_LegacyOpeningBatchId_4')
 CREATE UNIQUE INDEX [IX_InventoryCaptureSession_LegacyOpeningBatchId_4] ON [inv].[InventoryCaptureSession] ([LegacyOpeningBatchId]) WHERE [LegacyOpeningBatchId] IS NOT NULL;
 IF OBJECT_ID(N'inv.FK_InventoryCaptureSession_WarehouseLocation_PrimaryWarehouseLocationId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureSession_WarehouseLocation_PrimaryWarehouseLocationId] FOREIGN KEY ([PrimaryWarehouseLocationId]) REFERENCES [inv].[WarehouseLocation] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureSession_OpeningBalanceBatch_LegacyOpeningBatchId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureSession_OpeningBalanceBatch_LegacyOpeningBatchId] FOREIGN KEY ([LegacyOpeningBatchId]) REFERENCES [inv].[OpeningBalanceBatch] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureSession_User_ResponsibleUserId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureSession_User_ResponsibleUserId] FOREIGN KEY ([ResponsibleUserId]) REFERENCES [dbo].[AspNetUsers] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_PrimaryLocationCardId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_PrimaryLocationCardId] FOREIGN KEY ([Id],[PrimaryLocationCardId]) REFERENCES [inv].[InventoryCaptureLocationCard] ([SessionId],[Id]);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureSession_Status',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureSession_Status] CHECK ([StatusCode] COLLATE Latin1_General_100_BIN2 IN (N'Collecting',N'PendingReview',N'Reviewing',N'Completed',N'Archived'));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureSession_Source',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureSession_Source] CHECK ([SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport'));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureSession_LocationSource',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureSession_LocationSource] CHECK ([PrimaryLocationSourceType] COLLATE Latin1_General_100_BIN2 IN (N'FormalLocation',N'LocationCard',N'Note',N'None'));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureSession_PrimaryLocation',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureSession_PrimaryLocation] CHECK (([PrimaryLocationSourceType]=N'None' AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationCardId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N'FormalLocation' AND [PrimaryWarehouseLocationId] IS NOT NULL AND [PrimaryLocationCardId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N'LocationCard' AND [PrimaryLocationCardId] IS NOT NULL AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N'Note' AND [PrimaryLocationNote] IS NOT NULL AND LEN(LTRIM(RTRIM([PrimaryLocationNote])))>0 AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationCardId] IS NULL));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureSession_Order',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureSession_Order] CHECK ([NextCaptureOrder]>0);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureSession_Name',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureSession_Name] CHECK (LEN(LTRIM(RTRIM([Name])))>0);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_SessionId_OriginalCaptureOrder_0')
 CREATE UNIQUE INDEX [IX_InventoryCaptureDraft_SessionId_OriginalCaptureOrder_0] ON [inv].[InventoryCaptureDraft] ([SessionId],[OriginalCaptureOrder]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_SessionId_StatusCode_SortOrder_1')
 CREATE INDEX [IX_InventoryCaptureDraft_SessionId_StatusCode_SortOrder_1] ON [inv].[InventoryCaptureDraft] ([SessionId],[StatusCode],[SortOrder]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_ResponsibleUserId_StatusCode_2')
 CREATE INDEX [IX_InventoryCaptureDraft_ResponsibleUserId_StatusCode_2] ON [inv].[InventoryCaptureDraft] ([ResponsibleUserId],[StatusCode]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_ItemId_3')
 CREATE INDEX [IX_InventoryCaptureDraft_ItemId_3] ON [inv].[InventoryCaptureDraft] ([ItemId]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_WarehouseLocationId_4')
 CREATE INDEX [IX_InventoryCaptureDraft_WarehouseLocationId_4] ON [inv].[InventoryCaptureDraft] ([WarehouseLocationId]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_CapturedAt_5')
 CREATE INDEX [IX_InventoryCaptureDraft_CapturedAt_5] ON [inv].[InventoryCaptureDraft] ([CapturedAt]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_StatusCode_ConvertedAt_6')
 CREATE INDEX [IX_InventoryCaptureDraft_StatusCode_ConvertedAt_6] ON [inv].[InventoryCaptureDraft] ([StatusCode],[ConvertedAt]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_InventoryCaptureSession_SessionId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_InventoryCaptureSession_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [inv].[InventoryCaptureSession] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_User_ResponsibleUserId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_User_ResponsibleUserId] FOREIGN KEY ([ResponsibleUserId]) REFERENCES [dbo].[AspNetUsers] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_ProductSku_ItemId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_ProductSku_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [prd].[ProductSku] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_Warehouse_WarehouseId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_Warehouse_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [inv].[Warehouse] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_WarehouseLocationId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_WarehouseLocationId] FOREIGN KEY ([WarehouseId],[WarehouseLocationId]) REFERENCES [inv].[WarehouseLocation] ([WarehouseId],[Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_BinId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_BinId] FOREIGN KEY ([WarehouseId],[BinId]) REFERENCES [inv].[WarehouseLocation] ([WarehouseId],[Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_Unit_UnitId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_Unit_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [cmn].[Unit] ([Id]);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Status',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Status] CHECK ([StatusCode] COLLATE Latin1_General_100_BIN2 IN (N'Draft',N'AiProcessing',N'AiCompleted',N'PendingReview',N'Reviewed',N'Excluded',N'Converted',N'Deleted'));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Source',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Source] CHECK ([SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport'));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Order',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Order] CHECK ([OriginalCaptureOrder]>0 AND [SortOrder]>0);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Location',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Location] CHECK (([WarehouseLocationId] IS NULL AND [BinId] IS NULL) OR [WarehouseId] IS NOT NULL);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Quantity',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Quantity] CHECK ([Quantity] IS NULL OR [Quantity]>=0);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Exclusion',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Exclusion] CHECK (([StatusCode]=N'Excluded' AND [IsExcluded]=1 AND [ExcludedReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ExcludedReason])))>0) OR ([StatusCode]<>N'Excluded' AND [IsExcluded]=0));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Delete',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Delete] CHECK (([StatusCode]=N'Deleted' AND [IsDeleted]=1 AND [DeletedAt] IS NOT NULL) OR ([StatusCode]<>N'Deleted' AND [IsDeleted]=0));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Converted',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Converted] CHECK (([StatusCode]=N'Converted' AND [ConvertedAt] IS NOT NULL AND [ConvertedBy] IS NOT NULL) OR ([StatusCode]<>N'Converted' AND [ConvertedAt] IS NULL AND [ConvertedBy] IS NULL));
 IF OBJECT_ID(N'inv.CK_InventoryCaptureDraft_Gps',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureDraft_Gps] CHECK (([Latitude] IS NULL OR [Latitude] BETWEEN -90 AND 90) AND ([Longitude] IS NULL OR [Longitude] BETWEEN -180 AND 180) AND ([GpsAccuracy] IS NULL OR [GpsAccuracy]>=0));
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IX_InventoryCapturePhoto_SessionId_SortOrder_0')
 CREATE INDEX [IX_InventoryCapturePhoto_SessionId_SortOrder_0] ON [inv].[InventoryCapturePhoto] ([SessionId],[SortOrder]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IX_InventoryCapturePhoto_DraftId_PhotoType_1')
 CREATE INDEX [IX_InventoryCapturePhoto_DraftId_PhotoType_1] ON [inv].[InventoryCapturePhoto] ([DraftId],[PhotoType]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IX_InventoryCapturePhoto_FileHash_2')
 CREATE INDEX [IX_InventoryCapturePhoto_FileHash_2] ON [inv].[InventoryCapturePhoto] ([FileHash]) WHERE [FileHash] IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IX_InventoryCapturePhoto_ClientUploadId_3')
 CREATE UNIQUE INDEX [IX_InventoryCapturePhoto_ClientUploadId_3] ON [inv].[InventoryCapturePhoto] ([ClientUploadId]) WHERE [ClientUploadId] IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IX_InventoryCapturePhoto_DraftId_4')
 CREATE UNIQUE INDEX [IX_InventoryCapturePhoto_DraftId_4] ON [inv].[InventoryCapturePhoto] ([DraftId]) WHERE [IsPrimary] = 1 AND [DraftId] IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND name=N'IX_InventoryCapturePhoto_SessionId_5')
 CREATE UNIQUE INDEX [IX_InventoryCapturePhoto_SessionId_5] ON [inv].[InventoryCapturePhoto] ([SessionId]) WHERE [IsPrimary] = 1 AND [DraftId] IS NULL AND [SessionId] IS NOT NULL;
 IF OBJECT_ID(N'inv.FK_InventoryCapturePhoto_InventoryCaptureSession_SessionId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [FK_InventoryCapturePhoto_InventoryCaptureSession_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [inv].[InventoryCaptureSession] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCapturePhoto_InventoryCaptureDraft_DraftId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [FK_InventoryCapturePhoto_InventoryCaptureDraft_DraftId] FOREIGN KEY ([DraftId]) REFERENCES [inv].[InventoryCaptureDraft] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCapturePhoto_InventoryCaptureDraft_SessionId_DraftId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [FK_InventoryCapturePhoto_InventoryCaptureDraft_SessionId_DraftId] FOREIGN KEY ([SessionId],[DraftId]) REFERENCES [inv].[InventoryCaptureDraft] ([SessionId],[Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCapturePhoto_FileMaster_FileMasterId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [FK_InventoryCapturePhoto_FileMaster_FileMasterId] FOREIGN KEY ([FileMasterId]) REFERENCES [doc].[FileMaster] ([Id]);
 IF OBJECT_ID(N'inv.CK_InventoryCapturePhoto_Type',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [CK_InventoryCapturePhoto_Type] CHECK ([PhotoType] COLLATE Latin1_General_100_BIN2 IN (N'ItemPhoto',N'LocationCard',N'HandwrittenForm',N'Other'));
 IF OBJECT_ID(N'inv.CK_InventoryCapturePhoto_Owner',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [CK_InventoryCapturePhoto_Owner] CHECK ([SessionId] IS NOT NULL OR [DraftId] IS NOT NULL);
 IF OBJECT_ID(N'inv.CK_InventoryCapturePhoto_Size',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [CK_InventoryCapturePhoto_Size] CHECK ([FileSize]>0);
 IF OBJECT_ID(N'inv.CK_InventoryCapturePhoto_Sort',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [CK_InventoryCapturePhoto_Sort] CHECK ([SortOrder]>0);
 IF OBJECT_ID(N'inv.CK_InventoryCapturePhoto_Gps',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCapturePhoto] WITH CHECK ADD CONSTRAINT [CK_InventoryCapturePhoto_Gps] CHECK (([Latitude] IS NULL OR [Latitude] BETWEEN -90 AND 90) AND ([Longitude] IS NULL OR [Longitude] BETWEEN -180 AND 180) AND ([GpsAccuracy] IS NULL OR [GpsAccuracy]>=0));
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'IX_InventoryCaptureLocationCard_SessionId_SegmentOrder_0')
 CREATE UNIQUE INDEX [IX_InventoryCaptureLocationCard_SessionId_SegmentOrder_0] ON [inv].[InventoryCaptureLocationCard] ([SessionId],[SegmentOrder]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'IX_InventoryCaptureLocationCard_PhotoId_1')
 CREATE UNIQUE INDEX [IX_InventoryCaptureLocationCard_PhotoId_1] ON [inv].[InventoryCaptureLocationCard] ([PhotoId]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND name=N'IX_InventoryCaptureLocationCard_SessionId_StartSequence_2')
 CREATE INDEX [IX_InventoryCaptureLocationCard_SessionId_StartSequence_2] ON [inv].[InventoryCaptureLocationCard] ([SessionId],[StartSequence]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureLocationCard_InventoryCaptureSession_SessionId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureLocationCard] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureLocationCard_InventoryCaptureSession_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [inv].[InventoryCaptureSession] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureLocationCard_InventoryCapturePhoto_PhotoId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureLocationCard] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureLocationCard_InventoryCapturePhoto_PhotoId] FOREIGN KEY ([PhotoId]) REFERENCES [inv].[InventoryCapturePhoto] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureLocationCard_WarehouseLocation_SuggestedWarehouseLocationId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureLocationCard] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureLocationCard_WarehouseLocation_SuggestedWarehouseLocationId] FOREIGN KEY ([SuggestedWarehouseLocationId]) REFERENCES [inv].[WarehouseLocation] ([Id]);
 IF OBJECT_ID(N'inv.FK_InventoryCaptureLocationCard_WarehouseLocation_ConfirmedWarehouseLocationId',N'F') IS NULL
 ALTER TABLE [inv].[InventoryCaptureLocationCard] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureLocationCard_WarehouseLocation_ConfirmedWarehouseLocationId] FOREIGN KEY ([ConfirmedWarehouseLocationId]) REFERENCES [inv].[WarehouseLocation] ([Id]);
 IF OBJECT_ID(N'inv.CK_InventoryCaptureLocationCard_Segment',N'C') IS NULL
 ALTER TABLE [inv].[InventoryCaptureLocationCard] WITH CHECK ADD CONSTRAINT [CK_InventoryCaptureLocationCard_Segment] CHECK ([StartSequence]>0 AND [SegmentOrder]>0);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'IX_CaptureDraftFormalReceiveLink_DraftId_OpeningBalanceItemId_0')
 CREATE UNIQUE INDEX [IX_CaptureDraftFormalReceiveLink_DraftId_OpeningBalanceItemId_0] ON [inv].[CaptureDraftFormalReceiveLink] ([DraftId],[OpeningBalanceItemId]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'IX_CaptureDraftFormalReceiveLink_OpeningBalanceItemId_1')
 CREATE UNIQUE INDEX [IX_CaptureDraftFormalReceiveLink_OpeningBalanceItemId_1] ON [inv].[CaptureDraftFormalReceiveLink] ([OpeningBalanceItemId]);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'IX_CaptureDraftFormalReceiveLink_InventoryTransactionId_2')
 CREATE UNIQUE INDEX [IX_CaptureDraftFormalReceiveLink_InventoryTransactionId_2] ON [inv].[CaptureDraftFormalReceiveLink] ([InventoryTransactionId]) WHERE [InventoryTransactionId] IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'IX_CaptureDraftFormalReceiveLink_OperationId_3')
 CREATE INDEX [IX_CaptureDraftFormalReceiveLink_OperationId_3] ON [inv].[CaptureDraftFormalReceiveLink] ([OperationId]);
 IF OBJECT_ID(N'inv.FK_CaptureDraftFormalReceiveLink_InventoryCaptureDraft_DraftId',N'F') IS NULL
 ALTER TABLE [inv].[CaptureDraftFormalReceiveLink] WITH CHECK ADD CONSTRAINT [FK_CaptureDraftFormalReceiveLink_InventoryCaptureDraft_DraftId] FOREIGN KEY ([DraftId]) REFERENCES [inv].[InventoryCaptureDraft] ([Id]);
 IF OBJECT_ID(N'inv.FK_CaptureDraftFormalReceiveLink_OpeningBalanceItem_OpeningBalanceItemId',N'F') IS NULL
 ALTER TABLE [inv].[CaptureDraftFormalReceiveLink] WITH CHECK ADD CONSTRAINT [FK_CaptureDraftFormalReceiveLink_OpeningBalanceItem_OpeningBalanceItemId] FOREIGN KEY ([OpeningBalanceItemId]) REFERENCES [inv].[OpeningBalanceItem] ([Id]);
 IF OBJECT_ID(N'inv.FK_CaptureDraftFormalReceiveLink_InventoryTransaction_InventoryTransactionId',N'F') IS NULL
 ALTER TABLE [inv].[CaptureDraftFormalReceiveLink] WITH CHECK ADD CONSTRAINT [FK_CaptureDraftFormalReceiveLink_InventoryTransaction_InventoryTransactionId] FOREIGN KEY ([InventoryTransactionId]) REFERENCES [inv].[InventoryTransaction] ([Id]);
 IF OBJECT_ID(N'inv.CK_CaptureDraftFormalReceiveLink_Source',N'C') IS NULL
 ALTER TABLE [inv].[CaptureDraftFormalReceiveLink] WITH CHECK ADD CONSTRAINT [CK_CaptureDraftFormalReceiveLink_Source] CHECK ([SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport'));
 IF OBJECT_ID(N'inv.CK_CaptureDraftFormalReceiveLink_Quantity',N'C') IS NULL
 ALTER TABLE [inv].[CaptureDraftFormalReceiveLink] WITH CHECK ADD CONSTRAINT [CK_CaptureDraftFormalReceiveLink_Quantity] CHECK ([Quantity]>0);

 -- Existing same-name objects must match the 653 definition; never silently accept a partial schema.
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_SessionCode_0' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionCode') THROW 51653,'653 existing index differs: IX_InventoryCaptureSession_SessionCode_0.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_StatusCode_UpdatedAt_1' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'StatusCode,UpdatedAt') THROW 51653,'653 existing index differs: IX_InventoryCaptureSession_StatusCode_UpdatedAt_1.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_ResponsibleUserId_StatusCode_2' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ResponsibleUserId,StatusCode') THROW 51653,'653 existing index differs: IX_InventoryCaptureSession_ResponsibleUserId_StatusCode_2.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_CreatedAt_3' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'CreatedAt') THROW 51653,'653 existing index differs: IX_InventoryCaptureSession_CreatedAt_3.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_LegacyOpeningBatchId_4' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'LegacyOpeningBatchId' AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(N'[LegacyOpeningBatchId] IS NOT NULL',N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))) THROW 51653,'653 existing index differs: IX_InventoryCaptureSession_LegacyOpeningBatchId_4.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_SessionId_OriginalCaptureOrder_0' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId,OriginalCaptureOrder') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_SessionId_OriginalCaptureOrder_0.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_SessionId_StatusCode_SortOrder_1' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId,StatusCode,SortOrder') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_SessionId_StatusCode_SortOrder_1.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_ResponsibleUserId_StatusCode_2' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ResponsibleUserId,StatusCode') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_ResponsibleUserId_StatusCode_2.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_ItemId_3' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ItemId') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_ItemId_3.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_WarehouseLocationId_4' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'WarehouseLocationId') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_WarehouseLocationId_4.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_CapturedAt_5' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'CapturedAt') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_CapturedAt_5.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_StatusCode_ConvertedAt_6' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'StatusCode,ConvertedAt') THROW 51653,'653 existing index differs: IX_InventoryCaptureDraft_StatusCode_ConvertedAt_6.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND i.name=N'IX_InventoryCapturePhoto_SessionId_SortOrder_0' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId,SortOrder') THROW 51653,'653 existing index differs: IX_InventoryCapturePhoto_SessionId_SortOrder_0.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND i.name=N'IX_InventoryCapturePhoto_DraftId_PhotoType_1' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'DraftId,PhotoType') THROW 51653,'653 existing index differs: IX_InventoryCapturePhoto_DraftId_PhotoType_1.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND i.name=N'IX_InventoryCapturePhoto_FileHash_2' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'FileHash' AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(N'[FileHash] IS NOT NULL',N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))) THROW 51653,'653 existing index differs: IX_InventoryCapturePhoto_FileHash_2.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND i.name=N'IX_InventoryCapturePhoto_ClientUploadId_3' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'ClientUploadId' AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(N'[ClientUploadId] IS NOT NULL',N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))) THROW 51653,'653 existing index differs: IX_InventoryCapturePhoto_ClientUploadId_3.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND i.name=N'IX_InventoryCapturePhoto_DraftId_4' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'DraftId' AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(N'[IsPrimary] = 1 AND [DraftId] IS NOT NULL',N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))) THROW 51653,'653 existing index differs: IX_InventoryCapturePhoto_DraftId_4.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND i.name=N'IX_InventoryCapturePhoto_SessionId_5' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId' AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(N'[IsPrimary] = 1 AND [DraftId] IS NULL AND [SessionId] IS NOT NULL',N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))) THROW 51653,'653 existing index differs: IX_InventoryCapturePhoto_SessionId_5.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND i.name=N'IX_InventoryCaptureLocationCard_SessionId_SegmentOrder_0' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId,SegmentOrder') THROW 51653,'653 existing index differs: IX_InventoryCaptureLocationCard_SessionId_SegmentOrder_0.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND i.name=N'IX_InventoryCaptureLocationCard_PhotoId_1' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'PhotoId') THROW 51653,'653 existing index differs: IX_InventoryCaptureLocationCard_PhotoId_1.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND i.name=N'IX_InventoryCaptureLocationCard_SessionId_StartSequence_2' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId,StartSequence') THROW 51653,'653 existing index differs: IX_InventoryCaptureLocationCard_SessionId_StartSequence_2.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND i.name=N'IX_CaptureDraftFormalReceiveLink_DraftId_OpeningBalanceItemId_0' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'DraftId,OpeningBalanceItemId') THROW 51653,'653 existing index differs: IX_CaptureDraftFormalReceiveLink_DraftId_OpeningBalanceItemId_0.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND i.name=N'IX_CaptureDraftFormalReceiveLink_OpeningBalanceItemId_1' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'OpeningBalanceItemId') THROW 51653,'653 existing index differs: IX_CaptureDraftFormalReceiveLink_OpeningBalanceItemId_1.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND i.name=N'IX_CaptureDraftFormalReceiveLink_InventoryTransactionId_2' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=1
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'InventoryTransactionId' AND UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(N'[InventoryTransactionId] IS NOT NULL',N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''))) THROW 51653,'653 existing index differs: IX_CaptureDraftFormalReceiveLink_InventoryTransactionId_2.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND i.name=N'IX_CaptureDraftFormalReceiveLink_OperationId_3' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'OperationId') THROW 51653,'653 existing index differs: IX_CaptureDraftFormalReceiveLink_OperationId_3.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.name=N'FK_InventoryCaptureSession_WarehouseLocation_PrimaryWarehouseLocationId' AND fk.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'PrimaryWarehouseLocationId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureSession_WarehouseLocation_PrimaryWarehouseLocationId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.name=N'FK_InventoryCaptureSession_OpeningBalanceBatch_LegacyOpeningBatchId' AND fk.referenced_object_id=OBJECT_ID(N'inv.OpeningBalanceBatch') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'LegacyOpeningBatchId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureSession_OpeningBalanceBatch_LegacyOpeningBatchId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.name=N'FK_InventoryCaptureSession_User_ResponsibleUserId' AND fk.referenced_object_id=OBJECT_ID(N'dbo.AspNetUsers') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'ResponsibleUserId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureSession_User_ResponsibleUserId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.name=N'FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_PrimaryLocationCardId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id,PrimaryLocationCardId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId,Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_PrimaryLocationCardId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_InventoryCaptureSession_SessionId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_InventoryCaptureSession_SessionId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_User_ResponsibleUserId' AND fk.referenced_object_id=OBJECT_ID(N'dbo.AspNetUsers') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'ResponsibleUserId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_User_ResponsibleUserId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_ProductSku_ItemId' AND fk.referenced_object_id=OBJECT_ID(N'prd.ProductSku') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'ItemId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_ProductSku_ItemId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_Warehouse_WarehouseId' AND fk.referenced_object_id=OBJECT_ID(N'inv.Warehouse') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'WarehouseId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_Warehouse_WarehouseId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_WarehouseLocationId' AND fk.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'WarehouseId,WarehouseLocationId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'WarehouseId,Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_WarehouseLocationId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_BinId' AND fk.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'WarehouseId,BinId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'WarehouseId,Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_WarehouseLocation_WarehouseId_BinId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_Unit_UnitId' AND fk.referenced_object_id=OBJECT_ID(N'cmn.Unit') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'UnitId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureDraft_Unit_UnitId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND fk.name=N'FK_InventoryCapturePhoto_InventoryCaptureSession_SessionId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCapturePhoto_InventoryCaptureSession_SessionId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND fk.name=N'FK_InventoryCapturePhoto_InventoryCaptureDraft_DraftId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'DraftId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCapturePhoto_InventoryCaptureDraft_DraftId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND fk.name=N'FK_InventoryCapturePhoto_InventoryCaptureDraft_SessionId_DraftId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId,DraftId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId,Id') THROW 51653,'653 existing FK differs: FK_InventoryCapturePhoto_InventoryCaptureDraft_SessionId_DraftId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND fk.name=N'FK_InventoryCapturePhoto_FileMaster_FileMasterId' AND fk.referenced_object_id=OBJECT_ID(N'doc.FileMaster') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'FileMasterId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCapturePhoto_FileMaster_FileMasterId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.name=N'FK_InventoryCaptureLocationCard_InventoryCaptureSession_SessionId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureLocationCard_InventoryCaptureSession_SessionId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.name=N'FK_InventoryCaptureLocationCard_InventoryCapturePhoto_PhotoId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'PhotoId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureLocationCard_InventoryCapturePhoto_PhotoId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.name=N'FK_InventoryCaptureLocationCard_WarehouseLocation_SuggestedWarehouseLocationId' AND fk.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SuggestedWarehouseLocationId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureLocationCard_WarehouseLocation_SuggestedWarehouseLocationId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.name=N'FK_InventoryCaptureLocationCard_WarehouseLocation_ConfirmedWarehouseLocationId' AND fk.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'ConfirmedWarehouseLocationId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_InventoryCaptureLocationCard_WarehouseLocation_ConfirmedWarehouseLocationId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND fk.name=N'FK_CaptureDraftFormalReceiveLink_InventoryCaptureDraft_DraftId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'DraftId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_CaptureDraftFormalReceiveLink_InventoryCaptureDraft_DraftId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND fk.name=N'FK_CaptureDraftFormalReceiveLink_OpeningBalanceItem_OpeningBalanceItemId' AND fk.referenced_object_id=OBJECT_ID(N'inv.OpeningBalanceItem') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'OpeningBalanceItemId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_CaptureDraftFormalReceiveLink_OpeningBalanceItem_OpeningBalanceItemId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND fk.name=N'FK_CaptureDraftFormalReceiveLink_InventoryTransaction_InventoryTransactionId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryTransaction') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'InventoryTransactionId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51653,'653 existing FK differs: FK_CaptureDraftFormalReceiveLink_InventoryTransaction_InventoryTransactionId.',1;
 -- Compare catalog definitions produced by the same SQL Server parser.
 -- IN and BETWEEN can be expanded in sys.check_constraints; source-text comparison is invalid.
 -- Each expected CHECK is parsed on an empty local temp table with the referenced column types/collations.
 -- No production CHECK is dropped, disabled or overwritten; genuine mismatches still stop the upgrade.
 DECLARE @CaptureExpectedChecks TABLE
 (SequenceNo int IDENTITY(1,1), TableName sysname, ConstraintName sysname,
  PredicateSql nvarchar(max), ColumnSql nvarchar(max));
 INSERT INTO @CaptureExpectedChecks(TableName,ConstraintName,PredicateSql,ColumnSql) VALUES
 (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_Status',N'[StatusCode] COLLATE Latin1_General_100_BIN2 IN (N''Collecting'',N''PendingReview'',N''Reviewing'',N''Completed'',N''Archived'')',N'[StatusCode]'),
 (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_Source',N'[SourceType] COLLATE Latin1_General_100_BIN2 IN (N''PwaPhoto'',N''PwaDirectReceive'',N''OfficePhotoUpload'',N''HandwrittenAiImport'')',N'[SourceType]'),
 (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_LocationSource',N'[PrimaryLocationSourceType] COLLATE Latin1_General_100_BIN2 IN (N''FormalLocation'',N''LocationCard'',N''Note'',N''None'')',N'[PrimaryLocationSourceType]'),
 (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_PrimaryLocation',N'([PrimaryLocationSourceType]=N''None'' AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationCardId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N''FormalLocation'' AND [PrimaryWarehouseLocationId] IS NOT NULL AND [PrimaryLocationCardId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N''LocationCard'' AND [PrimaryLocationCardId] IS NOT NULL AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N''Note'' AND [PrimaryLocationNote] IS NOT NULL AND LEN(LTRIM(RTRIM([PrimaryLocationNote])))>0 AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationCardId] IS NULL)',N'[PrimaryLocationSourceType],[PrimaryWarehouseLocationId],[PrimaryLocationCardId],[PrimaryLocationNote]'),
 (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_Order',N'[NextCaptureOrder]>0',N'[NextCaptureOrder]'),
 (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_Name',N'LEN(LTRIM(RTRIM([Name])))>0',N'[Name]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Status',N'[StatusCode] COLLATE Latin1_General_100_BIN2 IN (N''Draft'',N''AiProcessing'',N''AiCompleted'',N''PendingReview'',N''Reviewed'',N''Excluded'',N''Converted'',N''Deleted'')',N'[StatusCode]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Source',N'[SourceType] COLLATE Latin1_General_100_BIN2 IN (N''PwaPhoto'',N''PwaDirectReceive'',N''OfficePhotoUpload'',N''HandwrittenAiImport'')',N'[SourceType]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Order',N'[OriginalCaptureOrder]>0 AND [SortOrder]>0',N'[OriginalCaptureOrder],[SortOrder]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Location',N'([WarehouseLocationId] IS NULL AND [BinId] IS NULL) OR [WarehouseId] IS NOT NULL',N'[WarehouseLocationId],[BinId],[WarehouseId]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Quantity',N'[Quantity] IS NULL OR [Quantity]>=0',N'[Quantity]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Exclusion',N'([StatusCode]=N''Excluded'' AND [IsExcluded]=1 AND [ExcludedReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ExcludedReason])))>0) OR ([StatusCode]<>N''Excluded'' AND [IsExcluded]=0)',N'[StatusCode],[IsExcluded],[ExcludedReason]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Delete',N'([StatusCode]=N''Deleted'' AND [IsDeleted]=1 AND [DeletedAt] IS NOT NULL) OR ([StatusCode]<>N''Deleted'' AND [IsDeleted]=0)',N'[StatusCode],[IsDeleted],[DeletedAt]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Converted',N'([StatusCode]=N''Converted'' AND [ConvertedAt] IS NOT NULL AND [ConvertedBy] IS NOT NULL) OR ([StatusCode]<>N''Converted'' AND [ConvertedAt] IS NULL AND [ConvertedBy] IS NULL)',N'[StatusCode],[ConvertedAt],[ConvertedBy]'),
 (N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Gps',N'([Latitude] IS NULL OR [Latitude] BETWEEN -90 AND 90) AND ([Longitude] IS NULL OR [Longitude] BETWEEN -180 AND 180) AND ([GpsAccuracy] IS NULL OR [GpsAccuracy]>=0)',N'[Latitude],[Longitude],[GpsAccuracy]'),
 (N'InventoryCapturePhoto',N'CK_InventoryCapturePhoto_Type',N'[PhotoType] COLLATE Latin1_General_100_BIN2 IN (N''ItemPhoto'',N''LocationCard'',N''HandwrittenForm'',N''Other'')',N'[PhotoType]'),
 (N'InventoryCapturePhoto',N'CK_InventoryCapturePhoto_Owner',N'[SessionId] IS NOT NULL OR [DraftId] IS NOT NULL',N'[SessionId],[DraftId]'),
 (N'InventoryCapturePhoto',N'CK_InventoryCapturePhoto_Size',N'[FileSize]>0',N'[FileSize]'),
 (N'InventoryCapturePhoto',N'CK_InventoryCapturePhoto_Sort',N'[SortOrder]>0',N'[SortOrder]'),
 (N'InventoryCapturePhoto',N'CK_InventoryCapturePhoto_Gps',N'([Latitude] IS NULL OR [Latitude] BETWEEN -90 AND 90) AND ([Longitude] IS NULL OR [Longitude] BETWEEN -180 AND 180) AND ([GpsAccuracy] IS NULL OR [GpsAccuracy]>=0)',N'[Latitude],[Longitude],[GpsAccuracy]'),
 (N'InventoryCaptureLocationCard',N'CK_InventoryCaptureLocationCard_Segment',N'[StartSequence]>0 AND [SegmentOrder]>0',N'[StartSequence],[SegmentOrder]'),
 (N'CaptureDraftFormalReceiveLink',N'CK_CaptureDraftFormalReceiveLink_Source',N'[SourceType] COLLATE Latin1_General_100_BIN2 IN (N''PwaPhoto'',N''PwaDirectReceive'',N''OfficePhotoUpload'',N''HandwrittenAiImport'')',N'[SourceType]'),
 (N'CaptureDraftFormalReceiveLink',N'CK_CaptureDraftFormalReceiveLink_Quantity',N'[Quantity]>0',N'[Quantity]');
 DECLARE @CaptureCheckNo int=1, @CaptureCheckCount int=(SELECT COUNT(*) FROM @CaptureExpectedChecks);
 DECLARE @CaptureCheckTable sysname, @CaptureCheckName sysname,
         @CaptureCheckPredicate nvarchar(max), @CaptureCheckColumns nvarchar(max),
         @CaptureCheckSql nvarchar(max), @CaptureCanonicalCheck nvarchar(max),
         @CaptureCheckError nvarchar(2048);
 WHILE @CaptureCheckNo<=@CaptureCheckCount
 BEGIN
  SELECT @CaptureCheckTable=TableName, @CaptureCheckName=ConstraintName,
         @CaptureCheckPredicate=PredicateSql, @CaptureCheckColumns=ColumnSql
  FROM @CaptureExpectedChecks WHERE SequenceNo=@CaptureCheckNo;
  SET @CaptureCanonicalCheck=NULL;
  SET @CaptureCheckSql=N'SELECT TOP (0) '+@CaptureCheckColumns+
      N' INTO #Capture653ExpectedCheck FROM [inv].'+QUOTENAME(@CaptureCheckTable)+N';
      ALTER TABLE #Capture653ExpectedCheck WITH CHECK ADD CHECK ('+@CaptureCheckPredicate+N');
      SELECT @Canonical=definition FROM tempdb.sys.check_constraints
      WHERE parent_object_id=OBJECT_ID(N''tempdb..#Capture653ExpectedCheck'');
      DROP TABLE #Capture653ExpectedCheck;';
  EXEC sys.sp_executesql @CaptureCheckSql,
       N'@Canonical nvarchar(max) OUTPUT', @Canonical=@CaptureCanonicalCheck OUTPUT;
  IF @CaptureCanonicalCheck IS NULL OR NOT EXISTS
  (
   SELECT 1 FROM sys.check_constraints
   WHERE parent_object_id=OBJECT_ID(N'inv.'+QUOTENAME(@CaptureCheckTable))
     AND name=@CaptureCheckName AND is_disabled=0 AND is_not_trusted=0
     AND is_not_for_replication=0
     AND definition COLLATE Latin1_General_100_BIN2=@CaptureCanonicalCheck COLLATE Latin1_General_100_BIN2
     AND DATALENGTH(definition)=DATALENGTH(@CaptureCanonicalCheck)
  )
  BEGIN
   SET @CaptureCheckError=N'653 existing constraint differs: '+@CaptureCheckName+N'.';
   THROW 51653,@CaptureCheckError,1;
  END;
  SET @CaptureCheckNo+=1;
 END;
 DECLARE @codes TABLE(CodeType nvarchar(50),Code nvarchar(50),NameZh nvarchar(100),NameEn nvarchar(100),SortOrder int);
 INSERT @codes VALUES
 (N'INV_CAPTURE_SESSION_STATUS',N'Collecting',N'採集中',N'Collecting',10),
 (N'INV_CAPTURE_SESSION_STATUS',N'PendingReview',N'待整理',N'Pending review',20),
 (N'INV_CAPTURE_SESSION_STATUS',N'Reviewing',N'整理中',N'Reviewing',30),
 (N'INV_CAPTURE_SESSION_STATUS',N'Completed',N'已完成',N'Completed',40),
 (N'INV_CAPTURE_SESSION_STATUS',N'Archived',N'已封存',N'Archived',50),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Draft',N'草稿',N'Draft',10),
 (N'INV_CAPTURE_DRAFT_STATUS',N'AiProcessing',N'AI 處理中',N'AI processing',20),
 (N'INV_CAPTURE_DRAFT_STATUS',N'AiCompleted',N'AI 處理完成',N'AI completed',30),
 (N'INV_CAPTURE_DRAFT_STATUS',N'PendingReview',N'待整理',N'Pending review',40),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Reviewed',N'已確認',N'Reviewed',50),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Excluded',N'已排除',N'Excluded',60),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Converted',N'已轉正式入庫',N'Converted',70),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Deleted',N'已刪除',N'Deleted',80),
 (N'INV_CAPTURE_SOURCE',N'PwaPhoto',N'PWA 拍照採集',N'PWA photo capture',10),
 (N'INV_CAPTURE_SOURCE',N'PwaDirectReceive',N'PWA 直接入庫',N'PWA direct receive',20),
 (N'INV_CAPTURE_SOURCE',N'OfficePhotoUpload',N'辦公室照片上傳',N'Office photo upload',30),
 (N'INV_CAPTURE_SOURCE',N'HandwrittenAiImport',N'手寫表格 AI 匯入',N'Handwritten AI import',40),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'FormalLocation',N'正式儲位',N'Formal location',10),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'LocationCard',N'位置卡',N'Location card',20),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'Note',N'位置說明',N'Location note',30),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'None',N'尚未指定',N'Unspecified',40),
 (N'INV_CAPTURE_PHOTO_TYPE',N'ItemPhoto',N'物料照片',N'Item photo',10),
 (N'INV_CAPTURE_PHOTO_TYPE',N'LocationCard',N'位置卡照片',N'Location card photo',20),
 (N'INV_CAPTURE_PHOTO_TYPE',N'HandwrittenForm',N'手寫表格',N'Handwritten form',30),
 (N'INV_CAPTURE_PHOTO_TYPE',N'Other',N'其他附件',N'Other attachment',40);
 INSERT cmn.CodeList(CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedDate)
 SELECT c.CodeType,N'INVENTORY',c.Code,c.NameZh,NULL,c.SortOrder,1,SYSUTCDATETIME() FROM @codes c
 WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeList x WITH(UPDLOCK,HOLDLOCK) WHERE x.CodeType=c.CodeType AND x.Code=c.Code);
 INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,CreatedAt)
 SELECT x.Id,t.Culture,t.Name,SYSUTCDATETIME() FROM @codes c JOIN cmn.CodeList x ON x.CodeType=c.CodeType AND x.Code=c.Code
 CROSS APPLY(VALUES(N'zh-TW',c.NameZh),(N'en-US',c.NameEn))t(Culture,Name)
 WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeListTranslation z WITH(UPDLOCK,HOLDLOCK) WHERE z.CodeListId=x.Id AND z.Culture=t.Culture);
 DECLARE @permissions TABLE(Code nvarchar(100),Name nvarchar(100),SortOrder int);
 INSERT @permissions VALUES
 (N'Inventory.Capture.Use',N'使用倉儲採集',6530),
 (N'Inventory.Capture.ManageAll',N'管理全部採集作業',6531),
 (N'Inventory.Capture.DirectReceive',N'採集直接入庫',6532),
 (N'Inventory.Capture.AiSingle',N'單筆採集 AI',6533),
 (N'Inventory.Capture.AiBatch',N'批次採集 AI',6534),
 (N'Inventory.Capture.AiLog',N'檢視採集 AI 紀錄',6535),
 (N'Inventory.Capture.Review',N'整理與確認採集',6536),
 (N'Inventory.Capture.Convert',N'轉正式入庫',6537),
 (N'Inventory.Capture.Restore',N'恢復採集／重新開啟',6538),
 (N'Inventory.Capture.Admin',N'採集系統管理',6539);
 INSERT auth.Permission(ModuleCode,PermissionCode,PermissionName,Description,SortOrder,IsSystemPermission,IsActive,CreatedAt)
 SELECT N'INVENTORY',p.Code,p.Name,N'653 Capture Core; display key: Capture.Permission.'+SUBSTRING(p.Code,LEN(N'Inventory.Capture.')+1,100),p.SortOrder,1,1,SYSUTCDATETIME()
 FROM @permissions p WHERE NOT EXISTS(SELECT 1 FROM auth.Permission x WITH(UPDLOCK,HOLDLOCK) WHERE x.PermissionCode=p.Code);
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
END CATCH;
