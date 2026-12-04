-- Preserve the effective access of existing Foundation managers on first rollout.
-- The permission matrix can then grant or remove individual operations.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @schemaLock int;
EXEC @schemaLock=sys.sp_getapplock @Resource=N'GTec.663.OpeningBatchPermissions',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
IF @schemaLock<0 THROW 51672, 'Could not acquire the opening-batch permissions lock.', 1;

DECLARE @newPermissions table (Id int NOT NULL);
INSERT auth.Permission(ModuleCode,PermissionCode,PermissionName,SortOrder,IsSystemPermission,IsActive,CreatedAt)
OUTPUT inserted.Id INTO @newPermissions(Id)
SELECT N'INVENTORY',p.Code,p.DisplayName,p.SortOrder,1,1,SYSUTCDATETIME()
FROM (VALUES
    (N'Inventory.OpeningBatch.Create',N'批次入庫－建立',6630),
    (N'Inventory.OpeningBatch.Edit',N'批次入庫－編輯與匯入',6631),
    (N'Inventory.OpeningBatch.Confirm',N'批次入庫－檢查與確認',6632),
    (N'Inventory.OpeningBatch.Post',N'批次入庫－正式放行',6633),
    (N'Inventory.OpeningBatch.Delete',N'批次入庫－刪除及清理',6634)
) p(Code,DisplayName,SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM auth.Permission WHERE PermissionCode=p.Code);

INSERT auth.RolePermission(RoleId,PermissionId,CreatedAt)
SELECT DISTINCT grants.RoleId,newPermission.Id,SYSUTCDATETIME()
FROM auth.RolePermission grants
JOIN auth.Permission oldPermission ON oldPermission.Id=grants.PermissionId
CROSS JOIN @newPermissions newPermission
WHERE oldPermission.PermissionCode=N'Inventory.Foundation.Manage' AND oldPermission.IsActive=1;

COMMIT;
