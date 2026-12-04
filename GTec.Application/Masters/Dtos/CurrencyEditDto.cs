using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class CurrencyEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "幣別代碼")]
        [Required(ErrorMessage = "請輸入幣別代碼。")]
        [StringLength(3, MinimumLength = 3, ErrorMessage = "幣別代碼必須為 3 碼英文。")]
        [RegularExpression(@"^[A-Za-z]{3}$", ErrorMessage = "幣別代碼格式錯誤，請輸入 ISO 4217 三碼英文代碼，例如 TWD、USD。")]
        public string? CurrencyCode { get; set; }

        [Display(Name = "幣別中文名稱")]
        [Required(ErrorMessage = "請輸入幣別中文名稱。")]
        [StringLength(50, ErrorMessage = "幣別中文名稱不可超過 50 字。")]
        public string? CurrencyName { get; set; }

        [Display(Name = "幣別英文名稱")]
        [Required(ErrorMessage = "請輸入幣別英文名稱。")]
        [StringLength(100, ErrorMessage = "幣別英文名稱不可超過 100 字。")]
        public string? CurrencyNameEn { get; set; }

        [Display(Name = "幣別符號")]
        [Required(ErrorMessage = "請輸入幣別符號。")]
        [StringLength(10, ErrorMessage = "幣別符號不可超過 10 字。")]
        public string? Symbol { get; set; }

        [Display(Name = "小數位數")]
        [Range(0, 6, ErrorMessage = "小數位數必須介於 0 到 6。")]
        public int DecimalPlaces { get; set; } = 2;

        [Display(Name = "本位幣")]
        public bool IsBaseCurrency { get; set; }

        [Display(Name = "排序")]
        [Range(0, 9999, ErrorMessage = "排序必須介於 0 到 9999。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
