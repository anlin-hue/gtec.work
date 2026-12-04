using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class VendorDiscoverySearchConfiguration : IEntityTypeConfiguration<VendorDiscoverySearch>
{
    public void Configure(EntityTypeBuilder<VendorDiscoverySearch> b)
    {
        b.ToTable("VendorSearch", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.SearchNo).IsRequired().HasMaxLength(20); b.HasIndex(x => x.SearchNo).IsUnique();
        b.Property(x => x.RequirementName).IsRequired().HasMaxLength(200);
        b.Property(x => x.CostCategory).HasMaxLength(100); b.Property(x => x.RequirementDescription).HasMaxLength(4000);
        b.Property(x => x.Quantity).HasPrecision(18, 4); b.Property(x => x.ServiceArea).HasMaxLength(300);
        b.Property(x => x.PreferredBrands).HasMaxLength(1000); b.Property(x => x.ExclusionConditions).HasMaxLength(2000);
        b.Property(x => x.Status).IsRequired().HasMaxLength(30); b.Property(x => x.CurrentStage).IsRequired().HasMaxLength(50);
        b.Property(x => x.FailureMessage).HasMaxLength(2000); b.Property(x => x.NaturalLanguageInput).HasColumnType("nvarchar(max)");
        b.Property(x => x.SettingsSnapshotJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ParserResultJson).HasColumnType("nvarchar(max)"); b.Property(x => x.ConfirmedSpecificationJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.DeepSeekModel).IsRequired().HasMaxLength(100); b.Property(x => x.PromptVersion).IsRequired().HasMaxLength(40);
        b.Property(x => x.SystemPromptVersion).IsRequired().HasMaxLength(40); b.Property(x => x.TotalApiCost).HasPrecision(18, 4);
        b.Property(x => x.CreatedById).IsRequired().HasMaxLength(450); b.Property(x => x.CreatedByName).IsRequired().HasMaxLength(200);
        b.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<VendorDiscoverySearch>().WithMany().HasForeignKey(x => x.ParentSearchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CurrentExecution).WithMany().HasForeignKey(x => x.CurrentExecutionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CreatedById, x.CreatedAt }); b.HasIndex(x => new { x.Status, x.LastHeartbeatAt });
        b.HasIndex(x => x.CreatedByTutorialSessionId).HasDatabaseName("IX_agv_VendorSearch_CreatedByTutorialSessionId");
    }
}

public sealed class VendorDiscoveryExecutionConfiguration : IEntityTypeConfiguration<VendorDiscoveryExecution>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryExecution> b)
    {
        b.ToTable("VendorSearchExecution", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Status).IsRequired().HasMaxLength(30); b.Property(x => x.CurrentStage).IsRequired().HasMaxLength(50);
        b.Property(x => x.FailureMessage).HasMaxLength(2000); b.Property(x => x.SearchSnapshotJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.SettingsSnapshotJson).HasColumnType("nvarchar(max)"); b.Property(x => x.DeepSeekModel).IsRequired().HasMaxLength(100);
        b.Property(x => x.Provider).IsRequired().HasMaxLength(50); b.Property(x => x.ResponseContentType).HasMaxLength(200);
        b.Property(x => x.RawResponse).HasColumnType("nvarchar(max)"); b.Property(x => x.ParserStatus).IsRequired().HasMaxLength(30); b.Property(x => x.ParserError).HasMaxLength(2000); b.Property(x => x.ResponseReceivedAt).HasPrecision(3);
        b.Property(x => x.PromptVersion).IsRequired().HasMaxLength(40); b.Property(x => x.SystemPromptVersion).IsRequired().HasMaxLength(40);
        b.Property(x => x.TotalApiCost).HasPrecision(18, 4); b.Property(x => x.CreatedById).IsRequired().HasMaxLength(450); b.Property(x => x.CreatedByName).IsRequired().HasMaxLength(200);
        b.HasOne(x => x.Search).WithMany(x => x.Executions).HasForeignKey(x => x.SearchId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SearchId, x.SequenceNo }).IsUnique(); b.HasIndex(x => new { x.Status, x.LastHeartbeatAt });
        b.HasIndex(x => x.SearchId).HasDatabaseName("UX_agv_Execution_OneAnalyzingPerSearch").IsUnique().HasFilter("[Status] = N'Analyzing'");
    }
}


