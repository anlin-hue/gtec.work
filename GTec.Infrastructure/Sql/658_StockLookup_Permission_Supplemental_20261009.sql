/* 658 Stock Lookup supplemental permission seed. Production / Test; user executes manually.
   No schema changes, migrations, inventory writes or automatic role grants. */
-- SQLFix02 final: SortOrder 6580 respects the confirmed 0..9999 CHECK range.
-- User confirmed successful execution on Test DB on 2026-10-09; not executed by this Closure work.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF OBJECT_ID(N'auth.Permission', N'U') IS NULL
    THROW 51658, '658 Stock Lookup requires the existing auth.Permission table.', 1;
IF COL_LENGTH(N'auth.Permission', N'PermissionCode') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'ModuleCode') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'PermissionName') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'Description') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'SortOrder') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'IsSystemPermission') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'IsActive') IS NULL OR
   COL_LENGTH(N'auth.Permission', N'CreatedAt') IS NULL
    THROW 51658, '658 Stock Lookup permission schema does not match the existing permission seed convention.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM auth.Permission WITH (UPDLOCK, HOLDLOCK) WHERE PermissionCode = N'Inventory.StockLookup.Use')
        INSERT auth.Permission(ModuleCode, PermissionCode, PermissionName, Description, SortOrder, IsSystemPermission, IsActive, CreatedAt)
        VALUES(N'INVENTORY', N'Inventory.StockLookup.Use', N'倉儲庫存唯讀查詢',
            N'Web / PWA stock lookup, QR lookup and single label print; no stock mutation or sensitive source access.',
            6580, 1, 1, SYSUTCDATETIME());
    -- Existing permission activation and role assignments are deliberately preserved.
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
