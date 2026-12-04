using System;

namespace GTec.Procurix.Web.Areas.Procurement.Models
{
    public sealed class PurchaseRequestHistoryItemViewModel
    {
        public int Id { get; set; }
        public string OldStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public string? Action { get; set; }
        public string? StepName { get; set; }
        public string? ChangedByName { get; set; }
        public DateTime ChangedAt { get; set; }
        public string? Remark { get; set; }
    }
}
