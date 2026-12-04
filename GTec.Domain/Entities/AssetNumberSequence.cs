namespace GTec.Domain.Entities
{
    /// <summary>
    /// 總務資產年度取號序號。
    /// </summary>
    public class AssetNumberSequence
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public int AssetCategoryId { get; set; }
        public int Year { get; set; }
        public int LastSequence { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public Company? Company { get; set; }
        public CommonCode? AssetCategory { get; set; }
    }
}
