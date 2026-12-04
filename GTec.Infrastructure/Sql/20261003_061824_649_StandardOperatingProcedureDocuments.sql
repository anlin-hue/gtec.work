-- 649 / Baseline 648. Run in the intended database while application writers are paused.
-- Insert-only data upgrade. No SOP document or version is created.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = N'GTec.Procurix.649.SOP', @LockMode = N'Exclusive',
        @LockOwner = N'Transaction', @LockTimeout = 15000;
    IF @LockResult < 0
    BEGIN
        ;THROW 51649, 'Unable to acquire the SOP upgrade lock.', 1;
    END;
    IF OBJECT_ID(N'doc.InternalDocumentCategory', N'U') IS NULL
    BEGIN
        ;THROW 51649, 'doc.InternalDocumentCategory is missing.', 1;
    END;
    IF COALESCE(COL_LENGTH(N'doc.InternalDocumentCategory', N'DocumentType'), -1) <> 60
       OR COALESCE(COL_LENGTH(N'doc.InternalDocumentCategory', N'CategoryCode'), -1) <> 100
       OR COALESCE(COL_LENGTH(N'doc.InternalDocumentCategory', N'CategoryName'), -1) <> 400
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'CategoryLevel') IS NULL
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'ParentCategoryId') IS NULL
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'SortOrder') IS NULL
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'IsActive') IS NULL
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'CreatedAt') IS NULL
       OR COL_LENGTH(N'doc.InternalDocumentCategory', N'DeletedAt') IS NULL
       OR COALESCE(COLUMNPROPERTY(OBJECT_ID(N'doc.InternalDocumentCategory'), N'Id', 'IsIdentity'), 0) <> 1
    BEGIN
        ;THROW 51649, 'Category schema differs from the 648 mapping; review before continuing.', 1;
    END;

    DECLARE @CategoryRows bigint, @RootSort bigint;
    SELECT @CategoryRows = COUNT_BIG(*)
    FROM [doc].[InternalDocumentCategory] WITH (TABLOCKX, HOLDLOCK);
    SELECT @RootSort = COALESCE(MAX(CONVERT(bigint, [SortOrder])), 0)
    FROM [doc].[InternalDocumentCategory]
    WHERE [ParentCategoryId] IS NULL AND [DeletedAt] IS NULL
      AND [CategoryCode] <> N'SOP_ROOT';

    IF EXISTS
    (
        SELECT 1 FROM [doc].[InternalDocumentCategory]
        WHERE ([CategoryCode] = N'SOP_ROOT'
           OR ([DocumentType] = N'SOP' AND [ParentCategoryId] IS NULL)
           OR ([CategoryName] = N'標準作業程序' AND [ParentCategoryId] IS NULL))
          AND ([DocumentType] <> N'SOP' OR [CategoryCode] <> N'SOP_ROOT'
            OR [CategoryName] <> N'標準作業程序' OR [ParentCategoryId] IS NOT NULL
            OR [CategoryLevel] <> 1 OR [IsActive] <> 1 OR [DeletedAt] IS NOT NULL
            OR [SortOrder] <= @RootSort)
    )
    BEGIN
        SELECT * FROM [doc].[InternalDocumentCategory]
        WHERE [CategoryCode] = N'SOP_ROOT' OR [DocumentType] = N'SOP'
           OR [CategoryName] = N'標準作業程序';
        ;THROW 51649, 'Existing SOP category conflicts with required root settings or ordering. No row was overwritten.', 1;
    END;
    IF (SELECT COUNT_BIG(*) FROM [doc].[InternalDocumentCategory] WHERE [CategoryCode] = N'SOP_ROOT') > 1
    BEGIN
        ;THROW 51649, 'Multiple SOP_ROOT categories require review.', 1;
    END;

    IF NOT EXISTS (SELECT 1 FROM [doc].[InternalDocumentCategory] WHERE [CategoryCode] = N'SOP_ROOT')
    BEGIN
        IF @RootSort > 2147483637
        BEGIN
            ;THROW 51649, 'Root category sort order exceeds the int range.', 1;
        END;
        INSERT INTO [doc].[InternalDocumentCategory]
            ([DocumentType], [ParentCategoryId], [CategoryCode], [CategoryName],
             [CategoryLevel], [Description], [SortOrder], [IsActive], [CreatedAt])
        VALUES
            (N'SOP', NULL, N'SOP_ROOT', N'標準作業程序', 1,
             N'公司標準作業程序及其歷次修訂版本。', CONVERT(int, @RootSort + 10), 1, SYSUTCDATETIME());
        PRINT '649 SOP_ROOT CREATED';
    END
    ELSE
    BEGIN
        PRINT '649 SOP_ROOT ALREADY EXISTS';
    END;
    IF OBJECT_ID(N'com.NumberingSequence', N'U') IS NULL
       OR OBJECT_ID(N'doc.InternalDocumentMaster', N'U') IS NULL
       OR OBJECT_ID(N'doc.InternalDocumentVersion', N'U') IS NULL
    BEGIN
        ;THROW 51649, 'Expected 648 numbering or version tables are missing.', 1;
    END;
    IF COALESCE(COL_LENGTH(N'com.NumberingSequence', N'DocType'), -1) <> 40
       OR COALESCE(COL_LENGTH(N'com.NumberingSequence', N'Prefix'), -1) <> 40
       OR COL_LENGTH(N'com.NumberingSequence', N'Year') IS NULL
       OR COL_LENGTH(N'com.NumberingSequence', N'CurrentNo') IS NULL
       OR COL_LENGTH(N'com.NumberingSequence', N'Padding') IS NULL
       OR COL_LENGTH(N'com.NumberingSequence', N'IsActive') IS NULL
       OR COL_LENGTH(N'com.NumberingSequence', N'CreatedAt') IS NULL
       OR COALESCE(COLUMNPROPERTY(OBJECT_ID(N'com.NumberingSequence'), N'Id', 'IsIdentity'), 0) <> 1
    BEGIN
        ;THROW 51649, 'NumberingSequence schema differs from the 648 mapping.', 1;
    END;
    DECLARE @SequenceRows bigint;
    SELECT @SequenceRows = COUNT_BIG(*) FROM [com].[NumberingSequence] WITH (TABLOCKX, HOLDLOCK);
    IF EXISTS
    (
        SELECT 1 FROM [com].[NumberingSequence] WHERE [DocType] = N'IDOC_SOP'
          AND ([Year] <> 0 OR [Prefix] IS NULL OR [Prefix] <> N'SOP'
            OR [Padding] <> 3 OR [IsActive] <> 1 OR [CurrentNo] < 0)
    )
    BEGIN
        SELECT * FROM [com].[NumberingSequence] WHERE [DocType] = N'IDOC_SOP';
        ;THROW 51649, 'IDOC_SOP has conflicting settings. Existing sequence was not reset or overwritten.', 1;
    END;
    IF (SELECT COUNT_BIG(*) FROM [com].[NumberingSequence] WHERE [DocType] = N'IDOC_SOP') > 1
    BEGIN
        ;THROW 51649, 'Multiple IDOC_SOP sequences require review.', 1;
    END;
    IF NOT EXISTS (SELECT 1 FROM [com].[NumberingSequence] WHERE [DocType] = N'IDOC_SOP')
    BEGIN
        INSERT INTO [com].[NumberingSequence]
            ([DocType], [Prefix], [Year], [CurrentNo], [Padding], [IsActive], [CreatedAt])
        VALUES (N'IDOC_SOP', N'SOP', 0, 0, 3, 1, SYSUTCDATETIME());
        PRINT '649 IDOC_SOP CREATED AT ZERO; NO NUMBER RESERVED';
    END;
    SELECT * FROM [com].[NumberingSequence] WHERE [DocType] = N'IDOC_SOP' AND [Year] = 0;
    SELECT * FROM [doc].[InternalDocumentCategory]
    WHERE [DocumentType] = N'SOP' AND [CategoryCode] = N'SOP_ROOT';
    COMMIT TRANSACTION;
    PRINT '649 SOP COMMITTED';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    SELECT ERROR_NUMBER() AS ErrorNumber, ERROR_LINE() AS ErrorLine, ERROR_MESSAGE() AS ErrorMessage;
    THROW;
END CATCH;
