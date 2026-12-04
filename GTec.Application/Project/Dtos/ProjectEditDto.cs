using System;
using System.ComponentModel.DataAnnotations;
using GTec.Application.Common.Validation;

namespace GTec.Application.Project.Dtos
{
    public class ProjectEditDto : IValidatableObject
    {
        public int? Id { get; set; }

        [Display(Name = "專案編號")]
        [Required(ErrorMessage = "請輸入專案編號。")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "專案編號必須為 6 碼。")]
        [RegularExpression(@"^\d{2}[A-Za-z0-9]{4}$", ErrorMessage = "專案編號前兩碼必須為年度後兩碼，且共 6 碼英數字。")]
        public string? ProjectNo { get; set; }

        [Display(Name = "專案名稱")]
        [Required(ErrorMessage = "請輸入專案名稱。")]
        [StringLength(255, ErrorMessage = "專案名稱不可超過 255 字。")]
        public string? ProjectNameCN { get; set; }

        [Display(Name = "專案英文名稱")]
        [StringLength(255, ErrorMessage = "專案英文名稱不可超過 255 字。")]
        public string? ProjectNameEN { get; set; }

        [Display(Name = "專案說明")]
        public string? ProjectDescription { get; set; }

        [Display(Name = "案件階段")]
        [Required(ErrorMessage = "請選擇案件階段。")]
        [StringLength(50, ErrorMessage = "案件階段不可超過 50 字。")]
        public string ProjectStageCode { get; set; } = "EXECUTING";

        [Display(Name = "標案編號")]
        [StringLength(50, ErrorMessage = "標案編號不可超過 50 字。")]
        public string? BidNo { get; set; }

        [Display(Name = "標案名稱")]
        [StringLength(500, ErrorMessage = "標案名稱不可超過 500 字。")]
        public string? BidName { get; set; }

        [Display(Name = "招標機關")]
        [StringLength(200, ErrorMessage = "招標機關不可超過 200 字。")]
        public string? TenderAgency { get; set; }

        [Display(Name = "投標日期")]
        [DataType(DataType.Date)]
        public DateTime? BidDate { get; set; }

        [Display(Name = "投標截止日")]
        [DataType(DataType.Date)]
        public DateTime? BidDueDate { get; set; }

        [Display(Name = "開標日期")]
        [DataType(DataType.Date)]
        public DateTime? BidOpeningDate { get; set; }