public sealed class VendorDiscoveryProviderExecutionConfiguration : IEntityTypeConfiguration<VendorDiscoveryProviderExecution>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryProviderExecution> b)
    {
        b.ToTable("VendorSearchProviderExecution", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.SourceCode).IsRequired().HasMaxLength(50); b.Property(x => x.SourceName).IsRequired().HasMaxLength(200);
        b.Property(x => x.Adapter).IsRequired().HasMaxLength(100); b.Property(x => x.Status).IsRequired().HasMaxLength(30); b.Property(x => x.Message).HasMaxLength(2000);
        b.Property(x => x.AiProvider).HasMaxLength(50); b.Property(x => x.AiModel).HasMaxLength(100);
        b.HasOne(x => x.Execution).WithMany(x => x.ProviderExecutions).HasForeignKey(x => x.ExecutionId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.ExecutionId, x.SourceCode }); b.HasIndex(x => new { x.Status, x.CompletedAt });
    }
}

public sealed class VendorDiscoverySpecificationConfiguration : IEntityTypeConfiguration<VendorDiscoverySpecification>
{
    public void Configure(EntityTypeBuilder<VendorDiscoverySpecification> b)
    {
        b.ToTable("VendorSearchSpecification", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Specification).IsRequired().HasMaxLength(1000); b.Property(x => x.Type).IsRequired().HasMaxLength(20);
        b.HasOne(x => x.Search).WithMany(x => x.Specifications).HasForeignKey(x => x.SearchId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Execution).WithMany(x => x.Specifications).HasForeignKey(x => x.ExecutionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SearchId, x.ExecutionId, x.SortOrder });
    }
}

public sealed class VendorDiscoveryCandidateConfiguration : IEntityTypeConfiguration<VendorDiscoveryCandidate>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryCandidate> b)
    {
        b.ToTable("VendorSearchCandidate", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.SourceType).IsRequired().HasMaxLength(20); b.Property(x => x.AgentOriginalName).IsRequired().HasMaxLength(300);
        b.Property(x => x.ShortName).HasMaxLength(100); b.Property(x => x.FullName).HasMaxLength(300); b.Property(x => x.TaxId).HasMaxLength(50);
        b.Property(x => x.Website).HasMaxLength(1000); b.Property(x => x.WebsiteDomain).HasMaxLength(300); b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.Phone).HasMaxLength(100); b.Property(x => x.Email).HasMaxLength(200); b.Property(x => x.MainProductsServices).HasMaxLength(2000);
        b.Property(x => x.RegistrationStatus).HasMaxLength(100); b.Property(x => x.RegistrationSourceType).HasMaxLength(100);
        b.Property(x => x.RegistrationSourceUrl).HasMaxLength(1000); b.Property(x => x.QualificationStatus).HasMaxLength(100);
        b.Property(x => x.AgentReason).HasMaxLength(4000); b.Property(x => x.ResultSection).IsRequired().HasMaxLength(30);
        b.Property(x => x.DecisionStatus).IsRequired().HasMaxLength(20); b.Property(x => x.DecisionNote).HasMaxLength(2000);
        b.Property(x => x.ConvertedVendorCode).HasMaxLength(50);
        b.HasOne(x => x.Search).WithMany(x => x.Candidates).HasForeignKey(x => x.SearchId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Execution).WithMany(x => x.Candidates).HasForeignKey(x => x.ExecutionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Vendor>().WithMany().HasForeignKey(x => x.ConvertedVendorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SearchId, x.ExecutionId, x.ResultSection, x.Rank });
    }
}


public sealed class VendorDiscoveryCandidateSourceConfiguration : IEntityTypeConfiguration<VendorDiscoveryCandidateSource>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryCandidateSource> b)
    {
        b.ToTable("VendorSearchCandidateSource", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.SourceCode).IsRequired().HasMaxLength(50); b.Property(x => x.SourceName).IsRequired().HasMaxLength(200);
        b.Property(x => x.SourceUrl).HasMaxLength(1000); b.Property(x => x.EvidenceText).HasMaxLength(2000); b.Property(x => x.ExternalReference).HasMaxLength(200);
        b.HasOne(x => x.Candidate).WithMany(x => x.Sources).HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Execution).WithMany().HasForeignKey(x => x.ExecutionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CandidateId, x.SourceCode }); b.HasIndex(x => x.ExecutionId);
    }
}

