-- 663 R07. Preserve historic import sessions and item data.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @schemaLock int;
EXEC @schemaLock=sys.sp_getapplock @Resource=N'GTec.663.OpeningSourceDocuments',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @schemaLock<0 THROW 51669, 'Could not acquire the opening-source schema lock.', 1;

IF OBJECT_ID(N'inv.OpeningBalanceBatch', N'U') IS NULL
   OR OBJECT_ID(N'inv.OpeningBalanceItem', N'U') IS NULL
   OR OBJECT_ID(N'inv.OpeningBalanceExcelImport', N'U') IS NULL
   OR OBJECT_ID(N'doc.FileMaster', N'U') IS NULL
    THROW 51670, 'Apply the prerequisite inventory and file schemas first.', 1;

IF OBJECT_ID(N'inv.OpeningBalanceSourceDocument', N'U') IS NULL
BEGIN
    CREATE TABLE inv.OpeningBalanceSourceDocument (
        Id int IDENTITY NOT NULL CONSTRAINT PK_OpeningBalanceSourceDocument PRIMARY KEY,
        OpeningBalanceBatchId int NULL,
        RemovedBatchId int NULL,
        FileMasterId int NOT NULL,
        ContentSha256 varchar(64) NOT NULL,
        DocumentType varchar(12) NOT NULL,
        CreatedAt datetime2 NOT NULL,
        CreatedBy nvarchar(450) NOT NULL,
        DeletedAt datetime2 NULL,
        CleanupPending bit NOT NULL CONSTRAINT DF_OpeningSourceDocument_CleanupPending DEFAULT (0),
        CONSTRAINT FK_OpeningSourceDocument_Batch FOREIGN KEY (OpeningBalanceBatchId) REFERENCES inv.OpeningBalanceBatch(Id),
        CONSTRAINT FK_OpeningSourceDocument_File FOREIGN KEY (FileMasterId) REFERENCES doc.FileMaster(Id)
    );
    CREATE UNIQUE INDEX IX_OpeningSourceDocument_File ON inv.OpeningBalanceSourceDocument(FileMasterId);
    CREATE INDEX IX_OpeningSourceDocument_BatchHash ON inv.OpeningBalanceSourceDocument(OpeningBalanceBatchId, ContentSha256);
END;

IF COL_LENGTH(N'inv.OpeningBalanceSourceDocument', N'RemovedBatchId') IS NULL
BEGIN
    ALTER TABLE inv.OpeningBalanceSourceDocument ALTER COLUMN OpeningBalanceBatchId int NULL;
    ALTER TABLE inv.OpeningBalanceSourceDocument ADD RemovedBatchId int NULL;
END;

IF COL_LENGTH(N'inv.OpeningBalanceSourceDocument', N'ParseStatus') IS NULL
BEGIN
    ALTER TABLE inv.OpeningBalanceSourceDocument ADD
        ParseStatus varchar(20) NOT NULL CONSTRAINT DF_OpeningSourceDocument_ParseStatus DEFAULT ('Uploaded'),
        ParseError nvarchar(500) NULL,
        ParseAttempt uniqueidentifier NULL;
END;

IF OBJECT_ID(N'inv.OpeningBalanceSourceRow', N'U') IS NULL
BEGIN
    CREATE TABLE inv.OpeningBalanceSourceRow (
        Id int IDENTITY NOT NULL CONSTRAINT PK_OpeningBalanceSourceRow PRIMARY KEY,
        SourceDocumentId int NOT NULL,
        OpeningBalanceItemId int NOT NULL,
        WorksheetName nvarchar(128) NULL,
        PageNumber int NULL,
        RowNumber int NOT NULL,
        OriginalValuesJson nvarchar(max) NOT NULL,
        CONSTRAINT FK_OpeningSourceRow_Document FOREIGN KEY (SourceDocumentId) REFERENCES inv.OpeningBalanceSourceDocument(Id),
        CONSTRAINT FK_OpeningSourceRow_Item FOREIGN KEY (OpeningBalanceItemId) REFERENCES inv.OpeningBalanceItem(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_OpeningSourceRow_Document ON inv.OpeningBalanceSourceRow(SourceDocumentId);
    CREATE UNIQUE INDEX IX_OpeningSourceRow_Item ON inv.OpeningBalanceSourceRow(OpeningBalanceItemId);
END;

IF COL_LENGTH(N'inv.OpeningBalanceExcelImport', N'SourceDocumentId') IS NULL
BEGIN
    ALTER TABLE inv.OpeningBalanceExcelImport ADD SourceDocumentId int NULL;
    EXEC(N'ALTER TABLE inv.OpeningBalanceExcelImport ADD CONSTRAINT FK_OpeningExcelImport_SourceDocument
        FOREIGN KEY (SourceDocumentId) REFERENCES inv.OpeningBalanceSourceDocument(Id);
        CREATE INDEX IX_OpeningExcelImport_SourceDocument ON inv.OpeningBalanceExcelImport(SourceDocumentId);');
END;

IF OBJECT_ID(N'inv.OpeningBalanceImageCandidate', N'U') IS NULL
    THROW 51671, 'Apply the prerequisite opening image schema first.', 1;

IF COL_LENGTH(N'inv.OpeningBalanceImageCandidate', N'OriginalValuesJson') IS NULL
    ALTER TABLE inv.OpeningBalanceImageCandidate ADD OriginalValuesJson nvarchar(max) NULL;

COMMIT;
