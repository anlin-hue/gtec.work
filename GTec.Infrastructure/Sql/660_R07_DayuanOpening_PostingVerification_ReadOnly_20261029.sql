/* 660 R07: READ ONLY, no Schema/Seed/Posting mutations.
   Run manually in the intended Test DB after the UI Post succeeds.
   Before posting this script is also safe: NOT_POSTED means no posting has occurred.
   All results are restricted to OB-DY-660-20261027, never global inventory counts.
   Later Move/Issue/Adjustment/Reversal may change current Balance; the immediate
   post checks below compare against the original Opening quantities intentionally. */
SET NOCOUNT ON;
IF DB_NAME()<>N'TestProcurixDb' THROW 51663,N'R07 verification requires TestProcurixDb.',1;
DECLARE @BatchCode nvarchar(80)=N'OB-DY-660-20261027';
IF (SELECT COUNT(*) FROM inv.OpeningBalanceBatch WHERE BatchCode=@BatchCode)<>1
 THROW 51663,N'Expected exactly one existing target batch.',1;
DECLARE @BatchId int=(SELECT Id FROM inv.OpeningBalanceBatch WHERE BatchCode=@BatchCode);
IF @BatchId IS NULL THROW 51660, 'Target opening batch not found in this database.', 1;

-- 1. Header and scoped counts. ReviewCount/BlockingCount must be zero before Posting.
SELECT b.Id,b.BatchCode,b.WarehouseId,w.WarehouseCode,b.Status,b.PostedAt,b.PostedBy,
       CASE WHEN b.Status<>N'Posted' THEN N'NOT_POSTED'
            WHEN b.PostedAt IS NULL OR NULLIF(LTRIM(RTRIM(b.PostedBy)),N'') IS NULL THEN N'AUDIT_MISSING'
            ELSE N'POSTED' END AS HeaderCheck,
       (SELECT COUNT(*) FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=b.Id) AS ItemCount,
       (SELECT COUNT(*) FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=b.Id AND i.Status=N'PendingReview') AS ReviewCount,
       (SELECT COUNT(*) FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=b.Id AND i.Status<>N'Excluded' AND i.ValidationStatus=N'Blocking') AS BlockingCount,
       (SELECT COUNT(*) FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=b.Id AND i.Status=N'Posted') AS PostedItemCount,
       (SELECT COUNT(*) FROM inv.InventoryTransaction t WHERE t.OpeningBalanceBatchId=b.Id AND t.TransactionType=N'OpeningBalance') AS OpeningTransactionCount,
       (SELECT COUNT(*) FROM inv.InventoryLot l WHERE EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=b.Id AND i.InventoryLotId=l.Id)) AS LinkedLotCount,
       (SELECT COUNT(*) FROM inv.InventoryBalance bal WHERE EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=b.Id AND i.InventoryLotId=bal.InventoryLotId)) AS LinkedBalanceCount
FROM inv.OpeningBalanceBatch b JOIN inv.Warehouse w ON w.Id=b.WarehouseId WHERE b.Id=@BatchId;

-- 2. All source items, including pending/excluded, with current masters and provenance.
SELECT i.Id AS OpeningBalanceItemId,i.Status,i.ValidationStatus,i.ValidationMessage,
       i.ProductSkuId,s.SkuCode,p.ProductName,s.SkuName,u.UnitCode,
       i.WarehouseLocationId,loc.LocationCode,loc.LocationType,loc.IsActive AS LocationActive,
       i.BinId,bin.BinCode,bin.Status AS BinStatus,bin.CurrentWarehouseLocationId,
       i.AvailableQuantity,i.PendingInspectionQuantity,i.DamagedQuantity,i.ScrapQuantity,i.UnitCost,
       i.InventoryLotId,l.LotCode,i.SourceDescription
FROM inv.OpeningBalanceItem i
LEFT JOIN prd.ProductSku s ON s.Id=i.ProductSkuId
LEFT JOIN prd.Product p ON p.Id=s.ProductId
LEFT JOIN cmn.Unit u ON u.Id=s.BaseUnitId
LEFT JOIN inv.WarehouseLocation loc ON loc.Id=i.WarehouseLocationId
LEFT JOIN inv.WarehouseBin bin ON bin.Id=i.BinId
LEFT JOIN inv.InventoryLot l ON l.Id=i.InventoryLotId
WHERE i.OpeningBalanceBatchId=@BatchId ORDER BY i.Id;

