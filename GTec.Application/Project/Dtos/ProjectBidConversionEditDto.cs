using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectBidConversionEditDto
    {
        [Required]
        public int BidProjectId { get; set; }

        [Display(Name = "備標專案編號")]
        public string BidProjectNo { get; set; } = string.Empty;

        [Display(Name = "備標專案名稱")]
        public string BidProjectNameCN { get; set; } = string.Empty;

        [Display(Name = "正式專案編號")]
        [Required(ErrorMessage = "請輸入正式專案編號。")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "正式專案編號必須為 6 碼。")]
        [RegularExpression(@"^\d{2}[A-Za-z0-9]{4}$", ErrorMessage = "正式專案編號前兩碼必須為年度後兩碼，且共 6 碼英數字。")]
        public string? FormalProjectNo { get; set; }

        [Display(Name = "正式專案中文名稱")]
        [Required(ErrorMessage = "請輸入正式專案中文名稱。")]
        [StringLength(255, ErrorMessage = "正式專案中文名稱不可超過 255 字。")]
        public string? FormalProjectNameCN { get; set; }

        [Display(Name = "專案狀態")]
        [Required(ErrorMessage = "請選擇正式專案狀態。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇正式專案狀態。")]
        public int? ProjectStatusID { get; set; }

        [Display(Name = "業主")]
        [Required(ErrorMessage = "請選擇業主。")]
        [Range(1, long.MaxValue, ErrorMessage = "請選擇業主。")]
        public long? OwnerID { get; set; }

        [Display(Name = "客戶")]
        [Required(ErrorMessage = "請選擇客戶。")]
        [Range(1, long.MaxValue, ErrorMessage = "請選擇客戶。")]
        public long? OrdererID { get; set; }

        [Display(Name = "專案經理")]
        [Required(ErrorMessage = "請選擇專案經理。")]
        [Range(1, long.MaxValue, ErrorMessage = "請選擇專案經理。")]
        public long? ProjectManagerID { get; set; }

        [Display(Name = "帶入備標專案主要成員")]
        public bool CarryCoreMembers { get; set; }

        [Display(Name = "合約起始日")]
        [DataType(DataType.Date)]
        public DateTime? ContractStartDate { get; set; }

        [Display(Name = "舊版保留原幣合約金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "舊版手動原幣合約金額不可小於 0。")]
        [Obsolete("Reserved legacy bid conversion amount field. Formal project contract amounts must come from contract records, not project master fields.")]
        public decimal? ContractAmountOrig { get; set; }

        [Display(Name = "舊版保留本幣合約金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "舊版手動本幣合約金額不可小於 0。")]
        [Obsolete("Reserved legacy bid conversion amount field. Formal project contract amounts must come from contract records, not project master fields.")]
        public decimal? ContractAmountLocal { get; set; }

        [Display(Name = "轉正式備註")]
        [StringLength(1000, ErrorMessage = "轉正式備註不可超過 1000 字。")]
        public string? ConversionNote { get; set; }
    }
}
