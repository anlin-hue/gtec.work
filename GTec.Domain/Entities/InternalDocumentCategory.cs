using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    public class InternalDocumentCategory
    {
        public int Id { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public int? ParentCategoryId { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int CategoryLevel { get; set; } = 1;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
        public InternalDocumentCategory? ParentCategory { get; set; }
        public ICollection<InternalDocumentCategory> ChildCategories { get; set; } = new List<InternalDocumentCategory>();
        public ICollection<InternalDocumentMaster> Documents { get; set; } = new List<InternalDocumentMaster>();
    }
}
