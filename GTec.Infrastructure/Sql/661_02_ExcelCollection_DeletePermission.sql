-- 661 R09. Continues after existing 661_01_ExcelCollection_CaptureSupport.sql.
-- Permission data only; execute manually on the target database. No EF Migration.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM auth.Permission WITH(UPDLOCK,HOLDLOCK) WHERE PermissionCode=N'Inventory.ExcelCollection.Delete')
  INSERT auth.Permission(ModuleCode,PermissionCode,PermissionName,Description,SortOrder,IsSystemPermission,IsActive,CreatedAt)
  VALUES(N'INVENTORY',N'Inventory.ExcelCollection.Delete',N'Excel 資料收集－刪除 Session',N'單筆撤銷尚未進入正式入庫的 Excel Collection Session；可重試已提交刪除的暫存檔清理。',6612,1,1,SYSUTCDATETIME());
 INSERT auth.RolePermission(RoleId,PermissionId,CreatedAt)
 SELECT r.Id,p.Id,SYSUTCDATETIME() FROM dbo.AspNetRoles r CROSS JOIN auth.Permission p
 WHERE r.NormalizedName=N'SYSTEM_ADMINISTRATOR' AND p.PermissionCode=N'Inventory.ExcelCollection.Delete'
 AND NOT EXISTS(SELECT 1 FROM auth.RolePermission rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id);
 -- No other default role grants. Preserve administrator-managed existing assignments.
 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