-- 3. One source Lot per posted item, not a fabricated physical batch number.
SELECT i.Id AS ItemId,i.Status,i.InventoryLotId,
       CONCAT(N'OB-',@BatchId,N'-',i.Id) AS ExpectedLotCode,
       l.LotCode,l.SourceType,l.SourceReference,l.ProductSkuId AS LotSku,
       CASE WHEN i.Status=N'Excluded' THEN N'EXCLUDED'
            WHEN i.Status<>N'Posted' THEN N'NOT_POSTED'
            WHEN l.Id IS NULL THEN N'MISSING_LOT'
            WHEN l.LotCode<>CONCAT(N'OB-',@BatchId,N'-',i.Id) OR l.ProductSkuId<>i.ProductSkuId
              OR ISNULL(l.SourceType,N'')<>N'OpeningBalance' OR ISNULL(l.SourceReference,N'')<>@BatchCode THEN N'LOT_MISMATCH'
            ELSE N'OK' END AS LotCheck
FROM inv.OpeningBalanceItem i LEFT JOIN inv.InventoryLot l ON l.Id=i.InventoryLotId
WHERE i.OpeningBalanceBatchId=@BatchId ORDER BY i.Id;

-- 4. Expected nonzero status lines -> immutable Opening transaction -> current Balance.
-- Quantity is never combined across Unit or InventoryStatus.
WITH Expected AS (
 SELECT i.Id AS ItemId,i.Status AS ItemStatus,i.ProductSkuId,i.WarehouseLocationId,i.BinId,i.InventoryLotId,q.InventoryStatus,q.Quantity,i.UnitCost
 FROM inv.OpeningBalanceItem i
 CROSS APPLY (VALUES (N'Available',i.AvailableQuantity),(N'PendingInspection',i.PendingInspectionQuantity),
                     (N'Damaged',i.DamagedQuantity),(N'Scrap',i.ScrapQuantity)) q(InventoryStatus,Quantity)
 WHERE i.OpeningBalanceBatchId=@BatchId AND i.Status<>N'Excluded' AND q.Quantity>0
)
SELECT e.*,tx.TransactionCount,tx.TransactionQuantity,bal.BalanceCount,bal.BalanceQuantity,
 CASE WHEN e.ItemStatus<>N'Posted' THEN N'NOT_POSTED'
      WHEN tx.TransactionCount<>1 OR ISNULL(tx.TransactionQuantity,0)<>e.Quantity THEN N'TRANSACTION_MISMATCH'
      WHEN bal.BalanceCount<>1 OR ISNULL(bal.BalanceQuantity,0)<>e.Quantity THEN N'BALANCE_MISMATCH'
      ELSE N'OK' END AS ImmediatePostCheck
FROM Expected e
OUTER APPLY (
 SELECT COUNT(*) AS TransactionCount,SUM(t.Quantity) AS TransactionQuantity
 FROM inv.InventoryTransaction t
 WHERE t.OpeningBalanceBatchId=@BatchId AND t.OpeningBalanceItemId=e.ItemId AND t.TransactionType=N'OpeningBalance'
 AND t.ProductSkuId=e.ProductSkuId AND t.WarehouseLocationId=e.WarehouseLocationId AND t.InventoryLotId=e.InventoryLotId
 AND (t.BinId=e.BinId OR (t.BinId IS NULL AND e.BinId IS NULL)) AND t.InventoryStatus=e.InventoryStatus
 AND (t.UnitCost=e.UnitCost OR (t.UnitCost IS NULL AND e.UnitCost IS NULL))
) tx
OUTER APPLY (
 SELECT COUNT(*) AS BalanceCount,SUM(b.Quantity) AS BalanceQuantity
 FROM inv.InventoryBalance b
 WHERE b.ProductSkuId=e.ProductSkuId AND b.WarehouseLocationId=e.WarehouseLocationId AND b.InventoryLotId=e.InventoryLotId
 AND (b.BinId=e.BinId OR (b.BinId IS NULL AND e.BinId IS NULL)) AND b.InventoryStatus=e.InventoryStatus
) bal ORDER BY e.ItemId,e.InventoryStatus;

