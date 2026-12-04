using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    /// <summary>
    /// 487: 工程投標成本分析表分類層的金額欄位。
    /// 分離成 partial DTO，避免 Web / Infrastructure 在完整重建時取得舊的 DTO metadata。
    /// </summary>
    public partial class ProjectWorkflowCostItemEditDto
    {
        [Range(typeof(decimal), "0", "9999999999999999")]
        public decimal? SuggestedAmount { get; set; }

        public bool IsAmountManuallyDecided { get; set; }
    }
}
