using System.Data;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.Numbering;

public static class DailyDocumentNumberGenerator
{
    public static async Task<string> NextAsync(ApplicationDbContext db, string docType, string prefix, DateTime localDate, CancellationToken cancellationToken = default)
    {
        var date = localDate.Date;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var sequence = await db.DailyNumberingSequences.FirstOrDefaultAsync(x => x.DocType == docType && x.SequenceDate == date, cancellationToken);
        if (sequence == null)
        {
            var textPrefix = $"{prefix}-{date:yyMMdd}-";
            var purchaseNos = await db.PurchasePaymentRequests.AsNoTracking().Where(x => x.RequestNo.StartsWith(textPrefix)).Select(x => x.RequestNo).ToListAsync(cancellationToken);
            var formNos = await db.ElectronicPaymentRequests.AsNoTracking().Where(x => x.RequestNo.StartsWith(textPrefix)).Select(x => x.RequestNo).ToListAsync(cancellationToken);
            var maxExisting = purchaseNos.Concat(formNos)
                .Select(x => x.Length > textPrefix.Length && int.TryParse(x[textPrefix.Length..], out var n) ? n : 0)
                .DefaultIfEmpty(0).Max();
            sequence = new DailyNumberingSequence { DocType = docType, SequenceDate = date, CurrentNo = maxExisting + 1, Padding = 3, CreatedAt = DateTime.UtcNow };
            db.DailyNumberingSequences.Add(sequence);
        }
        else
        {
            sequence.CurrentNo += 1;
            sequence.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return $"{prefix}-{date:yyMMdd}-{sequence.CurrentNo.ToString(new string('0', sequence.Padding))}";
    }
}