        [Display(Name = "預估投標金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "預估投標金額不可小於 0。")]
        public decimal? BidAmount { get; set; }

        [Display(Name = "投標結果")]
        [StringLength(50, ErrorMessage = "投標結果不可超過 50 字。")]
        public string? BidResultCode { get; set; }

        [Display(Name = "未得標原因")]
        [StringLength(1000, ErrorMessage = "未得標原因不可超過 1000 字。")]
        public string? LostReason { get; set; }
        public string QuotationAuthorizationStatusCode { get; set; } = "DRAFT";
        public int? SelectedQuotationAuthorizationFormId { get; set; }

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

        [Display(Name = "工地主任")]
        public long? SiteManagerID { get; set; }

        [Display(Name = "專案助理")]
        public long? ProjectAssistantID { get; set; }

        [Display(Name = "專案工程師")]
        public long? ProjectEngineerID { get; set; }

        [Display(Name = "歸屬部門代碼")]
        [StringLength(50, ErrorMessage = "歸屬部門代碼不可超過 50 字。")]
        public string? DepartmentID { get; set; }

        [Display(Name = "專案類型")]
        public int? ProjectTypeID { get; set; }

        [Display(Name = "專案狀態")]
        public int? ProjectStatusID { get; set; }

        [Display(Name = "認列方式")]
        public int? RecognitionMethodID { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "案場縣市")]
        [StringLength(50, ErrorMessage = "案場縣市不可超過 50 字。")]
        public string? City { get; set; }

        [Display(Name = "地區")]
        [StringLength(50, ErrorMessage = "地區不可超過 50 字。")]
        public string? District { get; set; }

        [Display(Name = "國別")]
        [StringLength(50, ErrorMessage = "國別不可超過 50 字。")]
        public string? Country { get; set; }

        [Display(Name = "工程地址")]
        [StringLength(500, ErrorMessage = "工程地址不可超過 500 字。")]
        public string? Address { get; set; }

        [Display(Name = "緯度")]
        [Range(-90, 90, ErrorMessage = "緯度必須介於 -90 到 90 之間。")]
        public double? Latitude { get; set; }

        [Display(Name = "經度")]
        [Range(-180, 180, ErrorMessage = "經度必須介於 -180 到 180 之間。")]
        public double? Longitude { get; set; }

        [Display(Name = "專案規模")]
        [StringLength(50, ErrorMessage = "專案規模不可超過 50 字。")]
        public string? Capacity { get; set; }

        [Display(Name = "容量單位")]
        [StringLength(50, ErrorMessage = "容量單位不可超過 50 字。")]
        public string? CapacityUnit { get; set; }

        [Display(Name = "實際開工日")]
        [DataType(DataType.Date)]
        public DateTime? StartDate { get; set; }

        [Display(Name = "預計完工日")]
        [DataType(DataType.Date)]
        public DateTime? EndDate { get; set; }

        [Display(Name = "合約起始日")]
        [DataType(DataType.Date)]
        public DateTime? ContractStartDate { get; set; }

        [Display(Name = "合約完成日")]
        [DataType(DataType.Date)]
        public DateTime? ContractEndDate { get; set; }

        [Display(Name = "保固起始日")]
        [DataType(DataType.Date)]
        public DateTime? WarrantyStartDate { get; set; }

        [Display(Name = "保固完成日")]
        [DataType(DataType.Date)]
        public DateTime? WarrantyEndDate { get; set; }

        [Display(Name = "得標日 / 接案日")]
        [DataType(DataType.Date)]
        public DateTime? AwardDate { get; set; }

        [Display(Name = "專案啟動日")]
        [DataType(DataType.Date)]
        public DateTime? KickoffDate { get; set; }

        [Display(Name = "實際完工日")]
        [DataType(DataType.Date)]
        public DateTime? ActualCompletionDate { get; set; }

        [Display(Name = "驗收日")]
        [DataType(DataType.Date)]
        public DateTime? AcceptanceDate { get; set; }

        [Display(Name = "結案日")]
        [DataType(DataType.Date)]
        public DateTime? CloseDate { get; set; }

        [Display(Name = "最新修正日期")]
        [DataType(DataType.Date)]
        public DateTime? LatestRevisionDate { get; set; }

        [Display(Name = "工期天數")]
        [Range(0, int.MaxValue, ErrorMessage = "工期天數不可小於 0。")]
        public int? DurationDays { get; set; }

        [Display(Name = "舊版保留預算金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "舊版手動預算金額不可小於 0。")]
        [Obsolete("Reserved legacy manual amount field. Use BudgetAmountSummary for display and ProjectAmountSummaryService for statistics.")]
        public decimal? BudgetAmount { get; set; }

        [Display(Name = "舊版保留原幣合約金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "舊版手動原幣合約金額不可小於 0。")]
        [Obsolete("Reserved legacy manual amount field. Use OriginalContractAmountSummary for display and ProjectAmountSummaryService for statistics.")]
        public decimal? ContractAmountOrig { get; set; }

        [Display(Name = "舊版保留本幣合約金額")]
        [Range(typeof(decimal), "0", "9999999999999999", ErrorMessage = "舊版手動本幣合約金額不可小於 0。")]
        [Obsolete("Reserved legacy manual amount field. Use CurrentContractAmountSummary for display and ProjectAmountSummaryService for statistics.")]
        public decimal? ContractAmountLocal { get; set; }

        [Display(Name = "舊版保留手動毛利率 %")]
        [Obsolete("Reserved legacy manual margin field. Use BudgetGrossMarginRate from ProjectAmountSummaryService for statistics.")]
        public decimal? LegacyGrossMarginRate { get; set; }

        [Display(Name = "預算金額合計")]
        public decimal BudgetAmountSummary { get; set; }

        [Display(Name = "收入端原始合約金額合計")]
        public decimal OriginalContractAmountSummary { get; set; }

        [Display(Name = "收入端合約金額合計")]
        public decimal CurrentContractAmountSummary { get; set; }

        public int EffectiveContractCount { get; set; }

        public int CurrentBudgetItemCount { get; set; }

        public string? CurrentBudgetReference { get; set; }

        [Display(Name = "原幣別")]
        public int? OriginalCurrencyID { get; set; }

        [Display(Name = "合約匯率")]
        [Range(typeof(decimal), "0.000001", "9999999999999999", ErrorMessage = "合約匯率必須大於 0。")]
        public decimal? ExchangeRate { get; set; } = 1.0m;

        [Display(Name = "預算毛利率 %")]
        [Range(typeof(decimal), "-999.9999", "999.9999", ErrorMessage = "毛利率需介於 -999.9999 到 999.9999 之間。")]
        public decimal? GrossMarginRate { get; set; }

        [Display(Name = "目前進度 %")]
        [Range(typeof(decimal), "0", "100", ErrorMessage = "目前進度需介於 0 到 100 之間。")]
        public decimal? ProgressPercent { get; set; }

        [Display(Name = "工程項目摘要")]
        [StringLength(500, ErrorMessage = "工程項目摘要不可超過 500 字。")]
        public string? ProjectItemSummary { get; set; }

        [Display(Name = "問題摘要 / 待處理事項")]
        [StringLength(1000, ErrorMessage = "問題摘要不可超過 1000 字。")]
        public string? IssueSummary { get; set; }

        [Display(Name = "臨時電已具備")]
        public bool HasTempPower { get; set; }

        [Display(Name = "臨時水已具備")]
        public bool HasTempWater { get; set; }

        [Display(Name = "保險已投保")]
        public bool HasInsurance { get; set; }

        [Display(Name = "執照已取得")]
        public bool HasConstPermit { get; set; }

        [Display(Name = "專案年度")]
        [Required(ErrorMessage = "請輸入專案年度。")]
        [RegularExpression(@"^\d{4}$", ErrorMessage = "專案年度必須為 4 碼年份。")]
        [StringLength(5, ErrorMessage = "專案年度長度不可超過 5 字。")]
        public string? Year { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var normalizedStageCode = (ProjectStageCode ?? string.Empty).Trim().ToUpperInvariant();
            var isBidProject = normalizedStageCode is "BIDDING" or "SUBMITTED" or "AWARDED" or "LOST" or "CANCELLED" or "CONVERTED";

            if (!isBidProject && (!ProjectStatusID.HasValue || ProjectStatusID.Value <= 0))
            {
                yield return new ValidationResult("請選擇專案狀態。", new[] { nameof(ProjectStatusID) });
            }

            if (isBidProject && string.IsNullOrWhiteSpace(BidName))
            {
                yield return new ValidationResult("請輸入標案名稱。", new[] { nameof(BidName) });
            }

            if (isBidProject && string.IsNullOrWhiteSpace(City))
            {
                yield return new ValidationResult("請輸入或定位取得案場縣市。", new[] { nameof(City) });
            }

            if (!string.IsNullOrWhiteSpace(ProjectNo) && ProjectNoYearResolver.TryResolveYear(ProjectNo, out var resolvedYear))
            {
                if (!string.Equals((Year ?? string.Empty).Trim(), resolvedYear, StringComparison.Ordinal))
                {
                    yield return new ValidationResult($"專案年度須依專案編號前兩碼推算為 {resolvedYear}。", new[] { nameof(Year) });
                }
            }

            var dateRanges = new[]
            {
                DateRangeValidator.Validate(BidDate, BidDueDate, "投標日期", "投標截止日", nameof(BidDueDate)),
                DateRangeValidator.Validate(BidDate, BidOpeningDate, "投標日期", "開標日期", nameof(BidOpeningDate)),
                DateRangeValidator.Validate(StartDate, EndDate, "實際開工日", "預計完工日", nameof(EndDate)),
                DateRangeValidator.Validate(StartDate, ActualCompletionDate, "實際開工日", "實際完工日", nameof(ActualCompletionDate)),
                DateRangeValidator.Validate(ContractStartDate, ContractEndDate, "合約起始日", "合約完成日", nameof(ContractEndDate)),
                DateRangeValidator.Validate(WarrantyStartDate, WarrantyEndDate, "保固起始日", "保固完成日", nameof(WarrantyEndDate))
            };

            foreach (var result in dateRanges.Where(x => x != null))
            {
                yield return result!;
            }

            if (AcceptanceDate.HasValue && ActualCompletionDate.HasValue && AcceptanceDate.Value.Date < ActualCompletionDate.Value.Date)
            {
                yield return new ValidationResult("驗收日不可早於實際完工日。", new[] { nameof(AcceptanceDate) });
            }

            if (CloseDate.HasValue && AcceptanceDate.HasValue && CloseDate.Value.Date < AcceptanceDate.Value.Date)
            {
                yield return new ValidationResult("結案日不可早於驗收日。", new[] { nameof(CloseDate) });
            }
        }
    }
}