public sealed class VendorDiscoveryCandidateScoreConfiguration : IEntityTypeConfiguration<VendorDiscoveryCandidateScore>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryCandidateScore> b)
    {
        b.ToTable("VendorSearchCandidateScore", "agv"); b.HasKey(x => x.CandidateId);
        foreach (var p in new[] { nameof(VendorDiscoveryCandidateScore.SpecificationScore), nameof(VendorDiscoveryCandidateScore.ExistingVendorScore), nameof(VendorDiscoveryCandidateScore.SourceReliabilityScore), nameof(VendorDiscoveryCandidateScore.QualificationScore), nameof(VendorDiscoveryCandidateScore.ServiceAreaScore), nameof(VendorDiscoveryCandidateScore.BrandAuthorizationScore), nameof(VendorDiscoveryCandidateScore.TotalScore) }) b.Property(p).HasPrecision(6, 2);
        b.HasOne(x => x.Candidate).WithOne(x => x.Score).HasForeignKey<VendorDiscoveryCandidateScore>(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class VendorDiscoveryCandidateRegistrySnapshotConfiguration : IEntityTypeConfiguration<VendorDiscoveryCandidateRegistrySnapshot>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryCandidateRegistrySnapshot> b)
    {
        b.ToTable("VendorCandidateRegistrySnapshot", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.SourceType).IsRequired().HasMaxLength(50); b.Property(x => x.SourceName).IsRequired().HasMaxLength(200); b.Property(x => x.SourceUrl).HasMaxLength(1000);
        b.Property(x => x.BusinessNo).HasMaxLength(20); b.Property(x => x.RegisteredName).HasMaxLength(300); b.Property(x => x.CompanyStatus).HasMaxLength(100); b.Property(x => x.CompanyType).HasMaxLength(100);
        b.Property(x => x.ResponsiblePerson).HasMaxLength(200); b.Property(x => x.RegisteredAddress).HasMaxLength(1000);
        b.Property(x => x.CapitalAmount).HasPrecision(18, 2); b.Property(x => x.PaidInCapitalAmount).HasPrecision(18, 2);
        b.Property(x => x.VerificationStatus).IsRequired().HasMaxLength(50); b.Property(x => x.MatchScore).HasPrecision(5, 2); b.Property(x => x.MatchReason).HasMaxLength(2000);
        b.Property(x => x.RawResponse).IsRequired();
        b.Property(x => x.ConfirmedById).HasMaxLength(450); b.Property(x => x.ConfirmedByName).HasMaxLength(200);
        b.HasOne(x => x.Candidate).WithMany(x => x.RegistrySnapshots).HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Execution).WithMany().HasForeignKey(x => x.ExecutionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CandidateId, x.RetrievedAt }); b.HasIndex(x => x.ExecutionId);
    }
}

public sealed class VendorDiscoverySpecificationMatchConfiguration : IEntityTypeConfiguration<VendorDiscoverySpecificationMatch>
{
    public void Configure(EntityTypeBuilder<VendorDiscoverySpecificationMatch> b)
    {
        b.ToTable("VendorSearchSpecificationMatch", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Status).IsRequired().HasMaxLength(20); b.Property(x => x.Score).HasPrecision(6, 2);
        b.Property(x => x.Reason).HasMaxLength(2000); b.Property(x => x.EvidenceSummary).HasMaxLength(2000);
        b.HasOne(x => x.Candidate).WithMany(x => x.SpecificationMatches).HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Specification).WithMany().HasForeignKey(x => x.SpecificationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CandidateId, x.SpecificationId }).IsUnique();
    }
}

public sealed class VendorDiscoveryEvidenceConfiguration : IEntityTypeConfiguration<VendorDiscoveryEvidence>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryEvidence> b)
    {
        b.ToTable("VendorSearchEvidence", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Url).IsRequired().HasMaxLength(1000); b.Property(x => x.PageTitle).HasMaxLength(500);
        b.Property(x => x.SourceType).IsRequired().HasMaxLength(100); b.Property(x => x.EvidenceSummary).HasMaxLength(2000);
        b.HasOne(x => x.Candidate).WithMany(x => x.Evidence).HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<VendorDiscoverySpecification>().WithMany().HasForeignKey(x => x.SpecificationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VendorDiscoveryDecisionAuditConfiguration : IEntityTypeConfiguration<VendorDiscoveryDecisionAudit>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryDecisionAudit> b)
    {
        b.ToTable("VendorSearchDecisionAudit", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.OldStatus).IsRequired().HasMaxLength(20); b.Property(x => x.NewStatus).IsRequired().HasMaxLength(20);
        b.Property(x => x.ChangedById).IsRequired().HasMaxLength(450); b.Property(x => x.ChangedByName).IsRequired().HasMaxLength(200); b.Property(x => x.Note).HasMaxLength(2000);
        b.HasOne(x => x.Candidate).WithMany(x => x.DecisionAudits).HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.CandidateId, x.ChangedAt });
    }
}

public sealed class VendorDiscoveryFileConfiguration : IEntityTypeConfiguration<VendorDiscoveryFile>
{
    public void Configure(EntityTypeBuilder<VendorDiscoveryFile> b)
    {
        b.ToTable("VendorSearchFile", "agv"); b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.OriginalFileName).IsRequired().HasMaxLength(500); b.Property(x => x.ParserResultJson).HasColumnType("nvarchar(max)");
        b.HasOne(x => x.Search).WithMany(x => x.Files).HasForeignKey(x => x.SearchId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
    }
}
