-- 657 Fix02 Phase 1: optional master-data seed; run AFTER the structure script.
-- A/B: 6 racks x 5 levels; C: 2 racks x 5 levels; D: 1 ground group x 1 ground level.
-- 4 Zones + 15 Rack groups (14 physical racks, 1 ground group) + 71 Levels = 90 locations.
-- Adds missing rows only. Never creates bins, batches, balances, transactions or a replacement warehouse.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @LockResult int;
 EXEC @LockResult=sys.sp_getapplock @Resource=N'657Fix02Phase1.InventoryStructure',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=10000;
 IF @LockResult<0 THROW 51657,'Could not acquire Dayuan seed lock.',1;
 IF OBJECT_ID(N'inv.WarehouseBin',N'U') IS NULL OR OBJECT_ID(N'inv.WarehouseBinMovement',N'U') IS NULL
  OR COL_LENGTH(N'inv.InventoryBalance',N'BinId') IS NULL
  THROW 51657,'Apply 657Fix02Phase1 structure before this seed.',1;
 DECLARE @WarehouseId int, @WarehouseCount bigint;
 SELECT @WarehouseCount=COUNT_BIG(*) FROM inv.Warehouse WITH (TABLOCKX,HOLDLOCK) WHERE WarehouseCode=N'WH-DY' AND IsActive=1;
 IF @WarehouseCount<>1 THROW 51657,'Exactly one active WH-DY warehouse is required; seed will not create/reactivate it.',1;
 SELECT @WarehouseId=Id FROM inv.Warehouse WHERE WarehouseCode=N'WH-DY' AND IsActive=1;
 DECLARE @LocationCount bigint;
 SELECT @LocationCount=COUNT_BIG(*) FROM inv.WarehouseLocation WITH (TABLOCKX,HOLDLOCK);
 IF EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE LocationType=N'Bin')
  THROW 51657,'Legacy Bin locations detected; seed stops without altering data.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.triggers WHERE object_id=OBJECT_ID(N'inv.TR_WarehouseLocation_Hierarchy') AND is_disabled=0)
  THROW 51657,'Required hierarchy trigger is missing/disabled.',1;

 DECLARE @Desired TABLE(LocationCode nvarchar(150) PRIMARY KEY, ParentCode nvarchar(150) NULL,
  LocationType nvarchar(20),SegmentCode nvarchar(30),LocationName nvarchar(150),Depth int);
 DECLARE @Zones TABLE(Code nvarchar(1),Racks int,Levels int);
 INSERT @Zones VALUES(N'A',6,5),(N'B',6,5),(N'C',2,5),(N'D',1,1);
 INSERT @Desired SELECT N'WH-DY-'+Code,NULL,N'Zone',Code,Code+N' 區',1 FROM @Zones;
 ;WITH Numbers AS (SELECT n FROM (VALUES(1),(2),(3),(4),(5),(6))v(n))
 INSERT @Desired
 SELECT N'WH-DY-'+z.Code+N'-R'+RIGHT(N'0'+CONVERT(nvarchar(2),n.n),2),N'WH-DY-'+z.Code,N'Rack',
  RIGHT(N'0'+CONVERT(nvarchar(2),n.n),2),CASE WHEN z.Code=N'D' THEN N'地面' ELSE N'R'+RIGHT(N'0'+CONVERT(nvarchar(2),n.n),2)+N' 架' END,2
 FROM @Zones z CROSS JOIN Numbers n WHERE n.n<=z.Racks;
 ;WITH Numbers AS (SELECT n FROM (VALUES(1),(2),(3),(4),(5),(6))v(n))
 INSERT @Desired
 SELECT N'WH-DY-'+z.Code+N'-R'+RIGHT(N'0'+CONVERT(nvarchar(2),r.n),2)+N'-L'+RIGHT(N'0'+CONVERT(nvarchar(2),l.n),2),
  N'WH-DY-'+z.Code+N'-R'+RIGHT(N'0'+CONVERT(nvarchar(2),r.n),2),N'Level',N'L'+RIGHT(N'0'+CONVERT(nvarchar(2),l.n),2),
  CASE WHEN z.Code=N'D' THEN N'地面存放區' ELSE N'L'+RIGHT(N'0'+CONVERT(nvarchar(2),l.n),2)+N' 層' END,3
 FROM @Zones z CROSS JOIN Numbers r CROSS JOIN Numbers l WHERE r.n<=z.Racks AND l.n<=z.Levels;

 DECLARE @Code nvarchar(150),@ParentCode nvarchar(150),@Type nvarchar(20),@Segment nvarchar(30),@Name nvarchar(150),
  @ParentId int,@ExistingId int,@Matches int,@Inserted int=0;
 DECLARE Locations CURSOR LOCAL FAST_FORWARD FOR SELECT LocationCode,ParentCode,LocationType,SegmentCode,LocationName FROM @Desired ORDER BY Depth,LocationCode;
 OPEN Locations;FETCH NEXT FROM Locations INTO @Code,@ParentCode,@Type,@Segment,@Name;
 WHILE @@FETCH_STATUS=0 BEGIN
  SET @ParentId=NULL;
  IF @ParentCode IS NOT NULL BEGIN
   SELECT @ParentId=Id FROM inv.WarehouseLocation WHERE WarehouseId=@WarehouseId AND LocationCode=@ParentCode AND IsActive=1;
   IF @ParentId IS NULL THROW 51657,'Expected active parent is missing; seed will not invent or reactivate hierarchy.',1;
  END;
  -- Match by global canonical code OR structural identity; catches occupied codes and noncanonical duplicates.
  SELECT @Matches=COUNT(*),@ExistingId=MIN(Id) FROM inv.WarehouseLocation
  WHERE LocationCode=@Code OR (WarehouseId=@WarehouseId AND ISNULL(ParentLocationId,0)=ISNULL(@ParentId,0)
    AND (SegmentCode=@Segment OR (@Type=N'Rack' AND SegmentCode=N'R'+@Segment)));
  IF @Matches>1 THROW 51657,'Multiple locations occupy the desired code/segment; seed will not merge.',1;
  IF @Matches=1 BEGIN
   IF NOT EXISTS(SELECT 1 FROM inv.WarehouseLocation WHERE Id=@ExistingId AND WarehouseId=@WarehouseId AND LocationType=@Type
     AND LocationCode=@Code AND ISNULL(ParentLocationId,0)=ISNULL(@ParentId,0) AND IsActive=1
     AND (SegmentCode=@Segment OR (@Type=N'Rack' AND SegmentCode=N'R'+@Segment)))
    THROW 51657,'Existing location conflicts with desired Dayuan hierarchy or is inactive; no overwrite.',1;
   -- Preserve existing names and audit fields.
  END ELSE BEGIN
   INSERT inv.WarehouseLocation(WarehouseId,ParentLocationId,LocationType,SegmentCode,LocationCode,LocationName,IsActive,CreatedAt,CreatedBy)
    VALUES(@WarehouseId,@ParentId,@Type,@Segment,@Code,@Name,1,SYSUTCDATETIME(),N'657Fix02Phase1');
   SET @Inserted+=1;
  END;
  FETCH NEXT FROM Locations INTO @Code,@ParentCode,@Type,@Segment,@Name;
 END;
 CLOSE Locations;DEALLOCATE Locations;
 IF (SELECT COUNT(*) FROM @Desired)<>90 THROW 51657,'Unexpected desired location count.',1;
 IF (SELECT COUNT(*) FROM @Desired d JOIN inv.WarehouseLocation l ON l.LocationCode=d.LocationCode AND l.WarehouseId=@WarehouseId AND l.IsActive=1)<>90
  THROW 51657,'Dayuan seed incomplete; rollback.',1;
 COMMIT TRANSACTION;
 SELECT @Inserted AS InsertedLocations,90 AS DesiredLocations,4 AS Zones,15 AS RackGroups,71 AS Levels;
 SELECT d.LocationCode,l.LocationName,d.LocationType FROM @Desired d JOIN inv.WarehouseLocation l ON l.LocationCode=d.LocationCode ORDER BY d.LocationCode;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