-- 5. Every transaction tagged with this batch, including any unexpected type/source.
SELECT t.Id,t.TransactionType,t.OpeningBalanceBatchId,t.OpeningBalanceItemId,
       t.InventoryLotId,t.ProductSkuId,t.WarehouseLocationId,t.BinId,t.InventoryStatus,t.Quantity,t.UnitCost,t.OccurredAt,
       CASE WHEN i.Id IS NULL OR i.Status<>N'Posted' OR t.TransactionType<>N'OpeningBalance'
         OR t.ProductSkuId<>i.ProductSkuId OR t.InventoryLotId<>i.InventoryLotId OR t.WarehouseLocationId<>i.WarehouseLocationId
         OR t.BinId<>i.BinId OR (t.BinId IS NULL AND i.BinId IS NOT NULL) OR (t.BinId IS NOT NULL AND i.BinId IS NULL)
         OR t.Quantity<>CASE t.InventoryStatus WHEN N'Available' THEN i.AvailableQuantity
             WHEN N'PendingInspection' THEN i.PendingInspectionQuantity WHEN N'Damaged' THEN i.DamagedQuantity
             WHEN N'Scrap' THEN i.ScrapQuantity ELSE -1 END THEN N'MISMATCH' ELSE N'OK' END AS TransactionCheck
FROM inv.InventoryTransaction t
LEFT JOIN inv.OpeningBalanceItem i ON i.Id=t.OpeningBalanceItemId AND i.OpeningBalanceBatchId=@BatchId
WHERE t.OpeningBalanceBatchId=@BatchId ORDER BY t.OpeningBalanceItemId,t.InventoryStatus,t.Id;

-- 6. Detect duplicate source status rows (zero rows expected).
SELECT t.OpeningBalanceItemId,t.InventoryStatus,COUNT(*) AS DuplicateCount
FROM inv.InventoryTransaction t WHERE t.OpeningBalanceBatchId=@BatchId AND t.TransactionType=N'OpeningBalance'
GROUP BY t.OpeningBalanceItemId,t.InventoryStatus HAVING COUNT(*)>1;

-- 7. Source lots with missing item links (zero rows expected).
SELECT l.Id,l.LotCode,l.SourceType,l.SourceReference
FROM inv.InventoryLot l WHERE l.SourceType=N'OpeningBalance' AND l.SourceReference=@BatchCode
AND NOT EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=@BatchId AND i.InventoryLotId=l.Id);

-- 8. Current stock from this batch, by SKU / Level / Bin / Status / BaseUnit.
SELECT s.Id AS ProductSkuId,s.SkuCode,p.ProductName,s.SkuName,loc.LocationCode,bin.BinCode,
       bal.InventoryStatus,u.UnitCode,SUM(bal.Quantity) AS CurrentBookQuantity
FROM inv.InventoryBalance bal
JOIN inv.OpeningBalanceItem i ON i.InventoryLotId=bal.InventoryLotId AND i.OpeningBalanceBatchId=@BatchId
JOIN prd.ProductSku s ON s.Id=bal.ProductSkuId JOIN prd.Product p ON p.Id=s.ProductId
JOIN cmn.Unit u ON u.Id=s.BaseUnitId JOIN inv.WarehouseLocation loc ON loc.Id=bal.WarehouseLocationId
LEFT JOIN inv.WarehouseBin bin ON bin.Id=bal.BinId
GROUP BY s.Id,s.SkuCode,p.ProductName,s.SkuName,loc.LocationCode,bin.BinCode,bal.InventoryStatus,u.UnitCode
ORDER BY s.SkuCode,loc.LocationCode,bin.BinCode,bal.InventoryStatus;

