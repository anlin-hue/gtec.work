using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Product.Models;

public sealed record ProductCreateCandidate(int Id, string Code, string Name, bool Exact, bool IsDeleted = false);

public sealed class ProductEditViewModel
{
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public int? Id { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public string ProductCode { get; set; } = string.Empty;
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsActive { get; set; } = true;
    public List<DesktopAttributeInput> Attributes { get; set; } = [];
    [Required(ErrorMessage = "請輸入物料名稱。"), StringLength(200, ErrorMessage = "物料名稱不可超過 200 個字元。"), Display(Name="物料名稱")]
    public string ProductName { get; set; } = string.Empty;
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public int ProductTypeId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "請選擇物料分類。"), Display(Name="物料分類")]
    public int ProductCategoryId { get; set; }
    [Display(Name="品牌")]
    public int? ProductBrandId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "請選擇基本單位。"), Display(Name="基本單位")]
    public int BaseUnitId { get; set; }
    [StringLength(100, ErrorMessage = "型號不可超過 100 個字元。"), Display(Name="型號")]
    public string? ModelNumber { get; set; }
    [StringLength(100, ErrorMessage = "製造商料號不可超過 100 個字元。"), Display(Name="製造商料號")]
    public string? ManufacturerPartNumber { get; set; }
    [StringLength(500, ErrorMessage = "簡短說明不可超過 500 個字元。"), Display(Name="簡短說明")]
    public string? ShortDescription { get; set; }
    [StringLength(4000, ErrorMessage = "完整說明不可超過 4,000 個字元。"), Display(Name="完整說明")]
    public string? Description { get; set; }
    [StringLength(1000, ErrorMessage = "規格摘要不可超過 1,000 個字元。"), Display(Name="規格摘要")]
    public string? SpecificationSummary { get; set; }
    [Display(Name="可採購")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsPurchasable { get; set; } = true;
    [Display(Name="庫存品")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsStockItem { get; set; } = true;
    [Display(Name="可轉資產")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsAssetItem { get; set; }
    [Display(Name="序號管理")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsSerialManaged { get; set; }
    [Display(Name="批號管理")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsBatchManaged { get; set; }
    [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "安全庫存不可小於 0。"), Display(Name="安全庫存")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public decimal? SafetyStockLevel { get; set; }
    [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "標準成本不可小於 0。"), Display(Name="標準成本")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public decimal? StandardCost { get; set; }
    [Display(Name="可銷售")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsSellable { get; set; }
    [Display(Name="B2B 上架")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsPublished { get; set; }
    [StringLength(200, ErrorMessage = "網址代稱不可超過 200 個字元。"), RegularExpression(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "網址代稱僅能使用小寫英文字母、數字及單一連字號。"), Display(Name="網址代稱")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public string? Slug { get; set; }
    [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "參考售價不可小於 0。"), Display(Name="參考售價")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public decimal? ReferencePrice { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "顯示順序不可小於 0。"), Display(Name="顯示順序")]
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public int DisplayOrder { get; set; }
    public List<Microsoft.AspNetCore.Http.IFormFile> Photos { get; set; } = [];
    public int? PrimaryPhotoIndex { get; set; }
    public string ProductTypeDisplayName { get; set; } = string.Empty;
    public string ProductCategoryDisplayName { get; set; } = string.Empty;
    public string ProductBrandDisplayName { get; set; } = string.Empty;
    public string BaseUnitDisplayName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> ProductTypes { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> ProductCategories { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> ProductBrands { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> Units { get; set; } = Array.Empty<SelectListItem>();
}

public sealed class ProductListItemViewModel
{
    public int Id { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string TypeName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string DefaultSkuCode { get; set; } = string.Empty;
    public int SkuCount { get; set; }
    public bool IsStockItem { get; set; }
    public bool IsAssetItem { get; set; }
    public bool IsPublished { get; set; }
    public bool IsActive { get; set; }
    public long? PrimaryMediaId { get; set; }
    public string? PrimaryMediaType { get; set; }
}


public sealed class ProductSkuEditViewModel
{
    public int? Id { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "物料不存在。")] public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    [Required(ErrorMessage = "請輸入品項代碼。"), StringLength(80, ErrorMessage = "品項代碼不可超過 80 個字元。"), Display(Name="品項代碼")] public string SkuCode { get; set; } = string.Empty;
    [StringLength(200, ErrorMessage = "品項名稱不可超過 200 個字元。"), Display(Name="品項名稱")] public string? SkuName { get; set; } = string.Empty;
    [Display(Name="重新產生品項名稱")] public bool RegenerateSkuName { get; set; }
    [StringLength(100), Display(Name="條碼")] public string? Barcode { get; set; }
    [StringLength(100), Display(Name="製造商料號")] public string? ManufacturerPartNumber { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "請選擇基本單位。"), Display(Name="基本單位")] public int BaseUnitId { get; set; }
    [Display(Name="採購單位")] public int? PurchaseUnitId { get; set; }
    [Display(Name="銷售單位")] public int? SalesUnitId { get; set; }
    [Display(Name="預設品項")] public bool IsDefault { get; set; }
    [Display(Name="啟用")] public bool IsActive { get; set; } = true;
    public string BaseUnitDisplayName { get; set; } = string.Empty;
    public string PurchaseUnitDisplayName { get; set; } = string.Empty;
    public string SalesUnitDisplayName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> Units { get; set; } = Array.Empty<SelectListItem>();
}

public sealed class ProductTypeEditViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "請輸入類型代碼。"), StringLength(30, ErrorMessage = "類型代碼不可超過 30 個字元。"), Display(Name="類型代碼")] public string TypeCode { get; set; } = string.Empty;
    [Required(ErrorMessage = "請輸入類型名稱。"), StringLength(100, ErrorMessage = "類型名稱不可超過 100 個字元。"), Display(Name="類型名稱")] public string TypeName { get; set; } = string.Empty;
    [StringLength(500), Display(Name="說明")] public string? Description { get; set; }
    [Display(Name="允許庫存")] public bool AllowsStock { get; set; }
    [Display(Name="允許轉資產")] public bool AllowsAssetConversion { get; set; }
    [Display(Name="允許序號管理")] public bool AllowsSerialTracking { get; set; }
    [Display(Name="允許批號管理")] public bool AllowsBatchTracking { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。"), Display(Name="排序")] public int SortOrder { get; set; }
    [Display(Name="啟用")] public bool IsActive { get; set; } = true;
}

public sealed class ProductCategoryEditViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "請輸入分類代碼。"), StringLength(50, ErrorMessage = "分類代碼不可超過 50 個字元。"), Display(Name="分類代碼")] public string CategoryCode { get; set; } = string.Empty;
    [Required(ErrorMessage = "請輸入分類名稱。"), StringLength(150, ErrorMessage = "分類名稱不可超過 150 個字元。"), Display(Name="分類名稱")] public string CategoryName { get; set; } = string.Empty;
    [Range(1, int.MaxValue, ErrorMessage = "請選擇物料類型。"), Display(Name="物料類型")] public int ProductTypeId { get; set; }
    [Display(Name="上層分類")] public int? ParentCategoryId { get; set; }
    [StringLength(500), Display(Name="說明")] public string? Description { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。"), Display(Name="排序")] public int SortOrder { get; set; }
    [Display(Name="啟用")] public bool IsActive { get; set; } = true;
    public string ProductTypeDisplayName { get; set; } = string.Empty;
    public string ProductCategoryDisplayName { get; set; } = string.Empty;
    public string ProductBrandDisplayName { get; set; } = string.Empty;
    public string BaseUnitDisplayName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> ProductTypes { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> ParentCategories { get; set; } = Array.Empty<SelectListItem>();
}

public sealed class ProductBrandEditViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "請輸入品牌代碼。"), StringLength(30, ErrorMessage = "品牌代碼不可超過 30 個字元。"), Display(Name="品牌代碼")] public string BrandCode { get; set; } = string.Empty;
    [Required(ErrorMessage = "請輸入品牌名稱。"), StringLength(150, ErrorMessage = "品牌名稱不可超過 150 個字元。"), Display(Name="品牌名稱")] public string BrandName { get; set; } = string.Empty;
    [StringLength(500), Display(Name="說明")] public string? Description { get; set; }
    [StringLength(500, ErrorMessage = "官方網站不可超過 500 個字元。"), Url(ErrorMessage = "請輸入完整且有效的官方網站網址。"), Display(Name="官方網站")] public string? Website { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。"), Display(Name="排序")] public int SortOrder { get; set; }
    [Display(Name="啟用")] public bool IsActive { get; set; } = true;
}


public sealed class ProductSkuVendorEditViewModel
{
    public long? Id { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "品項不存在。")] public int ProductSkuId { get; set; }
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string SkuCode { get; set; } = string.Empty;
    public string SkuName { get; set; } = string.Empty;
    [Range(1, int.MaxValue, ErrorMessage = "請選擇供應商。"), Display(Name="供應商")] public int VendorId { get; set; }
    public string VendorDisplayName { get; set; } = string.Empty;
    [StringLength(100), Display(Name="供應商料號")] public string? VendorProductCode { get; set; }
    [StringLength(200), Display(Name="供應商品名")] public string? VendorProductName { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "請選擇採購單位。"), Display(Name="採購單位")] public int PurchaseUnitId { get; set; }
    [Range(typeof(decimal), "0.0001", "99999999999999"), Display(Name="最低採購量")] public decimal MinimumOrderQuantity { get; set; } = 1;
    [Range(0, 3650), Display(Name="交期（天）")] public int? LeadTimeDays { get; set; }
    [Range(typeof(decimal), "0", "99999999999999"), Display(Name="預設採購價")] public decimal? DefaultPurchasePrice { get; set; }
    [Display(Name="幣別")] public int? CurrencyId { get; set; }
    [Display(Name="優先供應商")] public bool IsPreferred { get; set; }
    [Display(Name="啟用")] public bool IsActive { get; set; } = true;
    public IReadOnlyList<SelectListItem> Units { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> Currencies { get; set; } = Array.Empty<SelectListItem>();
}

public sealed class ProductSkuVendorListItemViewModel
{
    public long Id { get; set; }
    public int ProductSkuId { get; set; }
    public int VendorId { get; set; }
    public string VendorCode { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public string VendorProductCode { get; set; } = string.Empty;
    public string VendorProductName { get; set; } = string.Empty;
    public string PurchaseUnitName { get; set; } = string.Empty;
    public decimal MinimumOrderQuantity { get; set; }
    public int? LeadTimeDays { get; set; }
    public decimal? DefaultPurchasePrice { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public bool IsPreferred { get; set; }
    public bool IsActive { get; set; }
}
