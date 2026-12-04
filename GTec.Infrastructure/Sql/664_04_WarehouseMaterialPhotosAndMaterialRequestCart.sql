SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @lock int;
    EXEC @lock = sys.sp_getapplock @Resource=N'GTec.664.R04', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=15000;
    IF @lock < 0 THROW 51664, 'Could not acquire R04 schema lock.', 1;

    IF OBJECT_ID(N'inv.WarehouseMaterialPhoto', N'U') IS NULL
    BEGIN
        CREATE TABLE inv.WarehouseMaterialPhoto (
            Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_WarehouseMaterialPhoto PRIMARY KEY,
            WarehouseId int NOT NULL CONSTRAINT FK_WarehouseMaterialPhoto_Warehouse REFERENCES inv.Warehouse(Id),
            ProductSkuId int NOT NULL CONSTRAINT FK_WarehouseMaterialPhoto_Sku REFERENCES prd.ProductSku(Id),
            FileMasterId int NOT NULL CONSTRAINT FK_WarehouseMaterialPhoto_File REFERENCES doc.FileMaster(Id),
            IsPrimary bit NOT NULL,
            SortOrder int NOT NULL CONSTRAINT CK_WarehouseMaterialPhoto_Sort CHECK (SortOrder > 0),
            IsActive bit NOT NULL,
            CreatedAt datetime2 NOT NULL,
            CreatedBy nvarchar(450) NOT NULL,
            UpdatedAt datetime2 NULL,
            UpdatedBy nvarchar(450) NULL,
            RowVersion rowversion NOT NULL,
            CONSTRAINT CK_WarehouseMaterialPhoto_Primary CHECK (IsPrimary=0 OR IsActive=1),
            CONSTRAINT UQ_WarehouseMaterialPhoto_File UNIQUE (FileMasterId)
        );
        CREATE INDEX IX_WarehouseMaterialPhoto_Scope ON inv.WarehouseMaterialPhoto(WarehouseId, ProductSkuId, IsActive, SortOrder, Id);
        CREATE UNIQUE INDEX UX_WarehouseMaterialPhoto_Primary ON inv.WarehouseMaterialPhoto(WarehouseId, ProductSkuId)
            WHERE IsActive=1 AND IsPrimary=1;
    END;
    IF OBJECT_ID(N'inv.MaterialRequestCart', N'U') IS NULL
        CREATE TABLE inv.MaterialRequestCart (
            Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_MaterialRequestCart PRIMARY KEY,
            UserId nvarchar(450) NOT NULL CONSTRAINT FK_MaterialRequestCart_User REFERENCES dbo.AspNetUsers(Id),
            CreatedAt datetime2 NOT NULL,
            UpdatedAt datetime2 NOT NULL,
            CONSTRAINT UQ_MaterialRequestCart_User UNIQUE (UserId)
        );
    IF OBJECT_ID(N'inv.MaterialRequestCartItem', N'U') IS NULL
        CREATE TABLE inv.MaterialRequestCartItem (
            CartId bigint NOT NULL CONSTRAINT FK_MaterialRequestCartItem_Cart REFERENCES inv.MaterialRequestCart(Id),
            ProductSkuId int NOT NULL CONSTRAINT FK_MaterialRequestCartItem_Sku REFERENCES prd.ProductSku(Id),
            UnitId int NOT NULL CONSTRAINT FK_MaterialRequestCartItem_Unit REFERENCES cmn.Unit(Id),
            Quantity decimal(18,4) NOT NULL CONSTRAINT CK_MaterialRequestCartItem_Quantity CHECK (Quantity > 0),
            CreatedAt datetime2 NOT NULL,
            UpdatedAt datetime2 NOT NULL,
            CONSTRAINT PK_MaterialRequestCartItem PRIMARY KEY(CartId, ProductSkuId)
        );

    -- Compare the approved shape before writing permissions. Existing objects are never rebuilt.
    DECLARE @columns table (TableId int, ColumnName sysname, TypeName sysname, Bytes smallint,
        [Precision] tinyint, Scale tinyint, Nullable bit, IdentityColumn bit);
    INSERT @columns VALUES
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'Id', N'bigint', 8, 19, 0, 0, 1),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'WarehouseId', N'int', 4, 10, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'ProductSkuId', N'int', 4, 10, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'FileMasterId', N'int', 4, 10, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'IsPrimary', N'bit', 1, 1, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'SortOrder', N'int', 4, 10, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'IsActive', N'bit', 1, 1, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'CreatedAt', N'datetime2', 8, 27, 7, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'CreatedBy', N'nvarchar', 900, 0, 0, 0, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'UpdatedAt', N'datetime2', 8, 27, 7, 1, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'UpdatedBy', N'nvarchar', 900, 0, 0, 1, 0),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'RowVersion', N'timestamp', 8, 0, 0, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'Id', N'bigint', 8, 19, 0, 0, 1),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'UserId', N'nvarchar', 900, 0, 0, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'CreatedAt', N'datetime2', 8, 27, 7, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'UpdatedAt', N'datetime2', 8, 27, 7, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'CartId', N'bigint', 8, 19, 0, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'ProductSkuId', N'int', 4, 10, 0, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'UnitId', N'int', 4, 10, 0, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'Quantity', N'decimal', 9, 18, 4, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'CreatedAt', N'datetime2', 8, 27, 7, 0, 0),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'UpdatedAt', N'datetime2', 8, 27, 7, 0, 0);

    IF EXISTS (
        SELECT TableId, ColumnName, TypeName, Bytes, [Precision], Scale, Nullable, IdentityColumn FROM @columns
        EXCEPT
        SELECT c.object_id, c.name, TYPE_NAME(c.user_type_id), c.max_length, c.precision, c.scale, c.is_nullable, c.is_identity
        FROM sys.columns c
        WHERE c.is_computed=0 AND c.generated_always_type=0 AND c.default_object_id=0 AND c.rule_object_id=0
            AND (c.is_identity=0 OR EXISTS (
                SELECT 1 FROM sys.identity_columns i WHERE i.object_id=c.object_id AND i.column_id=c.column_id
                    AND i.seed_value=CONVERT(sql_variant, CONVERT(bigint, 1))
                    AND i.increment_value=CONVERT(sql_variant, CONVERT(bigint, 1)) AND i.is_not_for_replication=0))
    ) OR EXISTS (
        SELECT c.object_id, c.name FROM sys.columns c WHERE c.object_id IN (SELECT TableId FROM @columns)
        EXCEPT SELECT TableId, ColumnName FROM @columns
    )
        THROW 51664, 'Existing R04 columns are incompatible.', 1;

    DECLARE @foreignKeys table (TableId int, ConstraintName sysname, ColumnName sysname, TargetId int);
    INSERT @foreignKeys VALUES
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'FK_WarehouseMaterialPhoto_Warehouse', N'WarehouseId', OBJECT_ID(N'inv.Warehouse')),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'FK_WarehouseMaterialPhoto_Sku', N'ProductSkuId', OBJECT_ID(N'prd.ProductSku')),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'FK_WarehouseMaterialPhoto_File', N'FileMasterId', OBJECT_ID(N'doc.FileMaster')),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'FK_MaterialRequestCart_User', N'UserId', OBJECT_ID(N'dbo.AspNetUsers')),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'FK_MaterialRequestCartItem_Cart', N'CartId', OBJECT_ID(N'inv.MaterialRequestCart')),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'FK_MaterialRequestCartItem_Sku', N'ProductSkuId', OBJECT_ID(N'prd.ProductSku')),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'FK_MaterialRequestCartItem_Unit', N'UnitId', OBJECT_ID(N'cmn.Unit'));

    IF EXISTS (
        SELECT TableId, ConstraintName, ColumnName, TargetId FROM @foreignKeys
        EXCEPT
        SELECT f.parent_object_id, f.name, COL_NAME(f.parent_object_id, k.parent_column_id), f.referenced_object_id
        FROM sys.foreign_keys f JOIN sys.foreign_key_columns k ON k.constraint_object_id=f.object_id
        WHERE f.is_disabled=0 AND f.is_not_trusted=0 AND f.is_not_for_replication=0
            AND f.delete_referential_action=0 AND f.update_referential_action=0
            AND COL_NAME(k.referenced_object_id, k.referenced_column_id)=N'Id'
            AND NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns extra WHERE extra.constraint_object_id=f.object_id AND extra.constraint_column_id>1)
    ) OR EXISTS (
        SELECT f.parent_object_id, f.name FROM sys.foreign_keys f WHERE f.parent_object_id IN (SELECT TableId FROM @columns)
        EXCEPT SELECT TableId, ConstraintName FROM @foreignKeys
    )
        THROW 51664, 'Existing R04 foreign keys are incompatible.', 1;

    DECLARE @checks table (TableId int, ConstraintName sysname, Predicate nvarchar(100));
    INSERT @checks VALUES
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'CK_WarehouseMaterialPhoto_Sort', N'SortOrder>0'),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'CK_WarehouseMaterialPhoto_Primary', N'IsPrimary=0ORIsActive=1'),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'CK_MaterialRequestCartItem_Quantity', N'Quantity>0');

    IF EXISTS (
        SELECT TableId, ConstraintName, Predicate FROM @checks
        EXCEPT
        SELECT c.parent_object_id, c.name, REPLACE(TRANSLATE(c.definition, N'[]()' + NCHAR(9) + NCHAR(10) + NCHAR(13), N'       '), N' ', N'')
        FROM sys.check_constraints c WHERE c.is_disabled=0 AND c.is_not_trusted=0 AND c.is_not_for_replication=0
    ) OR EXISTS (
        SELECT c.parent_object_id, c.name FROM sys.check_constraints c WHERE c.parent_object_id IN (SELECT TableId FROM @columns)
        EXCEPT SELECT TableId, ConstraintName FROM @checks
    )
        THROW 51664, 'Existing R04 check constraints are incompatible.', 1;

    DECLARE @indexes table (TableId int, IndexName sysname, IndexType tinyint, UniqueIndex bit,
        PrimaryKey bit, UniqueConstraint bit, KeyColumns nvarchar(200), FilterPredicate nvarchar(100));
    INSERT @indexes VALUES
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'PK_WarehouseMaterialPhoto', 1, 1, 1, 0, N'Id', NULL),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'UQ_WarehouseMaterialPhoto_File', 2, 1, 0, 1, N'FileMasterId', NULL),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'IX_WarehouseMaterialPhoto_Scope', 2, 0, 0, 0, N'WarehouseId,ProductSkuId,IsActive,SortOrder,Id', NULL),
        (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'UX_WarehouseMaterialPhoto_Primary', 2, 1, 0, 0, N'WarehouseId,ProductSkuId', N'IsActive=1ANDIsPrimary=1'),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'PK_MaterialRequestCart', 1, 1, 1, 0, N'Id', NULL),
        (OBJECT_ID(N'inv.MaterialRequestCart'), N'UQ_MaterialRequestCart_User', 2, 1, 0, 1, N'UserId', NULL),
        (OBJECT_ID(N'inv.MaterialRequestCartItem'), N'PK_MaterialRequestCartItem', 1, 1, 1, 0, N'CartId,ProductSkuId', NULL);

    IF EXISTS (
        SELECT TableId, IndexName, IndexType, UniqueIndex, PrimaryKey, UniqueConstraint, KeyColumns, FilterPredicate FROM @indexes
        EXCEPT
        SELECT i.object_id, i.name, i.type, i.is_unique, i.is_primary_key, i.is_unique_constraint, keys.ColumnNames,
            REPLACE(TRANSLATE(i.filter_definition, N'[]()' + NCHAR(9) + NCHAR(10) + NCHAR(13), N'       '), N' ', N'')
        FROM sys.indexes i
        CROSS APPLY (
            SELECT STRING_AGG(CONVERT(nvarchar(max), COL_NAME(k.object_id, k.column_id)), N',')
                WITHIN GROUP (ORDER BY k.key_ordinal) AS ColumnNames
            FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0
        ) keys
        WHERE i.is_disabled=0 AND i.is_hypothetical=0 AND i.ignore_dup_key=0
            AND NOT EXISTS (SELECT 1 FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id
                AND (k.is_descending_key=1 OR k.is_included_column=1))
    ) OR EXISTS (
        SELECT i.object_id, i.name FROM sys.indexes i WHERE i.is_unique=1 AND i.object_id IN (SELECT TableId FROM @columns)
        EXCEPT SELECT TableId, IndexName FROM @indexes
    )
        THROW 51664, 'Existing R04 keys or indexes are incompatible.', 1;

    IF NOT EXISTS(SELECT 1 FROM auth.Permission WHERE PermissionCode=N'Inventory.WarehouseMaterialPhotos.Manage')
        INSERT auth.Permission(ModuleCode,PermissionCode,PermissionName,SortOrder,IsSystemPermission,IsActive,CreatedAt)
        VALUES(N'INVENTORY',N'Inventory.WarehouseMaterialPhotos.Manage',N'倉庫物料照片－維護',6640,1,1,SYSUTCDATETIME());
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