-- 9. Posting targets used for UI acceptance: scope remains this batch's lots.
SELECT loc.LocationCode,bin.BinCode,s.SkuCode,p.ProductName,s.SkuName,bal.InventoryStatus,u.UnitCode,SUM(bal.Quantity) AS BookQuantity
FROM inv.InventoryBalance bal
JOIN inv.OpeningBalanceItem i ON i.InventoryLotId=bal.InventoryLotId AND i.OpeningBalanceBatchId=@BatchId
JOIN prd.ProductSku s ON s.Id=bal.ProductSkuId JOIN prd.Product p ON p.Id=s.ProductId JOIN cmn.Unit u ON u.Id=s.BaseUnitId
JOIN inv.WarehouseLocation loc ON loc.Id=bal.WarehouseLocationId LEFT JOIN inv.WarehouseBin bin ON bin.Id=bal.BinId
WHERE s.SkuCode LIKE N'ELEC-BOX-00006%' OR p.ProductName LIKE N'%八角%'
 OR EXISTS(SELECT 1 FROM prd.ProductAlias a WHERE a.ProductId=p.Id AND a.IsActive=1 AND a.AliasName LIKE N'%RSG 管保護蓋%')
 OR EXISTS(SELECT 1 FROM prd.ProductAttributeValue a JOIN prd.ProductAttribute attr ON attr.Id=a.ProductAttributeId
     JOIN cmn.Unit au ON au.Id=attr.UnitId WHERE a.ProductId=p.Id AND (a.ProductSkuId=s.Id OR a.ProductSkuId IS NULL)
     AND a.ValueNumber=1.25 AND au.UnitCode=N'INCH')
 OR loc.LocationCode IN(N'WH-DY-A-R01-L01',N'WH-DY-A-R02-L03')
 OR bin.BinCode IN(N'BIN-0026',N'BIN-0085',N'BIN-0137')
GROUP BY loc.LocationCode,bin.BinCode,s.SkuCode,p.ProductName,s.SkuName,bal.InventoryStatus,u.UnitCode
ORDER BY loc.LocationCode,bin.BinCode,s.SkuCode,bal.InventoryStatus;

-- 10. R07 scoped control totals. Runtime checks stay WAIT until the UI actually posts.
SELECT b.BatchCode,b.Status,b.OpeningDate,b.PostedAt,b.PostedBy,
 CASE WHEN b.Status=N'Posted' AND b.PostedAt IS NOT NULL AND NULLIF(LTRIM(RTRIM(b.PostedBy)),N'') IS NOT NULL THEN N'PASS'
      WHEN b.Status<>N'Posted' THEN N'WAIT_LOCAL_POSTING' ELSE N'FAIL' END AS ActualPosting,
 (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId) AS TotalItems,
 (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status=N'Excluded') AS ExcludedItems,
 (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status<>N'Excluded') AS IncludedItems,
 (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status=N'PendingReview') AS PendingReview,
 (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND ValidationStatus=N'Blocking') AS BlockingAllItems,
 (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status=N'Posted') AS PostedIncluded,
 (SELECT COUNT(*) FROM inv.InventoryTransaction WHERE OpeningBalanceBatchId=@BatchId AND TransactionType=N'OpeningBalance') AS OpeningTransactions,
 (SELECT COUNT(*) FROM inv.InventoryLot WHERE SourceType=N'OpeningBalance' AND SourceReference=@BatchCode) AS SourceLots,
 (SELECT COUNT(*) FROM inv.InventoryBalance bal JOIN inv.InventoryLot l ON l.Id=bal.InventoryLotId
   WHERE l.SourceType=N'OpeningBalance' AND l.SourceReference=@BatchCode) AS SourceBalances,
 (SELECT COUNT(*) FROM (SELECT OpeningBalanceItemId,InventoryStatus FROM inv.InventoryTransaction
   WHERE OpeningBalanceBatchId=@BatchId AND TransactionType=N'OpeningBalance' GROUP BY OpeningBalanceItemId,InventoryStatus HAVING COUNT(*)>1) duplicates) AS DuplicateTransactions,
 (SELECT COUNT(*) FROM inv.InventoryLot l WHERE l.SourceType=N'OpeningBalance' AND l.SourceReference=@BatchCode
   AND NOT EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=@BatchId AND i.InventoryLotId=l.Id)) AS OrphanLots,
 (SELECT COUNT(*) FROM inv.InventoryTransaction tx JOIN inv.OpeningBalanceItem i ON i.Id=tx.OpeningBalanceItemId
   WHERE i.OpeningBalanceBatchId=@BatchId AND i.Status=N'Excluded') AS ExcludedTransactions,
 (SELECT COUNT(*) FROM inv.InventoryLot l JOIN inv.OpeningBalanceItem i
   ON l.Id=i.InventoryLotId OR (l.SourceType=N'OpeningBalance' AND l.SourceReference=@BatchCode AND l.LotCode=CONCAT(N'OB-',@BatchId,N'-',i.Id))
   WHERE i.OpeningBalanceBatchId=@BatchId AND i.Status=N'Excluded') AS ExcludedLots,
 (SELECT COUNT(*) FROM inv.InventoryBalance bal JOIN inv.InventoryLot l ON l.Id=bal.InventoryLotId
   JOIN inv.OpeningBalanceItem i ON l.Id=i.InventoryLotId OR (l.SourceType=N'OpeningBalance' AND l.SourceReference=@BatchCode AND l.LotCode=CONCAT(N'OB-',@BatchId,N'-',i.Id))
   WHERE i.OpeningBalanceBatchId=@BatchId AND i.Status=N'Excluded') AS ExcludedBalances,
 (SELECT COUNT(*) FROM log.AuditLog WHERE Action=N'DataCorrection' AND TargetType=N'OpeningBalanceBatch'
   AND TargetCode=@BatchCode AND Summary=N'660 R07 correction completed') AS CorrectionAuditCount
