-- INSTALL / UPGRADE. Run only on the explicitly selected and backed-up Procurix database.
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'prd.ProductMedia', N'U') IS NULL
        OR OBJECT_ID(N'prd.ProductSkuPhoto', N'U') IS NULL
        OR OBJECT_ID(N'inv.WarehouseMaterialPhoto', N'U') IS NULL
        THROW 50000, 'Capture photo prerequisite tables are missing.', 1;

    IF COL_LENGTH(N'prd.ProductMedia', N'CaptureUploadId') IS NULL
        ALTER TABLE prd.ProductMedia ADD CaptureUploadId uniqueidentifier NULL;
    IF COL_LENGTH(N'prd.ProductSkuPhoto', N'CaptureUploadId') IS NULL
        ALTER TABLE prd.ProductSkuPhoto ADD CaptureUploadId uniqueidentifier NULL;
    IF COL_LENGTH(N'inv.WarehouseMaterialPhoto', N'CaptureUploadId') IS NULL
        ALTER TABLE inv.WarehouseMaterialPhoto ADD CaptureUploadId uniqueidentifier NULL;
    IF COL_LENGTH(N'inv.WarehouseMaterialPhoto', N'Caption') IS NULL
        ALTER TABLE inv.WarehouseMaterialPhoto ADD Caption nvarchar(200) NULL;

    IF EXISTS (
        SELECT 1
        FROM (VALUES
            (OBJECT_ID(N'prd.ProductMedia'), N'CaptureUploadId', TYPE_ID(N'uniqueidentifier'), 16),
            (OBJECT_ID(N'prd.ProductSkuPhoto'), N'CaptureUploadId', TYPE_ID(N'uniqueidentifier'), 16),
            (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'CaptureUploadId', TYPE_ID(N'uniqueidentifier'), 16),
            (OBJECT_ID(N'inv.WarehouseMaterialPhoto'), N'Caption', TYPE_ID(N'nvarchar'), 400)
        ) AS expected(ObjectId, ColumnName, TypeId, ByteLength)
        LEFT JOIN sys.columns AS c ON c.object_id = expected.ObjectId AND c.name = expected.ColumnName
        WHERE c.column_id IS NULL OR c.user_type_id <> expected.TypeId
            OR c.max_length <> expected.ByteLength OR c.is_nullable <> 1
    )
        THROW 50001, 'Existing Capture photo columns have incompatible definitions.', 1;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'prd.ProductMedia') AND name = N'UX_ProductMedia_CaptureUpload')
        EXEC(N'CREATE UNIQUE INDEX UX_ProductMedia_CaptureUpload ON prd.ProductMedia(ProductId, CaptureUploadId) WHERE CaptureUploadId IS NOT NULL');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'prd.ProductSkuPhoto') AND name = N'UX_ProductSkuPhoto_CaptureUpload')
        EXEC(N'CREATE UNIQUE INDEX UX_ProductSkuPhoto_CaptureUpload ON prd.ProductSkuPhoto(ProductSkuId, CaptureUploadId) WHERE CaptureUploadId IS NOT NULL');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'inv.WarehouseMaterialPhoto') AND name = N'UX_WarehouseMaterialPhoto_CaptureUpload')
        EXEC(N'CREATE UNIQUE INDEX UX_WarehouseMaterialPhoto_CaptureUpload ON inv.WarehouseMaterialPhoto(WarehouseId, ProductSkuId, CaptureUploadId) WHERE CaptureUploadId IS NOT NULL');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
