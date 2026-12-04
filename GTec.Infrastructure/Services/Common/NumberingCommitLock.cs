using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
namespace GTec.Infrastructure.Services.Common;
public static class NumberingCommitLock
{
    public static async Task AcquireAsync(ApplicationDbContext db, string scope, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction == null || db.Database.CurrentTransaction.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("Number allocation requires a Serializable create transaction.");
        var resource = "GTec.Numbering." + scope;
        await db.Database.ExecuteSqlInterpolatedAsync($@"
DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @result < 0 THROW 51000, 'Number allocation lock could not be acquired.', 1;", ct);
    }
}