FROM inv.OpeningBalanceBatch b WHERE b.Id=@BatchId;

-- 11. R07 exact acceptance sources. Match immutable original source number; never assume ItemId equals row.
WITH Targets AS (
 SELECT * FROM (VALUES
 (26,N'外牙護套',CONVERT(decimal(18,6),NULL),CONVERT(decimal(18,6),1.25),CONVERT(decimal(18,4),16),N'BIN-0026'),
 (44,N'RSG 90°彎頭',NULL,1.25,2,N'BIN-0040'),(45,N'RSG 90°彎頭',NULL,1,57,N'BIN-0041'),
 (47,N'萬向吊架上部',45,NULL,100,N'BIN-0043'),(48,N'萬向吊架上部',45,NULL,130,N'BIN-0044'),
 (49,N'萬向吊架上部',25,NULL,57,N'BIN-0045'),(50,N'萬向吊架下部',42,NULL,30,N'BIN-0045'),
 (135,N'PVC 管接頭',NULL,4,2,N'BIN-0064'),(136,N'PVC 45°彎頭',NULL,4,11,N'BIN-0064')
 ) v(SourceNo,ProductName,SizeMm,PortIn,Qty,BinCode)
)
SELECT v.SourceNo,i.Id,i.Status,p.ProductName,s.SkuCode,s.SkuName,l.LocationCode,bin.BinCode,u.UnitCode,
 v.Qty AS ExpectedQty,i.AvailableQuantity AS DraftQty,bq.BookQty,
 CASE WHEN i.Id IS NULL OR ISNULL(p.ProductName,N'')<>v.ProductName OR ISNULL(bin.BinCode,N'')<>v.BinCode
  OR i.AvailableQuantity<>v.Qty THEN N'FAIL_SOURCE'
  WHEN v.SizeMm IS NOT NULL AND NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
    JOIN cmn.Unit au ON au.Id=a.UnitId WHERE av.ProductSkuId=s.Id AND a.AttributeCode=N'SIZE_MM' AND au.UnitCode=N'MM' AND av.ValueNumber=v.SizeMm) THEN N'FAIL_SIZE'
  WHEN v.PortIn IS NOT NULL AND NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
    WHERE av.ProductSkuId=s.Id AND a.AttributeCode=N'PORT1_IN' AND av.ValueNumber=v.PortIn) THEN N'FAIL_PORT'
  WHEN batch.Status<>N'Posted' THEN N'WAIT_LOCAL_POSTING'
  WHEN i.Status<>N'Posted' OR ISNULL(bq.BookQty,0)<>v.Qty THEN N'FAIL_BOOK_QUANTITY' ELSE N'PASS' END AS Acceptance
