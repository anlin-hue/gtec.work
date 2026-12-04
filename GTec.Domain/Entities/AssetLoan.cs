using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 共用資產借用單。保存借出、歸還與逾期追蹤的完整流程與稽核紀錄。
    /// </summary>
    public class AssetLoan
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public int BorrowerEmployeeId { get; set; }
        public string StatusCode { get; set; } = "BORROWED";

        public DateTime LoanDate { get; set; }
        public DateTime ExpectedReturnDate { get; set; }
        public DateTime? ReturnedDate { get; set; }
        public string Purpose { get; set; } = string.Empty;
        public string? LoanRemarks { get; set; }
        public string? ReturnCondition { get; set; }
        public string? ReturnRemarks { get; set; }

        public int LoanMovementId { get; set; }
        public int? ReturnMovementId { get; set; }

        public long? LoanedBy { get; set; }
        public DateTime LoanedAt { get; set; }
        public long? ReturnedBy { get; set; }
        public DateTime? ReturnedAt { get; set; }

        public Asset? Asset { get; set; }
        public Employee? BorrowerEmployee { get; set; }
        public AssetMovement? LoanMovement { get; set; }
        public AssetMovement? ReturnMovement { get; set; }
    }
}
