using System.ComponentModel.DataAnnotations;
using GTec.Application.Documents;

namespace GTec.Application.Documents.Dtos
{
    public class InternalDocumentCategoryListFilterDto
    {
        public string? Keyword { get; set; }
        public string? DocumentType { get; set; }
        public bool? IsActive { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }
    public class InternalDocumentCategoryListItemDto
    {
        public int Id { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string? ParentCategoryName { get; set; }
        public int CategoryLevel { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public int DocumentCount { get; set; }
    }
    public class InternalDocumentRootNavigationDto
    {
        public int Id { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public string NavigationKey => InternalDocumentConstants.GetRootNavigationKey(Id);
    }
    public class InternalDocumentCategoryOptionDto
    {
        public int Id { get; set; }
        public int? ParentCategoryId { get; set; }
        public int CategoryLevel { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string DisplayName => string.IsNullOrWhiteSpace(CategoryCode) ? CategoryName : $"{CategoryCode} {CategoryName}";
    }
    public class InternalDocumentCategoryDto
    {
        public int Id { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public int? ParentCategoryId { get; set; }
        public string? ParentCategoryName { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int CategoryLevel { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
    public class InternalDocumentCategoryEditDto
    {
        public int? Id { get; set; }
        [Required(ErrorMessage = "請選擇文件類型")]
        public string DocumentType { get; set; } = "REGULATION";
        public int? ParentCategoryId { get; set; }
        [Required(ErrorMessage = "請輸入分類代碼")]
        [StringLength(50)]
        public string CategoryCode { get; set; } = string.Empty;
        [Required(ErrorMessage = "請輸入分類名稱")]
        [StringLength(200)]
        public string CategoryName { get; set; } = string.Empty;
        public int CategoryLevel { get; set; } = 1;
        [StringLength(1000)]
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
