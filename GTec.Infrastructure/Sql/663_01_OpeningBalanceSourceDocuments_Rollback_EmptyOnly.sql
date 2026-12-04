-- Manual rollback of 663_01 before source documents or recognition snapshots are in use.
-- Run with the R06 application stopped. A populated schema is deliberately preserved.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @schemaLock int;
EXEC @schemaLock=sys.sp_getapplock @Resource=N'GTec.663.OpeningSourceDocuments',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @schemaLock<0 THROW 51669, 'Could not acquire the opening-source schema lock.', 1;

IF OBJECT_ID(N'inv.OpeningBalanceSourceDocument', N'U') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM inv.OpeningBalanceSourceDocument WITH (TABLOCKX,HOLDLOCK))
        THROW 51673, ''Opening source documents exist. Keep the R07 schema and its historical data.'', 1;');
IF OBJECT_ID(N'inv.OpeningBalanceSourceRow', N'U') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM inv.OpeningBalanceSourceRow WITH (TABLOCKX,HOLDLOCK))
        THROW 51673, ''Opening source traces exist. Keep the R07 schema.'', 1;');
IF COL_LENGTH(N'inv.OpeningBalanceImageCandidate', N'OriginalValuesJson') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM inv.OpeningBalanceImageCandidate WITH (TABLOCKX,HOLDLOCK) WHERE OriginalValuesJson IS NOT NULL)
        THROW 51673, ''Recognition snapshots exist. Keep the R07 schema.'', 1;
        ALTER TABLE inv.OpeningBalanceImageCandidate DROP COLUMN OriginalValuesJson;');

IF COL_LENGTH(N'inv.OpeningBalanceExcelImport', N'SourceDocumentId') IS NOT NULL
    EXEC(N'IF EXISTS (SELECT 1 FROM inv.OpeningBalanceExcelImport WITH (TABLOCKX,HOLDLOCK) WHERE SourceDocumentId IS NOT NULL)
        THROW 51673, ''Linked imports exist. Keep the R07 schema.'', 1;
        ALTER TABLE inv.OpeningBalanceExcelImport DROP CONSTRAINT FK_OpeningExcelImport_SourceDocument;
        DROP INDEX IX_OpeningExcelImport_SourceDocument ON inv.OpeningBalanceExcelImport;
        ALTER TABLE inv.OpeningBalanceExcelImport DROP COLUMN SourceDocumentId;');

DROP TABLE IF EXISTS inv.OpeningBalanceSourceRow;
DROP TABLE IF EXISTS inv.OpeningBalanceSourceDocument;
COMMIT;
