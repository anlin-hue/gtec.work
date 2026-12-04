using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractChangeEditDto
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "缺少合約識別碼")]
        [Display(Name = "所屬合約")]
        public int ProjectContractId { get; set; }

        [Required(ErrorMessage = "請輸入變更編號")]
        [StringLength(50)]
        [Display(Name = "變更編號")]
        public string ChangeNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇變更類型")]
        [StringLength(50)]
        [Display(Name = "變更類型")]
        public string ChangeTypeCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇變更日期")]
        [Display(Name = "變更日期")]
        public DateTime? ChangeDate { get; set; }

        [Required(ErrorMessage = "請輸入變更金額")]
        [Range(0, 999999999999.99, ErrorMessage = "變更金額不可小於 0")]
        [Display(Name = "變更金額")]
        public decimal ChangeAmount { get; set; }

        [Display(Name = "變更前合約金額")]
        [Range(0, 999999999999.99, ErrorMessage = "變更前金額不可小於 0")]
        public decimal? OriginalContractAmount { get; set; }

        [Display(Name = "變更後合約金額")]
        [Range(0, 999999999999.99, ErrorMessage = "變更後金額不可小於 0")]
        public decimal? NewContractAmount { get; set; }

        [Display(Name = "已備變更申請單")]
        public bool HasChangeApplication { get; set; }

        [StringLength(1000)]
        [Display(Name = "變更說明")]
        public string? Description { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
