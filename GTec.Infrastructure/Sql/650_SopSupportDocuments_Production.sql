/* 650 / sole baseline 649. Run this ONE script before installing 650 application files.
   Rerunnable. No document creation, number reservation, existing SOP/form/version data updates.
   results(6).zip contains table data; DDL is checked against the matching 649 EF configurations.
   This script is also embedded in the 650 EF migration; either entry point is idempotent. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock @Resource=N'GTec.Procurix.650.SopSupport', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=30000;
    IF @LockResult < 0 THROW 51650, 'Cannot acquire 650 deployment lock.', 1;

    IF OBJECT_ID(N'doc.InternalDocumentMaster', N'U') IS NULL
       OR OBJECT_ID(N'doc.InternalDocumentVersion', N'U') IS NULL
       OR OBJECT_ID(N'doc.InternalDocumentCategory', N'U') IS NULL
       OR OBJECT_ID(N'com.NumberingSequence', N'U') IS NULL
       OR OBJECT_ID(N'cmn.CodeList', N'U') IS NULL
       OR OBJECT_ID(N'cmn.CodeListTranslation', N'U') IS NULL
        THROW 51650, '649 document, sequence or 648 translation tables are missing.', 1;
    IF COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentCategory'), N'Id', 'IsIdentity') <> 1
       OR COLUMNPROPERTY(OBJECT_ID(N'com.NumberingSequence'), N'Id', 'IsIdentity') <> 1
       OR COLUMNPROPERTY(OBJECT_ID(N'cmn.CodeList'), N'Id', 'IsIdentity') <> 1
       OR COLUMNPROPERTY(OBJECT_ID(N'cmn.CodeListTranslation'), N'Id', 'IsIdentity') <> 1
        THROW 51650, 'Unexpected primary-key generation; review schema.', 1;
    IF COL_LENGTH(N'doc.InternalDocumentMaster', N'ParentInternalDocumentId') <> 4
       OR COL_LENGTH(N'doc.InternalDocumentMaster', N'SortOrder') <> 4
       OR COL_LENGTH(N'doc.InternalDocumentMaster', N'CurrentVersionId') <> 4
       OR COL_LENGTH(N'doc.InternalDocumentVersion', N'DocumentId') <> 4
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'DocumentType') <> 60
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'CategoryCode') <> 100
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'CategoryLevel') <> 4
       OR COL_LENGTH(N'cmn.CodeList', N'CodeType') <> 100
       OR COL_LENGTH(N'com.NumberingSequence', N'DocType') <> 40
        THROW 51650, 'Required 649 column shape differs from baseline.', 1;

    /* Protect the pre-existing parent and current-version relationships; never rewrite them. */
    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys AS fk
        JOIN sys.foreign_key_columns AS fc ON fc.constraint_object_id=fk.object_id
        WHERE fk.parent_object_id=OBJECT_ID(N'doc.InternalDocumentMaster')
          AND fc.parent_column_id=COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentMaster'),N'ParentInternalDocumentId','ColumnId')
          AND fk.referenced_object_id=OBJECT_ID(N'doc.InternalDocumentMaster')
          AND fc.referenced_column_id=COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentMaster'),N'Id','ColumnId')
          AND fk.delete_referential_action=0 AND fk.update_referential_action=0 AND fk.is_disabled=0 AND fk.is_not_trusted=0)
        THROW 51650, 'Existing parent-document FK is missing, untrusted or cascading.', 1;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes AS i JOIN sys.index_columns AS ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
        WHERE i.object_id=OBJECT_ID(N'doc.InternalDocumentMaster') AND i.is_unique=1 AND i.is_disabled=0
          AND ic.key_ordinal=1 AND ic.column_id=COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentMaster'),N'DocumentCode','ColumnId'))
        THROW 51650, 'Existing document-code unique index is missing.', 1;

    IF COL_LENGTH(N'doc.InternalDocumentMaster',N'SupportTypeCode') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE doc.InternalDocumentMaster ADD SupportTypeCode nvarchar(50) NULL;';
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'doc.InternalDocumentMaster') AND name=N'SupportTypeCode'
        AND system_type_id=231 AND max_length=100 AND is_nullable=1)
        THROW 51650, 'Existing SupportTypeCode shape conflicts; no overwrite.', 1;
    IF COL_LENGTH(N'doc.InternalDocumentVersion',N'ApplicableParentVersionId') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE doc.InternalDocumentVersion ADD ApplicableParentVersionId int NULL;';
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'doc.InternalDocumentVersion') AND name=N'ApplicableParentVersionId'
        AND system_type_id=56 AND is_nullable=1)
        THROW 51650, 'Existing ApplicableParentVersionId shape conflicts; no overwrite.', 1;

    IF OBJECT_ID(N'doc.FK_InternalDocumentVersion_ApplicableParentVersion',N'F') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE doc.InternalDocumentVersion WITH CHECK ADD CONSTRAINT FK_InternalDocumentVersion_ApplicableParentVersion
            FOREIGN KEY(ApplicableParentVersionId) REFERENCES doc.InternalDocumentVersion(Id) ON DELETE NO ACTION ON UPDATE NO ACTION;';
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys AS fk JOIN sys.foreign_key_columns AS fc ON fc.constraint_object_id=fk.object_id
        WHERE fk.object_id=OBJECT_ID(N'doc.FK_InternalDocumentVersion_ApplicableParentVersion')
          AND fk.parent_object_id=OBJECT_ID(N'doc.InternalDocumentVersion') AND fk.referenced_object_id=OBJECT_ID(N'doc.InternalDocumentVersion')
          AND fc.parent_column_id=COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentVersion'),N'ApplicableParentVersionId','ColumnId')
          AND fc.referenced_column_id=COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentVersion'),N'Id','ColumnId')
          AND fk.delete_referential_action=0 AND fk.update_referential_action=0 AND fk.is_disabled=0 AND fk.is_not_trusted=0
          AND (SELECT COUNT(*) FROM sys.foreign_key_columns AS allfc WHERE allfc.constraint_object_id=fk.object_id)=1)
        THROW 51650, 'Applicable parent version FK conflicts; no overwrite.', 1;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'doc.InternalDocumentVersion') AND name=N'IX_InternalDocumentVersion_ApplicableParentVersionId')
        EXEC sys.sp_executesql N'CREATE INDEX IX_InternalDocumentVersion_ApplicableParentVersionId ON doc.InternalDocumentVersion(ApplicableParentVersionId);';
    IF NOT EXISTS (SELECT 1 FROM sys.indexes AS i JOIN sys.index_columns AS ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
        WHERE i.object_id=OBJECT_ID(N'doc.InternalDocumentVersion') AND i.name=N'IX_InternalDocumentVersion_ApplicableParentVersionId'
          AND i.is_unique=0 AND i.is_disabled=0 AND i.has_filter=0 AND ic.key_ordinal=1
          AND ic.column_id=COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentVersion'),N'ApplicableParentVersionId','ColumnId')
          AND (SELECT COUNT(*) FROM sys.index_columns AS k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)=1)
        THROW 51650, 'Applicable parent version index conflicts; no overwrite.', 1;

    DECLARE @SopId int, @SopSort int;
    IF (SELECT COUNT(*) FROM doc.InternalDocumentCategory WITH (TABLOCKX,HOLDLOCK)
        WHERE CategoryCode=N'SOP_ROOT' AND DeletedAt IS NULL) <> 1
        THROW 51650, 'Expected one existing 649 SOP_ROOT; run 649 first.', 1;
    SELECT @SopId=Id,@SopSort=SortOrder FROM doc.InternalDocumentCategory
        WHERE CategoryCode=N'SOP_ROOT' AND DocumentType=N'SOP' AND ParentCategoryId IS NULL AND IsActive=1 AND DeletedAt IS NULL;
    IF @SopId IS NULL OR @SopSort >= 2147483647
        THROW 51650, '649 SOP root is unavailable or its sorting cannot be extended.', 1;
    DECLARE @SupportSort int=@SopSort+1;
    IF EXISTS (SELECT 1 FROM doc.InternalDocumentCategory WHERE ParentCategoryId IS NULL AND DeletedAt IS NULL
        AND CategoryCode<>N'SOP_SUPPORT_ROOT' AND SortOrder=@SupportSort)
        THROW 51650, 'No free sort slot immediately after SOP root; review without shifting existing categories.', 1;
    IF EXISTS (SELECT 1 FROM doc.InternalDocumentCategory WHERE CategoryCode=N'SOP_SUPPORT_ROOT' AND DeletedAt IS NOT NULL)
        THROW 51650, 'A soft-deleted SOP_SUPPORT_ROOT exists; review instead of recreating.', 1;
    IF (SELECT COUNT(*) FROM doc.InternalDocumentCategory WHERE CategoryCode=N'SOP_SUPPORT_ROOT' AND DeletedAt IS NULL)>1
        THROW 51650, 'Duplicate SOP_SUPPORT_ROOT codes; review.', 1;
    IF EXISTS (SELECT 1 FROM doc.InternalDocumentCategory WHERE CategoryCode=N'SOP_SUPPORT_ROOT' AND DeletedAt IS NULL
        AND (DocumentType<>N'SOP_SUPPORT' OR CategoryName<>N'SOP 配套文件' OR ParentCategoryId IS NOT NULL
             OR IsActive<>1 OR CategoryLevel<>1 OR SortOrder<>@SupportSort))
        THROW 51650, 'Existing SOP support root settings conflict; no overwrite.', 1;
    IF NOT EXISTS (SELECT 1 FROM doc.InternalDocumentCategory WHERE CategoryCode=N'SOP_SUPPORT_ROOT' AND DeletedAt IS NULL)
        INSERT doc.InternalDocumentCategory (DocumentType,ParentCategoryId,CategoryCode,CategoryName,CategoryLevel,Description,SortOrder,IsActive,CreatedById,CreatedAt)
            VALUES (N'SOP_SUPPORT',NULL,N'SOP_SUPPORT_ROOT',N'SOP 配套文件',1,N'獨立版本管理並關聯主 SOP 的配套文件。',@SupportSort,1,NULL,SYSUTCDATETIME());

    DECLARE @CodeId int;
    SELECT @CodeId=Id FROM cmn.CodeList WITH (TABLOCKX,HOLDLOCK) WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC_MANUAL';
    IF (SELECT COUNT(*) FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC_MANUAL')>1
        THROW 51650, 'Duplicate COMIC_MANUAL lookup rows.', 1;
    IF EXISTS (SELECT 1 FROM cmn.CodeList WHERE Id=@CodeId AND (Name<>N'漫畫教學手冊' OR IsActive<>1 OR CodeGroup IS NOT NULL OR SortOrder<>10))
        THROW 51650, 'Existing comic support type settings conflict; no overwrite.', 1;
    IF @CodeId IS NULL
    BEGIN
        INSERT cmn.CodeList(CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedBy,CreatedDate)
            VALUES(N'SOP_SUPPORT_TYPE',NULL,N'COMIC_MANUAL',N'漫畫教學手冊',NULL,10,1,NULL,SYSUTCDATETIME());
        SET @CodeId=CONVERT(int,SCOPE_IDENTITY());
    END;
    IF EXISTS (SELECT 1 FROM cmn.CodeListTranslation WITH (TABLOCKX,HOLDLOCK) WHERE CodeListId=@CodeId
        AND ((Culture=N'zh-TW' AND Name<>N'漫畫教學手冊') OR (Culture=N'en-US' AND Name<>N'Comic training manual')))
        THROW 51650, 'Existing support type translations conflict; no overwrite.', 1;
    IF (SELECT COUNT(*) FROM cmn.CodeListTranslation WHERE CodeListId=@CodeId AND Culture=N'zh-TW')>1
       OR (SELECT COUNT(*) FROM cmn.CodeListTranslation WHERE CodeListId=@CodeId AND Culture=N'en-US')>1
        THROW 51650, 'Duplicate support type translations.', 1;
    IF NOT EXISTS (SELECT 1 FROM cmn.CodeListTranslation WHERE CodeListId=@CodeId AND Culture=N'zh-TW')
        INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,Description,CreatedAt) VALUES(@CodeId,N'zh-TW',N'漫畫教學手冊',NULL,SYSUTCDATETIME());
    IF NOT EXISTS (SELECT 1 FROM cmn.CodeListTranslation WHERE CodeListId=@CodeId AND Culture=N'en-US')
        INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,Description,CreatedAt) VALUES(@CodeId,N'en-US',N'Comic training manual',NULL,SYSUTCDATETIME());

    IF EXISTS (SELECT 1 FROM com.NumberingSequence WITH (TABLOCKX,HOLDLOCK) WHERE DocType=N'IDOC_SOP_SUPPORT'
        AND (Prefix<>N'SOPS' OR Year<>0 OR Padding<>3 OR IsActive<>1 OR CurrentNo<0))
        THROW 51650, 'Existing SOP support numbering settings conflict; no overwrite.', 1;
    IF (SELECT COUNT(*) FROM com.NumberingSequence WHERE DocType=N'IDOC_SOP_SUPPORT')>1
        THROW 51650, 'Duplicate SOP support numbering settings.', 1;
    IF NOT EXISTS (SELECT 1 FROM com.NumberingSequence WHERE DocType=N'IDOC_SOP_SUPPORT')
        INSERT com.NumberingSequence(DocType,Prefix,Year,CurrentNo,Padding,IsActive,CreatedAt)
            VALUES(N'IDOC_SOP_SUPPORT',N'SOPS',0,0,3,1,SYSUTCDATETIME());

    COMMIT TRANSACTION;
    PRINT '650 SOP support deployment completed. No document numbers reserved.';
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    PRINT '650 STOPPED; transaction rolled back. Review the reported conflict before retrying.';
    THROW;
