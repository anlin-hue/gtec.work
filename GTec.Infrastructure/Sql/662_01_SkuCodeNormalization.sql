/* 662 SKU code normalization. Manual, target-database T-SQL; no EF Migration.
   Apply during a maintenance window before starting the 662 application.
   ProductCode/Ids/FKs/stock rows never change. This script does not rerun 660/661 imports.
   Results: mapping, before/after invariants, Applied / Already Applied (NO ACTION).
   Original Excel/AI/source JSON, aliases and historical Audit remain immutable provenance.
   Barcode is an independently entered identifier, not an automatically derived SKU field; preserve it unchanged.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT<>0 THROW 51662,'662 requires its own transaction; do not run inside an existing transaction.',1;
DECLARE @Action nvarchar(50)=N'Inventory.SkuCode.Normalized662', @Run uniqueidentifier=NEWID();
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @Lock int;
 EXEC @Lock=sys.sp_getapplock @Resource=N'GTec.Numbering.Product',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
 IF @Lock<0 THROW 51662,'662 could not lock product numbering.',1;
 EXEC @Lock=sys.sp_getapplock @Resource=N'GTec.Numbering.ProductSku',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
 IF @Lock<0 THROW 51662,'662 could not lock SKU numbering.',1;

 IF OBJECT_ID(N'prd.Product',N'U') IS NULL OR OBJECT_ID(N'prd.ProductSku',N'U') IS NULL OR OBJECT_ID(N'log.AuditLog',N'U') IS NULL
  THROW 51662,'662 requires the existing Product, ProductSku and central AuditLog tables.',1;
 -- Unexpected live denormalized code columns require explicit review; never update unrelated text/history blindly.
 IF EXISTS(SELECT 1 FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id
   WHERE c.name COLLATE DATABASE_DEFAULT LIKE N'%SkuCode%' AND t.object_id<>OBJECT_ID(N'prd.ProductSku')
    AND c.system_type_id IN(167,175,231,239))
 BEGIN
  SELECT SCHEMA_NAME(t.schema_id) SchemaName,t.name TableName,c.name ColumnName FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id
   WHERE c.name COLLATE DATABASE_DEFAULT LIKE N'%SkuCode%' AND t.object_id<>OBJECT_ID(N'prd.ProductSku') AND c.system_type_id IN(167,175,231,239);
  THROW 51662,'662 found an unreviewed redundant SKU-code column. No changes were applied.',1;
 END;
 IF EXISTS(SELECT 1 FROM sys.foreign_key_columns fc JOIN sys.columns c ON c.object_id=fc.referenced_object_id AND c.column_id=fc.referenced_column_id
   WHERE fc.referenced_object_id=OBJECT_ID(N'prd.ProductSku') AND c.name=N'SkuCode')
  THROW 51662,'662 found a text SKU-code foreign key. The reviewed schema uses immutable SKU Id FKs only.',1;

 CREATE TABLE #Invariant(Name nvarchar(128) COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY,BeforeCount bigint NOT NULL,BeforeQuantity decimal(38,4) NULL,
  BeforeRows nvarchar(max) COLLATE DATABASE_DEFAULT NOT NULL,AfterCount bigint NULL,AfterQuantity decimal(38,4) NULL,AfterRows nvarchar(max) COLLATE DATABASE_DEFAULT NULL);
 CREATE TABLE #Tables(Name nvarchar(128) COLLATE DATABASE_DEFAULT NOT NULL,QtyColumn sysname COLLATE DATABASE_DEFAULT NULL);
 INSERT #Tables VALUES(N'prd.Product',NULL),(N'prd.ProductSku',NULL),(N'inv.OpeningBalanceBatch',NULL),(N'inv.OpeningBalanceItem',NULL),
  (N'inv.InventoryLot',NULL),(N'inv.InventoryTransaction',N'Quantity'),(N'inv.InventoryBalance',N'Quantity');
 -- Preserve all actual incoming SKU-Id references, including vendor/spec/alias/capture tables.
 INSERT #Tables(Name,QtyColumn)
 SELECT DISTINCT SCHEMA_NAME(t.schema_id)+N'.'+t.name,NULL FROM sys.foreign_keys fk
 JOIN sys.tables t ON t.object_id=fk.parent_object_id
 WHERE fk.referenced_object_id=OBJECT_ID(N'prd.ProductSku')
 AND NOT EXISTS(SELECT 1 FROM #Tables b WHERE b.Name COLLATE DATABASE_DEFAULT=(SCHEMA_NAME(t.schema_id)+N'.'+t.name) COLLATE DATABASE_DEFAULT);
 DECLARE @Table nvarchar(128),@Qty sysname,@Sql nvarchar(max),@Columns nvarchar(max),@Order nvarchar(max),@Pass int=0;
 -- Snapshot every persisted column in stock/source tables, not just counts. SKU snapshot excludes ONLY
 -- SkuCode and server-generated rowversion; Barcode is preserved even when its text equals an old SKU code. This also verifies Id/FK relationships.
 WHILE @Pass<2
 BEGIN
  DECLARE tables_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT Name,QtyColumn FROM #Tables ORDER BY Name;
  OPEN tables_cursor;FETCH NEXT FROM tables_cursor INTO @Table,@Qty;
  WHILE @@FETCH_STATUS=0
  BEGIN
   IF OBJECT_ID(@Table,N'U') IS NULL THROW 51662,'662 invariant table is missing.',1;
   SELECT @Columns=STRING_AGG(CONVERT(nvarchar(max),QUOTENAME(c.name)),N',') WITHIN GROUP(ORDER BY c.column_id)
    FROM sys.columns c WHERE c.object_id=OBJECT_ID(@Table)
     AND NOT(@Table=N'prd.ProductSku' AND (c.name=N'SkuCode' OR c.system_type_id=189));
   SELECT @Order=STRING_AGG(CONVERT(nvarchar(max),QUOTENAME(c.name)),N',') WITHIN GROUP(ORDER BY ic.key_ordinal)
    FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
    JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
    WHERE i.object_id=OBJECT_ID(@Table) AND i.is_primary_key=1;
   IF @Order IS NULL THROW 51662,'662 cannot verify an incoming SKU relation without a primary key.',1;
   SET @Sql=N'DECLARE @n bigint,@q decimal(38,4),@rows nvarchar(max); SELECT @n=COUNT_BIG(*)'+
    CASE WHEN @Qty IS NULL THEN N'' ELSE N',@q=COALESCE(SUM(CONVERT(decimal(38,4),'+QUOTENAME(@Qty)+N')),0)' END+
    N' FROM '+QUOTENAME(PARSENAME(@Table,2))+N'.'+QUOTENAME(PARSENAME(@Table,1))+N' WITH(TABLOCKX,HOLDLOCK); '+
    N'SELECT @rows=(SELECT '+@Columns+N' FROM '+QUOTENAME(PARSENAME(@Table,2))+N'.'+QUOTENAME(PARSENAME(@Table,1))+N' ORDER BY '+@Order+N' FOR JSON PATH,INCLUDE_NULL_VALUES); '+
    CASE WHEN @Pass=0 THEN N'INSERT #Invariant(Name,BeforeCount,BeforeQuantity,BeforeRows) VALUES(@name,@n,@q,@rows);'
    ELSE N'UPDATE #Invariant SET AfterCount=@n,AfterQuantity=@q,AfterRows=@rows WHERE Name=@name;' END;
   EXEC sys.sp_executesql @Sql,N'@name nvarchar(128)',@name=@Table;
   FETCH NEXT FROM tables_cursor INTO @Table,@Qty;
  END;
  CLOSE tables_cursor;DEALLOCATE tables_cursor;
  IF @Pass=1 BREAK;

  IF EXISTS(SELECT 1 FROM prd.ProductSku s LEFT JOIN prd.Product p ON p.Id=s.ProductId WHERE p.Id IS NULL OR
    s.SkuCode IS NULL OR LEN(LTRIM(RTRIM(s.SkuCode)))=0 OR p.ProductCode IS NULL OR LEN(LTRIM(RTRIM(p.ProductCode)))=0 OR
    DATALENGTH(p.ProductCode)<>DATALENGTH(LTRIM(RTRIM(p.ProductCode))))
   THROW 51662,'662 precheck failed: missing product, null/empty code or whitespace product code.',1;
  IF EXISTS(SELECT SkuCode COLLATE DATABASE_DEFAULT FROM prd.ProductSku GROUP BY SkuCode COLLATE DATABASE_DEFAULT HAVING COUNT_BIG(*)>1)
   THROW 51662,'662 precheck failed: duplicate existing SKU codes.',1;

  CREATE TABLE #Map(SkuId int NOT NULL PRIMARY KEY,ProductId int NOT NULL,ProductCode nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,
   OldCode nvarchar(80) COLLATE DATABASE_DEFAULT NOT NULL,NewCode nvarchar(80) COLLATE DATABASE_DEFAULT NULL,
   OldBarcode nvarchar(100) COLLATE DATABASE_DEFAULT NULL,NewBarcode nvarchar(100) COLLATE DATABASE_DEFAULT NULL,
   IsBare bit NOT NULL,OldSequence int NULL,NewSequence bigint NULL,TempCode nvarchar(80) COLLATE DATABASE_DEFAULT NOT NULL);
  INSERT #Map(SkuId,ProductId,ProductCode,OldCode,OldBarcode,IsBare,OldSequence,TempCode)
  SELECT s.Id,s.ProductId,p.ProductCode,s.SkuCode,s.Barcode,
   CASE WHEN s.SkuCode COLLATE DATABASE_DEFAULT=p.ProductCode COLLATE DATABASE_DEFAULT AND DATALENGTH(s.SkuCode)=DATALENGTH(p.ProductCode) THEN 1 ELSE 0 END,
   CASE WHEN DATALENGTH(s.SkuCode)=DATALENGTH(p.ProductCode)+12
    AND LEFT(s.SkuCode,LEN(p.ProductCode)+1) COLLATE Latin1_General_100_BIN2=(p.ProductCode+N'-') COLLATE Latin1_General_100_BIN2
    AND RIGHT(s.SkuCode,5) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%'
    AND TRY_CONVERT(int,RIGHT(s.SkuCode,5)) BETWEEN 1 AND 99999 THEN TRY_CONVERT(int,RIGHT(s.SkuCode,5)) END,
   N'__662__'+REPLACE(CONVERT(nvarchar(36),@Run),N'-',N'')+N'_'+CONVERT(nvarchar(11),s.Id)
  FROM prd.ProductSku s JOIN prd.Product p ON p.Id=s.ProductId;
  ;WITH Groups AS(
   SELECT ProductId,MAX(CONVERT(int,IsBare)) HasBare,
    SUM(CASE WHEN IsBare=0 AND OldSequence IS NULL THEN 1 ELSE 0 END) CustomCount,
    MIN(OldSequence) MinimumSequence,COUNT(OldSequence) NumericCount,COUNT_BIG(*) TotalCount
   FROM #Map GROUP BY ProductId
  ), Ranked AS(
   SELECT m.SkuId,CASE
    WHEN g.HasBare=0 AND g.NumericCount=g.TotalCount AND g.MinimumSequence=1 THEN CONVERT(bigint,m.OldSequence)
    WHEN g.HasBare=1 AND g.CustomCount=0 THEN CASE WHEN m.IsBare=1 THEN 1 ELSE CONVERT(bigint,m.OldSequence)+1 END
    ELSE ROW_NUMBER() OVER(PARTITION BY m.ProductId ORDER BY m.IsBare DESC,CASE WHEN m.OldSequence IS NULL THEN 1 ELSE 0 END,m.OldSequence,m.SkuId)
   END Seq FROM #Map m JOIN Groups g ON g.ProductId=m.ProductId
  ) UPDATE m SET NewSequence=r.Seq FROM #Map m JOIN Ranked r ON r.SkuId=m.SkuId;
  IF EXISTS(SELECT 1 FROM #Map WHERE NewSequence NOT BETWEEN 1 AND 99999 OR NewSequence IS NULL)
   THROW 51662,'662 SKU sequence exceeds five digits. No changes were applied.',1;
  UPDATE #Map SET NewCode=ProductCode+N'-'+RIGHT(N'00000'+CONVERT(nvarchar(20),NewSequence),5);
  UPDATE #Map SET NewBarcode=OldBarcode;
  IF EXISTS(SELECT NewCode FROM #Map GROUP BY NewCode HAVING COUNT_BIG(*)>1) OR
   EXISTS(SELECT 1 FROM prd.ProductSku s JOIN #Map m ON s.SkuCode COLLATE DATABASE_DEFAULT=m.TempCode)

   THROW 51662,'662 final/temporary SKU-code collision. No changes were applied.',1;

  DECLARE @Changed int=(SELECT COUNT(*) FROM #Map WHERE OldCode COLLATE Latin1_General_100_BIN2<>NewCode COLLATE Latin1_General_100_BIN2 OR DATALENGTH(OldCode)<>DATALENGTH(NewCode));
  IF @Changed>0 AND EXISTS(SELECT 1 FROM log.AuditLog WITH(UPDLOCK,HOLDLOCK) WHERE Action=@Action)
   THROW 51662,'662 Already Applied marker exists, but code rules were violated afterward. Refusing a second sequence shift.',1;
  SELECT SkuId,ProductId,ProductCode,OldCode,NewCode,OldBarcode,NewBarcode FROM #Map ORDER BY ProductId,NewSequence;

  IF @Changed>0
  BEGIN
  -- Two phases avoid SkuCode unique collisions (-00001 -> -00002 etc.).
  UPDATE s SET SkuCode=m.TempCode
   FROM prd.ProductSku s JOIN #Map m ON m.SkuId=s.Id WHERE m.OldCode COLLATE Latin1_General_100_BIN2<>m.NewCode COLLATE Latin1_General_100_BIN2 OR DATALENGTH(m.OldCode)<>DATALENGTH(m.NewCode);
  UPDATE s SET SkuCode=m.NewCode FROM prd.ProductSku s JOIN #Map m ON m.SkuId=s.Id
   WHERE s.SkuCode COLLATE DATABASE_DEFAULT=m.TempCode;
  END;

  IF EXISTS(SELECT 1 FROM prd.ProductSku s JOIN prd.Product p ON p.Id=s.ProductId
   WHERE s.SkuCode IS NULL OR LEN(LTRIM(RTRIM(s.SkuCode)))=0 OR
    DATALENGTH(s.SkuCode)<>DATALENGTH(p.ProductCode)+12 OR
    LEFT(s.SkuCode,LEN(p.ProductCode)+1) COLLATE Latin1_General_100_BIN2<>(p.ProductCode+N'-') COLLATE Latin1_General_100_BIN2 OR
    RIGHT(s.SkuCode,5) COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9]%' OR TRY_CONVERT(int,RIGHT(s.SkuCode,5)) NOT BETWEEN 1 AND 99999 OR
    s.SkuCode COLLATE DATABASE_DEFAULT=p.ProductCode COLLATE DATABASE_DEFAULT)
   THROW 51662,'662 postcheck failed: SKU format.',1;
  IF EXISTS(SELECT SkuCode COLLATE DATABASE_DEFAULT FROM prd.ProductSku GROUP BY SkuCode COLLATE DATABASE_DEFAULT HAVING COUNT_BIG(*)>1)
   OR EXISTS(SELECT ProductId,RIGHT(SkuCode,5) COLLATE DATABASE_DEFAULT FROM prd.ProductSku GROUP BY ProductId,RIGHT(SkuCode,5) COLLATE DATABASE_DEFAULT HAVING COUNT_BIG(*)>1)
   OR EXISTS(SELECT ProductId FROM prd.ProductSku GROUP BY ProductId HAVING MIN(TRY_CONVERT(int,RIGHT(SkuCode,5)))<>1)
   THROW 51662,'662 postcheck failed: uniqueness/start sequence.',1;
  IF EXISTS(SELECT 1 FROM #Map m FULL JOIN prd.ProductSku s ON s.Id=m.SkuId
   WHERE m.SkuId IS NULL OR s.Id IS NULL OR s.ProductId<>m.ProductId OR s.SkuCode COLLATE Latin1_General_100_BIN2<>m.NewCode COLLATE Latin1_General_100_BIN2
    OR s.Barcode COLLATE Latin1_General_100_BIN2<>m.NewBarcode COLLATE Latin1_General_100_BIN2 OR ISNULL(DATALENGTH(s.Barcode),-1)<>ISNULL(DATALENGTH(m.NewBarcode),-1))
   THROW 51662,'662 postcheck failed: SKU Id, Product FK or final mapping mismatch.',1;
  SET @Pass=1;
 END;

 IF EXISTS(SELECT 1 FROM #Invariant WHERE BeforeCount<>AfterCount OR ISNULL(BeforeQuantity,0)<>ISNULL(AfterQuantity,0)
   OR DATALENGTH(BeforeRows)<>DATALENGTH(AfterRows) OR BeforeRows COLLATE Latin1_General_100_BIN2<>AfterRows COLLATE Latin1_General_100_BIN2)
  THROW 51662,'662 invariant failure: Product/SKU/Opening/Inventory Ids, FKs, quantities or non-code data changed.',1;
 -- The same central Audit acts as the durable Already Applied marker; no new migration/history table.
 IF NOT EXISTS(SELECT 1 FROM log.AuditLog WHERE Action=@Action)
  INSERT log.AuditLog(Action,TargetType,TargetId,ActorUserName,OccurredAt,Summary,NewValuesJson,DataJson)
  VALUES(@Action,N'ProductSku',N'662',LEFT(ORIGINAL_LOGIN(),100),SYSUTCDATETIME(),N'662 SKU Code normalization; identifiers and stock preserved',
   (SELECT SkuId,ProductId,ProductCode,OldCode,NewCode,OldBarcode,NewBarcode FROM #Map ORDER BY ProductId,NewSequence FOR JSON PATH,INCLUDE_NULL_VALUES),
   (SELECT @Run RunId,@Changed ChangedSkuCount,JSON_QUERY((SELECT Name,BeforeCount,AfterCount,BeforeQuantity,AfterQuantity FROM #Invariant ORDER BY Name FOR JSON PATH,INCLUDE_NULL_VALUES)) Invariants FOR JSON PATH,WITHOUT_ARRAY_WRAPPER));
 SELECT Name,BeforeCount,AfterCount,BeforeQuantity,AfterQuantity,N'PASS' Result FROM #Invariant ORDER BY Name;
 COMMIT TRANSACTION;
 SELECT CASE WHEN @Changed=0 THEN N'Already Applied / NO ACTION' ELSE N'Applied / PASS' END Result,@Changed ChangedSkuCount,@Run RunId;
 DROP TABLE #Map;DROP TABLE #Invariant;DROP TABLE #Tables;
END TRY
BEGIN CATCH
 IF CURSOR_STATUS('local','tables_cursor')>=0 CLOSE tables_cursor;
 IF CURSOR_STATUS('local','tables_cursor')>=-1 DEALLOCATE tables_cursor;
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
