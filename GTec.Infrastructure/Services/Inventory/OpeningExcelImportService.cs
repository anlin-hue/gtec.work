using System.Diagnostics;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using GTec.Application.Inventory;
using GTec.Application.Storage.Dtos;
using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Inventory;

public sealed class OpeningExcelImportService(ApplicationDbContext db,IInventoryFoundationService core,IMaterialMatchingService matching,IInventoryStorageMessages messages,GTec.Application.Storage.Interfaces.IFileStorageAppService files,ILogger<OpeningExcelImportService> logger,IOpeningImageAiRecognizer ai,OpeningSourceDeletionService sourceDeletion):IOpeningExcelImportService
{
    // 661 collection uses the existing Capture Session/Import/File/Draft tables.
    private static readonly string[] CollectionHeaders=["資材分類","品名","品牌","型號規格","工程用語","材質","單位","數量","LocationCode","BinCode","包裝","備註"];
    public byte[] CollectionTemplate()
    {
        using var book=new XLWorkbook();var sheet=book.Worksheets.Add("匯入資料");
        for(var c=0;c<CollectionHeaders.Length;c++)sheet.Cell(1,c+1).SetValue(CollectionHeaders[c]);
        sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);
        sheet.Columns(1,12).Width=22;sheet.Column(4).Width=35;sheet.Column(12).Width=40;
        sheet.Columns(1,12).Style.NumberFormat.Format="@";
        var guide=book.Worksheets.Add("填寫說明");
        string[] notes=["661 Excel 資料收集：只建立 Session 與 Staging，不建立批次或正式主檔。","請填寫「匯入資料」工作表，第 1 列為 Header，第 2 列起為資料。","必填：品名、單位、數量；數量須為大於 0 的有效數字。","其他 9 欄選填；Header 前後空白會 Trim，順序不限，選填欄可刪除。","缺必填 Header 或重複 Header：整份 Failed；額外欄位忽略、不寫入 Staging。","品牌、單位、分類、LocationCode、BinCode 找不到或箱位關係不一致為 Warning，仍接受。","型號規格原文保留，不進行格式推測、正規化、Product/SKU/AI/Alias Matching。","單位與品牌未知時不自動建立主檔；Warehouse 留到入庫前整理。","完全空白列忽略；有任意資料但缺必填值為 Error，不建立 Staging。","Success 無警告；Warning 列仍接受；Accepted=Success+Warning；Total=Accepted+Error。","僅支援單一 .xlsx，最多 10 MB、2000 資料列、100 欄；只讀公式快取、不執行公式。","請用純文字數量或數值；小數點使用 .，千分位逗號需正確三位分組。"];
        for(var i=0;i<notes.Length;i++)guide.Cell(i+1,1).SetValue(notes[i]);
        guide.Column(1).Width=110;guide.Column(1).Style.Alignment.WrapText=true;guide.RowsUsed().AdjustToContents();
        using var output=new MemoryStream();book.SaveAs(output);return output.ToArray();
    }
    public ExcelCollectionData ParseCollection(Stream file)
    {
        var parseClock=Stopwatch.StartNew();
        var data=new ExcelCollectionData();
        try
        {
            using(var archive=new ZipArchive(file,ZipArchiveMode.Read,true))
                if(archive.Entries.Count>5000||archive.Entries.Sum(x=>x.Length)>64L*1024*1024)
                    throw new InvalidDataException("Excel 解壓內容過大，請拆分檔案。");
            file.Position=0;using var book=new XLWorkbook(file);
            LogCollectionStage(parseClock,"WorkbookOpened");
            if(!book.TryGetWorksheet("匯入資料",out var sheet))throw new InvalidDataException("缺少「匯入資料」工作表。");
            var used=sheet.RangeUsed(XLCellsUsedOptions.Contents);
            if(used is null)throw new InvalidDataException("Excel 沒有 Header。");
            int lastRow=used.RangeAddress.LastAddress.RowNumber,lastCol=used.RangeAddress.LastAddress.ColumnNumber;
            if(lastCol>MaximumColumns||lastRow>MaximumRows+1)throw new InvalidDataException("最多 100 欄、2000 資料列，請拆分檔案。");
            static string Text(IXLCell cell)=>cell.HasFormula?cell.CachedValue.ToString(CultureInfo.InvariantCulture):cell.GetFormattedString(CultureInfo.InvariantCulture);
            var headers=Enumerable.Range(1,lastCol).Select(c=>Text(sheet.Cell(1,c)).Trim()).ToArray();
            data.OriginalHeader=Enumerable.Range(0,lastCol).ToDictionary(c=>$"欄{c+1}",c=>Text(sheet.Cell(1,c+1)));
            var nonempty=headers.Where(x=>x.Length>0).ToArray();
            if(nonempty.Distinct(StringComparer.Ordinal).Count()!=nonempty.Length)throw new InvalidDataException("Header 重複，請使用不重複的欄位名稱。");
            if(new[]{"品名","單位","數量"}.Any(x=>!headers.Contains(x,StringComparer.Ordinal)))throw new InvalidDataException("必要 Header 缺失：必須有品名、單位、數量。");
            LogCollectionStage(parseClock,"HeaderParsed");
            for(var r=2;r<=lastRow;r++)
            {
                var cells=Enumerable.Range(1,lastCol).Select(c=>Text(sheet.Cell(r,c))).ToArray();
                if(cells.All(string.IsNullOrWhiteSpace))continue;
                var row=new ExcelCollectionRow{SourceRowNumber=r};
                foreach(var header in CollectionHeaders){var c=Array.IndexOf(headers,header);row.Raw[header]=c<0?"":cells[c];}
                if(string.IsNullOrWhiteSpace(row.Raw["品名"]))row.Issues.Add(new("NAME_REQUIRED","品名不可空白。",true));
                if(string.IsNullOrWhiteSpace(row.Raw["單位"]))row.Issues.Add(new("UNIT_REQUIRED","單位不可空白。",true));
                if(!Number(row.Raw["數量"],out var quantity)||quantity<=0)row.Issues.Add(new("QUANTITY_INVALID","數量必須為大於 0 的有效數字。",true));
                else row.ParsedQuantity=quantity;
                if(row.Issues.Any(x=>x.Blocking))
                {
                    row.ValidationStatus="Error";
                    row.ErrorOriginalCells=Enumerable.Range(0,lastCol).ToDictionary(c=>$"欄{c+1}：{headers[c]}",c=>cells[c]);
                }
                data.Rows.Add(row);
            }
            LogCollectionStage(parseClock,"RowsParsed");
        }
        catch(Exception ex) when(ex is not OperationCanceledException && ex is not OutOfMemoryException)
        {
            data.Rows.Clear();data.FileErrors.Add(new("WORKBOOK_INVALID",ex is InvalidDataException?ex.Message:"Excel 無法解析，請確認為有效的 .xlsx。",true));
        }
        return data;
    }
    private async Task<string> CollectionUserAsync(string actor,CancellationToken ct)
    {
        return await db.UserProfiles.AsNoTracking().Where(x=>x.UserId==actor)
            .Select(x=>x.DisplayNameOverride??(x.Employee!=null?x.Employee.DisplayName:null)).FirstOrDefaultAsync(ct)??"使用者";
    }
    public async Task<int> CollectAsync(string fileName,Stream file,string actor,CancellationToken ct=default)
    {
        var collectClock=Stopwatch.StartNew();
        fileName=Path.GetFileName(fileName.Replace('\\','/'));
        if(!string.Equals(Path.GetExtension(fileName),".xlsx",StringComparison.OrdinalIgnoreCase)||fileName.Length>200)throw new ArgumentException("請選擇 .xlsx，檔名不可超過 200 字元。");
        using var buffer=new MemoryStream();var block=new byte[81920];int read;
        while((read=await file.ReadAsync(block,ct))>0){if(buffer.Length+read>MaximumBytes)throw new ArgumentException("Excel 不可超過 10 MB。");await buffer.WriteAsync(block.AsMemory(0,read),ct);}
        if(buffer.Length==0)throw new ArgumentException("檔案為空。");buffer.Position=0;
        LogCollectionStage(collectClock,"FileBuffered");
        var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(buffer)).ToLowerInvariant();buffer.Position=0;
        LogCollectionStage(collectClock,"Sha256Completed");
        var data=ParseCollection(buffer);
        LogCollectionStage(collectClock,"ParseCompleted");
        var prior=await (from f in db.CaptureImportFiles.AsNoTracking() join b in db.CaptureImportBatches.AsNoTracking() on f.BatchId equals b.Id
            where f.FileHash==hash && b.SourceType=="Excel" orderby b.UploadedAt descending
            select new {b.Id,f.OriginalFilename,b.UploadedAt,b.UploadedBy,b.Status}).ToListAsync(ct);
        foreach(var b in prior)data.Duplicates.Add(new(b.Id,b.OriginalFilename,b.UploadedAt,await CollectionUserAsync(b.UploadedBy,ct),b.Status));
        if(data.FileErrors.Count==0)
        {
            var brands=await db.ProductBrands.AsNoTracking().Where(x=>x.IsActive).Select(x=>new{x.BrandCode,x.BrandName}).ToListAsync(ct);
            var units=await db.Units.AsNoTracking().Where(x=>x.IsActive).Select(x=>new{x.UnitCode,x.UnitName,x.DisplaySymbol}).ToListAsync(ct);
            var categories=await db.ProductCategories.AsNoTracking().Where(x=>x.IsActive).Select(x=>new{x.CategoryCode,x.CategoryName}).ToListAsync(ct);
            var locations=await db.WarehouseLocations.AsNoTracking().Where(x=>x.IsActive).Select(x=>new{x.Id,x.LocationCode}).ToListAsync(ct);
            var bins=await db.WarehouseBins.AsNoTracking().Where(x=>x.IsActive).Select(x=>new{x.BinCode,x.CurrentWarehouseLocationId}).ToListAsync(ct);
            LogCollectionStage(collectClock,"LookupPreloadCompleted");
            foreach(var row in data.Rows.Where(x=>x.ValidationStatus!="Error"))
            {
                string Value(string k)=>row.Raw[k].Trim();
                void Warn(string code,string message)=>row.Issues.Add(new(code,message,false));
                static bool Exact(string a,string? b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
                if(Value("品牌").Length>0&&!brands.Any(x=>Exact(Value("品牌"),x.BrandCode)||Exact(Value("品牌"),x.BrandName)))Warn("BRAND_UNKNOWN","品牌找不到既有主檔，保留原文待整理。");
                if(!units.Any(x=>Exact(Value("單位"),x.UnitCode)||Exact(Value("單位"),x.UnitName)||Exact(Value("單位"),x.DisplaySymbol)))Warn("UNIT_UNKNOWN","單位找不到既有主檔，保留原文待整理。");
                if(Value("資材分類").Length>0&&!categories.Any(x=>Exact(Value("資材分類"),x.CategoryCode)||Exact(Value("資材分類"),x.CategoryName)))Warn("CATEGORY_UNKNOWN","資材分類無法對應，保留原文待整理。");
                var location=locations.SingleOrDefault(x=>Exact(Value("LocationCode"),x.LocationCode));
                var bin=bins.SingleOrDefault(x=>Exact(Value("BinCode"),x.BinCode));
                if(Value("LocationCode").Length>0&&location is null)Warn("LOCATION_UNKNOWN","LocationCode 找不到，保留原文待整理。");
                if(Value("BinCode").Length>0&&bin is null)Warn("BIN_UNKNOWN","BinCode 找不到，保留原文待整理。");
                if(location!=null&&bin!=null&&bin.CurrentWarehouseLocationId!=location.Id)Warn("BIN_LOCATION_MISMATCH","箱號目前位置與 LocationCode 不一致，待整理確認。");
                if(row.Issues.Count>0)row.ValidationStatus="Warning";
            }
        }
        LogCollectionStage(collectClock,"ValidationCompleted");
        var now=DateTime.UtcNow;
        var session=new InventoryCaptureSession{SessionCode=$"CAP-{now:yyyyMMdd}-{Guid.NewGuid():N}",Name=fileName,SourceType="Excel",StatusCode="Collecting",PrimaryLocationSourceType="None",ResponsibleUserId=actor,NextCaptureOrder=1,CreatedBy=actor,CreatedAt=now,UpdatedBy=actor,UpdatedAt=now};
        var import=new CaptureImportBatch{SourceType="Excel",Status=data.FileErrors.Count>0?"Failed":"Uploaded",UploadedBy=actor,UploadedAt=now,FileCount=1,PageCount=0,UpdatedBy=actor,UpdatedAt=now};
        GTec.Application.Storage.Dtos.FileUploadResultDto? uploaded=null;
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.InventoryCaptureSessions.Add(session);await db.SaveChangesAsync(ct);
            LogCollectionStage(collectClock,"SessionInsertCompleted");
            import.SessionId=session.Id;db.CaptureImportBatches.Add(import);await db.SaveChangesAsync(ct);
            LogCollectionStage(collectClock,"ImportBatchCompleted");
            buffer.Position=0;
            uploaded=await files.UploadAsync(new(){Content=buffer,OriginalFileName=fileName,ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",FileSizeBytes=buffer.Length,Prefix="inventory/excel-collection",ModuleCode="INVENTORY",ReferenceType="CAPTURE_EXCEL",ReferenceId=session.Id.ToString(CultureInfo.InvariantCulture),FileCategory="documents",SourceType="IMPORT",AccessScope="PRIVATE",UserId=actor,ReportCompensationFailure=true},ct);
            var master=await db.FileMasters.SingleAsync(x=>x.Id==uploaded.FileMasterId,ct);master.Checksum=hash;
            db.CaptureImportFiles.Add(new(){BatchId=import.Id,FileMasterId=uploaded.FileMasterId,OriginalFilename=fileName,ContentType=master.ContentType,FileSize=buffer.Length,FileHash=hash,PageCount=1});
            var staged=new List<(ExcelCollectionRow Row,InventoryCaptureDraft Draft)>();
            foreach(var row in data.Rows.Where(x=>x.ValidationStatus!="Error"))
            {
                var order=session.NextCaptureOrder++;
                var draft=new InventoryCaptureDraft{SessionId=session.Id,SourceType="Excel",StatusCode="Draft",SortOrder=order,OriginalCaptureOrder=order,ResponsibleUserId=actor,CapturedBy=actor,CapturedAt=now,CreatedBy=actor,CreatedAt=now,UpdatedBy=actor,UpdatedAt=now,
                    SourceDataJson=JsonSerializer.Serialize(row)};
                // Keep full decimal/raw quantity in source JSON; never round it to fit a formal quantity field.
                if(row.ParsedQuantity is decimal q&&q<=99999999999999.9999m&&decimal.Round(q,4)==q)draft.Quantity=q;
                db.InventoryCaptureDrafts.Add(draft);staged.Add((row,draft));
            }
            await db.SaveChangesAsync(ct);
            LogCollectionStage(collectClock,"ImportFileCompleted");
            LogCollectionStage(collectClock,"DraftInsertCompleted");
            foreach(var pair in staged){pair.Row.DraftId=pair.Draft.Id;pair.Draft.SourceDataJson=JsonSerializer.Serialize(pair.Row);}
            import.DraftCount=data.Accepted;import.DataJson=JsonSerializer.Serialize(data);
            if(data.FileErrors.Count>0){import.ErrorCode=data.FileErrors[0].Code;import.ErrorMessage=data.FileErrors[0].Message;}
            await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);
            LogCollectionStage(collectClock,"TransactionCommitted");
            return import.Id;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);db.ChangeTracker.Clear();
            if(uploaded!=null)await files.DeleteAsync(uploaded.ObjectName,actor,CancellationToken.None);
            throw;
        }
    }
    private void LogCollectionStage(Stopwatch clock,string stage)
        => logger.LogInformation("ExcelCollection Stage={Stage} ElapsedMs={ElapsedMs} ActivityId={ActivityId}",
            stage,clock.Elapsed.TotalMilliseconds,Activity.Current?.TraceId.ToString());

    public async Task<ExcelCollectionSession> CollectionAsync(int id,CancellationToken ct=default)
    {
        var row=await (from b in db.CaptureImportBatches.AsNoTracking() join f in db.CaptureImportFiles.AsNoTracking() on b.Id equals f.BatchId
            join s in db.InventoryCaptureSessions.AsNoTracking() on b.SessionId equals s.Id
            where b.Id==id&&b.SourceType=="Excel"
            orderby f.Id select new{Batch=b,File=f,Session=s}).FirstOrDefaultAsync(ct)??throw new KeyNotFoundException("找不到 Excel 收集 Session。");
        var data=JsonSerializer.Deserialize<ExcelCollectionData>(row.Batch.DataJson??"{}")??new();
        return new(row.Batch.Id,row.Session.Id,row.Session.SessionCode,row.File.OriginalFilename,row.File.FileHash,await CollectionUserAsync(row.Batch.UploadedBy,ct),row.Batch.UploadedAt,row.Batch.Status,data);
    }
    public async Task<ExcelCollectionPage> CollectionsAsync(string? keyword,int page,int size,CancellationToken ct=default)
    {
        page=Math.Clamp(page,1,100000);size=new[]{10,20,50,100}.Contains(size)?size:20;
        var query=from b in db.CaptureImportBatches.AsNoTracking() join f in db.CaptureImportFiles.AsNoTracking() on b.Id equals f.BatchId
            where b.SourceType=="Excel" select new{b.Id,f.OriginalFilename};
        if(!string.IsNullOrWhiteSpace(keyword))query=query.Where(x=>x.OriginalFilename.Contains(keyword));
        var distinctIds=query.Select(x=>x.Id).Distinct();
        var total=await distinctIds.CountAsync(ct);page=Math.Min(page,Math.Max(1,(int)Math.Ceiling(total/(double)size)));
        var ids=await distinctIds.OrderByDescending(x=>x).Skip((page-1)*size).Take(size).ToListAsync(ct);
        var rows=new List<ExcelCollectionSession>();foreach(var id in ids)rows.Add(await CollectionAsync(id,ct));
        return new(rows,total,page,size);
    }
    public async Task<GTec.Application.Storage.Dtos.CloudStorageDownloadResult> CollectionOriginalAsync(int id,string actor,CancellationToken ct=default)
    {
        await CollectionAsync(id,ct);
        var objectName=await (from f in db.CaptureImportFiles.AsNoTracking() join m in db.FileMasters.AsNoTracking() on f.FileMasterId equals m.Id where f.BatchId==id&&m.IsActive select m.ObjectName).SingleAsync(ct);
        return await files.DownloadAsync(objectName,actor,null,null,ct);
    }
    public async Task<byte[]> CollectionErrorsAsync(int id,CancellationToken ct=default)
    {
        var session=await CollectionAsync(id,ct);using var book=new XLWorkbook();var sheet=book.Worksheets.Add("錯誤資料");
        string[] columns=["SourceRowNumber","原始資料","ErrorCode","ErrorMessage"];
        for(var i=0;i<columns.Length;i++)sheet.Cell(1,i+1).SetValue(columns[i]);int r=2;
        foreach(var row in session.Data.Rows.Where(x=>x.ValidationStatus=="Error"))
        {
            var raw=JsonSerializer.Serialize(row.ErrorOriginalCells??row.Raw);
            foreach(var issue in row.Issues.Where(x=>x.Blocking))for(var offset=0;offset<raw.Length;offset+=30000)
            {sheet.Cell(r,1).SetValue(row.SourceRowNumber);sheet.Cell(r,2).SetValue(raw.Substring(offset,Math.Min(30000,raw.Length-offset)));sheet.Cell(r,3).SetValue(issue.Code);sheet.Cell(r++,4).SetValue(issue.Message+(raw.Length>30000?$"（原始資料片段 {offset/30000+1}）":""));}
        }
        foreach(var issue in session.Data.FileErrors)
        {
            var header=JsonSerializer.Serialize(session.Data.OriginalHeader);
            for(var offset=0;offset<header.Length;offset+=30000){sheet.Cell(r,1).SetValue(1);sheet.Cell(r,2).SetValue(header.Substring(offset,Math.Min(30000,header.Length-offset)));sheet.Cell(r,3).SetValue(issue.Code);sheet.Cell(r++,4).SetValue(issue.Message);}
        }
        sheet.Columns(1,4).Width=30;sheet.Column(2).Width=80;sheet.Column(4).Width=60;sheet.Columns(1,4).Style.Alignment.WrapText=true;
        using var output=new MemoryStream();book.SaveAs(output);return output.ToArray();
    }
    private const int MaximumRows=2000,MaximumColumns=100,MaximumBytes=10*1024*1024;
    private static readonly Dictionary<string,string[]> Aliases=new()
    {
        ["Sku"]=["料號","品號","商品編號","物料編號","sku","skucode","item","itemno","itemcode","productcode"],
        ["Name"]=["品名","名稱","商品名稱","物料名稱","itemname","productname","name"],
        ["Specification"]=["規格","型號","spec","specification","model"],
        ["Warehouse"]=["倉庫","倉庫代碼","warehouse","warehousecode"],
        ["Location"]=["儲位","庫位","儲位代碼","location","locationcode","levelcode"],
        ["BinCode"]=["箱號","箱子","箱子代碼","bincode","bin"],
        ["Quantity"]=["數量","庫存數量","盤點數量","現有庫存","quantity","qty","stockquantity","onhand"],
        ["Unit"]=["單位","基本單位","unit","uom"], ["Cost"]=["單價","成本","單位成本","unitcost","cost","price"],
        ["Lot"]=["批號","批次","lot","batch","lotno","batchno"], ["Serial"]=["序號","serial","serialno","serialnumber"],
        ["Remark"]=["備註","說明","remark","remarks","note","notes"]
    };
    private static string Normalize(string value)=>Regex.Replace(MaterialText.Clean(value).ToLowerInvariant(),@"[\s_\-./（）()：:]","");
    private static string Suggest(string header)=>Aliases.FirstOrDefault(x=>x.Value.Contains(Normalize(header))).Key??"";
    private static bool Same(string? a,string? b)=>!string.IsNullOrWhiteSpace(a)&&MaterialText.Key(a)==MaterialText.Key(b);
    private static bool Number(string value,out decimal number)
    {
        // Invariant decimal point; commas are accepted only as complete 3-digit grouping.
        value=MaterialText.Clean(value);
        if(value.Contains(',')&&!Regex.IsMatch(value,@"^[+-]?\d{1,3}(,\d{3})+(\.\d+)?$")){number=0;return false;}
        return decimal.TryParse(value,NumberStyles.Float|NumberStyles.AllowThousands,CultureInfo.InvariantCulture,out number);
    }
    private async Task<OpeningBalanceBatch> DraftAsync(int id,CancellationToken ct)
    {
        var b=await db.OpeningBalanceBatches.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct)??throw new InvalidOperationException("找不到盤點批次。");
        if(b.Status!="Draft")throw new InvalidOperationException("資料匯入只允許草稿；待入庫批次請先撤回確認。");
        if(!await db.Warehouses.AnyAsync(x=>x.Id==b.WarehouseId&&x.IsActive,ct))throw new InvalidOperationException("批次倉庫未啟用，請先修正倉庫資料。");
        return b;
    }
    private async Task<OpeningBalanceExcelImport> FindAsync(string token,string user,CancellationToken ct)
    {
        var row=await db.OpeningBalanceExcelImports.SingleOrDefaultAsync(x=>x.SessionKey==token&&x.CreatedBy==user,ct)
            ??throw new InvalidOperationException("找不到此使用者的匯入 Session，請重新上傳。");
        if(row.Status=="Completed")throw new InvalidOperationException($"此 Session 已匯入 {row.ImportedRows} 筆，不能重複確認。請返回批次查看。");
        if(row.ExpiresAt<=DateTime.UtcNow||row.DataJson is null)throw new InvalidOperationException("匯入 Session 已到期，請重新上傳。");
        await DraftAsync(row.OpeningBalanceBatchId,ct);return row;
    }
    private static ImportWorkbook Data(OpeningBalanceExcelImport row)=>JsonSerializer.Deserialize<ImportWorkbook>(row.DataJson!)??throw new InvalidOperationException("解析資料已失效，請重新上傳。");
    private static ImportSheetData Sheet(ImportWorkbook data,string? name)=>data.Sheets.SingleOrDefault(x=>x.Name==name)??throw new InvalidOperationException("Worksheet 不存在。");
    private static IReadOnlyList<OpeningExcelColumn> Columns(ImportSheetData sheet,int header)
    {
        var row=sheet.Rows.SingleOrDefault(x=>x.Number==header)??throw new InvalidOperationException("所選標題列沒有資料，請改選正確列號。");
        var used=new HashSet<string>();
        return row.Cells.Select((c,i)=>{var guess=Suggest(c.Text);if(!used.Add(guess))guess="";return new OpeningExcelColumn(i+1,string.IsNullOrWhiteSpace(c.Text)?$"未命名欄 {i+1}":c.Text,guess);}).ToArray();
    }
    private async Task<OpeningExcelSessionView> ViewAsync(OpeningBalanceExcelImport row,CancellationToken ct)
    {
        var data=Data(row);var sheet=Sheet(data,row.WorksheetName);var columns=Columns(sheet,row.HeaderRow!.Value);
        var siblings=row.SourceDocumentId is int sourceId
            ?await db.OpeningBalanceExcelImports.AsNoTracking()
                .Where(x=>x.SourceDocumentId==sourceId && x.Id!=row.Id && x.Status!="Completed" && x.ExpiresAt>DateTime.UtcNow && x.CreatedBy==row.CreatedBy)
                .OrderBy(x=>x.Id).Select(x=>new OpeningExcelWorksheetSession(x.SessionKey,x.WorksheetName!)).ToListAsync(ct)
            :[];
        return new() {Token=row.SessionKey,BatchId=row.OpeningBalanceBatchId,BatchCode=(await DraftAsync(row.OpeningBalanceBatchId,ct)).BatchCode,
            FileName=row.OriginalFileName,DocumentType=sheet.PageNumber.HasValue?"PDF":"Excel",SourceDocumentId=row.SourceDocumentId,
            SheetName=sheet.Name,PageNumber=sheet.PageNumber,HeaderRow=row.HeaderRow.Value,Revision=row.Revision,
            Sheets=data.Sheets.Select(x=>new OpeningExcelSheet(x.Name,x.Rows.First().Number,x.Rows.Last().Number,x.ColumnCount)).ToArray(),Columns=columns,
            OtherWorksheets=siblings,
            Mapping=row.MappingJson is null?columns.Select(x=>new OpeningExcelMap{Column=x.Number,Target=x.SuggestedTarget}).ToArray():JsonSerializer.Deserialize<List<OpeningExcelMap>>(row.MappingJson)??[]};
    }
    public Task<string> UploadAsync(int batchId,string fileName,Stream file,string userId,CancellationToken ct=default,bool allowDuplicate=false) =>
        UploadDocumentAsync(batchId,fileName,file,userId,false,null,allowDuplicate,ct);

    public Task<string> UploadPdfAsync(int batchId,string fileName,Stream file,string userId,string? provider,CancellationToken ct=default,bool allowDuplicate=false) =>
        UploadDocumentAsync(batchId,fileName,file,userId,true,provider,allowDuplicate,ct);

    private async Task<string> UploadDocumentAsync(int batchId,string fileName,Stream file,string userId,bool isPdf,string? provider,bool allowDuplicate,CancellationToken ct)
    {
        await DraftAsync(batchId,ct);
        fileName=Path.GetFileName(fileName.Replace('\\','/'));
        if(!string.Equals(Path.GetExtension(fileName),isPdf?".pdf":".xlsx",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(isPdf?"請上傳 .pdf 檔案。":"請將 .xls 另存為 .xlsx 後上傳。");
        if(fileName.Length>200)throw new InvalidOperationException("檔名不可超過 200 字元。");
        using var buffer=new MemoryStream();var bytes=new byte[81920];int read;
        while((read=await file.ReadAsync(bytes,ct))>0){if(buffer.Length+read>MaximumBytes)throw new InvalidOperationException("檔案不可超過 10 MB。");await buffer.WriteAsync(bytes.AsMemory(0,read),ct);}
        if(buffer.Length==0)throw new InvalidOperationException("檔案為空。");buffer.Position=0;
        if(isPdf && !buffer.GetBuffer().AsSpan(0,(int)buffer.Length).StartsWith("%PDF-"u8))
            throw new InvalidOperationException("檔案內容不是 PDF。");
        var hash=Convert.ToHexString(SHA256.HashData(buffer));
        buffer.Position=0;
        await db.OpeningBalanceExcelImports.Where(x=>x.OpeningBalanceBatchId==batchId && x.ExpiresAt<DateTime.UtcNow &&
            x.Status!="Completed" && x.DataJson!=null)
            .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.DataJson,(string?)null).SetProperty(x=>x.MappingJson,(string?)null),ct);
        int documentId;
        await using(var uploadTransaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
        {
            FileUploadResultDto? uploaded=null;
            try
            {
                await DraftAsync(batchId,ct);
                if(!allowDuplicate && await db.OpeningBalanceSourceDocuments.AnyAsync(x=>x.OpeningBalanceBatchId==batchId && x.DeletedAt==null && x.ContentSha256==hash,ct))
                    throw new InvalidOperationException("本批次已有內容相同的來源文件。確認仍要上傳後，請勾選允許重複再送出。");

                uploaded=await files.UploadAsync(new FileUploadRequestDto
                {
                    Content=buffer,
                    OriginalFileName=fileName,
                    ContentType=isPdf?"application/pdf":"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    FileSizeBytes=buffer.Length,
                    Prefix=$"inventory/opening/{batchId}/sources",
                    ModuleCode="INVENTORY",
                    ReferenceType="OPENING_BALANCE_SOURCE",
                    ReferenceId=batchId.ToString(CultureInfo.InvariantCulture),
                    FileCategory="documents",
                    UserId=userId,
                    ReportCompensationFailure=true
                },ct);
                var document=new OpeningBalanceSourceDocument
                {
                    OpeningBalanceBatchId=batchId,
                    FileMasterId=uploaded.FileMasterId,
                    ContentSha256=hash,
                    DocumentType=isPdf?"PDF":"Excel",
                    CreatedAt=DateTime.UtcNow,
                    CreatedBy=userId
                };
                db.OpeningBalanceSourceDocuments.Add(document);
                await db.SaveChangesAsync(ct);
                await uploadTransaction.CommitAsync(ct);
                documentId=document.Id;
            }
            catch
            {
                await uploadTransaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                if(uploaded!=null)
                {
                    try { await files.DeleteAsync(uploaded.ObjectName,userId,CancellationToken.None); }
                    catch(Exception ex) { logger.LogError(ex,"Could not remove the failed opening document upload {ObjectName}",uploaded.ObjectName); }
                }
                throw;
            }
        }
        return await ParseSourceAsync(batchId,documentId,userId,ct,provider);
    }

    private IQueryable<OpeningBalanceSourceDocument> ImportSource(int batchId,int documentId) =>
        db.OpeningBalanceSourceDocuments.Where(x=>x.Id==documentId && x.OpeningBalanceBatchId==batchId &&
            (x.DocumentType=="Excel" || x.DocumentType=="PDF") && x.DeletedAt==null);

    public async Task CancelSourceParseAsync(int batchId,int documentId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        await DraftAsync(batchId,ct);
        if(await ImportSource(batchId,documentId).Where(x=>x.ParseStatus=="Uploaded" || x.ParseStatus=="Parsing")
            .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ParseStatus,"Cancelled"),ct)==0)
            throw new InvalidOperationException("此來源已完成解析或目前不可取消。");
        await tx.CommitAsync(ct);
    }

    public async Task<string> ParseSourceAsync(int batchId,int documentId,string userId,CancellationToken ct=default,string? provider=null)
    {
        await DraftAsync(batchId,ct);
        var attempt=Guid.NewGuid();
        var now=DateTime.UtcNow;
        await using(var claim=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
        {
            await DraftAsync(batchId,ct);
            var running=ImportSource(batchId,documentId).Where(x=>x.ParseStatus=="Uploaded" || x.ParseStatus=="Failed" ||
                x.ParseStatus=="Cancelled" || x.ParseStatus=="Preview" &&
                !db.OpeningBalanceExcelImports.Any(s=>s.SourceDocumentId==documentId && s.Status!="Completed" && s.ExpiresAt>now));
            if(await running.ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ParseStatus,"Parsing")
                .SetProperty(x=>x.ParseAttempt,attempt).SetProperty(x=>x.ParseError,(string?)null),ct)==0)
                throw new InvalidOperationException("來源正在解析或已建立預覽或草稿，請使用既有資料。");
            await claim.CommitAsync(ct);
        }
        try
        {
            var source=await (from doc in ImportSource(batchId,documentId).AsNoTracking()
                join file in db.FileMasters.AsNoTracking() on doc.FileMasterId equals file.Id
                where file.IsActive
                select new {file.ObjectName,file.OriginalFileName,doc.ContentSha256,doc.DocumentType}).SingleOrDefaultAsync(ct)
                ??throw new InvalidOperationException("來源文件已無法讀取。");
            var fileResult=await files.TryReadAsync(source.ObjectName,ct);
            ct.ThrowIfCancellationRequested();
            if(fileResult is null)throw new InvalidOperationException("來源文件已無法讀取。");
            await using var content=fileResult.Content;
            using var buffer=new MemoryStream();
            await content.CopyToAsync(buffer,ct);
            if(buffer.Length==0 || buffer.Length>MaximumBytes)throw new InvalidOperationException("來源文件大小不符。");
            buffer.Position=0;
            if(Convert.ToHexString(SHA256.HashData(buffer))!=source.ContentSha256)
                throw new InvalidOperationException("來源文件內容已變更。");
            buffer.Position=0;
            var data=source.DocumentType=="PDF"
                ?await new OpeningPdfReader(ai).ReadAsync(buffer,batchId,documentId,provider,ct)
                :ParseWorkbook(buffer,ct);
            var selected=data.Sheets.OrderByDescending(x=>x.Rows.Take(30).Max(r=>r.Cells.Count(c=>Suggest(c.Text).Length>0))).First();
            var json=JsonSerializer.Serialize(data);
            if(json.Length>12*1024*1024)throw new InvalidOperationException("解析資料過大，請拆分檔案。");

            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            await DraftAsync(batchId,ct);
            if(await ImportSource(batchId,documentId).Where(x=>x.ParseAttempt==attempt && x.ParseStatus=="Parsing")
                .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ParseStatus,"Preview"),ct)==0)
                throw new InvalidOperationException("此解析已取消，未建立預覽。");
            var previous=await db.OpeningBalanceExcelImports.Where(x=>x.SourceDocumentId==documentId && x.Status!="Completed" &&
                x.ExpiresAt<=now).OrderBy(x=>x.Id).ToListAsync(ct);
            var hasCompleted=await db.OpeningBalanceExcelImports.AnyAsync(x=>x.SourceDocumentId==documentId && x.Status=="Completed",ct);
            if(hasCompleted && previous.Count==0)throw new InvalidOperationException("此來源已匯入，沒有待恢復的頁面。");
            var nextToken=Guid.NewGuid().ToString("N");
            if(previous.Count>1 || hasCompleted)
            {
                if(previous.Any(x=>x.CreatedBy!=userId))throw new InvalidOperationException("請由原匯入人恢復尚未完成的頁面。");
                // Keep original session IDs and mappings for outstanding sheets. Completed sheets are never queued again.
                foreach(var expired in previous)
                {
                    var sheet=Sheet(data,expired.WorksheetName);
                    expired.DataJson=JsonSerializer.Serialize(new ImportWorkbook{Sheets=[sheet]});
                    expired.ExpiresAt=DateTime.UtcNow.AddHours(2);
                    expired.UpdatedAt=DateTime.UtcNow;
                    expired.UpdatedBy=userId;
                    expired.SessionKey=Guid.NewGuid().ToString("N");
                    expired.Revision++;
                    if(expired.MappingJson==null)expired.Status="Uploaded";
                }
                nextToken=previous[0].SessionKey;
            }
            else
            {
                if(previous.Count==1)db.OpeningBalanceExcelImports.Remove(previous[0]);
                db.OpeningBalanceExcelImports.Add(new OpeningBalanceExcelImport
                {
                    OpeningBalanceBatchId=batchId,SourceDocumentId=documentId,SessionKey=nextToken,
                    OriginalFileName=source.OriginalFileName,WorksheetName=selected.Name,HeaderRow=SuggestedHeader(selected),
                    DataJson=json,ExpiresAt=DateTime.UtcNow.AddHours(2),CreatedAt=DateTime.UtcNow,CreatedBy=userId
                });
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return nextToken;
        }
        catch(Exception ex)
        {
            db.ChangeTracker.Clear();
            var cancelled=ex is OperationCanceledException;
            var message=cancelled?"解析已取消。":ex is InvalidOperationException?ex.Message:"文件解析失敗，可重新嘗試。";
            await ImportSource(batchId,documentId).Where(x=>x.ParseAttempt==attempt && x.ParseStatus=="Parsing")
                .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ParseStatus,cancelled?"Cancelled":"Failed")
                    .SetProperty(x=>x.ParseError,message[..Math.Min(500,message.Length)]),CancellationToken.None);
            throw;
        }
    }

    private static ImportWorkbook ParseWorkbook(MemoryStream buffer,CancellationToken ct)
    {
        var data=new ImportWorkbook();
        try
        {
            using(var zip=new ZipArchive(buffer,ZipArchiveMode.Read,true))
                if(zip.Entries.Count>5000||zip.Entries.Sum(x=>x.Length)>64L*1024*1024)throw new InvalidOperationException("Excel 解壓內容過大，請拆分檔案。");
            buffer.Position=0;using var workbook=new XLWorkbook(buffer);
            if(workbook.Worksheets.Count()>30)throw new InvalidOperationException("Worksheet 超過 30 張，請拆分檔案。");
            var total=0;
            foreach(var ws in workbook.Worksheets)
            {
                ct.ThrowIfCancellationRequested();var range=ws.RangeUsed(XLCellsUsedOptions.Contents);if(range is null)continue;
                var last=range.RangeAddress.LastAddress;var first=range.RangeAddress.FirstAddress.RowNumber;
                if(last.ColumnNumber>MaximumColumns||last.RowNumber-first>MaximumRows+50)throw new InvalidOperationException("每張 Worksheet 最多 100 欄、2000 資料列及 50 列標題區；請拆分檔案。");
                var sheet=new ImportSheetData{Name=ws.Name,ColumnCount=last.ColumnNumber};
                for(var row=first;row<=last.RowNumber;row++)
                {
                    var cells=new List<ImportCell>();
                    for(var col=1;col<=last.ColumnNumber;col++)
                    {
                        var cell=ws.Cell(row,col);var value=cell.HasFormula?cell.CachedValue:cell.Value;
                        var text=cell.HasFormula?value.ToString(CultureInfo.InvariantCulture):cell.GetFormattedString(CultureInfo.InvariantCulture);
                        if(text.Length>10000)throw new InvalidOperationException($"{ws.Name} 第 {row} 列文字過長，單格最多 10000 字元。");
                        cells.Add(new(){Text=text.Trim(),Number=value.IsNumber?value.GetNumber().ToString("R",CultureInfo.InvariantCulture):null,
                            Error=value.IsError?"Excel 儲存格含錯誤值。":cell.HasFormula&&value.IsBlank?"公式沒有快取結果，請在 Excel 計算後儲存，或貼上為值。":null});
                    }
                    if(cells.Any(x=>x.Text.Length>0||x.Error!=null))sheet.Rows.Add(new(){Number=row,Cells=cells});
                }
                if(sheet.Rows.Count==0)continue;
                total+=sheet.Rows.Count;if(total>10000)throw new InvalidOperationException("整個活頁簿非空列超過 10000，請拆分檔案。");data.Sheets.Add(sheet);
            }
        }
        catch(InvalidOperationException){throw;}
        catch(Exception ex) when(ex is not OperationCanceledException){throw new InvalidOperationException("無法解析 Excel；請確認未加密，並重新另存為有效 .xlsx。",ex);}
        if(data.Sheets.Count==0)throw new InvalidOperationException("Excel 沒有可用的非空 Worksheet。");
        return data;
    }
    public async Task<OpeningExcelOriginalPage> OriginalWorksheetAsync(Stream content,int batchId,int documentId,
        string? sheet,int page,int? focus,CancellationToken ct=default)
    {
        using var buffer=new MemoryStream();
        await content.CopyToAsync(buffer,ct);
        if(buffer.Length==0 || buffer.Length>MaximumBytes)throw new InvalidOperationException("Excel 文件大小不符。");
        buffer.Position=0;
        var data=ParseWorkbook(buffer,ct);
        var selected=sheet is null?data.Sheets[0]:Sheet(data,sheet);
        const int pageSize=40;
        var index=focus.HasValue?selected.Rows.FindIndex(x=>x.Number==focus.Value):-1;
        var pageCount=(selected.Rows.Count+pageSize-1)/pageSize;
        page=index<0?Math.Clamp(page,1,pageCount):index/pageSize+1;
        return new(batchId,documentId,selected.Name,data.Sheets.Select(x=>x.Name).ToArray(),page,pageCount,focus,
            selected.Rows.Skip((page-1)*pageSize).Take(pageSize)
                .Select(x=>new OpeningExcelOriginalRow(x.Number,x.Cells.Select(cell=>cell.Text).ToArray())).ToArray());
    }
    public async Task<OpeningExcelSessionView> SessionAsync(string token,string userId,CancellationToken ct=default)=>await ViewAsync(await FindAsync(token,userId,ct),ct);
    private static int SuggestedHeader(ImportSheetData sheet)=>sheet.Rows.Take(30)
        .OrderByDescending(r=>r.Cells.Select(c=>Suggest(c.Text)).Distinct().Count(s=>s.Length>0)).First().Number;
    public async Task SelectWorksheetsAsync(string token,IReadOnlyList<string> worksheets,string userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var row=await FindAsync(token,userId,ct);
        var data=Data(row);
        if(row.SourceDocumentId is null || data.Sheets.Count<2 || worksheets.Count<1 || worksheets.Count>data.Sheets.Count)
            throw new InvalidOperationException("請選擇至少一個有效的 Worksheet。");
        var selection=worksheets.Distinct(StringComparer.Ordinal).Select(name=>Sheet(data,name)).ToArray();
        void AssignSheet(OpeningBalanceExcelImport session,ImportSheetData sheet)
        {
            session.WorksheetName=sheet.Name;
            session.HeaderRow=SuggestedHeader(sheet);
            session.DataJson=JsonSerializer.Serialize(new ImportWorkbook{Sheets=[sheet]});
            session.MappingJson=null;
            session.Status="Uploaded";
        }
        AssignSheet(row,selection[0]);
        row.Revision++;
        foreach(var sheet in selection.Skip(1))
        {
            var session=new OpeningBalanceExcelImport
            {
                OpeningBalanceBatchId=row.OpeningBalanceBatchId,
                SourceDocumentId=row.SourceDocumentId,
                SessionKey=Guid.NewGuid().ToString("N"),
                OriginalFileName=row.OriginalFileName,
                CreatedAt=DateTime.UtcNow,
                CreatedBy=userId,
                ExpiresAt=row.ExpiresAt
            };
            AssignSheet(session,sheet);
            db.OpeningBalanceExcelImports.Add(session);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task ConfigureAsync(string token,string sheet,int headerRow,string userId,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await FindAsync(token,userId,ct);
        Columns(Sheet(Data(row),sheet),headerRow);row.WorksheetName=sheet;row.HeaderRow=headerRow;row.MappingJson=null;row.Status="Uploaded";row.Revision++;
        row.UpdatedAt=DateTime.UtcNow;row.UpdatedBy=userId;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private static void ValidateMapping(IReadOnlyList<OpeningExcelMap> maps,int columns,bool partial=false)
    {
        var chosen=maps.Where(x=>!string.IsNullOrWhiteSpace(x.Target)).ToArray();
        if(chosen.Any(x=>x.Column<1||x.Column>columns||!OpeningExcelFields.All.Any(f=>f.Key==x.Target))||maps.Select(x=>x.Column).Distinct().Count()!=maps.Count)
            throw new InvalidOperationException("Mapping 欄號或目標欄位無效。");
        if(chosen.GroupBy(x=>x.Target).Any(g=>g.Count()>1))throw new InvalidOperationException("同一目標只能 Mapping 一個來源欄位。");
        if(!partial && (!chosen.Any(x=>x.Target is "Sku" or "Name")||!chosen.Any(x=>x.Target=="Location")||!chosen.Any(x=>x.Target=="Quantity")))
            throw new InvalidOperationException("請至少 Mapping SKU／品名、儲位及數量。");
    }
    public async Task<OpeningExcelPreview> PreviewAsync(string token,IReadOnlyList<OpeningExcelMap>? mapping,string userId,CancellationToken ct=default)
    {
        var row=await FindAsync(token,userId,ct);var sheet=Sheet(Data(row),row.WorksheetName);
        if(mapping!=null)
        {
            mapping=mapping.Select(x=>new OpeningExcelMap{Column=x.Column,Target=x.Target??""}).ToArray();
            ValidateMapping(mapping,sheet.ColumnCount,sheet.PageNumber.HasValue);row.MappingJson=JsonSerializer.Serialize(mapping);row.Status="Preview";row.Revision++;
            row.UpdatedAt=DateTime.UtcNow;row.UpdatedBy=userId;await db.SaveChangesAsync(ct);
        }
        if(row.Status!="Preview"||row.MappingJson is null)throw new InvalidOperationException("請先確認 Mapping 再預覽。");
        var maps=JsonSerializer.Deserialize<List<OpeningExcelMap>>(row.MappingJson)??[];ValidateMapping(maps,sheet.ColumnCount,sheet.PageNumber.HasValue);
        return await EvaluateAsync(row,sheet,maps,ct);
    }
    private sealed record SkuMaster(int Id,string Code,string? Barcode,string? ManufacturerPartNumber,string ProductCode,string Name,string? Specification,string UnitCode,string UnitName,string? Symbol);
    private async Task<OpeningExcelPreview> EvaluateAsync(OpeningBalanceExcelImport session,ImportSheetData sheet,IReadOnlyList<OpeningExcelMap> mapping,CancellationToken ct)
    {
        var batch=await DraftAsync(session.OpeningBalanceBatchId,ct);
        var warehouse=await db.Warehouses.AsNoTracking().SingleAsync(x=>x.Id==batch.WarehouseId,ct);
        var skus=await db.LiveProductSkus.AsNoTracking().Where(x=>x.IsActive&&x.Product.IsActive&&x.Product.InternalProfile!=null&&x.Product.InternalProfile.IsStockItem)
            .Select(x=>new SkuMaster(x.Id,x.SkuCode,x.Barcode,x.ManufacturerPartNumber,x.Product.ProductCode,x.Product.ProductName,x.Product.SpecificationSummary,x.BaseUnit.UnitCode,x.BaseUnit.UnitName,x.BaseUnit.DisplaySymbol)).ToListAsync(ct);
        var workspace=await matching.LoadAsync(batch.Id,ct);
        var locations=await db.WarehouseLocations.AsNoTracking().Where(x=>x.WarehouseId==batch.WarehouseId&&x.IsActive&&x.LocationType=="Level").ToListAsync(ct);
        var rows=new List<OpeningExcelPreviewRow>();var map=mapping.Where(x=>!string.IsNullOrWhiteSpace(x.Target)).ToDictionary(x=>x.Target,x=>x.Column-1);
        var sources=sheet.Rows.Where(x=>x.Number>session.HeaderRow).ToArray();if(sources.Length>MaximumRows)throw new InvalidOperationException("所選資料超過 2000 列，請拆分檔案。");
        foreach(var source in sources)
        {
            ct.ThrowIfCancellationRequested();
            ImportCell Cell(string field)=>map.TryGetValue(field,out var col)?source.Cells[col]:new();
            string Text(string field)=>Cell(field).Text;
            if(!source.SourceImageId.HasValue&&!sheet.PageNumber.HasValue&&map.Keys.All(x=>string.IsNullOrWhiteSpace(Text(x))&&Cell(x).Error is null))continue;
            var row=new OpeningExcelPreviewRow{RowNumber=source.Number,Sku=Text("Sku"),ItemName=Text("Name"),Specification=Text("Specification"),Warehouse=Text("Warehouse"),Location=Text("Location"),BinCode=Text("BinCode"),Quantity=Text("Quantity"),Unit=Text("Unit"),Cost=Text("Cost"),Lot=Text("Lot"),Serial=Text("Serial"),Remark=Text("Remark")};
            row.Warehouse=MaterialText.Clean(row.Warehouse);row.Location=MaterialText.Clean(row.Location);
            row.Quantity=MaterialText.Clean(row.Quantity);row.Cost=MaterialText.Clean(row.Cost);
            row.SourceImageId=source.SourceImageId;row.SourceImageName=source.SourceImageName;row.RecognitionNote=source.RecognitionNote;
            var errors=new List<string>();var warnings=new List<string>();
            if(source.RequiresReview)errors.Add("辨識信心不足，請對照原始文件後補正。"+source.RecognitionNote);
            foreach(var field in map.Keys)if(Cell(field).Error is string error)errors.Add($"{field}：{error}");
            if(row.Warehouse.Length==0)row.Warehouse=warehouse.WarehouseCode;
            else if(!Same(row.Warehouse,warehouse.WarehouseCode)&&!Same(row.Warehouse,warehouse.WarehouseName))errors.Add("來源倉庫與批次倉庫不一致。");
            row.MaterialSource=new(row.Sku,row.ItemName,row.Specification,row.Unit);
            row.Unit=MaterialText.Clean(row.Unit);row.Lot=row.Lot.Trim();row.Serial=row.Serial.Trim();row.Remark=row.Remark.Trim();
            row.MaterialReference=source.SourceImageId.HasValue?source.Number.ToString():$"{session.Id}:{MaterialText.Snapshot(sheet.Name)[..16]}:{source.Number}";
            row.MaterialMatch=matching.Match(workspace,row.MaterialSource,source.SourceImageId.HasValue?"Image":"Excel",row.MaterialReference);
            SkuMaster? sku=skus.SingleOrDefault(x=>x.Id==row.MaterialMatch.ResolvedSkuId);
            if(row.MaterialMatch.NeedsReview)errors.Add("物料尚待人工確認，請使用本列「物料判斷」操作。");
            warnings.AddRange(row.MaterialMatch.Messages);
            if(sku is null)errors.Add("找不到對應物料。");
            var found=locations.Where(x=>Same(row.Location,x.LocationCode)).ToArray();
            if(found.Length==0)found=locations.Where(x=>Same(row.Location,x.LocationName)||Same(row.Location,x.SegmentCode)).ToArray();
            WarehouseLocation? location=found.Length==1?found[0]:null;
            if(location is null)errors.Add(found.Length>1?"儲位名稱／分段碼不唯一，請使用完整 LocationCode。":"找不到目前倉庫的有效儲位。");
            WarehouseBin? bin=null;
            if(!string.IsNullOrWhiteSpace(row.BinCode)) {
                bin=await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x=>x.BinCode==row.BinCode.Trim().ToUpper(),ct);
                if(bin==null)errors.Add(messages.Format("BinNotFound"));
                else if(!bin.IsActive||bin.Status!="Active")errors.Add(messages.Format(bin.Status=="Retired"?"BinRetired":"BinInactive"));
                else if(location==null||bin.CurrentWarehouseLocationId!=location.Id)errors.Add(messages.Format("BinCurrentLocationMismatch",bin.BinCode,await db.WarehouseLocations.Where(x=>x.Id==bin.CurrentWarehouseLocationId).Select(x=>x.LocationCode).SingleOrDefaultAsync(ct)??"—"));
            }
            if(!Number(Cell("Quantity").Number??row.Quantity,out var quantity))errors.Add("數量無法解析；請使用數字與小數點。");
            decimal? cost=null;
            if(row.Cost.Length>0){if(Number(Cell("Cost").Number??row.Cost,out var parsed))cost=parsed;else errors.Add("非空成本格式錯誤。");}
            if(sku!=null)
            {
                if(row.Unit.Length>0&&!Same(MaterialText.Clean(row.Unit),MaterialText.Clean(sku.UnitCode))&&!Same(MaterialText.Clean(row.Unit),MaterialText.Clean(sku.UnitName))&&!Same(MaterialText.Clean(row.Unit),MaterialText.Clean(sku.Symbol)))errors.Add("單位須與 SKU 基本單位一致；本版不轉換數量。");
                row.MatchedSkuId=sku.Id;row.Sku=sku.Code;if(row.ItemName.Length==0)row.ItemName=sku.Name;if(row.Specification.Length==0)row.Specification=sku.Specification??"";
                if(row.Unit.Length==0)row.Unit=sku.UnitCode;
            }
            if(sku!=null&&location!=null&&errors.Count==0)
            {
                var prefix=source.SourceImageId.HasValue
                    ? $"Image #{source.SourceImageId} | {source.SourceImageName} | Candidate {source.SourceSequence} | Row {source.Number}"
                    : $"{(sheet.PageNumber.HasValue?"PDF":"Excel")} Import #{session.Id} | {session.OriginalFileName} | {sheet.Name} | Row {source.Number} | {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC";
                if(row.Lot.Length>0)prefix+=$" | Source Lot: {row.Lot}";
                if(Text("Name").Length>0)prefix+=$" | Source Name: {Text("Name")}";
                if(Text("Specification").Length>0)prefix+=$" | Source Spec: {Text("Specification")}";
                var description=prefix+(row.Remark.Length>0?" | "+row.Remark:"");
                if(description.Length>1000){description=description[..1000];warnings.Add("來源說明／備註超過 1000 字，匯入時將截短。");}
                var request=new CreateOpeningItemRequest(batch.Id,sku.Id,location.Id,quantity,0,0,0,cost,string.IsNullOrWhiteSpace(row.Serial)?null:row.Serial,description,bin?.Id);
                try
                {
                    if(row.Serial.Length>100)throw new InvalidOperationException("序號最多 100 字元。");
                    var validation=await core.ValidateDraftItemAsync(request,ct);
                    if(validation.Status=="Warning")warnings.Add(validation.Message??"資料需人工確認。");row.Request=request;
                }
                catch(InventoryStorageException ex){errors.Add(messages.Format(ex.Code,ex.Arguments));}
                catch(InvalidOperationException ex) when(ex.Source=="GTec.Infrastructure"){errors.Add(ex.Message);}
            }
            row.Status=errors.Count>0?"Error":warnings.Count>0?"Warning":"Valid";row.Messages.AddRange(errors);row.Messages.AddRange(warnings);rows.Add(row);
        }
        // All occurrences of a duplicate incoming serial are errors, never arbitrarily import one.
        foreach(var group in rows.Where(x=>x.MatchedSkuId.HasValue&&x.Serial.Length>0).GroupBy(x=>(x.MatchedSkuId,Serial:x.Serial.ToUpperInvariant())).Where(x=>x.Count()>1))
            foreach(var row in group){row.Status="Error";row.Messages.Add("所選匯入資料內 SKU／序號重複。");row.Request=null;}
        return new(){Session=await ViewAsync(session,ct),Rows=rows};
    }
    public async Task<OpeningExcelImportResult> ConfirmAsync(string token,int revision,bool includeWarnings,string userId,CancellationToken ct=default,
        int? replaceDocumentId=null,string? replaceVersion=null)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var session=await FindAsync(token,userId,ct);
        if(session.Status!="Preview"||session.Revision!=revision||session.MappingJson is null)throw new InvalidOperationException("預覽已更新或尚未完成，請重新預覽後確認。");
        var sheet=Sheet(Data(session),session.WorksheetName);var maps=JsonSerializer.Deserialize<List<OpeningExcelMap>>(session.MappingJson)??[];ValidateMapping(maps,sheet.ColumnCount,sheet.PageNumber.HasValue);
        if(replaceDocumentId is int oldDocument)
        {
            if(session.SourceDocumentId is not int newDocument || string.IsNullOrWhiteSpace(replaceVersion))
                throw new InvalidOperationException("缺少原匯入範圍或取代版本。");
            await sourceDeletion.ReplaceRowsAsync(session.OpeningBalanceBatchId,newDocument,oldDocument,replaceVersion,
                sheet.PageNumber.HasValue?null:sheet.Name,sheet.PageNumber,userId,ct);
        }
        // Re-evaluate current master data server-side; never trust posted row IDs or preview quantities.
        var preview=await EvaluateAsync(session,sheet,maps,ct);
        if(replaceDocumentId.HasValue && (preview.ErrorCount>0 || !includeWarnings && preview.WarningCount>0))
            throw new InvalidOperationException("修正版仍有阻擋或未接受的警告，原匯入已保留。");
        var rowsToImport=session.SourceDocumentId.HasValue
            ?preview.Rows
            :preview.Rows.Where(x=>x.Status=="Valid" || includeWarnings && x.Status=="Warning").ToArray();
        if(rowsToImport.Count==0)throw new InvalidOperationException("沒有可匯入列。");
        var originalRows=sheet.Rows.ToDictionary(x=>x.Number);
        var batch=await DraftAsync(session.OpeningBalanceBatchId,ct);
        foreach(var row in rowsToImport)
        {
            OpeningBalanceItem item;
            if(row.Request!=null && (row.Status=="Valid" || includeWarnings && row.Status=="Warning"))
                item=await core.CreateItemAsync(row.Request,userId,ct);
            else
            {
                var message="來源待補正。"+string.Join(" ",row.Messages.Take(2));
                item=new OpeningBalanceItem
                {
                    OpeningBalanceBatchId=batch.Id,
                    WarehouseId=batch.WarehouseId,
                    ProductSkuId=row.MatchedSkuId,
                    Status="PendingReview",
                    ValidationStatus="Blocking",
                    ValidationMessage=message[..Math.Min(1000,message.Length)],
                    CreatedAt=DateTime.UtcNow,
                    CreatedBy=userId
                };
                db.OpeningBalanceItems.Add(item);
                await db.SaveChangesAsync(ct);
            }
            if(session.SourceDocumentId is int documentId)
            {
                var cells=originalRows[row.RowNumber].Cells;
                db.OpeningBalanceSourceRows.Add(new OpeningBalanceSourceRow
                {
                    SourceDocumentId=documentId,
                    OpeningBalanceItemId=item.Id,
                    WorksheetName=sheet.PageNumber.HasValue?null:sheet.Name,
                    PageNumber=sheet.PageNumber,
                    RowNumber=row.RowNumber,
                    OriginalValuesJson=JsonSerializer.Serialize(new OpeningSourceValues(cells.Select(x=>(string?)x.Text).ToArray(),
                        maps.Where(x=>!string.IsNullOrWhiteSpace(x.Target)).ToDictionary(x=>x.Target,x=>(string?)cells[x.Column-1].Text)))
                });
            }
        }
        session.Status="Completed";session.TotalRows=preview.Rows.Count;session.ImportedRows=rowsToImport.Count;session.WarningRows=preview.WarningCount;session.ErrorRows=preview.ErrorCount;
        session.ImportedAt=DateTime.UtcNow;session.UpdatedAt=session.ImportedAt;session.UpdatedBy=userId;session.DataJson=null;session.MappingJson=null;
        await db.SaveChangesAsync(ct);
        if(session.SourceDocumentId is int sourceId &&
            !await db.OpeningBalanceExcelImports.AnyAsync(x=>x.SourceDocumentId==sourceId && x.Status!="Completed",ct))
            await ImportSource(session.OpeningBalanceBatchId,sourceId).ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ParseStatus,"Imported"),ct);
        await tx.CommitAsync(ct);
        return new(session.OpeningBalanceBatchId,session.TotalRows,session.ImportedRows,session.WarningRows,session.ErrorRows,session.TotalRows-session.ImportedRows);
    }
    // 640: image candidates enter the exact 639 matching/validation path; no Excel file or session is persisted.
    public async Task<OpeningExcelPreview> PreviewCandidatesAsync(int batchId,IReadOnlyList<OpeningImportCandidate> candidates,CancellationToken ct=default)
    {
        if(candidates.Count>MaximumRows)throw new InvalidOperationException("同次預覽最多 2000 列。");
        var fields=OpeningExcelFields.All;
        var sheet=new ImportSheetData{Name="Image AI",ColumnCount=fields.Count};
        sheet.Rows.Add(new(){Number=0,Cells=fields.Select(x=>new ImportCell{Text=x.Label}).ToList()});
        foreach(var c in candidates)
        {
            var values=new[]{c.Sku,c.ItemName,c.Specification,c.Warehouse,c.Location,"",c.Quantity,c.Unit,c.Cost,c.Lot,c.Serial,c.Remark};
            sheet.Rows.Add(new(){Number=c.RowNumber,SourceImageId=c.SourceImageId,SourceImageName=c.SourceImageName,
                SourceSequence=c.SourceSequence,RecognitionNote=c.RecognitionNote,Cells=values.Select(x=>new ImportCell{Text=x??""}).ToList()});
        }
        var session=new OpeningBalanceExcelImport{OpeningBalanceBatchId=batchId,OriginalFileName="Image AI",WorksheetName=sheet.Name,HeaderRow=0,
            DataJson=JsonSerializer.Serialize(new ImportWorkbook{Sheets=[sheet]})};
        return await EvaluateAsync(session,sheet,fields.Select((x,i)=>new OpeningExcelMap{Column=i+1,Target=x.Key}).ToArray(),ct);
    }
    public sealed class ImportWorkbook {public List<ImportSheetData> Sheets {get;set;}=[];}
    public sealed class ImportSheetData {public string Name {get;set;}="";public int? PageNumber {get;set;}public int ColumnCount {get;set;}public List<ImportSourceRow> Rows {get;set;}=[];}
    public sealed class ImportSourceRow {public int Number {get;set;}public int? SourceImageId {get;set;}public string? SourceImageName {get;set;}public int SourceSequence {get;set;}public string? RecognitionNote {get;set;}public bool RequiresReview {get;set;}public List<ImportCell> Cells {get;set;}=[];}
    public sealed class ImportCell {public string Text {get;set;}="";public string? Number {get;set;}public string? Error {get;set;}}
}
