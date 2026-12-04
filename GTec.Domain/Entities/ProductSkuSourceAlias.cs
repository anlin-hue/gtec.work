namespace GTec.Domain.Entities;
// Only explicitly confirmed, exact source tuples are reused. No master merge or fuzzy auto mapping.
public sealed class ProductSkuSourceAlias
{
    public int Id {get;set;}
    public string SourceHash {get;set;}=null!;
    public string SourceJson {get;set;}=null!;
    public int ProductSkuId {get;set;}
    public bool IsActive {get;set;}=true;
    public byte[] RowVersion {get;set;}=null!;
    public DateTime CreatedAt {get;set;}
    public string? CreatedBy {get;set;}
    public DateTime? UpdatedAt {get;set;}
    public string? UpdatedBy {get;set;}
}
public sealed class OpeningMaterialDecision
{
    public int Id {get;set;}
    public int? OpeningBalanceBatchId {get;set;}
    public int? SourceSkuId {get;set;}
    public int? MatchedSkuId {get;set;}
    public string SourceKind {get;set;}=null!;
    public string SourceReference {get;set;}=null!;
    public string SourceHash {get;set;}=null!;
    public string? TargetHash {get;set;}
    public string SourceJson {get;set;}=null!;
    public string Decision {get;set;}=null!;
    public DateTime CreatedAt {get;set;}
    public string? CreatedBy {get;set;}
}
