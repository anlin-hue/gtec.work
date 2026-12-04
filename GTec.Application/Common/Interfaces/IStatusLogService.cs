using System.Threading;
using System.Threading.Tasks;
using GTec.Application.Common.Models;

namespace GTec.Application.Common.Interfaces
{
    public interface IStatusLogService
    {
        /// <summary>
        /// 新增一筆狀態異動紀錄，並立即 SaveChanges。
        /// </summary>
        Task AddAsync(
            StatusLogCreateDto input,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 新增一筆狀態異動紀錄，但不立即 SaveChanges。
        /// 適合與主檔狀態異動放在同一個交易中，由呼叫端統一 SaveChanges。
        /// </summary>
        Task AddPendingAsync(
            StatusLogCreateDto input,
            CancellationToken cancellationToken = default);
    }
}
