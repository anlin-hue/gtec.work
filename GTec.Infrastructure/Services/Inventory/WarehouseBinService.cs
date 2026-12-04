using System.Data;
using System.Globalization;
using System.Text.Json;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Inventory;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class WarehouseBinService(ApplicationDbContext db, IInventoryLocationValidationService storage, IAuditLogService audit) : IWarehouseBinService
{
    public Task<WarehouseBin?> FindByCodeAsync(string binCode, CancellationToken ct = default) =>
        db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x => x.BinCode == binCode.Trim().ToUpperInvariant(), ct);

    public async Task<WarehouseBin> CreateAsync(CreateWarehouseBinRequest request, string? userId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Bin creation owns its numbering transaction.");
        var name = string.IsNullOrWhiteSpace(request.BinName) ? null : request.BinName.Trim();
        if (name?.Length > 150) throw new InventoryStorageException("TextTooLong");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await storage.ValidateStorageTargetAsync(request.CurrentWarehouseLocationId, null, ct: ct);
        // Lock the existing generic sequence until the bin and optional initial history are committed.
        var sequence = await db.NumberingSequences.FromSqlInterpolated(
            $"SELECT * FROM [com].[NumberingSequence] WITH (UPDLOCK,HOLDLOCK) WHERE [DocType]={InventoryCodes.BinNumberingDocType} AND [Year]=0")
            .SingleOrDefaultAsync(ct) ?? throw new InvalidOperationException("請先套用 657Fix02 Phase1 SQL 的 Bin 編號設定。");
        if (!sequence.IsActive || sequence.Prefix != "BIN" || sequence.Padding != 4 || sequence.CurrentNo < 0)
            throw new InvalidOperationException("Bin 編號設定不符合 INV_BIN／Year=0／BIN／Padding=4。");
        sequence.CurrentNo = checked(sequence.CurrentNo + 1);
        sequence.UpdatedAt = DateTime.UtcNow;
        var code = sequence.Prefix + "-" + sequence.CurrentNo.ToString("D" + sequence.Padding, CultureInfo.InvariantCulture);
        if (await db.WarehouseBins.AnyAsync(x => x.BinCode == code, ct))
            throw new InvalidOperationException("Bin 編號已使用，請核對編號序列；不可重用退役箱號。");
        var now = DateTime.UtcNow; var operation = Guid.NewGuid().ToString("N");
        var bin = new WarehouseBin { BinCode = code, BinName = name, CurrentWarehouseLocationId = request.CurrentWarehouseLocationId,
            Status = request.CurrentWarehouseLocationId.HasValue ? InventoryCodes.BinStatuses.Active : InventoryCodes.BinStatuses.Unassigned,
            CreatedAt = now, CreatedBy = userId };
        db.WarehouseBins.Add(bin);
        await db.SaveChangesAsync(ct);
        if (request.CurrentWarehouseLocationId.HasValue)
        {
            db.WarehouseBinMovements.Add(new WarehouseBinMovement { BinId = bin.Id, ToWarehouseLocationId = request.CurrentWarehouseLocationId,
                MovedAt = now, MovedBy = userId, Reason = "Initial assignment", OperationId = operation, CreatedAt = now, CreatedBy = userId });
            await db.SaveChangesAsync(ct);
        }
        await LogAsync(bin, "Inventory.Bin.Create", null, null, operation, userId, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return bin;
    }

    public async Task<WarehouseBin> GetAsync(int id, CancellationToken ct = default) =>
        await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new InventoryStorageException("BinNotFound");
    public async Task<IReadOnlyList<WarehouseBinRow>> SearchAsync(string? keyword, int? locationId = null, bool includeRetired = false, CancellationToken ct = default)
    {
        var q = (keyword ?? "").Trim();
        if (q.Length > 150) throw new InventoryStorageException("Input");
        return await db.WarehouseBins.AsNoTracking().Where(x => (includeRetired || (x.IsActive && x.Status != "Retired"))
            && (!locationId.HasValue || (x.CurrentWarehouseLocationId == locationId && x.Status == "Active"))
            && (q == "" || x.BinCode.Contains(q) || (x.BinName != null && x.BinName.Contains(q))))
            .OrderBy(x => x.BinCode).Take(200).Select(x => new WarehouseBinRow(x.Id, x.BinCode, x.BinName, x.CurrentWarehouseLocationId,
                db.WarehouseLocations.Where(l => l.Id == x.CurrentWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(), x.Status,
                db.InventoryBalances.Any(b => b.BinId == x.Id && b.Quantity != 0), Convert.ToBase64String(x.RowVersion))).ToListAsync(ct);
    }
    // Read-only normalization from the same formal INV_BIN settings used by CreateAsync.
    public async Task<string> NormalizeCodeNumberAsync(string number, CancellationToken ct = default)
    {
        if (!long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < 0)
            throw new InventoryStorageException("Input");
        var sequence = await db.NumberingSequences.AsNoTracking()
            .SingleOrDefaultAsync(x => x.DocType == InventoryCodes.BinNumberingDocType && x.Year == 0, ct);
        if (sequence == null || sequence.Prefix != "BIN" || sequence.Padding != 4)
            throw new InventoryStorageException("Input");
        return sequence.Prefix + "-" + value.ToString("D" + sequence.Padding, CultureInfo.InvariantCulture);
    }

    // Management list only. Existing picker SearchAsync and all write operations stay unchanged.
    public async Task<WarehouseBinPage> SearchPageAsync(string? keyword, bool includeRetired, int page, int pageSize, string sort, bool descending, CancellationToken ct = default, bool exactBinCode = false)
    {
        var term = (keyword ?? "").Trim();
        term = term[..Math.Min(term.Length, 150)];
        pageSize = pageSize is 20 or 50 or 100 ? pageSize : 20;
        sort = sort is "BinCode" or "BinName" or "Location" or "Status" ? sort : "BinCode";
        var query = from bin in db.WarehouseBins.AsNoTracking()
                    join location in db.WarehouseLocations.AsNoTracking() on bin.CurrentWarehouseLocationId equals (int?)location.Id into locations
                    from location in locations.DefaultIfEmpty()
                    where (includeRetired || (bin.IsActive && bin.Status != "Retired"))
                        && (term == "" || (exactBinCode ? bin.BinCode == term : bin.BinCode.Contains(term) || (bin.BinName != null && bin.BinName.Contains(term))))
                    select new { Bin = bin, LocationCode = location == null ? null : location.LocationCode };
        var count = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(count / (double)pageSize)));
        var ordered = sort switch {
            "BinName" => descending ? query.OrderByDescending(x => x.Bin.BinName) : query.OrderBy(x => x.Bin.BinName),
            "Location" => descending ? query.OrderByDescending(x => x.LocationCode) : query.OrderBy(x => x.LocationCode),
            "Status" => descending ? query.OrderByDescending(x => x.Bin.Status) : query.OrderBy(x => x.Bin.Status),
            _ => descending ? query.OrderByDescending(x => x.Bin.BinCode) : query.OrderBy(x => x.Bin.BinCode)
        };
        var rows = await ordered.ThenBy(x => x.Bin.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new WarehouseBinRow(x.Bin.Id, x.Bin.BinCode, x.Bin.BinName, x.Bin.CurrentWarehouseLocationId,
                x.LocationCode, x.Bin.Status, db.InventoryBalances.Any(b => b.BinId == x.Bin.Id && b.Quantity != 0),
                Convert.ToBase64String(x.Bin.RowVersion))).ToListAsync(ct);
        return new WarehouseBinPage(rows, count, page, pageSize, sort, descending);
    }
    public Task<WarehouseBin> EditAsync(int id, WarehouseBinChange r, string? userId, CancellationToken ct = default) => ChangeAsync(id, r, "Edit", userId, ct);
    public Task<WarehouseBin> MoveAsync(int id, WarehouseBinChange r, string? userId, CancellationToken ct = default) => ChangeAsync(id, r, "Move", userId, ct);
    public Task<WarehouseBin> RetireAsync(int id, WarehouseBinChange r, string? userId, CancellationToken ct = default) => ChangeAsync(id, r, "Retire", userId, ct);
    public Task<WarehouseBin> ReactivateAsync(int id, WarehouseBinChange r, string? userId, CancellationToken ct = default) => ChangeAsync(id, r, "Reactivate", userId, ct);
    private async Task<WarehouseBin> ChangeAsync(int id, WarehouseBinChange r, string action, string? userId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var bin = await db.WarehouseBins.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new InventoryStorageException("BinNotFound");
            byte[] version;
            try { version = Convert.FromBase64String(r.Version ?? ""); } catch (FormatException) { throw new InventoryStorageException("ConcurrencyConflict"); }
            if (version.Length == 0 || !version.SequenceEqual(bin.RowVersion)) throw new InventoryStorageException("ConcurrencyConflict");
            db.Entry(bin).Property(x => x.RowVersion).OriginalValue = version;
            var before = Snapshot(bin); var now = DateTime.UtcNow; var operation = Guid.NewGuid().ToString("N");
            var reason = r.Reason?.Trim();
            if (action != "Edit" && (string.IsNullOrEmpty(reason) || reason.Length > 1000)) throw new InventoryStorageException("BinMoveReasonRequired");
            if (r.Remark?.Length > 1000) throw new InventoryStorageException("TextTooLong");
            if (action == "Reactivate")
            {
                if (bin.Status != InventoryCodes.BinStatuses.Retired) throw new InventoryStorageException("BinMustBeRetired");
                await storage.ValidateStorageTargetAsync(bin.CurrentWarehouseLocationId, null, ct: ct);
                bin.IsActive = true;
                bin.Status = bin.CurrentWarehouseLocationId.HasValue ? InventoryCodes.BinStatuses.Active : InventoryCodes.BinStatuses.Unassigned;
            }
            else
            {
                if (bin.Status == InventoryCodes.BinStatuses.Retired) throw new InventoryStorageException("BinRetired");
                if (!bin.IsActive) throw new InventoryStorageException("BinInactive");
                if (action == "Edit")
                {
                    var name = string.IsNullOrWhiteSpace(r.BinName) ? null : r.BinName.Trim();
                    if (name?.Length > 150) throw new InventoryStorageException("TextTooLong");
                    bin.BinName = name;
                }
                else if (action == "Retire")
                {
                    if (await db.InventoryBalances.AnyAsync(x => x.BinId == id && x.Quantity != 0, ct)) throw new InventoryStorageException("BinHasInventoryCannotRetire");
                    bin.IsActive = false; bin.Status = InventoryCodes.BinStatuses.Retired;
                }
                else if (action == "Move")
                {
                    if (bin.CurrentWarehouseLocationId == r.ToWarehouseLocationId) throw new InventoryStorageException("BinMoveSameLocation");
                    await storage.ValidateStorageTargetAsync(r.ToWarehouseLocationId, null, ct: ct);
                    var balances = await db.InventoryBalances.Where(x => x.BinId == id).ToListAsync(ct);
                    if (!r.ToWarehouseLocationId.HasValue && balances.Any(x => x.Quantity != 0)) throw new InventoryStorageException("BinHasInventoryCannotUnassign");
                    if (balances.Any(x => x.Quantity != 0 && x.WarehouseLocationId != bin.CurrentWarehouseLocationId)) throw new InventoryStorageException("BinBalanceLocationMismatch");
                    // Empty balance rows retain their last fixed location while unassigned; the next assignment updates all of them.
                    if (r.ToWarehouseLocationId.HasValue) foreach (var balance in balances) { balance.WarehouseLocationId = r.ToWarehouseLocationId.Value; balance.UpdatedAt = now; balance.UpdatedBy = userId; }
                    db.WarehouseBinMovements.Add(new WarehouseBinMovement { BinId = id, FromWarehouseLocationId = bin.CurrentWarehouseLocationId,
                        ToWarehouseLocationId = r.ToWarehouseLocationId, MovedAt = now, MovedBy = userId, Reason = reason!, Remark = r.Remark,
                        OperationId = operation, CreatedAt = now, CreatedBy = userId });
                    bin.CurrentWarehouseLocationId = r.ToWarehouseLocationId;
                    bin.Status = r.ToWarehouseLocationId.HasValue ? InventoryCodes.BinStatuses.Active : InventoryCodes.BinStatuses.Unassigned;
                }
            }
            bin.UpdatedAt = now; bin.UpdatedBy = userId;
            await LogAsync(bin, "Inventory.Bin." + action, before, reason, operation, userId, ct);
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return bin;
        }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); throw new InventoryStorageException("ConcurrencyConflict"); }
        catch { db.ChangeTracker.Clear(); throw; }
    }
    private static string Snapshot(WarehouseBin b) => JsonSerializer.Serialize(new { b.Id,b.BinCode,b.BinName,b.CurrentWarehouseLocationId,b.Status,b.IsActive,b.CreatedAt,b.CreatedBy,b.UpdatedAt,b.UpdatedBy });
    private Task LogAsync(WarehouseBin bin, string action, string? before, string? reason, string operation, string? userId, CancellationToken ct) =>
        audit.AddPendingAsync(new AuditLogCreateDto { Action = action, TargetType = nameof(WarehouseBin), TargetId = bin.Id.ToString(), TargetCode = bin.BinCode,
            ActorUserId = userId, OccurredAtUtc = DateTime.UtcNow, OldValuesJson = before, NewValuesJson = Snapshot(bin),
            DataJson = JsonSerializer.Serialize(new { OperationId = operation, Reason = reason }), Remark = reason?.Length > 500 ? reason[..500] : reason }, ct);
    public async Task<IReadOnlyList<WarehouseBinHistory>> HistoryAsync(int id, CancellationToken ct = default) =>
        await db.WarehouseBinMovements.AsNoTracking().Where(x => x.BinId == id).OrderByDescending(x => x.MovedAt).ThenByDescending(x => x.Id).Take(200)
            .Select(x => new WarehouseBinHistory(x.Id, db.WarehouseLocations.Where(l => l.Id == x.FromWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                db.WarehouseLocations.Where(l => l.Id == x.ToWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(), x.MovedAt, x.MovedBy, x.Reason, x.Remark, x.OperationId)).ToListAsync(ct);
}