END CATCH;

/* Post-checks: empty anomaly result sets are normal before any support document exists. */
SELECT * FROM doc.InternalDocumentCategory WHERE CategoryCode=N'SOP_SUPPORT_ROOT';
SELECT * FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE';
SELECT t.* FROM cmn.CodeListTranslation AS t JOIN cmn.CodeList AS c ON c.Id=t.CodeListId WHERE c.CodeType=N'SOP_SUPPORT_TYPE';
SELECT * FROM com.NumberingSequence WHERE DocType=N'IDOC_SOP_SUPPORT';
SELECT OBJECT_SCHEMA_NAME(object_id) AS SchemaName,OBJECT_NAME(object_id) AS TableName,name AS ColumnName,TYPE_NAME(user_type_id) AS DataType,max_length,is_nullable
    FROM sys.columns WHERE (object_id=OBJECT_ID(N'doc.InternalDocumentMaster') AND name=N'SupportTypeCode')
       OR (object_id=OBJECT_ID(N'doc.InternalDocumentVersion') AND name=N'ApplicableParentVersionId');
SELECT name,delete_referential_action_desc,is_disabled,is_not_trusted FROM sys.foreign_keys
    WHERE parent_object_id IN(OBJECT_ID(N'doc.InternalDocumentMaster'),OBJECT_ID(N'doc.InternalDocumentVersion'));
