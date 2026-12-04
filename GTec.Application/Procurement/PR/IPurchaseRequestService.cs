using GTec.Application.Common.Authorization;
using GTec.Application.Common.Models;
using GTec.Application.Procurement.PR.Dtos;

namespace GTec.Application.Procurement.PR
{
    /// <summary>
    /// 採購申請單 (PR) 應用服務介面。
    /// 目前先提供：清單查詢、單筆查詢、建立 / 修改草稿，以及基本狀態流程：
    /// 草稿 → 紙本送簽 → 紙本完成 / 退回 → 採購接手。
    /// </summary>
    public interface IPurchaseRequestService
    {
        Task<PurchaseRequestDto?> GetByIdAsync(
            int id,
            string currentUserId,
            CancellationToken cancellationToken = default);

        Task<PurchaseRequestDto?> GetByIdAsync(
            int id,
            string currentUserId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default);

        Task<PagedResult<PurchaseRequestListItemDto>> GetListAsync(
            PurchaseRequestListFilterDto filter,
            string currentUserId,
            CancellationToken cancellationToken = default);

        Task<PagedResult<PurchaseRequestListItemDto>> GetListAsync(
            PurchaseRequestListFilterDto filter,
            string currentUserId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 建立新的採購申請草稿。
        /// </summary>
        Task<PurchaseRequestDto> CreateDraftAsync(
            PurchaseRequestCreateDto dto,
            string currentUserId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 僅依表頭必要欄位先建立 DRAFT 主檔，供新增明細／建議廠商前取得 PurchaseRequestId。
        /// </summary>
        Task<PurchaseRequestDto> CreateHeaderDraftAsync(
            PurchaseRequestCreateDto dto,
            string currentUserId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 更新已存在的草稿 (或退回單)。
        /// </summary>
        Task<PurchaseRequestDto> UpdateDraftAsync(
            int id,
            PurchaseRequestCreateDto dto,
            string currentUserId,
            bool allowOwnerOverride = false,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 將草稿 / 退回單送出審核。
        /// </summary>
        Task SubmitAsync(
            int id,
            string currentUserId,
            bool allowOwnerOverride = false,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 確認實際紙本簽核已完成。此動作僅記錄紙本結果，不代表系統操作者為實際核准人。
        /// </summary>
        Task ConfirmPaperApprovalAsync(
            int id,
            string currentUserId,
            string? comment,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 依紙本簽核結果退回申請人修改。
        /// </summary>
        Task ReturnPaperApprovalAsync(
            int id,
            string currentUserId,
            string reason,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 作廢申請單。
        /// </summary>
        Task CancelAsync(
            int id,
            string currentUserId,
            string? reason,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 紙本核准後由採購人員接手，建立採購作業主檔並指定承辦人。
        /// </summary>
        Task<ProcurementStartResultDto> AcceptProcurementAsync(
            int id,
            string currentUserId,
            CancellationToken cancellationToken = default);
    }
}
