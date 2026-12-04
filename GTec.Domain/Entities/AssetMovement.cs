using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 總務資產異動紀錄。每筆紀錄保存異動前後的管理狀態，並與資產主檔同步更新。
    /// </summary>
    public class AssetMovement
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public int MovementTypeId { get; set; }
        public DateTime MovementDate { get; set; }

        public int FromCompanyId { get; set; }
        public int? FromDepartmentId { get; set; }
        public int? FromAssignedEmployeeId { get; set; }
        public int? FromAssetLocationId { get; set; }
        public int FromAssetStatusId { get; set; }

        public int ToCompanyId { get; set; }
        public int? ToDepartmentId { get; set; }
        public int? ToAssignedEmployeeId { get; set; }
        public int? ToAssetLocationId { get; set; }
        public int ToAssetStatusId { get; set; }

        public string Reason { get; set; } = string.Empty;
        public string? Remarks { get; set; }

        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }

        public Asset? Asset { get; set; }
        public CommonCode? MovementType { get; set; }

        public Company? FromCompany { get; set; }
        public Department? FromDepartment { get; set; }
        public Employee? FromAssignedEmployee { get; set; }
        public CommonCode? FromAssetLocation { get; set; }
        public CommonCode? FromAssetStatus { get; set; }

        public Company? ToCompany { get; set; }
        public Department? ToDepartment { get; set; }
        public Employee? ToAssignedEmployee { get; set; }
        public CommonCode? ToAssetLocation { get; set; }
        public CommonCode? ToAssetStatus { get; set; }
    }
}
