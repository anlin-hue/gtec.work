/* 659 R01 SOP support types. SEED/DATA ONLY; no schema/sequence changes.
   Source: R08 configurations + results(2).zip CodeList/Document data.
   Existing COMIC_MANUAL -> COMIC preserves lookup identity when possible.
   User executes; Work has not executed this script. Rerunnable. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @LockResult int;
    EXEC @LockResult=sys.sp_getapplock @Resource=N'GTec.Procurix.659.R01.SopSupportTypes',
        @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=30000;
    IF @LockResult<0 THROW 51659, 'Cannot acquire SOP support seed lock.', 1;
    IF OBJECT_ID(N'cmn.CodeList',N'U') IS NULL OR OBJECT_ID(N'cmn.CodeListTranslation',N'U') IS NULL
       OR OBJECT_ID(N'doc.InternalDocumentMaster',N'U') IS NULL
       OR COL_LENGTH(N'doc.InternalDocumentMaster',N'SupportTypeCode') IS NULL
        THROW 51659, 'Required existing tables/columns are missing. No schema changes made.', 1;

    -- Serialize lookup/mapping changes and inspect current usage before changing codes.
    SELECT c.Id,c.Code,c.Name,c.IsActive,COUNT(d.Id) AS ExistingDocumentCount
    FROM cmn.CodeList c WITH (TABLOCKX,HOLDLOCK)
    LEFT JOIN doc.InternalDocumentMaster d ON d.DocumentType=N'SOP_SUPPORT' AND d.SupportTypeCode=c.Code
    WHERE c.CodeType=N'SOP_SUPPORT_TYPE'
    GROUP BY c.Id,c.Code,c.Name,c.IsActive;
    IF EXISTS(SELECT Code FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE'
        GROUP BY Code HAVING COUNT(*)>1)
        THROW 51659, 'Duplicate support type codes. Review before applying seed.', 1;
    IF EXISTS(SELECT CodeListId,Culture FROM cmn.CodeListTranslation WITH (TABLOCKX,HOLDLOCK)
        WHERE CodeListId IN(SELECT Id FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE')
        GROUP BY CodeListId,Culture HAVING COUNT(*)>1)
        THROW 51659, 'Duplicate support type translations. Review before applying seed.', 1;

    IF EXISTS(SELECT 1 FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC_MANUAL')
    BEGIN
        IF EXISTS(SELECT 1 FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC_MANUAL' AND Name<>N'漫畫教學手冊')
            THROW 51659, 'Legacy COMIC_MANUAL meaning differs. Review mapping before applying seed.', 1;
        IF NOT EXISTS(SELECT 1 FROM cmn.CodeList WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC')
            UPDATE cmn.CodeList SET Code=N'COMIC',LastModifiedDate=SYSUTCDATETIME()
                WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC_MANUAL';
        ELSE
            UPDATE cmn.CodeList SET IsActive=0,LastModifiedDate=SYSUTCDATETIME()
                WHERE CodeType=N'SOP_SUPPORT_TYPE' AND Code=N'COMIC_MANUAL';
        -- Only the known legacy comic code is mapped; unrelated custom types stay intact.
        UPDATE doc.InternalDocumentMaster WITH (UPDLOCK,HOLDLOCK)
            SET SupportTypeCode=N'COMIC',UpdatedAt=SYSUTCDATETIME()
            WHERE DocumentType=N'SOP_SUPPORT' AND SupportTypeCode=N'COMIC_MANUAL';
    END;

    DECLARE @Types TABLE(Code nvarchar(50) PRIMARY KEY,ZhName nvarchar(100),EnName nvarchar(100),SortOrder int);
    INSERT @Types VALUES
        (N'GENERAL',N'其他／一般配套文件',N'Other / General Support Document',10),
        (N'MANUAL',N'操作手冊',N'Operation Manual',20),
        (N'COMIC',N'漫畫教學手冊',N'Comic Training Manual',30),
        (N'FORM_TEMPLATE',N'表單／範本',N'Form / Template',40),
        (N'REFERENCE',N'附件／參考資料',N'Attachment / Reference',50);
    UPDATE c SET Name=t.ZhName,SortOrder=t.SortOrder,IsActive=1,LastModifiedDate=SYSUTCDATETIME()
        FROM cmn.CodeList c JOIN @Types t ON t.Code=c.Code
        WHERE c.CodeType=N'SOP_SUPPORT_TYPE'
        AND (c.Name<>t.ZhName OR c.SortOrder<>t.SortOrder OR c.IsActive<>1);
    INSERT cmn.CodeList(CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedBy,CreatedDate)
        SELECT N'SOP_SUPPORT_TYPE',NULL,t.Code,t.ZhName,NULL,t.SortOrder,1,NULL,SYSUTCDATETIME()
        FROM @Types t WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeList c WHERE c.CodeType=N'SOP_SUPPORT_TYPE' AND c.Code=t.Code);
    DECLARE @Translations TABLE(CodeListId int,Culture nvarchar(20),Name nvarchar(100));
    INSERT @Translations
        SELECT c.Id,v.Culture,v.Name FROM cmn.CodeList c JOIN @Types t ON c.Code=t.Code
        CROSS APPLY(VALUES(N'zh-TW',t.ZhName),(N'en-US',t.EnName))v(Culture,Name)
        WHERE c.CodeType=N'SOP_SUPPORT_TYPE';
    UPDATE tr SET Name=t.Name,UpdatedAt=SYSUTCDATETIME()
        FROM cmn.CodeListTranslation tr JOIN @Translations t ON tr.CodeListId=t.CodeListId AND tr.Culture=t.Culture
        WHERE tr.Name<>t.Name;
    INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,Description,CreatedAt)
        SELECT t.CodeListId,t.Culture,t.Name,NULL,SYSUTCDATETIME() FROM @Translations t
        WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeListTranslation tr WHERE tr.CodeListId=t.CodeListId AND tr.Culture=t.Culture);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
SELECT c.Id,c.Code,c.Name,c.SortOrder,c.IsActive FROM cmn.CodeList c WHERE c.CodeType=N'SOP_SUPPORT_TYPE' ORDER BY c.SortOrder,c.Code;
SELECT d.Id,d.DocumentCode,d.SupportTypeCode FROM doc.InternalDocumentMaster d
    WHERE d.DocumentType=N'SOP_SUPPORT' AND d.SupportTypeCode=N'COMIC_MANUAL'; -- normally empty
