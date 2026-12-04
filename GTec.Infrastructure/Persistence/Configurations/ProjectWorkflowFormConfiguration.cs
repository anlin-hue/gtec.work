using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectWorkflowFormConfiguration : IEntityTypeConfiguration<ProjectWorkflowForm>
    {
        public void Configure(EntityTypeBuilder<ProjectWorkflowForm> builder)
        {
            builder.ToTable("ProjectWorkflowForm", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.FormTypeCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.FormNo).IsRequired().HasMaxLength(80);
            builder.Property(x => x.IsCurrent).HasDefaultValue(true);
            builder.Property(x => x.ReferencedQuotationAuthorizationFormId).HasColumnType("int");
            builder.Property(x => x.ReferencedBidCostAnalysisFormId).HasColumnType("int");
            builder.Property(x => x.StatusCode).IsRequired().HasMaxLength(30).HasDefaultValue("DRAFT");
            builder.Property(x => x.ProjectNoSnapshot).HasMaxLength(50);
            builder.Property(x => x.ProjectNameSnapshot).HasMaxLength(255);
            builder.Property(x => x.TenderAgencySnapshot).HasMaxLength(200);
            builder.Property(x => x.BidAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.EstimatedCostAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.QuotationAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.EstimatedGrossProfitAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.EstimatedGrossMarginRate).HasColumnType("decimal(9,4)");
            builder.Property(x => x.BidResultCode).HasMaxLength(50);
            builder.Property(x => x.AwardVendorName).HasMaxLength(200);
            builder.Property(x => x.AwardAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.ResultReason).HasMaxLength(1000);
            builder.Property(x => x.AddressSnapshot).HasMaxLength(500);
            builder.Property(x => x.Notes).HasMaxLength(2000);
            builder.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)");
            builder.Property(x => x.VoidReason).HasMaxLength(1000);
            builder.Property(x => x.VoidType).HasMaxLength(30);
            builder.Property(x => x.VersionSource).HasMaxLength(30);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.IsActive).HasDefaultValue(true);

            builder.HasIndex(x => x.FormNo).IsUnique().HasDatabaseName("UX_ProjectWorkflowForm_FormNo");
            builder.HasIndex(x => new { x.ProjectId, x.FormTypeCode, x.VersionNo }).IsUnique().HasDatabaseName("UX_ProjectWorkflowForm_Project_Type_Version");
            builder.HasIndex(x => new { x.ProjectId, x.FormTypeCode, x.StatusCode }).HasDatabaseName("IX_ProjectWorkflowForm_Project_Type_Status");
            builder.HasIndex(x => new { x.ProjectId, x.FormTypeCode, x.IsCurrent }).HasDatabaseName("IX_ProjectWorkflowForm_Project_Type_Current");
            builder.HasIndex(x => x.ReferencedQuotationAuthorizationFormId).HasDatabaseName("IX_ProjectWorkflowForm_ReferencedQuotationAuthorization");
            builder.HasIndex(x => x.ReferencedBidCostAnalysisFormId).HasDatabaseName("IX_ProjectWorkflowForm_ReferencedBidCostAnalysis");
            builder.HasIndex(x => x.PreviousVersionId).HasDatabaseName("IX_ProjectWorkflowForm_PreviousVersion");
            builder.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
