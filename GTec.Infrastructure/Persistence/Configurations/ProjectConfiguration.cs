using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectConfiguration : IEntityTypeConfiguration<Project>
    {
        public void Configure(EntityTypeBuilder<Project> builder)
        {
            builder.ToTable("Project", "prj", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_Project_ProjectNo_Format", "LEN(LTRIM(RTRIM([ProjectNo]))) = 6 AND [ProjectNo] NOT LIKE '%[^0-9A-Za-z]%' AND SUBSTRING([ProjectNo], 1, 2) NOT LIKE '%[^0-9]%'");
                tableBuilder.HasCheckConstraint("CK_Project_Year_FromProjectNo", "[Year] = CONCAT('20', SUBSTRING([ProjectNo], 1, 2))");
                tableBuilder.HasCheckConstraint("CK_Project_BidAmount_Range", "[BidAmount] IS NULL OR [BidAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_Project_BudgetAmount_Range", "[BudgetAmount] IS NULL OR [BudgetAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_Project_ContractAmountOrig_Range", "[ContractAmountOrig] IS NULL OR [ContractAmountOrig] >= 0");
                tableBuilder.HasCheckConstraint("CK_Project_ContractAmountLocal_Range", "[ContractAmountLocal] IS NULL OR [ContractAmountLocal] >= 0");
                tableBuilder.HasCheckConstraint("CK_Project_ExchangeRate_Range", "[ExchangeRate] IS NULL OR [ExchangeRate] > 0");
                tableBuilder.HasCheckConstraint("CK_Project_ProgressPercent_Range", "[ProgressPercent] IS NULL OR ([ProgressPercent] >= 0 AND [ProgressPercent] <= 100)");
                tableBuilder.HasCheckConstraint("CK_Project_DurationDays_Range", "[DurationDays] IS NULL OR [DurationDays] >= 0");
                tableBuilder.HasCheckConstraint("CK_Project_BidDate_BidDueDate", "[BidDate] IS NULL OR [BidDueDate] IS NULL OR [BidDate] <= [BidDueDate]");
                tableBuilder.HasCheckConstraint("CK_Project_BidDate_BidOpeningDate", "[BidDate] IS NULL OR [BidOpeningDate] IS NULL OR [BidDate] <= [BidOpeningDate]");
                tableBuilder.HasCheckConstraint("CK_Project_StartDate_EndDate", "[StartDate] IS NULL OR [EndDate] IS NULL OR [StartDate] <= [EndDate]");
                tableBuilder.HasCheckConstraint("CK_Project_StartDate_ActualCompletionDate", "[StartDate] IS NULL OR [ActualCompletionDate] IS NULL OR [StartDate] <= [ActualCompletionDate]");
                tableBuilder.HasCheckConstraint("CK_Project_ContractStartDate_ContractEndDate", "[ContractStartDate] IS NULL OR [ContractEndDate] IS NULL OR [ContractStartDate] <= [ContractEndDate]");
                tableBuilder.HasCheckConstraint("CK_Project_WarrantyStartDate_WarrantyEndDate", "[WarrantyStartDate] IS NULL OR [WarrantyEndDate] IS NULL OR [WarrantyStartDate] <= [WarrantyEndDate]");
                tableBuilder.HasCheckConstraint("CK_Project_ActualCompletionDate_AcceptanceDate", "[ActualCompletionDate] IS NULL OR [AcceptanceDate] IS NULL OR [ActualCompletionDate] <= [AcceptanceDate]");
                tableBuilder.HasCheckConstraint("CK_Project_AcceptanceDate_CloseDate", "[AcceptanceDate] IS NULL OR [CloseDate] IS NULL OR [AcceptanceDate] <= [CloseDate]");
            });
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Id).ValueGeneratedOnAdd();
            builder.Property(p => p.ProjectNo).IsRequired().HasColumnType("nvarchar(6)");
            builder.HasIndex(p => p.ProjectNo).IsUnique();
            builder.Property(p => p.ProjectNameCN).IsRequired().HasMaxLength(255);
            builder.Property(p => p.ProjectNameEN).HasMaxLength(255);
            builder.Property(p => p.ProjectDescription).HasColumnType("nvarchar(max)");
            builder.Property(p => p.CoverProjectPhotoId).HasColumnType("int");
            builder.Property(p => p.ProjectStageCode).IsRequired().HasMaxLength(50).HasDefaultValue("EXECUTING");
            builder.Property(p => p.BidNo).HasMaxLength(50);
            builder.Property(p => p.BidName).HasMaxLength(500);
            builder.Property(p => p.QuotationAuthorizationStatusCode).IsRequired().HasMaxLength(20).HasDefaultValue("DRAFT");
            builder.Property(p => p.SelectedQuotationAuthorizationFormId).HasColumnType("int");
            builder.Property(p => p.TenderAgency).HasMaxLength(200);
            builder.Property(p => p.BidDate).HasColumnType("date");
            builder.Property(p => p.BidDueDate).HasColumnType("date");
            builder.Property(p => p.BidOpeningDate).HasColumnType("date");
            builder.Property(p => p.BidAmount).HasColumnType("decimal(18,2)");
            builder.Property(p => p.BidResultCode).HasMaxLength(50);
            builder.Property(p => p.LostReason).HasMaxLength(1000);
            builder.Property(p => p.OwnerID).HasColumnType("bigint");
            builder.Property(p => p.OrdererID).HasColumnType("bigint");
            builder.Property(p => p.ProjectManagerID).HasColumnType("bigint");
            builder.Property(p => p.SiteManagerID).HasColumnType("bigint");
            builder.Property(p => p.ProjectAssistantID).HasColumnType("bigint");
            builder.Property(p => p.ProjectEngineerID).HasColumnType("bigint");
            builder.Property(p => p.DepartmentID).HasMaxLength(50);
            builder.Property(p => p.ProjectTypeID).HasColumnType("int");
            builder.Property(p => p.ProjectStatusID).HasColumnType("int");
            builder.Property(p => p.RecognitionMethodID).HasColumnType("int");
            builder.Property(p => p.Capacity).HasMaxLength(50);
            builder.Property(p => p.CapacityUnit).HasMaxLength(50);
            builder.Property(p => p.City).HasMaxLength(50);
            builder.Property(p => p.District).HasMaxLength(50);
            builder.Property(p => p.Country).HasMaxLength(50);
            builder.Property(p => p.Address).HasMaxLength(500);
            builder.Property(p => p.Latitude).HasColumnType("float");
            builder.Property(p => p.Longitude).HasColumnType("float");
            builder.Property(p => p.StartDate).HasColumnType("date");
            builder.Property(p => p.EndDate).HasColumnType("date");
            builder.Property(p => p.ContractStartDate).HasColumnType("date");
            builder.Property(p => p.ContractEndDate).HasColumnType("date");
            builder.Property(p => p.WarrantyStartDate).HasColumnType("date");
            builder.Property(p => p.WarrantyEndDate).HasColumnType("date");
            builder.Property(p => p.AwardDate).HasColumnType("date");
            builder.Property(p => p.KickoffDate).HasColumnType("date");
            builder.Property(p => p.ActualCompletionDate).HasColumnType("date");
            builder.Property(p => p.AcceptanceDate).HasColumnType("date");
            builder.Property(p => p.CloseDate).HasColumnType("date");
            builder.Property(p => p.LatestRevisionDate).HasColumnType("date");
            builder.Property(p => p.DurationDays).HasColumnType("int");
            builder.Property(p => p.BudgetAmount).HasColumnType("decimal(18,2)");
            builder.Property(p => p.ContractAmountOrig).HasColumnType("decimal(18,2)");
            builder.Property(p => p.ContractAmountLocal).HasColumnType("decimal(18,2)");
            builder.Property(p => p.OriginalCurrencyID).HasColumnType("int");
            builder.Property(p => p.ExchangeRate).HasColumnType("decimal(18,8)").HasDefaultValue(1.0m);
            builder.Property(p => p.GrossMarginRate).HasColumnType("decimal(9,4)");
            builder.Property(p => p.ProgressPercent).HasColumnType("decimal(9,4)");
            builder.Property(p => p.ProjectItemSummary).HasMaxLength(500);
            builder.Property(p => p.IssueSummary).HasMaxLength(1000);
            builder.Property(p => p.HasTempPower).HasDefaultValue(false);
            builder.Property(p => p.HasTempWater).HasDefaultValue(false);
            builder.Property(p => p.HasInsurance).HasDefaultValue(false);
            builder.Property(p => p.HasConstPermit).HasDefaultValue(false);
            builder.Property(p => p.Year).IsRequired().HasMaxLength(5);
            builder.Property(p => p.IsActive).HasDefaultValue(true);
            builder.Property(p => p.CreatedBy).HasColumnType("bigint");
            builder.Property(p => p.CreatedDate).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(p => p.LastModifiedBy).HasColumnType("bigint");
            builder.Property(p => p.LastModifiedDate).IsRequired(false);

            builder.HasOne(p => p.CoverProjectPhoto)
                .WithMany()
                .HasForeignKey(p => p.CoverProjectPhotoId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne<CommonCode>()
                .WithMany()
                .HasForeignKey(p => p.ProjectTypeID)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<CommonCode>()
                .WithMany()
                .HasForeignKey(p => p.ProjectStatusID)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<CommonCode>()
                .WithMany()
                .HasForeignKey(p => p.RecognitionMethodID)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Currency>()
                .WithMany()
                .HasForeignKey(p => p.OriginalCurrencyID)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}

