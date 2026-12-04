-- 654 PWA Photo Receiving. Apply the corrected 653 Production script first.
-- Numbered T-SQL is authoritative; do not run EF migrations or modify __EFMigrationsHistory.
-- SQL Server 2019+. No data deletion, no master creation, no receipt-source seed.
-- New defaults apply to future drafts; legacy photos, queues and receipts are preserved.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT<>0 THROW 51654,'Run 654 outside an existing transaction.',1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lockResult654 int;
 EXEC @lockResult654=sys.sp_getapplock @Resource=N'GTec.Inventory.Capture.654',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=30000;
 IF @lockResult654<0 THROW 51654,'Cannot acquire 654 upgrade lock.',1;
 IF OBJECT_ID(N'inv.InventoryCaptureSession',N'U') IS NULL THROW 51654,'653 prerequisite missing: inv.InventoryCaptureSession.',1;
 IF OBJECT_ID(N'inv.InventoryCaptureDraft',N'U') IS NULL THROW 51654,'653 prerequisite missing: inv.InventoryCaptureDraft.',1;
 IF OBJECT_ID(N'inv.InventoryCapturePhoto',N'U') IS NULL THROW 51654,'653 prerequisite missing: inv.InventoryCapturePhoto.',1;
 IF OBJECT_ID(N'inv.InventoryCaptureLocationCard',N'U') IS NULL THROW 51654,'653 prerequisite missing: inv.InventoryCaptureLocationCard.',1;
 DECLARE @addedActiveCard654 bit=0;
 IF COL_LENGTH(N'inv.InventoryCaptureSession',N'CurrentBinId') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureSession] ADD [CurrentBinId] int NULL;';
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND c.name=N'CurrentBinId' AND t.name=N'int' AND c.max_length=4 AND c.is_nullable=1) THROW 51654,'654 existing column differs: InventoryCaptureSession.CurrentBinId.',1;
 IF COL_LENGTH(N'inv.InventoryCaptureSession',N'ActiveLocationCardId') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureSession] ADD [ActiveLocationCardId] int NULL;';
  SET @addedActiveCard654=1;
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND c.name=N'ActiveLocationCardId' AND t.name=N'int' AND c.max_length=4 AND c.is_nullable=1) THROW 51654,'654 existing column differs: InventoryCaptureSession.ActiveLocationCardId.',1;
 IF COL_LENGTH(N'inv.InventoryCaptureSession',N'IsLocationLocked') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureSession] ADD [IsLocationLocked] bit NOT NULL CONSTRAINT [DF_InventoryCaptureSession_IsLocationLocked_654] DEFAULT (0) WITH VALUES;';
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND c.name=N'IsLocationLocked' AND t.name=N'bit' AND c.max_length=1 AND c.is_nullable=0) THROW 51654,'654 existing column differs: InventoryCaptureSession.IsLocationLocked.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.default_constraints d ON d.parent_object_id=c.object_id AND d.parent_column_id=c.column_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND c.name=N'IsLocationLocked' AND REPLACE(REPLACE(REPLACE(d.definition,N'(',N''),N')',N''),N' ',N'')=N'0') THROW 51654,'654 existing default differs: InventoryCaptureSession.IsLocationLocked.',1;
 IF COL_LENGTH(N'inv.InventoryCaptureDraft',N'LocationCardId') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureDraft] ADD [LocationCardId] int NULL;';
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND c.name=N'LocationCardId' AND t.name=N'int' AND c.max_length=4 AND c.is_nullable=1) THROW 51654,'654 existing column differs: InventoryCaptureDraft.LocationCardId.',1;
 IF COL_LENGTH(N'inv.InventoryCapturePhoto',N'IsRemoved') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCapturePhoto] ADD [IsRemoved] bit NOT NULL CONSTRAINT [DF_InventoryCapturePhoto_IsRemoved_654] DEFAULT (0) WITH VALUES;';
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND c.name=N'IsRemoved' AND t.name=N'bit' AND c.max_length=1 AND c.is_nullable=0) THROW 51654,'654 existing column differs: InventoryCapturePhoto.IsRemoved.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.default_constraints d ON d.parent_object_id=c.object_id AND d.parent_column_id=c.column_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND c.name=N'IsRemoved' AND REPLACE(REPLACE(REPLACE(d.definition,N'(',N''),N')',N''),N' ',N'')=N'0') THROW 51654,'654 existing default differs: InventoryCapturePhoto.IsRemoved.',1;
 IF COL_LENGTH(N'inv.InventoryCapturePhoto',N'RemovedAt') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCapturePhoto] ADD [RemovedAt] datetime2 NULL;';
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND c.name=N'RemovedAt' AND t.name=N'datetime2' AND c.max_length=8 AND c.is_nullable=1) THROW 51654,'654 existing column differs: InventoryCapturePhoto.RemovedAt.',1;
 IF COL_LENGTH(N'inv.InventoryCapturePhoto',N'RemovedBy') IS NULL
 BEGIN
  EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCapturePhoto] ADD [RemovedBy] nvarchar(450) NULL;';
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID(N'inv.InventoryCapturePhoto') AND c.name=N'RemovedBy' AND t.name=N'nvarchar' AND c.max_length=900 AND c.is_nullable=1) THROW 51654,'654 existing column differs: InventoryCapturePhoto.RemovedBy.',1;
 -- Preserve the known 653 primary card only when adding the new column for the first time.
 IF @addedActiveCard654=1
  EXEC sys.sp_executesql N'UPDATE [inv].[InventoryCaptureSession] SET [ActiveLocationCardId]=[PrimaryLocationCardId] WHERE [PrimaryLocationSourceType]=N''LocationCard'' AND [PrimaryLocationCardId] IS NOT NULL;';
 -- Existing drafts have no explicit card association; do not guess historical segments.
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_CurrentBinId') EXEC sys.sp_executesql N'CREATE INDEX [IX_InventoryCaptureSession_CurrentBinId] ON [inv].[InventoryCaptureSession] ([CurrentBinId]);';
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_CurrentBinId' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0 AND i.type=2 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'CurrentBinId' AND NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.is_included_column=1)) THROW 51654,'654 existing index differs: IX_InventoryCaptureSession_CurrentBinId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND name=N'IX_InventoryCaptureSession_Id_ActiveLocationCardId') EXEC sys.sp_executesql N'CREATE INDEX [IX_InventoryCaptureSession_Id_ActiveLocationCardId] ON [inv].[InventoryCaptureSession] ([Id],[ActiveLocationCardId]);';
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND i.name=N'IX_InventoryCaptureSession_Id_ActiveLocationCardId' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0 AND i.type=2 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'Id,ActiveLocationCardId' AND NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.is_included_column=1)) THROW 51654,'654 existing index differs: IX_InventoryCaptureSession_Id_ActiveLocationCardId.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'IX_InventoryCaptureDraft_SessionId_LocationCardId') EXEC sys.sp_executesql N'CREATE INDEX [IX_InventoryCaptureDraft_SessionId_LocationCardId] ON [inv].[InventoryCaptureDraft] ([SessionId],[LocationCardId]);';
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND i.name=N'IX_InventoryCaptureDraft_SessionId_LocationCardId' AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0 AND i.type=2 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'SessionId,LocationCardId' AND NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.is_included_column=1)) THROW 51654,'654 existing index differs: IX_InventoryCaptureDraft_SessionId_LocationCardId.',1;
 IF OBJECT_ID(N'inv.FK_InventoryCaptureSession_WarehouseLocation_CurrentBinId',N'F') IS NULL EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureSession_WarehouseLocation_CurrentBinId] FOREIGN KEY ([CurrentBinId]) REFERENCES [inv].[WarehouseLocation] ([Id]);';
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.name=N'FK_InventoryCaptureSession_WarehouseLocation_CurrentBinId' AND fk.referenced_object_id=OBJECT_ID(N'inv.WarehouseLocation') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0 AND fk.update_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'CurrentBinId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id') THROW 51654,'654 existing FK differs: FK_InventoryCaptureSession_WarehouseLocation_CurrentBinId.',1;
 IF OBJECT_ID(N'inv.FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_ActiveLocationCardId',N'F') IS NULL EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureSession] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_ActiveLocationCardId] FOREIGN KEY ([Id],[ActiveLocationCardId]) REFERENCES [inv].[InventoryCaptureLocationCard] ([SessionId],[Id]);';
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND fk.name=N'FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_ActiveLocationCardId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0 AND fk.update_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'Id,ActiveLocationCardId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId,Id') THROW 51654,'654 existing FK differs: FK_InventoryCaptureSession_InventoryCaptureLocationCard_Id_ActiveLocationCardId.',1;
 IF OBJECT_ID(N'inv.FK_InventoryCaptureDraft_InventoryCaptureLocationCard_SessionId_LocationCardId',N'F') IS NULL EXEC sys.sp_executesql N'ALTER TABLE [inv].[InventoryCaptureDraft] WITH CHECK ADD CONSTRAINT [FK_InventoryCaptureDraft_InventoryCaptureLocationCard_SessionId_LocationCardId] FOREIGN KEY ([SessionId],[LocationCardId]) REFERENCES [inv].[InventoryCaptureLocationCard] ([SessionId],[Id]);';
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys fk WHERE fk.parent_object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND fk.name=N'FK_InventoryCaptureDraft_InventoryCaptureLocationCard_SessionId_LocationCardId' AND fk.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureLocationCard') AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.delete_referential_action=0 AND fk.update_referential_action=0
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.parent_object_id,c.parent_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId,LocationCardId'
 AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(c.referenced_object_id,c.referenced_column_id)),N',') WITHIN GROUP(ORDER BY c.constraint_column_id) FROM sys.foreign_key_columns c WHERE c.constraint_object_id=fk.object_id)=N'SessionId,Id') THROW 51654,'654 existing FK differs: FK_InventoryCaptureDraft_InventoryCaptureLocationCard_SessionId_LocationCardId.',1;
 COMMIT;
 PRINT '654 Capture PWA schema upgrade completed.';
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
END CATCH;
