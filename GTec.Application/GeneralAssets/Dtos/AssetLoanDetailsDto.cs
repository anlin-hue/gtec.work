namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetLoanDetailsDto
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }
        public string AssetStatusCode { get; set; } = string.Empty;
        public string AssetStatusName { get; set; } = string.Empty;
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public int BorrowerEmployeeId { get; set; }
        public string BorrowerEmployeeName { get; set; } = string.Empty;
        public string? BorrowerEmployeeNo { get; set; }
        public string? BorrowerDepartmentCode { get; set; }
        public DateTime LoanDate { get; set; }
        public DateTime ExpectedReturnDate { get; set; }
        public DateTime? ReturnedDate { get; set; }
        public string Purpose { get; set; } = string.Empty;
        public string? LoanRemarks { get; set; }
        public string? ReturnCondition { get; set; }
        public string? ReturnRemarks { get; set; }
        public bool IsOverdue { get; set; }
        public int DaysOverdue { get; set; }
        public int LoanMovementId { get; set; }
        public int? ReturnMovementId { get; set; }

        public long? LoanedBy { get; set; }
        public string? LoanedByName { get; set; }
        public DateTime LoanedAt { get; set; }
        public long? ReturnedBy { get; set; }
        public string? ReturnedByName { get; set; }
        public DateTime? ReturnedAt { get; set; }
    }
}
