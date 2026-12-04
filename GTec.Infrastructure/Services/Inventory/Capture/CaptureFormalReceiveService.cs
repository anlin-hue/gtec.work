using System.Data;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GTec.Infrastructure.Services.Inventory.Capture;

public sealed class CaptureFormalReceiveService(ApplicationDbContext db, ICaptureAccessService access, ICaptureAuditService audit,
    ICaptureValidationService validation, ICaptureStateService states, IInventoryFoundationService receiving,
    ILogger<CaptureFormalReceiveService> logger) : CaptureServiceSupport(db,access,audit), ICaptureFormalReceiveService
{
    private static void Selection(FormalReceiveRequest input)
    {
        if (input.Rows is null || input.Rows.Count is <1 or >100 || input.Rows.Any(x=>x.Id<1) || input.Rows.Select(x=>x.Id).Distinct().Count()!=input.Rows.Count)
            throw new CaptureRuleException("Selection");
    }
    public async Task<FormalReceivePreview> PreviewAsync(FormalReceiveRequest input,string userId,CancellationToken ct=default)
    {
        await RequireAsync(userId,ct:ct); await RequireAsync(userId,CapturePermissions.Convert,ct); Selection(input);
        var rows=new List<FormalReceiveRow>(); var issues=new CaptureValidationResult();
        if (!InventoryCodes.BatchTypes.Contains(input.ReceiptSource) || !await Db.CommonCodes.AnyAsync(x=>x.CodeType==InventoryCodes.ReceiptSourceCodeType && x.Code==input.ReceiptSource && x.IsActive,ct)) issues.Error("ReceiptSource");
        if (input.ReceiveDate==default || input.ReceiveDate.Date>DateTime.UtcNow.AddDays(1).Date) issues.Error("ReceiveDate");
        foreach(var selection in input.Rows.OrderBy(x=>x.Id))
        {
            var d=await Db.InventoryCaptureDrafts.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==selection.Id,ct) ?? throw new CaptureRuleException("NotFound");
            var s=await Db.InventoryCaptureSessions.AsNoTracking().SingleAsync(x=>x.Id==d.SessionId,ct);
            var check=await validation.ValidateDraftAsync(d,CaptureValidationStage.FormalReceive,userId,ct);
            if (Convert.ToBase64String(d.RowVersion)!=selection.Version) check.Error("Concurrency",id:d.Id);
            if (s.StatusCode!="Reviewing") check.Error("SessionStatus",id:d.Id);
            var sku=await Db.LiveProductSkus.AsNoTracking().Include(x=>x.Product).ThenInclude(x=>x.InternalProfile).SingleOrDefaultAsync(x=>x.Id==d.ItemId,ct);
            var unit=await Db.Units.AsNoTracking().Where(x=>x.Id==d.UnitId).Select(x=>x.UnitName).SingleOrDefaultAsync(ct);
            var warehouse=await Db.Warehouses.AsNoTracking().Where(x=>x.Id==d.WarehouseId).Select(x=>x.WarehouseCode+" / "+x.WarehouseName).SingleOrDefaultAsync(ct);
            var location=await Db.WarehouseLocations.AsNoTracking().Where(x=>x.Id==d.WarehouseLocationId).Select(x=>x.LocationCode).SingleOrDefaultAsync(ct);
            var bin=await Db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==d.BinId,ct);
            var serial=Text(selection.SerialNumber); var required=sku?.Product.InternalProfile?.IsSerialManaged==true;
            if (serial?.Length>100 || (required && (d.Quantity!=1 || serial==null || await Db.InventoryLots.AnyAsync(x=>x.ProductSkuId==d.ItemId && x.SerialNumber==serial,ct))) || (!required && serial!=null)) check.Error("SerialNumber", "SerialNumber",d.Id);
            if (bin!=null && selection.BinVersion!=null && Convert.ToBase64String(bin.RowVersion)!=selection.BinVersion) check.Error("BinPositionChanged","BinId",d.Id);
            rows.Add(new(new(d.Id,Convert.ToBase64String(d.RowVersion),bin==null?null:Convert.ToBase64String(bin.RowVersion),serial),s.Id,s.Name,d.ItemId,sku?.SkuCode,
                sku?.Product.ProductName,d.Specification,d.Quantity,d.UnitId,unit,d.WarehouseId,warehouse,d.WarehouseLocationId,location,d.BinId,bin?.BinCode,d.SourceType,required,check.Issues));
        }
        if(rows.Select(x=>x.SessionId).Distinct().Count()!=1) issues.Error("SameSession");
        if(rows.Select(x=>x.WarehouseId).Distinct().Count()!=1) issues.Error("SameWarehouse");
        foreach(var group in rows.Where(x=>x.SerialRequired && x.Selection.SerialNumber!=null).GroupBy(x=>new{x.ItemId,x.Selection.SerialNumber}).Where(g=>g.Count()>1))
            foreach(var row in group) issues.Error("SerialNumber","SerialNumber",row.Selection.Id);
        var first=rows[0]; var session=await Db.InventoryCaptureSessions.AsNoTracking().SingleAsync(x=>x.Id==first.SessionId,ct);
        if(input.SessionId.HasValue && input.SessionId!=session.Id) issues.Error("SameSession");
        if(input.SessionVersion!=null && input.SessionVersion!=Convert.ToBase64String(session.RowVersion)) issues.Error("Concurrency");
        return new(session.Id,session.Name,Convert.ToBase64String(session.RowVersion),input.ReceiptSource,input.ReceiveDate.Date,rows,issues.Issues);
    }
    private async Task<FormalReceiveResult> ResultAsync(int batchId,int sessionId,int count,bool replay,CancellationToken ct)
    {
        var batch=await Db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x=>x.Id==batchId,ct);
        var status=await Db.InventoryCaptureSessions.AsNoTracking().Where(x=>x.Id==sessionId).Select(x=>x.StatusCode).SingleAsync(ct);
        var remaining=await Db.InventoryCaptureDrafts.CountAsync(x=>x.SessionId==sessionId&&!x.IsDeleted&&!x.IsExcluded&&x.StatusCode!="Converted",ct);
        return new(batch.Id,batch.BatchCode,count,sessionId,status,remaining,replay);
    }
    public async Task<FormalReceiveResult> ConvertAsync(FormalReceiveRequest input,string userId,CancellationToken ct=default)
    {
        await RequireAsync(userId,ct:ct);await RequireAsync(userId,CapturePermissions.Convert,ct);Selection(input);
        if (!input.Confirmed || input.OperationId==Guid.Empty || input.SessionId is null || input.SessionVersion is null) throw new CaptureRuleException("OfficeConfirm");
        var op=input.OperationId.ToString("N");
        try
        {
            return await AtomicAsync(async()=>
            {
                // Lock the session first, then selected drafts and containers in ID order. All mutations finish in this transaction.
                var session=await Db.InventoryCaptureSessions.FromSqlInterpolated($"SELECT * FROM inv.InventoryCaptureSession WITH (UPDLOCK,HOLDLOCK) WHERE Id={input.SessionId.Value}").SingleOrDefaultAsync(ct) ?? throw new CaptureRuleException("NotFound");
                var previous=await Db.CaptureDraftFormalReceiveLinks.AsNoTracking().Where(x=>x.OperationId==op).ToListAsync(ct);
                if(previous.Count>0)
                {
                    if(previous.Count!=input.Rows.Count || previous.Any(x=>x.CreatedBy!=userId || !input.Rows.Any(r=>r.Id==x.DraftId))) throw new CaptureRuleException("OperationMismatch");
                    var items=await Db.OpeningBalanceItems.AsNoTracking().Where(x=>previous.Select(l=>l.OpeningBalanceItemId).Contains(x.Id)).ToListAsync(ct);
                    if(items.Select(x=>x.OpeningBalanceBatchId).Distinct().Count()!=1 || items.Any(x=>x.Status!="Posted") || !await Db.InventoryCaptureDrafts.AllAsync(x=>!input.Rows.Select(r=>r.Id).Contains(x.Id)||x.SessionId==session.Id,ct)) throw new CaptureRuleException("ConvertedInconsistent");
                    var existingBatch=await Db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x=>x.Id==items[0].OpeningBalanceBatchId,ct);
                    if(existingBatch.BatchType!=input.ReceiptSource || existingBatch.OpeningDate.Date!=input.ReceiveDate.Date || items.Any(i=>Text(i.SerialNumber)!=Text(input.Rows.Single(r=>r.Id==previous.Single(l=>l.OpeningBalanceItemId==i.Id).DraftId).SerialNumber))) throw new CaptureRuleException("OperationMismatch");
                    return await ResultAsync(items[0].OpeningBalanceBatchId,session.Id,previous.Count,true,ct);
                }
                Version(session,session.RowVersion,input.SessionVersion);
                if(session.IsDeleted || session.StatusCode!="Reviewing") throw new CaptureRuleException("SessionReadOnly");
                var drafts=new List<InventoryCaptureDraft>();
                foreach(var row in input.Rows.OrderBy(x=>x.Id))
                {
                    var d=await Db.InventoryCaptureDrafts.FromSqlInterpolated($"SELECT * FROM inv.InventoryCaptureDraft WITH (UPDLOCK,HOLDLOCK) WHERE Id={row.Id}").SingleOrDefaultAsync(ct) ?? throw new CaptureRuleException("NotFound");
                    if(d.SessionId!=session.Id) throw new CaptureRuleException("SameSession");
                    Version(d,d.RowVersion,row.Version); await UnconvertedAsync(d,ct);drafts.Add(d);
                }
                foreach(var binId in drafts.Where(x=>x.BinId.HasValue).Select(x=>x.BinId!.Value).Distinct().Order())
                {
                    var bin=await Db.WarehouseBins.FromSqlInterpolated($"SELECT * FROM inv.WarehouseBin WITH (UPDLOCK,HOLDLOCK) WHERE Id={binId}").SingleOrDefaultAsync(ct) ?? throw new CaptureRuleException("BinNotFound");
                    foreach(var d in drafts.Where(x=>x.BinId==binId))
                    {
                        var row=input.Rows.Single(x=>x.Id==d.Id);
                        if(row.BinVersion==null || row.BinVersion!=Convert.ToBase64String(bin.RowVersion) || bin.CurrentWarehouseLocationId!=d.WarehouseLocationId)
                            throw new CaptureRuleException("BinPositionChanged",new CaptureValidationResult { Issues = { new("BinPositionChanged",CaptureSeverity.Error,"BinId",d.Id) } });
                    }
                }
                var preview=await PreviewAsync(input,userId,ct);
                var checks=new CaptureValidationResult(); checks.Issues.AddRange(preview.Issues);checks.Issues.AddRange(preview.Rows.SelectMany(x=>x.Issues.Select(i=>i with {EntityId=x.Selection.Id})));
                Valid(checks);
                if(!input.AcceptWarnings && checks.Issues.Any(x=>x.Severity==CaptureSeverity.Warning)) throw new CaptureRuleException("WarningConfirm",checks);
                var sequence=await Db.NumberingSequences.FromSqlInterpolated($"SELECT * FROM com.NumberingSequence WITH (UPDLOCK,HOLDLOCK) WHERE DocType={"INV_RECEIVE"} AND Year=0").SingleOrDefaultAsync(ct);
                if(sequence==null || !sequence.IsActive || sequence.CurrentNo<0 || sequence.CurrentNo==int.MaxValue || sequence.Padding is <1 or >12 || string.IsNullOrWhiteSpace(sequence.Prefix)) throw new CaptureRuleException("ReceiveNumbering");
                sequence.CurrentNo++;sequence.UpdatedAt=DateTime.UtcNow;
                var code=sequence.Prefix+"-"+sequence.CurrentNo.ToString().PadLeft(sequence.Padding,'0');
                if(await Db.OpeningBalanceBatches.AnyAsync(x=>x.BatchCode==code,ct)) throw new CaptureRuleException("ReceiveNumbering");
                var batch=await receiving.CreateBatchAsync(new(drafts[0].WarehouseId!.Value,code,code,input.ReceiptSource,input.ReceiveDate,$"Capture {session.SessionCode}"),userId,ct);
                var pairs=new List<(InventoryCaptureDraft Draft,OpeningBalanceItem Item,string Before)>();
                foreach(var d in drafts)
                {
                    var source=Text(d.Note);if(source?.Length>1000)source=source[..1000];
                    var item=await receiving.CreateItemAsync(new(batch.Id,d.ItemId,d.WarehouseLocationId,d.Quantity!.Value,0,0,0,null,input.Rows.Single(x=>x.Id==d.Id).SerialNumber,source,d.BinId),userId,ct);
                    pairs.Add((d,item,Json(d)));
                }
                await receiving.PrepareBatchAsync(batch.Id,userId,ct);await receiving.PostReceiveAsync(batch.Id,userId,ct);
                foreach(var (d,item,before) in pairs)
                {
                    var transaction=await Db.InventoryTransactions.SingleAsync(x=>x.OpeningBalanceItemId==item.Id&&x.TransactionType=="Receive"&&x.InventoryStatus=="Available",ct);
                    Db.CaptureDraftFormalReceiveLinks.Add(new(){DraftId=d.Id,OpeningBalanceItemId=item.Id,InventoryTransactionId=transaction.Id,SourceType=d.SourceType,Quantity=d.Quantity!.Value,OperationId=op,CreatedBy=userId,CreatedAt=DateTime.UtcNow});
                    CaptureStateService.FinalizeDirectReceive(d,userId);
                    await AuditAsync(userId,d,d.Id,CaptureActions.FormalReceiveConverted,before,null,op,ct);
                }
                await audit.AddPendingAsync(new(userId,nameof(OpeningBalanceBatch),batch.Id,"Capture.BatchPosted",null,Json(new{batch.BatchCode,Count=pairs.Count}),null,op),ct);
                Touch(session,userId);await Db.SaveChangesAsync(ct);
                await states.TryCompleteAfterReceiveAsync(session.Id,userId,ct);
                return await ResultAsync(batch.Id,session.Id,pairs.Count,false,ct);
            },ct,IsolationLevel.Serializable);
        }
        catch(Exception ex)
        {
            logger.LogWarning(ex,"Formal receive failed: session {SessionId}, operation {OperationId}",input.SessionId,op);
            if(ex is OperationCanceledException) throw;
            if(ex is CaptureRuleException or CaptureConcurrencyException) throw;
            if(ex is DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number:2601 or 2627 or 1205 } }) throw new CaptureConcurrencyException(ex);
            throw new CaptureRuleException("FormalReceiveFailed");
        }
    }
}
