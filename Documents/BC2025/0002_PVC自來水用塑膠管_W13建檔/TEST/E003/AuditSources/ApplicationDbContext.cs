using GTec.Domain.Identity;
using GTec.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace GTec.Infrastructure.Persistence
{
    public class ApplicationDbContext : IdentityDbContext<User>, IDataProtectionKeyContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<ProductSkuSourceAlias> ProductSkuSourceAliases => Set<ProductSkuSourceAlias>();
        public DbSet<ProductAlias> ProductAliases => Set<ProductAlias>();
        public DbSet<OpeningMaterialDecision> OpeningMaterialDecisions => Set<OpeningMaterialDecision>();

        // Cloud Run 跨版本共用的 ASP.NET Core Data Protection 金鑰。
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

        // --- 1. 組織與權限 (Org & Auth) ---
        public DbSet<UserProfile> UserProfiles { get; set; } = null!;
        public DbSet<Permission> Permissions { get; set; } = null!;
        public DbSet<RolePermission> RolePermissions { get; set; } = null!;
        public DbSet<Employee> Employees { get; set; } = null!;
        public DbSet<Company> Companies { get; set; } = null!;
        public DbSet<Department> Departments { get; set; } = null!;
        public DbSet<Office> Offices { get; set; } = null!;
        public DbSet<OfficeExtension> OfficeExtensions { get; set; } = null!;
        public DbSet<Vendor> Vendors { get; set; } = null!;
        public DbSet<VendorContact> VendorContacts { get; set; } = null!;
        public DbSet<VendorCategory> VendorCategories { get; set; } = null!;

        // --- 1-1. 總務資產 (General Assets) ---
        public DbSet<Asset> Assets { get; set; } = null!;
        public DbSet<AssetMovement> AssetMovements { get; set; } = null!;
        public DbSet<AssetNumberSequence> AssetNumberSequences { get; set; } = null!;
        public DbSet<AssetInventory> AssetInventories { get; set; } = null!;
        public DbSet<AssetInventoryItem> AssetInventoryItems { get; set; } = null!;
        public DbSet<AssetMaintenance> AssetMaintenances { get; set; } = null!;
        public DbSet<AssetLoan> AssetLoans { get; set; } = null!;
        public DbSet<AssetDisposal> AssetDisposals { get; set; } = null!;
        public DbSet<SoftwareLicense> SoftwareLicenses { get; set; } = null!;
        public DbSet<SoftwareAssignment> SoftwareAssignments { get; set; } = null!;
        public DbSet<SoftwareAssetImportBatch> SoftwareAssetImportBatches { get; set; } = null!;
        public DbSet<SoftwareAssetImportRow> SoftwareAssetImportRows { get; set; } = null!;

        // --- 2. 專案管理 (Project) ---
        public DbSet<Project> Projects { get; set; } = null!;
        public DbSet<ProjectUser> ProjectUsers { get; set; } = null!;
        public DbSet<ProjectMember> ProjectMembers { get; set; } = null!;
        public DbSet<ProjectMemberRole> ProjectMemberRoles { get; set; } = null!;
        public DbSet<ProjectMemberRolePermission> ProjectMemberRolePermissions { get; set; } = null!;
        public DbSet<ProjectProgress> ProjectProgresses { get; set; } = null!;
        public DbSet<ProjectContract> ProjectContracts { get; set; } = null!;
        public DbSet<ProjectContractTerm> ProjectContractTerms { get; set; } = null!;
        public DbSet<ProjectContractDocumentStatus> ProjectContractDocumentStatuses { get; set; } = null!;
        public DbSet<ProjectContractChange> ProjectContractChanges { get; set; } = null!;
        public DbSet<ProjectContractBilling> ProjectContractBillings { get; set; } = null!;
        public DbSet<ProjectContractValuation> ProjectContractValuations { get; set; } = null!;
        public DbSet<ProjectContractAttachment> ProjectContractAttachments { get; set; } = null!;
        public DbSet<ProjectContractBillingAttachment> ProjectContractBillingAttachments { get; set; } = null!;
        public DbSet<ProjectContractValuationAttachment> ProjectContractValuationAttachments { get; set; } = null!;
        public DbSet<ProjectProgressLog> ProjectProgressLogs { get; set; } = null!;
        public DbSet<ProjectProgressTemplate> ProjectProgressTemplates { get; set; } = null!;
        public DbSet<ProjectProgressTemplateItem> ProjectProgressTemplateItems { get; set; } = null!;
        public DbSet<ProjectPhoto> ProjectPhotos { get; set; } = null!;
        public DbSet<ProjectPhotoAlbum> ProjectPhotoAlbums { get; set; } = null!;
        public DbSet<ProjectBudget> ProjectBudgets { get; set; } = null!;
        public DbSet<ProjectBudgetItem> ProjectBudgetItems { get; set; } = null!;
        public DbSet<ProjectBidConversion> ProjectBidConversions { get; set; } = null!;
        public DbSet<ProjectWorkflowForm> ProjectWorkflowForms { get; set; } = null!;
        public DbSet<ProjectWorkflowFormAttachment> ProjectWorkflowFormAttachments { get; set; } = null!;
        public DbSet<ProjectBidBoqItem> ProjectBidBoqItems { get; set; } = null!;
        public DbSet<ProjectBidCostItemBoqItem> ProjectBidCostItemBoqItems { get; set; } = null!;

        // --- 2-1. Agent 小工具 / 供應商探索 ---
        public DbSet<VendorDiscoverySearch> VendorDiscoverySearches { get; set; } = null!;
        public DbSet<VendorDiscoveryExecution> VendorDiscoveryExecutions { get; set; } = null!;
        public DbSet<VendorDiscoveryProviderExecution> VendorDiscoveryProviderExecutions { get; set; } = null!;
        public DbSet<VendorDiscoverySpecification> VendorDiscoverySpecifications { get; set; } = null!;
        public DbSet<VendorDiscoveryCandidate> VendorDiscoveryCandidates { get; set; } = null!;
        public DbSet<VendorDiscoveryCandidateSource> VendorDiscoveryCandidateSources { get; set; } = null!;
        public DbSet<VendorDiscoveryCandidateScore> VendorDiscoveryCandidateScores { get; set; } = null!;
        public DbSet<VendorDiscoverySpecificationMatch> VendorDiscoverySpecificationMatches { get; set; } = null!;
        public DbSet<VendorDiscoveryEvidence> VendorDiscoveryEvidence { get; set; } = null!;
        public DbSet<VendorDiscoveryDecisionAudit> VendorDiscoveryDecisionAudits { get; set; } = null!;
        public DbSet<VendorDiscoveryCandidateRegistrySnapshot> VendorDiscoveryCandidateRegistrySnapshots { get; set; } = null!;
        public DbSet<VendorDiscoveryFile> VendorDiscoveryFiles { get; set; } = null!;

        // --- 3. 採購交易 (Procurement Transaction) ---
        public DbSet<PurchaseRequest> PurchaseRequests { get; set; } = null!;
        public DbSet<PurchaseRequestItem> PurchaseRequestItems { get; set; } = null!;
        public DbSet<PurchaseRequestSuggestedVendor> PurchaseRequestSuggestedVendors { get; set; } = null!;
        public DbSet<PurchaseRequestQuotation> PurchaseRequestQuotations { get; set; } = null!;
        public DbSet<PurchaseRequestQuotationItem> PurchaseRequestQuotationItems { get; set; } = null!;
        public DbSet<PurchaseRequestProcurementProposal> PurchaseRequestProcurementProposals { get; set; } = null!;
        public DbSet<PurchaseRequestAttachment> PurchaseRequestAttachments { get; set; } = null!;
        public DbSet<PurchaseOrder> PurchaseOrders { get; set; } = null!;
        public DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; } = null!;
        public DbSet<PurchaseOrderReceipt> PurchaseOrderReceipts { get; set; } = null!;
        public DbSet<PurchaseOrderReceiptItem> PurchaseOrderReceiptItems { get; set; } = null!;
        public DbSet<PurchasePaymentRequest> PurchasePaymentRequests { get; set; } = null!;
        public DbSet<ElectronicPaymentRequest> ElectronicPaymentRequests { get; set; } = null!;
        public DbSet<ElectronicPaymentRequestItem> ElectronicPaymentRequestItems { get; set; } = null!;
        public DbSet<ProcurementCase> ProcurementCases { get; set; } = null!;
        public DbSet<ProcurementInquiry> ProcurementInquiries { get; set; } = null!;
        public DbSet<ProcurementInquiryVendor> ProcurementInquiryVendors { get; set; } = null!;
        public DbSet<ProcurementInquiryItem> ProcurementInquiryItems { get; set; } = null!;
        public DbSet<ProcurementVendorQuotation> ProcurementVendorQuotations { get; set; } = null!;
        public DbSet<ProcurementVendorQuotationItem> ProcurementVendorQuotationItems { get; set; } = null!;
        public DbSet<ProcurementVendorQuotationAttachment> ProcurementVendorQuotationAttachments { get; set; } = null!;
        public DbSet<ProcurementRecommendation> ProcurementRecommendations { get; set; } = null!;
        public DbSet<ProcurementCaseRecommendation> ProcurementCaseRecommendations { get; set; } = null!;
        public DbSet<ProcurementRecommendationItem> ProcurementRecommendationItems { get; set; } = null!;

        // --- 3-1. 品項核心主檔 (Product Core) ---
        public DbSet<ProductType> ProductTypes { get; set; } = null!;
        public DbSet<ProductCategory> ProductCategories { get; set; } = null!;
        public DbSet<ProductBrand> ProductBrands { get; set; } = null!;
        public DbSet<Product> Products { get; set; } = null!;
        public DbSet<ProductSku> ProductSkus { get; set; } = null!;
        public IQueryable<Product> LiveProducts => Products.Where(x => !x.IsDeleted);
        public IQueryable<ProductSku> LiveProductSkus => ProductSkus.Where(x => !x.IsDeleted && !x.Product.IsDeleted);
        public IQueryable<ProductSku> SelectableProductSkus => LiveProductSkus.Where(x => x.IsActive && x.Product.IsActive);
        public DbSet<ProductInternalProfile> ProductInternalProfiles { get; set; } = null!;
        public DbSet<ProductCommerceProfile> ProductCommerceProfiles { get; set; } = null!;
        public DbSet<ProductAttribute> ProductAttributes { get; set; } = null!;
        public DbSet<CategoryAttribute> CategoryAttributes { get; set; } = null!;
        public DbSet<ProductAttributeValue> ProductAttributeValues { get; set; } = null!;
        public DbSet<ProductImage> ProductImages { get; set; } = null!;
        public DbSet<ProductMedia> ProductMedia { get; set; } = null!;
        public DbSet<ProductDocument> ProductDocuments { get; set; } = null!;
        public DbSet<ProductSkuVendor> ProductSkuVendors { get; set; } = null!;
        public DbSet<ProductUnitConversion> ProductUnitConversions { get; set; } = null!;
        public DbSet<ProductSpecPlasticPipe> ProductSpecPlasticPipes { get; set; } = null!;
        public DbSet<ProductSpecMetalPipe> ProductSpecMetalPipes { get; set; } = null!;
        public DbSet<ProductSpecValve> ProductSpecValves { get; set; } = null!;
        public DbSet<ProductSpecFitting> ProductSpecFittings { get; set; } = null!;
        public DbSet<ProductSpecFlange> ProductSpecFlanges { get; set; } = null!;
        public DbSet<ProductSpecElectrical> ProductSpecElectricals { get; set; } = null!;
        public DbSet<ProductSpecFastener> ProductSpecFasteners { get; set; } = null!;
        public DbSet<ProductSpecAuxiliary> ProductSpecAuxiliaries { get; set; } = null!;

        // 636: inventory core; existing product and unit masters are reused.
        public DbSet<Warehouse> Warehouses { get; set; } = null!;
        public DbSet<WarehouseLocation> WarehouseLocations { get; set; } = null!;
        public DbSet<WarehouseBin> WarehouseBins => Set<WarehouseBin>();
        public DbSet<WarehouseBinMovement> WarehouseBinMovements => Set<WarehouseBinMovement>();
        public DbSet<InventoryLot> InventoryLots { get; set; } = null!;
        public DbSet<OpeningBalanceBatch> OpeningBalanceBatches { get; set; } = null!;
        public DbSet<OpeningBalanceItem> OpeningBalanceItems { get; set; } = null!;
        public DbSet<OpeningBalanceAttachment> OpeningBalanceAttachments { get; set; } = null!;
        public DbSet<OpeningBalanceAiAnalysis> OpeningBalanceAiAnalyses { get; set; } = null!;
        public DbSet<InventoryBalance> InventoryBalances { get; set; } = null!;
        public DbSet<InventoryTransaction> InventoryTransactions { get; set; } = null!;

        // 653: capture core is independent of formal receipt batches.
        public DbSet<CaptureSavedFilter> CaptureSavedFilters => Set<CaptureSavedFilter>();
        public DbSet<CaptureDraftRelation> CaptureDraftRelations => Set<CaptureDraftRelation>();
        public DbSet<CaptureOfficeSnapshot> CaptureOfficeSnapshots => Set<CaptureOfficeSnapshot>();
        public DbSet<CaptureImportBatch> CaptureImportBatches => Set<CaptureImportBatch>();
        public DbSet<CaptureImportFile> CaptureImportFiles => Set<CaptureImportFile>();
        public DbSet<CaptureImportPage> CaptureImportPages => Set<CaptureImportPage>();
        public DbSet<CaptureImportRow> CaptureImportRows => Set<CaptureImportRow>();
        public DbSet<CaptureAiGroupingOperation> CaptureAiGroupingOperations => Set<CaptureAiGroupingOperation>();
        public DbSet<CaptureAiGroupingMember> CaptureAiGroupingMembers => Set<CaptureAiGroupingMember>();
        public DbSet<InventoryCaptureAiExecution> InventoryCaptureAiExecutions => Set<InventoryCaptureAiExecution>();
        public DbSet<InventoryCaptureSession> InventoryCaptureSessions => Set<InventoryCaptureSession>();
        public DbSet<InventoryCaptureDraft> InventoryCaptureDrafts => Set<InventoryCaptureDraft>();
        public DbSet<InventoryCapturePhoto> InventoryCapturePhotos => Set<InventoryCapturePhoto>();
        public DbSet<InventoryCaptureLocationCard> InventoryCaptureLocationCards => Set<InventoryCaptureLocationCard>();
        public DbSet<CaptureDraftFormalReceiveLink> CaptureDraftFormalReceiveLinks => Set<CaptureDraftFormalReceiveLink>();

        // --- 6. 文件與檔案管理 (Document & File) ---
        public DbSet<FileMaster> FileMasters { get; set; } = null!;
        public DbSet<ProjectDocumentMaster> ProjectDocumentMasters { get; set; } = null!;
        public DbSet<ProjectDocumentVersion> ProjectDocumentVersions { get; set; } = null!;
        public DbSet<FileDownloadLog> FileDownloadLogs { get; set; } = null!;
        public DbSet<AttachmentExternalShare> AttachmentExternalShares { get; set; } = null!;
        public DbSet<InternalDocumentCategory> InternalDocumentCategories { get; set; } = null!;
        public DbSet<InternalDocumentMaster> InternalDocumentMasters { get; set; } = null!;
        public DbSet<InternalDocumentVersion> InternalDocumentVersions { get; set; } = null!;
        public DbSet<InternalDocumentPermission> InternalDocumentPermissions { get; set; } = null!;

        // --- 6-1. ISO 文件管理 (ISO Document Control) ---
        public DbSet<IsoDocumentCategory> IsoDocumentCategories { get; set; } = null!;
        public DbSet<IsoDocumentMaster> IsoDocumentMasters { get; set; } = null!;
        public DbSet<IsoDocumentVersion> IsoDocumentVersions { get; set; } = null!;
        public DbSet<IsoDocumentDownloadLog> IsoDocumentDownloadLogs { get; set; } = null!;
        public DbSet<IsoDocumentReview> IsoDocumentReviews { get; set; } = null!;

        // --- 6-2. ISO 記錄文件管理 (ISO Record Control) ---
        public DbSet<IsoRecordDocument> IsoRecordDocuments { get; set; } = null!;
        public DbSet<IsoRecordDocumentVersion> IsoRecordDocumentVersions { get; set; } = null!;
        public DbSet<IsoRecordDocumentPermission> IsoRecordDocumentPermissions { get; set; } = null!;
        public DbSet<IsoRecordDocumentDefaultPermission> IsoRecordDocumentDefaultPermissions { get; set; } = null!;
        public DbSet<IsoRecordDocumentDownloadLog> IsoRecordDocumentDownloadLogs { get; set; } = null!;

        // --- 7. 通用與系統 (Common & System) ---
        public DbSet<CodeListTranslation> CodeListTranslations { get; set; } = null!;
        public DbSet<UnitTranslation> UnitTranslations { get; set; } = null!;
        public DbSet<Unit> Units { get; set; } = null!;
        public DbSet<Currency> Currencies { get; set; } = null!;
        public DbSet<NumberingSequence> NumberingSequences { get; set; } = null!;
        public DbSet<DailyNumberingSequence> DailyNumberingSequences { get; set; } = null!;
        public DbSet<StatusLog> StatusLogs { get; set; } = null!;
        public DbSet<AuditLog> AuditLogs { get; set; } = null!;
        public DbSet<UserAccessLog> UserAccessLogs { get; set; } = null!;
        public DbSet<ErrorLog> ErrorLogs { get; set; } = null!;
        public DbSet<CommonCode> CommonCodes { get; set; } = null!;
        public DbSet<SystemSetting> SystemSettings { get; set; } = null!;
        public DbSet<UserUiPreference> UserUiPreferences { get; set; } = null!;
        public DbSet<PwaNotification> PwaNotifications { get; set; } = null!;
        public DbSet<PwaNotificationRecipient> PwaNotificationRecipients { get; set; } = null!;
        public DbSet<PwaPushSubscription> PwaPushSubscriptions { get; set; } = null!;
        public DbSet<PwaWebPushKey> PwaWebPushKeys { get; set; } = null!;
        public DbSet<HomeAnnouncement> HomeAnnouncements { get; set; } = null!;
        public DbSet<HomeQuickLink> HomeQuickLinks { get; set; } = null!;

        public DbSet<OpeningBalanceExcelImport> OpeningBalanceExcelImports { get; set; } = null!;
        public DbSet<OpeningBalanceSourceDocument> OpeningBalanceSourceDocuments => Set<OpeningBalanceSourceDocument>();
        public DbSet<OpeningBalanceSourceRow> OpeningBalanceSourceRows => Set<OpeningBalanceSourceRow>();
        public DbSet<OpeningBalanceImage> OpeningBalanceImages { get; set; } = null!;
        public DbSet<OpeningBalanceImageCandidate> OpeningBalanceImageCandidates { get; set; } = null!;

        private void GuardInventoryHistory()
        {
            ChangeTracker.DetectChanges();
            if (ChangeTracker.Entries<WarehouseBin>().Any(x => x.State == EntityState.Deleted))
                throw new InvalidOperationException("Warehouse bins cannot be deleted; retire them instead.");
            if (ChangeTracker.Entries<WarehouseBin>().Any(x => x.State == EntityState.Modified && x.Property(b => b.BinCode).IsModified))
                throw new InvalidOperationException("A warehouse bin code is permanent and cannot be changed.");
            if (ChangeTracker.Entries<WarehouseBinMovement>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Warehouse bin movement history is append-only.");
            if (ChangeTracker.Entries<InventoryTransaction>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Inventory transactions are immutable; append a reversal or adjustment.");
            if (ChangeTracker.Entries<OpeningBalanceItem>().Any(x =>
                x.State is EntityState.Modified or EntityState.Deleted && x.OriginalValues.GetValue<string>("Status") == "Posted"))
                throw new InvalidOperationException("Posted opening items are immutable.");
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            GuardInventoryHistory();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            GuardInventoryHistory();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        internal static string TranslateLookupText(string value, string from, string to) => throw new NotSupportedException();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.HasDbFunction(() => TranslateLookupText("", "", "")).HasName("TRANSLATE").IsBuiltIn();

            // 自動載入所有 Configuration (包含 material 相關的 14 個設定檔)
            builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }
    }
}
