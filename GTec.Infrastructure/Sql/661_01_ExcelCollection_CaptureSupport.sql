-- 661_01: reuse existing Capture import/session/draft; no fixed database, no Migration.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT<>0 THROW 51661,'Run 661_01 outside an existing transaction.',1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GTec.661.ExcelCollection.Schema',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
 IF @lock<0 THROW 51661,'Cannot obtain 661 schema lock.',1;
 IF OBJECT_ID(N'inv.InventoryCaptureSession',N'U') IS NULL OR OBJECT_ID(N'inv.InventoryCaptureDraft',N'U') IS NULL OR OBJECT_ID(N'inv.CaptureImportBatch',N'U') IS NULL OR OBJECT_ID(N'inv.CaptureImportFile',N'U') IS NULL OR OBJECT_ID(N'doc.FileMaster',N'U') IS NULL
  THROW 51661,'Required Capture/FileMaster tables are missing; apply existing numbered core scripts first.',1;
 IF COL_LENGTH(N'inv.CaptureImportBatch',N'DataJson') IS NULL EXEC(N'ALTER TABLE [inv].[CaptureImportBatch] ADD [DataJson] nvarchar(max) NULL;');
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND name=N'DataJson' AND TYPE_NAME(system_type_id)=N'nvarchar' AND max_length=-1 AND is_nullable=1 AND is_computed=0) THROW 51661,'Existing column differs: inv.CaptureImportBatch.DataJson.',1;
 IF COL_LENGTH(N'inv.CaptureImportBatch',N'UpdatedAt') IS NULL EXEC(N'ALTER TABLE [inv].[CaptureImportBatch] ADD [UpdatedAt] datetime2(7) NULL;');
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND name=N'UpdatedAt' AND TYPE_NAME(system_type_id)=N'datetime2' AND max_length=8 AND is_nullable=1 AND is_computed=0 AND scale=7) THROW 51661,'Existing column differs: inv.CaptureImportBatch.UpdatedAt.',1;
 IF COL_LENGTH(N'inv.CaptureImportBatch',N'UpdatedBy') IS NULL EXEC(N'ALTER TABLE [inv].[CaptureImportBatch] ADD [UpdatedBy] nvarchar(450) NULL;');
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND name=N'UpdatedBy' AND TYPE_NAME(system_type_id)=N'nvarchar' AND max_length=900 AND is_nullable=1 AND is_computed=0) THROW 51661,'Existing column differs: inv.CaptureImportBatch.UpdatedBy.',1;
 IF COL_LENGTH(N'inv.InventoryCaptureDraft',N'SourceDataJson') IS NULL EXEC(N'ALTER TABLE [inv].[InventoryCaptureDraft] ADD [SourceDataJson] nvarchar(max) NULL;');
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'inv.InventoryCaptureDraft') AND name=N'SourceDataJson' AND TYPE_NAME(system_type_id)=N'nvarchar' AND max_length=-1 AND is_nullable=1 AND is_computed=0) THROW 51661,'Existing column differs: inv.InventoryCaptureDraft.SourceDataJson.',1;
 CREATE TABLE #Expected661Source([SourceType] nvarchar(30) NULL,
  CHECK ([SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport')),
  CHECK ([SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport',N'Excel')));
 DECLARE @table sysname,@constraint sysname,@definition nvarchar(max),@old nvarchar(max),@new nvarchar(max),@ddl nvarchar(max);
 SELECT @old=definition FROM tempdb.sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'tempdb..#Expected661Source') AND definition NOT LIKE N'%Excel%';
 SELECT @new=definition FROM tempdb.sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'tempdb..#Expected661Source') AND definition LIKE N'%Excel%';
 SET @old=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@old,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),CHAR(9),N''),CHAR(10),N''),CHAR(13),N''); SET @new=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@new,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),CHAR(9),N''),CHAR(10),N''),CHAR(13),N'');
 DECLARE source_checks CURSOR LOCAL FAST_FORWARD FOR SELECT * FROM (VALUES
  (N'InventoryCaptureSession',N'CK_InventoryCaptureSession_Source'),(N'InventoryCaptureDraft',N'CK_InventoryCaptureDraft_Source')) v(t,c);
 OPEN source_checks;FETCH NEXT FROM source_checks INTO @table,@constraint;
 WHILE @@FETCH_STATUS=0
 BEGIN
  SET @definition=NULL;
  SELECT @definition=definition FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'inv.'+@table) AND name=@constraint AND is_disabled=0 AND is_not_trusted=0;
  SET @definition=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@definition,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),CHAR(9),N''),CHAR(10),N''),CHAR(13),N'');
  IF @definition IS NULL OR (@definition COLLATE DATABASE_DEFAULT<>@old COLLATE DATABASE_DEFAULT AND @definition COLLATE DATABASE_DEFAULT<>@new COLLATE DATABASE_DEFAULT)
   THROW 51661,'Capture source constraint is missing or differs; no automatic replacement.',1;
  IF @definition COLLATE DATABASE_DEFAULT=@old COLLATE DATABASE_DEFAULT
  BEGIN
   SET @ddl=N'ALTER TABLE inv.'+QUOTENAME(@table)+N' DROP CONSTRAINT '+QUOTENAME(@constraint)+N'; ALTER TABLE inv.'+QUOTENAME(@table)+N' WITH CHECK ADD CONSTRAINT '+QUOTENAME(@constraint)+N' CHECK ([SourceType] COLLATE Latin1_General_100_BIN2 IN (N''PwaPhoto'',N''PwaDirectReceive'',N''OfficePhotoUpload'',N''HandwrittenAiImport'',N''Excel''));';
   EXEC sys.sp_executesql @ddl;
  END;
  FETCH NEXT FROM source_checks INTO @table,@constraint;
 END;
 CLOSE source_checks;DEALLOCATE source_checks;DROP TABLE #Expected661Source;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND name=N'UX_CaptureImportBatch_ExcelSession')
  CREATE UNIQUE INDEX UX_CaptureImportBatch_ExcelSession ON inv.CaptureImportBatch(SessionId) WHERE SourceType=N'Excel' AND SessionId IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND name=N'UX_CaptureImportBatch_ExcelSession' AND is_unique=1 AND is_disabled=0 AND has_filter=1
 AND (SELECT COUNT(*) FROM sys.index_columns c WHERE c.object_id=sys.indexes.object_id AND c.index_id=sys.indexes.index_id AND c.key_ordinal>0)=1
 AND EXISTS(SELECT 1 FROM sys.index_columns c WHERE c.object_id=sys.indexes.object_id AND c.index_id=sys.indexes.index_id AND c.key_ordinal=1 AND COL_NAME(c.object_id,c.column_id)=N'SessionId'))
 THROW 51661,'Excel session index differs.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportFile') AND name=N'IX_CaptureImportFile_FileHash')
  CREATE INDEX IX_CaptureImportFile_FileHash ON inv.CaptureImportFile(FileHash);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportFile') AND name=N'IX_CaptureImportFile_FileHash' AND is_unique=0 AND is_disabled=0 AND has_filter=0
 AND (SELECT COUNT(*) FROM sys.index_columns c WHERE c.object_id=sys.indexes.object_id AND c.index_id=sys.indexes.index_id AND c.key_ordinal>0)=1
 AND EXISTS(SELECT 1 FROM sys.index_columns c WHERE c.object_id=sys.indexes.object_id AND c.index_id=sys.indexes.index_id AND c.key_ordinal=1 AND COL_NAME(c.object_id,c.column_id)=N'FileHash'))
 THROW 51661,'File hash index differs.',1;
 -- Reuse and verify existing FKs; do not create parallel relationships.
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys k JOIN sys.foreign_key_columns c ON c.constraint_object_id=k.object_id WHERE k.parent_object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND k.referenced_object_id=OBJECT_ID(N'inv.InventoryCaptureSession') AND COL_NAME(c.parent_object_id,c.parent_column_id)=N'SessionId' AND COL_NAME(c.referenced_object_id,c.referenced_column_id)=N'Id' AND k.is_disabled=0 AND k.is_not_trusted=0)
  THROW 51661,'Capture import session FK missing or untrusted.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys k JOIN sys.foreign_key_columns c ON c.constraint_object_id=k.object_id WHERE k.parent_object_id=OBJECT_ID(N'inv.CaptureImportFile') AND k.referenced_object_id=OBJECT_ID(N'doc.FileMaster') AND COL_NAME(c.parent_object_id,c.parent_column_id)=N'FileMasterId' AND COL_NAME(c.referenced_object_id,c.referenced_column_id)=N'Id' AND k.is_disabled=0 AND k.is_not_trusted=0)
  THROW 51661,'Capture source FileMaster FK missing or untrusted.',1;
 DECLARE @filter nvarchar(max);
 SELECT @filter=filter_definition FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureImportBatch') AND name=N'UX_CaptureImportBatch_ExcelSession';
 SET @filter=REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@filter,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N'');
 IF @filter COLLATE Latin1_General_100_BIN2<>N'SourceType=N''Excel''ANDSessionIdISNOTNULL' COLLATE Latin1_General_100_BIN2
  THROW 51661,'Excel session unique index filter differs.',1;
 COMMIT TRANSACTION;
 SELECT DB_NAME() AS CurrentDatabase,N'661_01 schema verified' AS Result;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
