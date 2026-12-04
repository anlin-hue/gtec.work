/* 658 Inventory Capture Formal Receive. Apply manually after backup; never run by application startup.
   Baseline: 657 Fix02 + DI registration patch; latest data truth results(20261008-030254).
   No new tables/columns, no migration, no history edits. Atomic and safe to rerun. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF OBJECT_ID(N'inv.InventoryTransaction',N'U') IS NULL OR OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink',N'U') IS NULL
    OR OBJECT_ID(N'com.NumberingSequence',N'U') IS NULL OR OBJECT_ID(N'log.StatusLog',N'U') IS NULL
    THROW 51658,'658 prerequisite tables missing. Apply completed 657 Fix02 first.',1;
 IF COL_LENGTH(N'inv.InventoryTransaction',N'BinId') IS NULL OR COL_LENGTH(N'inv.InventoryCaptureDraft',N'RowVersion') IS NULL
    OR COL_LENGTH(N'inv.WarehouseBin',N'RowVersion') IS NULL OR COL_LENGTH(N'inv.CaptureDraftFormalReceiveLink',N'OperationId') IS NULL
    THROW 51658,'658 prerequisite columns missing. Do not guess schema.',1;
 -- Receive is explicitly authorized. Preserve all previous transaction types.
 DECLARE @typeDefinition nvarchar(max)=(SELECT definition FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'inv.InventoryTransaction') AND name=N'CK_InventoryTransaction_Type');
 IF @typeDefinition IS NULL THROW 51658,'Inventory transaction type constraint missing; explicit reconciliation required.',1;
 IF @typeDefinition NOT LIKE N'%''Receive''%'
 BEGIN
  IF @typeDefinition NOT LIKE N'%''OpeningBalance''%' OR @typeDefinition NOT LIKE N'%''Reversal''%' OR @typeDefinition NOT LIKE N'%''Adjustment''%'
    THROW 51658,'Unexpected transaction type vocabulary; do not replace unknown rules.',1;
  ALTER TABLE inv.InventoryTransaction DROP CONSTRAINT CK_InventoryTransaction_Type;
  ALTER TABLE inv.InventoryTransaction WITH CHECK ADD CONSTRAINT CK_InventoryTransaction_Type
    CHECK(TransactionType COLLATE Latin1_General_100_BIN2 IN(N'OpeningBalance',N'Receive',N'Reversal',N'Adjustment'));
 END;
 ALTER TABLE inv.InventoryTransaction WITH CHECK CHECK CONSTRAINT CK_InventoryTransaction_Type;
 IF EXISTS(SELECT 1 FROM inv.CaptureDraftFormalReceiveLink GROUP BY DraftId HAVING COUNT(*)>1)
    THROW 51658,'Multiple existing formal links for one draft. Reconcile explicitly; 658 does not delete history.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND name=N'UX_CaptureDraftFormalReceiveLink_Draft')
    CREATE UNIQUE INDEX UX_CaptureDraftFormalReceiveLink_Draft ON inv.CaptureDraftFormalReceiveLink(DraftId);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.CaptureDraftFormalReceiveLink') AND i.name=N'UX_CaptureDraftFormalReceiveLink_Draft' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=0
  AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'DraftId')
    THROW 51658,'Unexpected UX_CaptureDraftFormalReceiveLink_Draft shape.',1;
 IF EXISTS(SELECT 1 FROM inv.InventoryTransaction WHERE TransactionType=N'Receive' AND OpeningBalanceItemId IS NOT NULL GROUP BY OpeningBalanceItemId,InventoryStatus HAVING COUNT(*)>1)
    THROW 51658,'Duplicate existing receive source entries. No automatic cleanup.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'inv.InventoryTransaction') AND name=N'UX_InventoryTransaction_ReceiveSource')
    CREATE UNIQUE INDEX UX_InventoryTransaction_ReceiveSource ON inv.InventoryTransaction(OpeningBalanceItemId,InventoryStatus) WHERE TransactionType=N'Receive' AND OpeningBalanceItemId IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id=OBJECT_ID(N'inv.InventoryTransaction') AND i.name=N'UX_InventoryTransaction_ReceiveSource' AND i.is_unique=1 AND i.is_disabled=0 AND i.has_filter=1
  AND REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(LOWER(i.filter_definition),N'[',N''),N']',N''),N' ',N''),N'(',N''),N')',N'')=N'transactiontype=n''receive''andopeningbalanceitemidisnotnull'
  AND (SELECT STRING_AGG(CONVERT(nvarchar(max),COL_NAME(ic.object_id,ic.column_id)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=N'OpeningBalanceItemId,InventoryStatus')
    THROW 51658,'Unexpected receive source index shape.',1;
 -- Extend current provenance/terminal guards in place; preserve their other protection rules.
 DECLARE @triggers TABLE(Name sysname);
 INSERT @triggers VALUES(N'TR_InventoryTransaction_Source'),(N'TR_OpeningBalanceBatch_ProtectPosted');
 DECLARE @name sysname,@definition nvarchar(max),@modified nvarchar(max),@start int;
 WHILE EXISTS(SELECT 1 FROM @triggers)
 BEGIN
  SELECT TOP(1) @name=Name FROM @triggers ORDER BY Name;
  SET @definition=OBJECT_DEFINITION(OBJECT_ID(N'inv.'+@name));
  IF @definition IS NULL THROW 51658,'Required provenance/terminal trigger missing or encrypted.',1;
  IF @definition NOT LIKE N'%''Receive''%'
  BEGIN
   SET @modified=REPLACE(@definition,N'=N''OpeningBalance''',N' IN(N''OpeningBalance'',N''Receive'')');
   SET @modified=REPLACE(@modified,N'= N''OpeningBalance''',N' IN(N''OpeningBalance'',N''Receive'')');
   SET @modified=REPLACE(@modified,N'= ''OpeningBalance''',N' IN(N''OpeningBalance'',N''Receive'')');
   IF @modified=@definition THROW 51658,'Unrecognized current trigger formatting; explicit review required.',1;
   SET @start=CHARINDEX(N'TRIGGER',UPPER(@modified));
   IF @start=0 THROW 51658,'Unrecognized trigger header.',1;
   SET @modified=N'ALTER '+SUBSTRING(@modified,@start,LEN(@modified));
   EXEC sys.sp_executesql @modified;
  END;
  DELETE @triggers WHERE Name=@name;
 END;
 -- No existing Receive batch numbering rule in latest truth. Global permanent sequence, same Year=0 convention as INV_BIN.
 IF EXISTS(SELECT 1 FROM com.NumberingSequence WITH(UPDLOCK,HOLDLOCK) WHERE DocType=N'INV_RECEIVE' AND (Year<>0 OR IsActive<>1 OR CurrentNo<0 OR Prefix IS NULL OR Prefix<>N'RCV' OR Padding<>6))
    THROW 51658,'Existing INV_RECEIVE rule differs; never reset numbering.',1;
 IF (SELECT COUNT(*) FROM com.NumberingSequence WITH(UPDLOCK,HOLDLOCK) WHERE DocType=N'INV_RECEIVE')>1 THROW 51658,'Multiple receive numbering rules.',1;
 IF NOT EXISTS(SELECT 1 FROM com.NumberingSequence WITH(UPDLOCK,HOLDLOCK) WHERE DocType=N'INV_RECEIVE' AND Year=0)
 BEGIN
  IF EXISTS(SELECT 1 FROM inv.OpeningBalanceBatch WHERE BatchCode LIKE N'RCV-%') THROW 51658,'RCV batches exist without sequence. Reconcile numbering explicitly.',1;
  INSERT com.NumberingSequence(DocType,Prefix,Year,CurrentNo,Padding,IsActive,CreatedAt) VALUES(N'INV_RECEIVE',N'RCV',0,0,6,1,SYSUTCDATETIME());
 END;
 IF NOT EXISTS(SELECT 1 FROM cmn.CodeList WHERE CodeType=N'INV_TRANSACTION_TYPE' AND Code=N'Receive')
    INSERT cmn.CodeList(CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedDate)
      VALUES(N'INV_TRANSACTION_TYPE',N'INVENTORY',N'Receive',N'正式入庫',N'658 Formal Receive',4,1,SYSUTCDATETIME());
 DECLARE @receiveCodeId int=(SELECT Id FROM cmn.CodeList WHERE CodeType=N'INV_TRANSACTION_TYPE' AND Code=N'Receive');
 IF OBJECT_ID(N'cmn.CodeListTranslation',N'U') IS NOT NULL
 BEGIN
  IF NOT EXISTS(SELECT 1 FROM cmn.CodeListTranslation WHERE CodeListId=@receiveCodeId AND Culture=N'zh-TW')
   INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,Description,CreatedAt) VALUES(@receiveCodeId,N'zh-TW',N'正式入庫',N'658 Formal Receive',SYSUTCDATETIME());
  IF NOT EXISTS(SELECT 1 FROM cmn.CodeListTranslation WHERE CodeListId=@receiveCodeId AND Culture=N'en-US')
   INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,Description,CreatedAt) VALUES(@receiveCodeId,N'en-US',N'Formal receive',N'658 Formal Receive',SYSUTCDATETIME());
 END;
 -- Existing Foundation.Manage (view/print), Capture.Convert (execute), Restore (reopen) remain. No role grants/bypass changes.
 IF NOT EXISTS(SELECT 1 FROM auth.Permission WHERE PermissionCode=N'Inventory.Capture.Convert' AND IsActive=1)
    THROW 51658,'Existing Capture.Convert permission missing; apply baseline permission seed.',1;
 COMMIT TRANSACTION;
 PRINT '658 committed. No historical transaction, quantity, location or bin was modified.';
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