FROM Targets v
LEFT JOIN inv.OpeningBalanceItem i ON i.OpeningBalanceBatchId=@BatchId
 AND i.SourceDescription LIKE N'%|Row='+RIGHT(N'000'+CONVERT(nvarchar(10),v.SourceNo),3)+N'|%'
LEFT JOIN inv.OpeningBalanceBatch batch ON batch.Id=i.OpeningBalanceBatchId
LEFT JOIN prd.ProductSku s ON s.Id=i.ProductSkuId LEFT JOIN prd.Product p ON p.Id=s.ProductId
LEFT JOIN cmn.Unit u ON u.Id=s.BaseUnitId LEFT JOIN inv.WarehouseLocation l ON l.Id=i.WarehouseLocationId
LEFT JOIN inv.WarehouseBin bin ON bin.Id=i.BinId
OUTER APPLY(SELECT SUM(b.Quantity) AS BookQty FROM inv.InventoryBalance b
 WHERE b.InventoryLotId=i.InventoryLotId AND b.ProductSkuId=i.ProductSkuId AND b.WarehouseLocationId=i.WarehouseLocationId
 AND (b.BinId=i.BinId OR (b.BinId IS NULL AND i.BinId IS NULL)) AND b.InventoryStatus=N'Available') bq
ORDER BY v.SourceNo;

-- 12. These must return zero rows AFTER correction (even before Posting).
SELECT i.Id,i.Status,i.ValidationStatus,i.ValidationMessage,s.SkuCode,a.AttributeCode,av.ValueNumber,av.ValueText
FROM inv.OpeningBalanceItem i LEFT JOIN prd.ProductSku s ON s.Id=i.ProductSkuId
LEFT JOIN prd.ProductAttributeValue av ON av.ProductSkuId=s.Id LEFT JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
WHERE i.OpeningBalanceBatchId=@BatchId AND i.Status<>N'Excluded'
AND (i.Status=N'PendingReview' OR i.ValidationStatus=N'Blocking' OR i.ProductSkuId IS NULL
 OR a.AttributeCode IN(N'SIZE_CM',N'LENGTH_M'));

-- 13. Color must be absent/NULL for all three sources, not a guessed color.
SELECT i.Id,s.SkuCode,a.AttributeCode,av.ValueText,av.ValueNumber,av.ValueBoolean,av.ValueDate
FROM inv.OpeningBalanceItem i JOIN prd.ProductSku s ON s.Id=i.ProductSkuId
JOIN prd.ProductAttributeValue av ON av.ProductSkuId=s.Id JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
WHERE i.OpeningBalanceBatchId=@BatchId AND a.AttributeCode=N'COLOR'
AND (i.SourceDescription LIKE N'%|Row=061|%' OR i.SourceDescription LIKE N'%|Row=062|%' OR i.SourceDescription LIKE N'%|Row=063|%')
AND (av.ValueText IS NOT NULL OR av.ValueNumber IS NOT NULL OR av.ValueBoolean IS NOT NULL OR av.ValueDate IS NOT NULL);

-- 14. Engineering alias resolves the same Product (one active alias expected).
SELECT p.Id,p.ProductCode,p.ProductName,a.AliasName,a.AliasType,a.IsActive
FROM prd.ProductAlias a JOIN prd.Product p ON p.Id=a.ProductId
WHERE a.AliasName=N'外牙護口' AND EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i JOIN prd.ProductSku sk ON sk.Id=i.ProductSkuId
 WHERE i.OpeningBalanceBatchId=@BatchId AND sk.ProductId=p.Id);

-- 15. Exact Excluded source membership. Keep source/quantity; all lot references and source counts must be zero.
SELECT i.Id,i.Status,i.ValidationStatus,i.ProductSkuId,i.InventoryLotId,i.AvailableQuantity,i.SourceDescription
FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=@BatchId
AND (i.Status=N'Excluded' OR i.SourceDescription LIKE N'%|Row=139|%' OR i.SourceDescription LIKE N'%|Row=140|%'
 OR i.SourceDescription LIKE N'%|Row=141|%' OR i.SourceDescription LIKE N'%|Row=142|%') ORDER BY i.Id;
