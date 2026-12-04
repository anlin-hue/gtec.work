using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;
public sealed class ProductSkuSourceAliasConfiguration:IEntityTypeConfiguration<ProductSkuSourceAlias>
{
    public void Configure(EntityTypeBuilder<ProductSkuSourceAlias> b)
    {
        b.ToTable("ProductSkuSourceAlias","prd");b.HasKey(x=>x.Id);
        b.Property(x=>x.SourceHash).HasMaxLength(64).IsRequired();b.Property(x=>x.SourceJson).IsRequired();
        b.Property(x=>x.RowVersion).IsRowVersion();InventoryConfiguration.Audit(b);
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>x.SourceHash).IsUnique();b.HasIndex(x=>x.ProductSkuId);
    }
}
public sealed class OpeningMaterialDecisionConfiguration:IEntityTypeConfiguration<OpeningMaterialDecision>
{
    public void Configure(EntityTypeBuilder<OpeningMaterialDecision> b)
    {
        b.ToTable("OpeningMaterialDecision","inv",t=>{
            t.HasCheckConstraint("CK_OpeningMaterialDecision_SourceKind","[SourceKind] IN (N'Master',N'Excel',N'Image',N'Draft')");
            t.HasCheckConstraint("CK_OpeningMaterialDecision_Decision","[Decision] IN (N'UseExisting',N'KeepCurrent',N'SameMaterial',N'NotDuplicate',N'Cleanup',N'AliasEnabled',N'AliasDisabled')");
        });b.HasKey(x=>x.Id);
        b.Property(x=>x.SourceKind).HasMaxLength(20).IsRequired();b.Property(x=>x.SourceReference).HasMaxLength(160).IsRequired();
        b.Property(x=>x.SourceHash).HasMaxLength(64).IsRequired();b.Property(x=>x.TargetHash).HasMaxLength(64);b.Property(x=>x.SourceJson).IsRequired();
        b.Property(x=>x.Decision).HasMaxLength(30).IsRequired();b.Property(x=>x.CreatedBy).HasMaxLength(450);
        b.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x=>x.OpeningBalanceBatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.SourceSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.MatchedSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>new{x.SourceKind,x.SourceReference,x.SourceHash});b.HasIndex(x=>new{x.OpeningBalanceBatchId,x.CreatedAt});
        b.HasIndex(x=>x.SourceSkuId);b.HasIndex(x=>x.MatchedSkuId);
    }
}