SELECT OBJECT_NAME(object_id) AS TableName,name,is_unique,is_disabled,filter_definition FROM sys.indexes
    WHERE object_id IN(OBJECT_ID(N'doc.InternalDocumentMaster'),OBJECT_ID(N'doc.InternalDocumentVersion')) AND name IS NOT NULL;
EXEC sys.sp_executesql N'
SELECT s.Id,s.DocumentCode,s.ParentInternalDocumentId,p.DocumentType AS ParentType
    FROM doc.InternalDocumentMaster AS s LEFT JOIN doc.InternalDocumentMaster AS p ON p.Id=s.ParentInternalDocumentId
    WHERE s.DocumentType=N''SOP_SUPPORT'' AND s.DeletedAt IS NULL AND s.ParentInternalDocumentId IS NOT NULL
      AND (p.Id IS NULL OR p.DocumentType<>N''SOP'' OR s.Id=p.Id);
SELECT s.Id,s.DocumentCode,s.SupportTypeCode FROM doc.InternalDocumentMaster AS s
    WHERE s.DocumentType=N''SOP_SUPPORT'' AND s.DeletedAt IS NULL
      AND (s.SupportTypeCode IS NULL OR NOT EXISTS(SELECT 1 FROM cmn.CodeList AS c WHERE c.CodeType=N''SOP_SUPPORT_TYPE'' AND c.Code=s.SupportTypeCode));
