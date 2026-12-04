SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'prd.Product', N'U') IS NULL OR OBJECT_ID(N'prd.ProductSku', N'U') IS NULL
        THROW 66401, 'R29 requires prd.Product and prd.ProductSku.', 1;

    DECLARE @table sysname, @qualified nvarchar(260), @sql nvarchar(max), @object int;
    DECLARE targets CURSOR LOCAL FAST_FORWARD FOR
        SELECT name FROM (VALUES (N'Product'), (N'ProductSku')) AS t(name);
    OPEN targets;
    FETCH NEXT FROM targets INTO @table;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @qualified = N'[prd].' + QUOTENAME(@table);
        SET @object = OBJECT_ID(@qualified);
        IF COL_LENGTH(@qualified, 'IsDeleted') IS NULL
        BEGIN
            SET @sql = N'ALTER TABLE ' + @qualified + N' ADD IsDeleted bit NOT NULL CONSTRAINT '
                       + QUOTENAME(N'DF_' + @table + N'_IsDeleted') + N' DEFAULT (0) WITH VALUES;';
            EXEC sys.sp_executesql @sql;
        END;
        IF COL_LENGTH(@qualified, 'DeletedAt') IS NULL
            EXEC(N'ALTER TABLE ' + @qualified + N' ADD DeletedAt datetime2(7) NULL;');
        IF COL_LENGTH(@qualified, 'DeletedBy') IS NULL
            EXEC(N'ALTER TABLE ' + @qualified + N' ADD DeletedBy nvarchar(450) NULL;');

        IF (SELECT COUNT(*) FROM sys.columns c LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
            WHERE c.object_id = @object AND c.is_computed = 0 AND c.user_type_id = c.system_type_id
              AND ((c.name = 'IsDeleted' AND TYPE_NAME(c.user_type_id) = 'bit' AND c.is_nullable = 0
                    AND REPLACE(REPLACE(REPLACE(d.definition,'(',''),')',''),' ','') = '0')
                OR (c.name = 'DeletedAt' AND TYPE_NAME(c.user_type_id) = 'datetime2' AND c.scale = 7 AND c.is_nullable = 1)
                OR (c.name = 'DeletedBy' AND TYPE_NAME(c.user_type_id) = 'nvarchar' AND c.max_length = 900 AND c.is_nullable = 1))) <> 3
            THROW 66402, 'R29 soft-delete columns have incompatible types, nullability or default.', 1;

        DECLARE @check sysname = N'CK_' + @table + N'_SoftDeleteState';
        DECLARE @state nvarchar(300) = N'IsDeleted=0 AND DeletedAt IS NULL AND DeletedBy IS NULL OR IsDeleted=1 AND DeletedAt IS NOT NULL AND DeletedBy IS NOT NULL';
        IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id = @object AND name = @check)
        BEGIN
            SET @sql = N'ALTER TABLE ' + @qualified + N' WITH CHECK ADD CONSTRAINT ' + QUOTENAME(@check) + N' CHECK (' + @state + N');';
            EXEC sys.sp_executesql @sql;
        END;
        IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id = @object AND name = @check
            AND is_disabled = 0 AND is_not_trusted = 0 AND is_not_for_replication = 0
            AND REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(definition,'[',''),']',''),'(',''),')',''),' ','')
                  = REPLACE(@state,' ',''))
            THROW 66403, 'R29 soft-delete CHECK is incompatible, disabled or untrusted.', 1;

        DECLARE @index sysname = N'IX_' + @table + N'_SoftDelete';
        DECLARE @key sysname = CASE @table WHEN N'Product' THEN N'DeletedAt' ELSE N'ProductId' END;
        IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id = @object AND name = @index)
        BEGIN
            SET @sql = N'CREATE INDEX ' + QUOTENAME(@index) + N' ON ' + @qualified + N' (IsDeleted, ' + QUOTENAME(@key) + N', Id);';
            EXEC sys.sp_executesql @sql;
        END;
        IF NOT EXISTS(SELECT 1 FROM sys.indexes i WHERE i.object_id = @object AND i.name = @index
            AND i.type = 2 AND i.is_unique = 0 AND i.is_disabled = 0 AND i.has_filter = 0
            AND (SELECT COUNT(*) FROM sys.index_columns c WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND c.key_ordinal > 0) = 3
            AND (SELECT COUNT(*) FROM sys.index_columns c WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND c.is_descending_key = 0
                AND ((c.key_ordinal = 1 AND COL_NAME(c.object_id,c.column_id) = 'IsDeleted')
                  OR (c.key_ordinal = 2 AND COL_NAME(c.object_id,c.column_id) = @key)
                  OR (c.key_ordinal = 3 AND COL_NAME(c.object_id,c.column_id) = 'Id'))) = 3)
            THROW 66404, 'R29 soft-delete index has incompatible keys or state.', 1;

        FETCH NEXT FROM targets INTO @table;
    END;
    CLOSE targets;
    DEALLOCATE targets;

    EXEC(N'IF EXISTS(SELECT 1 FROM prd.ProductSku s JOIN prd.Product p ON p.Id=s.ProductId
          WHERE s.IsDeleted <> p.IsDeleted OR s.DeletedAt <> p.DeletedAt OR s.DeletedBy <> p.DeletedBy)
          THROW 66405, ''Product and SKU delete state is inconsistent.'', 1;');
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK;
    THROW;
END CATCH;
