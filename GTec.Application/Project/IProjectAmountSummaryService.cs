using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    /// <summary>
    /// 專案合約 / 預算 / 請款金額的共用統計服務。
    /// 畫面與報表需要即時統計時應使用此服務；需要保留版本歷史時，應將結果寫入 Snapshot 欄位。
    /// 統計服務會套用有效合約、有效請款與有效估驗白名單狀態，避免草稿或取消資料混入統計。
    /// </summary>
    public interface IProjectAmountSummaryService
    {
        Task<ProjectAmountSummaryDto> GetSummaryAsync(int projectId, CancellationToken cancellationToken = default);
        Task<IReadOnlyDictionary<int, ProjectAmountSummaryDto>> GetSummariesAsync(IEnumerable<int> projectIds, CancellationToken cancellationToken = default);
    }
}
