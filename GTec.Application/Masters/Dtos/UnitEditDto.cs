using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class UnitEditDto
    {
        public int? Id { get; set; }
        [Display(Name = "Units.Code")]
        [Required(ErrorMessage = "Validation.UnitCodeRequired")]
        [StringLength(20, ErrorMessage = "Validation.StringLength")]
        public string? UnitCode { get; set; }
        [Display(Name = "Units.Name")]
        [Required(ErrorMessage = "Validation.UnitNameRequired")]
        [StringLength(50, ErrorMessage = "Validation.StringLength")]
        public string? UnitName { get; set; }
        [Display(Name = "Units.Symbol")]
        [Required(ErrorMessage = "Units.SymbolRequired")]
        [StringLength(50, ErrorMessage = "Validation.StringLength")]
        public string? DisplaySymbol { get; set; }
        [Display(Name = "Units.Category")]
        [StringLength(30, ErrorMessage = "Validation.StringLength")]
        public string? Category { get; set; }
        [Display(Name = "Units.Aliases")]
        [StringLength(1000, ErrorMessage = "Validation.StringLength")]
        public string? Aliases { get; set; }
        [Display(Name = "Units.SortOrder")]
        [Range(0,9999, ErrorMessage = "Validation.Range")]
        public int SortOrder { get; set; }
        [Display(Name = "Units.IsActive")]
        public bool IsActive { get; set; } = true;
    }
}
