/* VERSION: 658 / REVISION: R05 / DATE: 2026-10-12
   Documents historical preview-counter reconciliation. DATA ONLY; no schema/seed.
   Not executed by Work. Run the entire batch in the intended database.
   Read Before/Audit/After results. No hard-coded counters from the export.
   SOP and SOPS include soft-deleted masters to prevent reusing issued numbers;
   other types use the existing allocator's DeletedAt IS NULL scope.
   FORM has ONE shared IDOC_FORM counter across every category, including legacy
   FRM-FORM-ROOT codes. Versions and support files never enter the SOP maximum.
   Missing sequence rows, unexpected formats/configuration, or invalid counters
   are reported and stop the batch; no guessing or creating replacement rows.
   Locks use the allocator's sequence-before-master order. HOLDLOCK protects the
   recomputed maxima until commit; concurrent formal creates wait for reconciliation.
   Re-runnable: only differing CurrentNo values and their UpdatedAt are updated.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0
    THROW 51658, 'R05 reconciliation requires its own transaction.', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @Map TABLE (
        SequenceKey nvarchar(20) PRIMARY KEY,
        DocumentType nvarchar(30) NOT NULL,
        ExpectedPrefix nvarchar(20) NOT NULL,
        IncludeDeleted bit NOT NULL
    );
    INSERT @Map VALUES
        (N'IDOC_REG',N'REGULATION',N'HR-REG',0),
        (N'IDOC_FIN_POLICY',N'FINANCE_POLICY',N'FIN-POL',0),
        (N'IDOC_PPT',N'PRESENTATION',N'PPT',0),
        (N'IDOC_FORM',N'FORM',N'FRM-',0),
        (N'IDOC_GEN',N'GENERAL',N'GEN',0),
        (N'IDOC_SOP',N'SOP',N'SOP',1),
        (N'IDOC_SOP_SUPPORT',N'SOP_SUPPORT',N'SOPS',1);

    -- Capture and lock only the seven document sequences, Year=0. INV_* untouched.
    SELECT s.Id,s.DocType,s.Prefix,s.[Year],s.CurrentNo,s.Padding,s.IsActive,s.UpdatedAt
    INTO #R05DocumentBefore
    FROM com.NumberingSequence AS s WITH (UPDLOCK,HOLDLOCK)
    INNER JOIN @Map AS m ON m.SequenceKey=s.DocType
    WHERE s.[Year]=0;
    SELECT N'Before' AS Stage,DB_NAME() AS DatabaseName,* FROM #R05DocumentBefore ORDER BY DocType;

    -- A master owns the issued code; CurrentVersionNo/revision/version tables are ignored.
    -- Split only at the last '-' and require an ASCII, positive, int-sized suffix.
    SELECT m.SequenceKey,d.Id,d.DocumentType,d.CategoryId,d.DeletedAt,
           LTRIM(RTRIM(d.DocumentCode)) AS DocumentCode,
           TRY_CONVERT(int,p.Suffix) AS SequenceNo,
           CASE WHEN h.HyphenFromEnd>1
                     AND p.Suffix COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%'
                     AND TRY_CONVERT(int,p.Suffix)>0
                     AND ((m.SequenceKey=N'IDOC_FORM' AND LTRIM(RTRIM(d.DocumentCode)) LIKE N'FRM-%')
                          OR (m.SequenceKey<>N'IDOC_FORM' AND p.Prefix=m.ExpectedPrefix))
                THEN 0 ELSE 1 END AS InvalidFormat
    INTO #R05DocumentFormalCodes
    FROM doc.InternalDocumentMaster AS d WITH (UPDLOCK,HOLDLOCK)
    INNER JOIN @Map AS m ON m.DocumentType=d.DocumentType
    CROSS APPLY (SELECT CHARINDEX(N'-',REVERSE(LTRIM(RTRIM(d.DocumentCode)))) AS HyphenFromEnd) AS h
    CROSS APPLY (SELECT
        RIGHT(LTRIM(RTRIM(d.DocumentCode)),CASE WHEN h.HyphenFromEnd>1 THEN h.HyphenFromEnd-1 ELSE 0 END) AS Suffix,
        LEFT(LTRIM(RTRIM(d.DocumentCode)),CASE WHEN h.HyphenFromEnd>1
             THEN LEN(LTRIM(RTRIM(d.DocumentCode)))-h.HyphenFromEnd ELSE 0 END) AS Prefix) AS p
    WHERE (d.DeletedAt IS NULL OR m.IncludeDeleted=1)
      AND d.DocumentCode IS NOT NULL AND LTRIM(RTRIM(d.DocumentCode))<>N'';

    SELECT m.SequenceKey,m.DocumentType,m.ExpectedPrefix,m.IncludeDeleted,
           b.Id AS SequenceId,b.Prefix AS StoredPrefix,b.CurrentNo AS BeforeCurrentNo,
           COALESCE(a.FormalCount,0) AS FormalCount,
           COALESCE(a.InvalidCount,0) AS InvalidCount,
           COALESCE(a.ExpectedCurrentNo,0) AS ExpectedCurrentNo,
           CASE WHEN b.Id IS NULL THEN N'BLOCK: missing Year=0 sequence'
                WHEN b.CurrentNo<0 OR b.Padding<>3 OR b.IsActive<>1 THEN N'BLOCK: sequence configuration'
                WHEN (m.SequenceKey=N'IDOC_FORM' AND (b.Prefix IS NULL OR b.Prefix NOT LIKE N'FRM-%'))
                  OR (m.SequenceKey<>N'IDOC_FORM' AND (b.Prefix IS NULL OR b.Prefix<>m.ExpectedPrefix))
                     THEN N'BLOCK: sequence prefix'
                WHEN COALESCE(a.InvalidCount,0)>0 THEN N'BLOCK: unrecognized formal code'
                WHEN b.CurrentNo>COALESCE(a.ExpectedCurrentNo,0) THEN N'RECONCILE DOWN'
                WHEN b.CurrentNo<COALESCE(a.ExpectedCurrentNo,0) THEN N'RECONCILE UP'
                ELSE N'UNCHANGED' END AS Decision
    INTO #R05DocumentAudit
    FROM @Map AS m
    LEFT JOIN #R05DocumentBefore AS b ON b.DocType=m.SequenceKey
    OUTER APPLY (SELECT COUNT(*) AS FormalCount,SUM(f.InvalidFormat) AS InvalidCount,
                MAX(CASE WHEN f.InvalidFormat=0 THEN f.SequenceNo ELSE NULL END) AS ExpectedCurrentNo
                FROM #R05DocumentFormalCodes AS f WHERE f.SequenceKey=m.SequenceKey) AS a;

    SELECT N'Audit' AS Stage,DB_NAME() AS DatabaseName,* FROM #R05DocumentAudit ORDER BY SequenceKey;
    SELECT N'FormalCodeEvidence' AS Stage,* FROM #R05DocumentFormalCodes ORDER BY SequenceKey,SequenceNo,Id;
    -- These rows are diagnostic only: the current document allocator uses Year=0.
    SELECT N'NonZeroYear_NotModified' AS Stage,s.*
    FROM com.NumberingSequence AS s INNER JOIN @Map AS m ON m.SequenceKey=s.DocType
    WHERE s.[Year]<>0;
    IF EXISTS (SELECT 1 FROM #R05DocumentAudit WHERE Decision LIKE N'BLOCK:%')
        THROW 51658, 'R05 document sequence audit blocked; inspect Audit/FormalCodeEvidence. No changes committed.', 1;

    UPDATE s SET s.CurrentNo=a.ExpectedCurrentNo,s.UpdatedAt=SYSUTCDATETIME()
    OUTPUT N'Reconciled' AS Stage,inserted.DocType,deleted.CurrentNo AS BeforeCurrentNo,inserted.CurrentNo AS AfterCurrentNo
    FROM com.NumberingSequence AS s
    INNER JOIN #R05DocumentAudit AS a ON a.SequenceId=s.Id
    WHERE s.[Year]=0 AND s.CurrentNo<>a.ExpectedCurrentNo;

    SELECT N'After' AS Stage,DB_NAME() AS DatabaseName,s.Id,s.DocType,s.Prefix,s.[Year],s.CurrentNo,s.Padding,s.IsActive,s.UpdatedAt
    FROM com.NumberingSequence AS s INNER JOIN @Map AS m ON m.SequenceKey=s.DocType
    WHERE s.[Year]=0 ORDER BY s.DocType;
    COMMIT TRANSACTION;
    DROP TABLE #R05DocumentFormalCodes;
    DROP TABLE #R05DocumentAudit;
    DROP TABLE #R05DocumentBefore;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DROP TABLE IF EXISTS #R05DocumentFormalCodes;
    DROP TABLE IF EXISTS #R05DocumentAudit;
    DROP TABLE IF EXISTS #R05DocumentBefore;
    THROW;
END CATCH;