SELECT Id,DocumentCode FROM doc.InternalDocumentMaster WHERE DocumentType=N''SOP_SUPPORT'' AND DeletedAt IS NULL AND ParentInternalDocumentId IS NULL;
SELECT v.Id,v.DocumentId,v.ApplicableParentVersionId,s.ParentInternalDocumentId,pv.DocumentId AS ApplicableDocumentId
    FROM doc.InternalDocumentVersion AS v JOIN doc.InternalDocumentMaster AS s ON s.Id=v.DocumentId
    LEFT JOIN doc.InternalDocumentVersion AS pv ON pv.Id=v.ApplicableParentVersionId
    WHERE v.ApplicableParentVersionId IS NOT NULL
      AND (s.DocumentType<>N''SOP_SUPPORT'' OR s.ParentInternalDocumentId IS NULL OR pv.Id IS NULL OR pv.DocumentId<>s.ParentInternalDocumentId);
SELECT s.Id,s.DocumentCode,p.Status,p.IsActive,p.DeletedAt AS ParentDeletedAt FROM doc.InternalDocumentMaster AS s
    JOIN doc.InternalDocumentMaster AS p ON p.Id=s.ParentInternalDocumentId
    WHERE s.DocumentType=N''SOP_SUPPORT'' AND s.DeletedAt IS NULL AND (p.DeletedAt IS NOT NULL OR p.IsActive=0 OR p.Status=N''Archived'');';
