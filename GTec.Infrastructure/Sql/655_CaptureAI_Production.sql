-- 655 PWA Capture AI, from 654. No EF migration; no business data deletion/backfill.
-- Run manually outside any existing transaction. SQL Server 2019+.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT<>0 THROW 51655, 'Run 655 outside an existing transaction.', 1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lockResult int;
 EXEC @lockResult=sys.sp_getapplock @Resource=N'GTec.Inventory.Capture.655',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=30000;
 IF @lockResult<0 THROW 51655, 'Cannot acquire 655 upgrade lock.', 1;
 IF OBJECT_ID(N'inv.InventoryCaptureDraft',N'U') IS NULL THROW 51655, '654 Capture draft prerequisite missing.', 1;
 IF OBJECT_ID(N'ai.AiUsageLog',N'U') IS NULL THROW 51655, 'Existing shared ai.AiUsageLog prerequisite missing.', 1;
 IF OBJECT_ID(N'inv.InventoryCaptureAiExecution',N'U') IS NULL
 CREATE TABLE inv.InventoryCaptureAiExecution (
  [Id] int IDENTITY(1,1) NOT NULL,
  [DraftId] int NOT NULL,
  [ClientRequestId] uniqueidentifier NOT NULL,
  [RetryOfId] int NULL,
  [CreatedBy] nvarchar(450) NOT NULL,
  [Provider] nvarchar(40) NOT NULL,
  [Model] nvarchar(200) NOT NULL,
  [Status] nvarchar(20) NOT NULL,
  [Stage] nvarchar(40) NOT NULL,
  [StartedAt] datetime2 NOT NULL,
  [ExpiresAt] datetime2 NOT NULL,
  [CompletedAt] datetime2 NULL,
  [DraftVersion] nvarchar(24) NOT NULL,
  [PhotoSnapshotJson] nvarchar(max) NOT NULL,
  [ResultJson] nvarchar(max) NULL,
  [RawResponse] nvarchar(max) NULL,
  [ErrorCode] nvarchar(80) NULL,
  [InputTokens] bigint NOT NULL,
  [OutputTokens] bigint NOT NULL,
  [CachedInputTokens] bigint NOT NULL,
  [UsageAvailable] bit NOT NULL,
  [CostUsd] decimal(18,8) NULL,
  [DurationMs] bigint NOT NULL,
  [HttpStatusCode] int NULL,
  [ProviderRequestId] nvarchar(200) NULL,
  [RowVersion] rowversion NOT NULL,
  CONSTRAINT PK_InventoryCaptureAiExecution PRIMARY KEY (Id),
  CONSTRAINT CK_CaptureAi_Status CHECK ([Status] IN (N'Running',N'Completed',N'Failed',N'TimedOut',N'Interrupted')),
  CONSTRAINT CK_CaptureAi_Tokens CHECK (InputTokens>=0 AND OutputTokens>=0 AND CachedInputTokens>=0 AND CachedInputTokens<=InputTokens AND DurationMs>=0),
  CONSTRAINT CK_CaptureAi_Json CHECK (ISJSON(PhotoSnapshotJson)=1 AND (ResultJson IS NULL OR ISJSON(ResultJson)=1)),
  CONSTRAINT FK_CaptureAi_Draft FOREIGN KEY (DraftId) REFERENCES inv.InventoryCaptureDraft(Id),
  CONSTRAINT FK_CaptureAi_Retry FOREIGN KEY (RetryOfId) REFERENCES inv.InventoryCaptureAiExecution(Id)
 );
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0 AND is_identity=1) THROW 51655, '655 table shape differs: Id.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'DraftId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=0) THROW 51655, '655 table shape differs: DraftId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'ClientRequestId' AND TYPE_NAME(system_type_id)=N'uniqueidentifier' AND is_nullable=0) THROW 51655, '655 table shape differs: ClientRequestId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'RetryOfId' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51655, '655 table shape differs: RetryOfId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CreatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=900) THROW 51655, '655 table shape differs: CreatedBy.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'Provider' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=80) THROW 51655, '655 table shape differs: Provider.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'Model' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=400) THROW 51655, '655 table shape differs: Model.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'Status' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=40) THROW 51655, '655 table shape differs: Status.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'Stage' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=80) THROW 51655, '655 table shape differs: Stage.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'StartedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51655, '655 table shape differs: StartedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'ExpiresAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=0) THROW 51655, '655 table shape differs: ExpiresAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CompletedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND is_nullable=1) THROW 51655, '655 table shape differs: CompletedAt.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'DraftVersion' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=48) THROW 51655, '655 table shape differs: DraftVersion.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'PhotoSnapshotJson' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=0 AND max_length=-1) THROW 51655, '655 table shape differs: PhotoSnapshotJson.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'ResultJson' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=-1) THROW 51655, '655 table shape differs: ResultJson.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'RawResponse' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=-1) THROW 51655, '655 table shape differs: RawResponse.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'ErrorCode' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=160) THROW 51655, '655 table shape differs: ErrorCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'InputTokens' AND TYPE_NAME(system_type_id)=N'bigint' AND is_nullable=0) THROW 51655, '655 table shape differs: InputTokens.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'OutputTokens' AND TYPE_NAME(system_type_id)=N'bigint' AND is_nullable=0) THROW 51655, '655 table shape differs: OutputTokens.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CachedInputTokens' AND TYPE_NAME(system_type_id)=N'bigint' AND is_nullable=0) THROW 51655, '655 table shape differs: CachedInputTokens.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'UsageAvailable' AND TYPE_NAME(system_type_id)=N'bit' AND is_nullable=0) THROW 51655, '655 table shape differs: UsageAvailable.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CostUsd' AND TYPE_NAME(system_type_id)=N'decimal' AND is_nullable=1 AND precision=18 AND scale=8) THROW 51655, '655 table shape differs: CostUsd.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'DurationMs' AND TYPE_NAME(system_type_id)=N'bigint' AND is_nullable=0) THROW 51655, '655 table shape differs: DurationMs.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'HttpStatusCode' AND TYPE_NAME(system_type_id)=N'int' AND is_nullable=1) THROW 51655, '655 table shape differs: HttpStatusCode.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'ProviderRequestId' AND TYPE_NAME(system_type_id)=N'nvarchar' AND is_nullable=1 AND max_length=400) THROW 51655, '655 table shape differs: ProviderRequestId.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'RowVersion' AND TYPE_NAME(system_type_id)=N'timestamp' AND is_nullable=0 AND max_length=8) THROW 51655, '655 table shape differs: RowVersion.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'IX_InventoryCaptureAiExecution_ClientRequestId') CREATE UNIQUE INDEX [IX_InventoryCaptureAiExecution_ClientRequestId] ON inv.InventoryCaptureAiExecution(ClientRequestId);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'UX_CaptureAi_RunningDraft') CREATE UNIQUE INDEX [UX_CaptureAi_RunningDraft] ON inv.InventoryCaptureAiExecution(DraftId) WHERE [Status]=N'Running';
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'IX_InventoryCaptureAiExecution_DraftId_StartedAt') CREATE INDEX [IX_InventoryCaptureAiExecution_DraftId_StartedAt] ON inv.InventoryCaptureAiExecution(DraftId,StartedAt);
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'FK_CaptureAi_Draft')
 ALTER TABLE inv.InventoryCaptureAiExecution WITH CHECK ADD CONSTRAINT FK_CaptureAi_Draft FOREIGN KEY(DraftId) REFERENCES inv.InventoryCaptureDraft(Id);
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'FK_CaptureAi_Retry')
 ALTER TABLE inv.InventoryCaptureAiExecution WITH CHECK ADD CONSTRAINT FK_CaptureAi_Retry FOREIGN KEY(RetryOfId) REFERENCES inv.InventoryCaptureAiExecution(Id);
 IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CK_CaptureAi_Status')
 ALTER TABLE inv.InventoryCaptureAiExecution WITH CHECK ADD CONSTRAINT CK_CaptureAi_Status CHECK ([Status] IN (N'Running',N'Completed',N'Failed',N'TimedOut',N'Interrupted'));
 IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CK_CaptureAi_Tokens')
 ALTER TABLE inv.InventoryCaptureAiExecution WITH CHECK ADD CONSTRAINT CK_CaptureAi_Tokens CHECK (InputTokens>=0 AND OutputTokens>=0 AND CachedInputTokens>=0 AND CachedInputTokens<=InputTokens AND DurationMs>=0);
 IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND name=N'CK_CaptureAi_Json')
 ALTER TABLE inv.InventoryCaptureAiExecution WITH CHECK ADD CONSTRAINT CK_CaptureAi_Json CHECK (ISJSON(PhotoSnapshotJson)=1 AND (ResultJson IS NULL OR ISJSON(ResultJson)=1));
 IF EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND i.name IN(N'UX_CaptureAi_RunningDraft',N'IX_InventoryCaptureAiExecution_ClientRequestId') AND (i.is_unique=0 OR i.is_disabled=1))
 THROW 51655, '655 AI execution admission index must be enabled and unique.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
  WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND i.name=N'UX_CaptureAi_RunningDraft' AND ic.key_ordinal=1 AND c.name=N'DraftId' AND i.has_filter=1)
 THROW 51655, '655 running draft index shape differs.', 1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
  WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureAiExecution') AND i.name=N'IX_InventoryCaptureAiExecution_ClientRequestId' AND ic.key_ordinal=1 AND c.name=N'ClientRequestId' AND i.has_filter=0)
 THROW 51655, '655 request deduplication index shape differs.', 1;
 -- Reuse existing Capture.AiSingle and Capture.AiLog permission registrations from 653.
 -- Provider vision capability is saved in existing cfg.SystemSetting JSON by the existing admin page.
 COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
