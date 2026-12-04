/* 662 R05: SKU photo metadata only. No file bytes, seeds or EF migration.
   Apply to the intended database explicitly before deploying R05. */
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0 THROW 51605, 'R05 requires its own transaction.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'prd.ProductSku', N'U') IS NULL OR OBJECT_ID(N'doc.FileMaster', N'U') IS NULL
        THROW 51605, 'Required ProductSku/FileMaster schema is missing.', 1;
    IF OBJECT_ID(N'prd.ProductSkuPhoto', N'U') IS NULL
    BEGIN
        CREATE TABLE prd.ProductSkuPhoto (
            Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductSkuPhoto PRIMARY KEY,
            ProductSkuId int NOT NULL,
            FileMasterId int NOT NULL,
            PhotoType nvarchar(20) NULL,
            Caption nvarchar(500) NULL,
            IsPrimary bit NOT NULL CONSTRAINT DF_ProductSkuPhoto_IsPrimary DEFAULT(0),
            SortOrder int NOT NULL CONSTRAINT DF_ProductSkuPhoto_SortOrder DEFAULT(0),
            IsActive bit NOT NULL CONSTRAINT DF_ProductSkuPhoto_IsActive DEFAULT(1),
            CreatedAt datetime2 NOT NULL CONSTRAINT DF_ProductSkuPhoto_CreatedAt DEFAULT(SYSUTCDATETIME()),
            CreatedBy nvarchar(450) NULL,
            UpdatedAt datetime2 NULL,
            UpdatedBy nvarchar(450) NULL,
            RowVersion rowversion NOT NULL
        );
    END;
    IF COL_LENGTH(N'prd.ProductSkuPhoto', N'RowVersion') IS NULL
        THROW 51605, 'Existing ProductSkuPhoto schema is incompatible; review before applying.', 1;
    IF OBJECT_ID(N'prd.FK_ProductSkuPhoto_ProductSku', N'F') IS NULL
        ALTER TABLE prd.ProductSkuPhoto WITH CHECK ADD CONSTRAINT FK_ProductSkuPhoto_ProductSku
            FOREIGN KEY(ProductSkuId) REFERENCES prd.ProductSku(Id);
    IF OBJECT_ID(N'prd.FK_ProductSkuPhoto_FileMaster', N'F') IS NULL
        ALTER TABLE prd.ProductSkuPhoto WITH CHECK ADD CONSTRAINT FK_ProductSkuPhoto_FileMaster
            FOREIGN KEY(FileMasterId) REFERENCES doc.FileMaster(Id);
    IF OBJECT_ID(N'prd.CK_ProductSkuPhoto_PhotoType', N'C') IS NULL
        ALTER TABLE prd.ProductSkuPhoto WITH CHECK ADD CONSTRAINT CK_ProductSkuPhoto_PhotoType
            CHECK(PhotoType IS NULL OR PhotoType IN (N'Front',N'Side',N'Back',N'Connector',N'Nameplate',N'Packaging',N'Other'));
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'prd.ProductSkuPhoto') AND name=N'UX_ProductSkuPhoto_ActivePrimary')
        CREATE UNIQUE INDEX UX_ProductSkuPhoto_ActivePrimary ON prd.ProductSkuPhoto(ProductSkuId)
            WHERE IsActive=1 AND IsPrimary=1;
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'prd.ProductSkuPhoto') AND name=N'IX_ProductSkuPhoto_Read')
        CREATE INDEX IX_ProductSkuPhoto_Read ON prd.ProductSkuPhoto(ProductSkuId,SortOrder,Id)
            INCLUDE(IsActive,IsPrimary,FileMasterId,PhotoType,Caption);
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'prd.ProductSkuPhoto') AND name=N'IX_ProductSkuPhoto_FileMasterId')
        CREATE INDEX IX_ProductSkuPhoto_FileMasterId ON prd.ProductSkuPhoto(FileMasterId);
    EXEC sys.sp_executesql N'CREATE OR ALTER TRIGGER prd.TR_ProductSkuPhoto_ActiveLimit
        ON prd.ProductSkuPhoto AFTER INSERT, UPDATE AS
        BEGIN
            SET NOCOUNT ON;
            -- Serialize active-set validation per SKU, including multi-row writes.
            DECLARE @locked int;
            SELECT @locked=s.Id FROM prd.ProductSku s WITH(UPDLOCK,HOLDLOCK)
              WHERE s.Id IN (SELECT ProductSkuId FROM inserted UNION SELECT ProductSkuId FROM deleted)
              ORDER BY s.Id;
            IF EXISTS(SELECT p.ProductSkuId FROM prd.ProductSkuPhoto p WITH(UPDLOCK,HOLDLOCK)
              WHERE p.IsActive=1 AND p.ProductSkuId IN (SELECT ProductSkuId FROM inserted)
              GROUP BY p.ProductSkuId HAVING COUNT_BIG(*)>5)
                THROW 51605, ''A SKU may have at most five active photos.'', 1;
        END';
    IF EXISTS(SELECT ProductSkuId FROM prd.ProductSkuPhoto WHERE IsActive=1 GROUP BY ProductSkuId HAVING COUNT_BIG(*)>5)
        THROW 51605, 'Existing SKU photo active limit is invalid.', 1;
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
