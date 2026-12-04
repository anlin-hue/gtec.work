# 657 Fix02 Phase 1 — Bin Reference Inventory

基準：657Fix01 SQLFIX2；2026-10-07。這是 Baseline 來源盤點，行號指 Baseline，不是重構後行號。

全 Solution 的 .cs／.cshtml／.js 來源以 BinId、CurrentBinId、LocationType 與 Bin、BinLocation、ParentLocation 查找；排除歷史 Migrations 與第三方 JS。找到 93 個來源命中、36 個檔案。SQL 的四個原 Bin FK、唯一鍵、三個既有階層/來源 Trigger 另由既有 636、653、654、657 編號脚本核對；舊腳本與 Migrations 不回寫。

Core model/mapping 的變更請見主文件。UI／PWA／Office／Excel／Handwritten 的 legacy 讀取與 BinWithinLocation 判斷是 Phase 2 清單，本版未替換其操作流程。Application Contracts 保留原 Id 名稱，後續把 query 與驗證改接 WarehouseBin。

## GTec.Application/Inventory/Capture/CaptureContracts.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
40:     public int? BinId { get; set; }
```

## GTec.Application/Inventory/Capture/CaptureImportContracts.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
28: public sealed record CaptureImportLocation(string Version, int LocationId, int? BinId, bool SplitSession);
29: public sealed record CaptureImportRowEdit(string Version, string? ItemName, decimal? Quantity, int? ItemId, int? UnitId, int? LocationId, int? BinId, bool Confirm);
```

## GTec.Application/Inventory/Capture/CaptureOfficeContracts.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
30: public sealed record CaptureOfficeSegment(int CardId, string Version, int Start, int? End, int Order, int? LocationId, int? BinId, string? Note, IReadOnlyList<CaptureOfficeSelection> Rows, bool Apply, bool Confirmed = false);
```

## GTec.Application/Inventory/Capture/CapturePwaContracts.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
5:     string? Note, int? BinId, bool Locked, bool ConfirmReplace = false);
```

## GTec.Application/Inventory/IInventoryFoundationService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
5: public sealed record CreateLocationRequest(int WarehouseId, int? ParentLocationId, string Type, string SegmentCode, string Name);
```

## GTec.Domain/Entities/CaptureImportEntities.cs

本版已修改（範圍以主文件為準）。

```text
43:  public int? BinId { get; set; }
60:  public int? BinId { get; set; }
```

## GTec.Domain/Entities/InventoryCaptureDraft.cs

本版已修改（範圍以主文件為準）。

```text
17:     public int? BinId { get; set; }
```

## GTec.Domain/Entities/InventoryCaptureSession.cs

本版已修改（範圍以主文件為準）。

```text
17:     public int? CurrentBinId { get; set; }
```

## GTec.Domain/Entities/WarehouseLocation.cs

本版已修改（範圍以主文件為準）。

```text
7:     public int? ParentLocationId { get; set; }
```

## GTec.Domain/Inventory/InventoryCodes.cs

本版已修改（範圍以主文件為準）。

```text
18:     public static readonly IReadOnlyList<string> LocationTypes = Array.AsReadOnly(new[] { "Zone", "Rack", "Level", "Bin" });
```

## GTec.Infrastructure/Persistence/Configurations/CaptureImportConfigurations.cs

本版已修改（範圍以主文件為準）。

```text
26:   b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.LocationId).OnDelete(DeleteBehavior.NoAction);b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.BinId).OnDelete(DeleteBehavior.NoAction);
36:   b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.LocationId).OnDelete(DeleteBehavior.NoAction);b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.BinId).OnDelete(DeleteBehavior.NoAction);
```

## GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs

本版已修改（範圍以主文件為準）。

```text
33:         b.Property(x => x.CurrentBinId).HasColumnType("int");
36:         b.HasIndex(x => x.CurrentBinId);
38:         b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.CurrentBinId).OnDelete(DeleteBehavior.NoAction);
77:             t.HasCheckConstraint("CK_InventoryCaptureDraft_Location", "([WarehouseLocationId] IS NULL AND [BinId] IS NULL) OR [WarehouseId] IS NOT NULL");
98:         b.Property(x => x.BinId).HasColumnType("int");
136:         b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => new { x.WarehouseId, x.BinId }).HasPrincipalKey(x => new { x.WarehouseId, x.Id }).OnDelete(DeleteBehavior.NoAction);
```

## GTec.Infrastructure/Persistence/Configurations/InventoryCoreConfigurations.cs

本版已修改（範圍以主文件為準）。

```text
52:         b.HasIndex(x => new { x.WarehouseId, x.ParentLocationId, x.SegmentCode }).IsUnique().HasFilter(null);
54:         b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => new { x.WarehouseId, x.ParentLocationId }).HasPrincipalKey(x => new { x.WarehouseId, x.Id }).OnDelete(DeleteBehavior.Restrict);
58:             t.HasCheckConstraint("CK_WarehouseLocation_Parent", "([LocationType] = N'Zone' AND [ParentLocationId] IS NULL) OR ([LocationType] <> N'Zone' AND [ParentLocationId] IS NOT NULL)");
59:             t.HasCheckConstraint("CK_WarehouseLocation_NoVirtualBin", "[SegmentCode] <> N'000' AND ([ParentLocationId] IS NULL OR [ParentLocationId] <> [Id])");
```

## GTec.Infrastructure/Services/Inventory/Capture/CaptureDraftService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
15:             WarehouseLocationId = s.PrimaryWarehouseLocationId, BinId = s.CurrentBinId, LocationCardId = s.ActiveLocationCardId ?? s.PrimaryLocationCardId,
55:             d.ItemId = input.ItemId; d.WarehouseId = input.WarehouseId; d.WarehouseLocationId = input.WarehouseLocationId; d.BinId = input.BinId; d.LocationCardId = input.LocationCardId;
```

## GTec.Infrastructure/Services/Inventory/Capture/CaptureImportDraftService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
19:    d.ItemId=row.ItemId;d.Quantity=row.Quantity;d.UnitId=row.UnitId;d.WarehouseLocationId=row.LocationId??page.LocationId;d.BinId=row.BinId??page.BinId;
```

## GTec.Infrastructure/Services/Inventory/Capture/CaptureOfficeAggregateService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
32:      var d=CaptureDraftService.NewDraft(s,new(source.SourceType),actor);d.CapturedAt=source.CapturedAt;d.CapturedBy=source.CapturedBy;d.Latitude=source.Latitude;d.Longitude=source.Longitude;d.GpsAccuracy=source.GpsAccuracy;d.WarehouseId=source.WarehouseId;d.WarehouseLocationId=source.WarehouseLocationId;d.BinId=source.BinId;d.LocationCardId=source.LocationCardId;d.ResponsibleUserId=source.ResponsibleUserId;d.Note=source.Note;
```

## GTec.Infrastructure/Services/Inventory/Capture/CapturePwaService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
46:             probe.WarehouseId = warehouse; probe.WarehouseLocationId = input.LocationId; probe.BinId = input.BinId;
50:             s.PrimaryLocationNote = note; s.CurrentBinId = input.BinId;
60:         var before = Json(d); var item = d.ItemId; var location = d.WarehouseLocationId; var bin = d.BinId; var responsible = d.ResponsibleUserId;
62:         d.BinId = input.BinId; d.LocationCardId = input.LocationCardId; d.Quantity = input.Quantity; d.UnitId = input.UnitId;
69:         if (bin != d.BinId) await AuditAsync(userId, d, d.Id, CaptureActions.BinChanged, before, null, op, ct);
161:                 var item = await receiving.CreateItemAsync(new(batch.Id, d.ItemId, d.BinId ?? d.WarehouseLocationId,
```

## GTec.Infrastructure/Services/Inventory/Capture/CaptureSessionService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
74:             if (s.PrimaryWarehouseLocationId != input.WarehouseLocationId) { s.CurrentBinId = null; s.IsLocationLocked = false; }
```

## GTec.Infrastructure/Services/Inventory/Capture/CaptureValidationService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
32:         if (d.BinId.HasValue)
34:             var bin = await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == d.BinId && x.IsActive && x.LocationType == "Bin", ct);
35:             if (bin == null || bin.WarehouseId != d.WarehouseId || location == null) r.Error("Bin", "BinId");
42:                     cursor = cursor.ParentLocationId.HasValue ? await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == cursor.ParentLocationId && x.IsActive, ct) : null;
44:                 if (!matched) r.Error("Bin", "BinId");
66:         if (location != null && location.LocationType is not ("Level" or "Bin") && !d.BinId.HasValue) r.Error("Location", "WarehouseLocationId");
103:                     if (receipt == null || receipt.Status != "Posted" || receipt.ProductSkuId != d.ItemId || receipt.WarehouseId != d.WarehouseId || receipt.WarehouseLocationId != (d.BinId ?? d.WarehouseLocationId)) r.Error("ConvertedInconsistent", id: d.Id);
```

## GTec.Infrastructure/Services/Inventory/InventoryFoundationService.cs

本版已修改（範圍以主文件為準）。

```text
49:             if (r.ParentLocationId.HasValue) throw new InvalidOperationException("Zone 直接隸屬倉庫。");
55:             var parent = await db.WarehouseLocations.SingleOrDefaultAsync(x => x.Id == r.ParentLocationId && x.WarehouseId == r.WarehouseId && x.IsActive, ct)
58:             if (parent.LocationType != expected) throw new InvalidOperationException("儲位必須依 Zone → Rack → Level → Bin 建立。");
66:         var row = new WarehouseLocation { WarehouseId=r.WarehouseId, ParentLocationId=r.ParentLocationId, LocationType=r.Type,
113:         if (!await db.Warehouses.AnyAsync(x=>x.Id==item.WarehouseId && x.IsActive,ct) || location is null || !location.IsActive || location.WarehouseId!=item.WarehouseId || location.LocationType is not ("Level" or "Bin"))
232:         if(locationId.HasValue && !await db.WarehouseLocations.AnyAsync(x=>x.Id==locationId && x.WarehouseId==warehouseId && x.IsActive && (x.LocationType=="Level" || x.LocationType=="Bin"),ct))throw new InvalidOperationException("儲位須為同倉庫的啟用 Level 或 Bin。");
```

## GTec.Infrastructure/Services/Inventory/InventoryTestOperationService.cs

本版已修改（範圍以主文件為準）。

```text
45:         if (location is null || location.LocationType is not ("Level" or "Bin")) throw new InvalidOperationException("須指定啟用的 Level 或 Bin。");
77:         if (!location.IsActive || location.LocationType is not ("Level" or "Bin")) throw new InvalidOperationException("儲位未啟用或層級不正確。");
```

## GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
164:         var locations=await db.WarehouseLocations.AsNoTracking().Where(x=>x.WarehouseId==batch.WarehouseId&&x.IsActive&&(x.LocationType=="Level"||x.LocationType=="Bin")).ToListAsync(ct);
```

## GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureIntakeController.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
42:   if(r.DraftId.HasValue&&!draftId.HasValue ){var d=await drafts.GetAsync(r.DraftId.Value,Actor,ct);var edit=CaptureOfficeOperations.Edit(d);edit.Note=note;if(locationId.HasValue){edit.WarehouseLocationId=locationId;edit.WarehouseId=await db.WarehouseLocations.Where(x=>x.Id==locationId&&x.IsActive).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);edit.BinId=null;}if(responsibleUserId!=null)edit.ResponsibleUserId=responsibleUserId;await drafts.UpdateForOfficeAsync(d.Id,Convert.ToBase64String(d.RowVersion),edit,Actor,ct);}
53:   var members=await (from m in db.CaptureAiGroupingMembers.AsNoTracking() join d in db.InventoryCaptureDrafts on m.DraftId equals d.Id where ids.Contains(m.OperationId) select new{m.Id,m.OperationId,m.DraftId,m.GroupKey,m.GroupType,m.SuggestedItem,m.Confidence,m.Reason,m.Decision,version=Convert.ToBase64String(m.RowVersion),draftVersion=Convert.ToBase64String(d.RowVersion),d.WarehouseLocationId,d.BinId,location=db.WarehouseLocations.Where(x=>x.Id==d.WarehouseLocationId).Select(x=>x.LocationCode).FirstOrDefault(),photoId=db.InventoryCapturePhotos.Where(x=>x.DraftId==d.Id&&!x.IsRemoved&&x.ProcessedStoragePath!=null).OrderByDescending(x=>x.IsPrimary).Select(x=>(int?)x.Id).FirstOrDefault()}).ToListAsync(ct);
93:   bool Match(WarehouseLocation l){var seen=new HashSet<int>();var chain=new List<WarehouseLocation>();WarehouseLocation? cursor=l;while(cursor!=null&&seen.Add(cursor.Id)){chain.Add(cursor);cursor=cursor.ParentLocationId.HasValue?index.GetValueOrDefault(cursor.ParentLocationId.Value):null;}bool Layer(string? code,string type)=>code==null||chain.Any(x=>x.LocationType.Equals(type,StringComparison.OrdinalIgnoreCase)&&x.SegmentCode.Equals(code,StringComparison.OrdinalIgnoreCase));return Layer(r.ZoneCode,"Zone")&&Layer(r.RackCode,"Rack")&&Layer(r.BinCode,"Bin");}
```

## GTec.Procurix.Web/Areas/Inventory/Controllers/CaptureOfficeController.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
90:   var rows=await q.OrderBy(d=>d.OriginalCaptureOrder).Skip((page-1)*100).Take(100).Select(d=>new{d.Id,d.OriginalCaptureOrder,d.WarehouseLocationId,d.BinId,d.StatusCode,d.RowVersion}).ToListAsync(ct);
91:   return Json(new{total,page,rows=rows.Select(d=>new{d.Id,d.OriginalCaptureOrder,d.WarehouseLocationId,d.BinId,d.StatusCode,version=Convert.ToBase64String(d.RowVersion)})});
98:   if(input.Apply){var warehouse=await db.WarehouseLocations.Where(x=>x.Id==input.LocationId).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);var check=await validation.ValidateDraftAsync(new(){SessionId=card.SessionId,StatusCode="Draft",SourceType="PwaPhoto",SortOrder=1,OriginalCaptureOrder=1,CapturedAt=DateTime.UtcNow,WarehouseId=warehouse,WarehouseLocationId=input.LocationId,BinId=input.BinId},CaptureValidationStage.Basic,Actor,ct);if(!check.IsValid)throw new CaptureRuleException("ValidationFailed",check);}
105:     var edit=CaptureOfficeOperations.Edit(d);edit.WarehouseLocationId=input.LocationId;edit.WarehouseId=await db.WarehouseLocations.Where(x=>x.Id==input.LocationId&&x.IsActive).Select(x=>(int?)x.WarehouseId).SingleAsync(ct);edit.BinId=input.BinId;edit.LocationCardId=card.Id;
```

## GTec.Procurix.Web/Areas/Inventory/Controllers/FoundationController.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
40:                 var row=await service.CreateLocationAsync(new(model.WarehouseId,model.ParentLocationId,model.LocationType,model.SegmentCode??"",model.LocationName??""),userId,ct);
62:         Locations=await db.WarehouseLocations.AsNoTracking().OrderBy(x=>x.Id).Select(x=>new {x.Id,x.WarehouseId,x.ParentLocationId,x.LocationType,x.LocationCode}).Take(200).ToListAsync(ct),
104:             where l.IsActive && w.IsActive && (l.LocationType=="Level" || l.LocationType=="Bin") orderby l.Id
```

## GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningBalancesController.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
157:             case "Location":q=from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses on l.WarehouseId equals w.Id where warehouse.HasValue && l.WarehouseId==warehouse && w.IsActive && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin") && (l.LocationCode.Contains(k)||l.LocationName.Contains(k)) select new PickerRow {Id=l.Id,Code=l.LocationCode,Text=l.LocationName,Meta=w.WarehouseName};break;
```

## GTec.Procurix.Web/Areas/Inventory/Models/InventoryFoundationViewModel.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
9:     [Display(Name="Inventory.ParentLocationId")] public int? ParentLocationId { get; set; }
```

## GTec.Procurix.Web/Areas/Inventory/Services/CaptureHandwrittenService.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
67:    if(result.LocationConfidence is <0 or >1)result.LocationConfidence=null;p.AiResultJson=JsonSerializer.Serialize(result);p.Status="AiCompleted";p.LocationConfirmed=false;p.LocationId=null;p.BinId=null;
76:   var loc=await db.WarehouseLocations.SingleOrDefaultAsync(x=>x.Id==input.LocationId&&x.IsActive,ct)??throw new CaptureRuleException("Location");if(!await db.WarehouseLocations.Where(x=>x.Id==loc.Id&&CaptureOfficeSql.BinWithinLocation(input.BinId,loc.Id,loc.WarehouseId)).AnyAsync(ct))throw new CaptureRuleException("BinLocation");
79:   p.LocationId=loc.Id;p.BinId=input.BinId;p.LocationConfirmed=true;b.Status="Reviewing";await Log(actor,nameof(CaptureImportPage),p.Id,"ImportLocationConfirmed",input,ct);await db.SaveChangesAsync(ct);return p;
86:   if(input.LocationId.HasValue){var loc=await db.WarehouseLocations.SingleOrDefaultAsync(x=>x.Id==input.LocationId&&x.IsActive,ct)??throw new CaptureRuleException("Location");if(!await db.WarehouseLocations.Where(x=>x.Id==loc.Id&&CaptureOfficeSql.BinWithinLocation(input.BinId,loc.Id,loc.WarehouseId)).AnyAsync(ct))throw new CaptureRuleException("BinLocation");}
88:   r.ItemName=input.ItemName;r.Quantity=input.Quantity;r.ItemId=input.ItemId;r.UnitId=input.UnitId;r.LocationId=input.LocationId;r.BinId=input.BinId;db.Entry(p).Property(x=>x.Status).IsModified=true;
```

## GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeOperations.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
9:  public static CaptureDraftEdit Edit(InventoryCaptureDraft d)=>new(){ItemId=d.ItemId,WarehouseId=d.WarehouseId,WarehouseLocationId=d.WarehouseLocationId,BinId=d.BinId,Quantity=d.Quantity,UnitId=d.UnitId,Specification=d.Specification,Note=d.Note,ResponsibleUserId=d.ResponsibleUserId,LocationCardId=d.LocationCardId};
35:     var edit=Edit(d);int? value=null; if(input.Field is "WarehouseId" or "WarehouseLocationId" or "BinId" or "ItemId" or "UnitId") { if(!string.IsNullOrWhiteSpace(input.Value))value=int.TryParse(input.Value,out var n)?n:throw new CaptureRuleException("Input"); }
38:      case "WarehouseId":edit.WarehouseId=value;edit.WarehouseLocationId=null;edit.BinId=null;break;
39:      case "WarehouseLocationId":edit.WarehouseLocationId=value;edit.WarehouseId=await db.WarehouseLocations.Where(x=>x.Id==value).Select(x=>(int?)x.WarehouseId).SingleOrDefaultAsync(ct);edit.BinId=null;break;
40:      case "BinId":edit.BinId=value;break;
```

## GTec.Procurix.Web/Areas/Inventory/Services/CaptureOfficeQuery.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
22:     || !db.WarehouseLocations.Any(l=>l.Id==d.WarehouseLocationId && l.WarehouseId==d.WarehouseId && l.IsActive && (l.LocationType=="Level"||l.LocationType=="Bin"||d.BinId!=null))
23:     || (d.BinId!=null && !CaptureOfficeSql.BinWithinLocation(d.BinId,d.WarehouseLocationId,d.WarehouseId))
30:     LocationId=d.WarehouseLocationId,Location=db.WarehouseLocations.Where(l=>l.Id==d.WarehouseLocationId).Select(l=>l.LocationCode).FirstOrDefault(),Bin=db.WarehouseLocations.Where(l=>l.Id==d.BinId).Select(l=>l.LocationCode).FirstOrDefault(),
52:   if(f.Bin.HasValue)q=q.Where(x=>db.InventoryCaptureDrafts.Any(d=>d.Id==x.Id&&d.BinId==f.Bin));
```

## GTec.Procurix.Web/Areas/Inventory/Views/CaptureOffice/Index.cshtml

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
23: <div id="office-bulk" class="hidden kt-card"><div class="kt-card-content p-4 flex flex-wrap items-center gap-2.5"><span id="office-selected"></span><select id="bulk-action" class="kt-select max-w-[200px]" data-kt-menu-dismiss="true">@foreach(var a in new[]{"Edit","Validate","Ai","Grouping","Review","Revoke","Exclude","Restore","Delete","Merge"}){<option value="@a">@InventoryText["Office.Action."+a]</option>}</select><select id="bulk-field" class="kt-select max-w-[180px]">@foreach(var a in new[]{"ResponsibleUserId","WarehouseId","WarehouseLocationId","BinId","ItemId","UnitId","Specification","Note"}){<option value="@a">@InventoryText["Office.Field."+a]</option>}</select><button id="office-bulk-go" type="button" class="kt-btn kt-btn-outline">@InventoryText["Office.Apply"]</button></div></div>
```

## GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Create.cshtml

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
62: <div class="kt-form-item flex flex-col gap-2.5"><label asp-for="ParentLocationId" class="kt-form-label">@Html.DisplayNameFor(x => x.ParentLocationId)</label><input asp-for="ParentLocationId" type="text" class="kt-input w-full" inputmode="numeric" placeholder="Zone 留空；其他層級填入父層 ID"  /><span asp-validation-for="ParentLocationId" class="text-sm text-destructive"></span></div>
```

## GTec.Procurix.Web/Areas/Pwa/Controllers/CaptureController.cs

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
58:         var bin = s.CurrentBinId.HasValue ? await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == s.CurrentBinId, ct) : null;
99:         var data = await query.Skip((page - 1) * pageSize).Take(pageSize).Select(x => new { x.Id, x.StatusCode, x.ItemId, x.Quantity, x.UnitId, x.Note, x.WarehouseLocationId, x.BinId,
104:             binCode = db.WarehouseLocations.Where(l => l.Id == x.BinId).Select(l => l.LocationCode).FirstOrDefault(),
168:             var query = from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses.AsNoTracking() on l.WarehouseId equals w.Id where l.IsActive && w.IsActive select new { l.Id, l.ParentLocationId, l.LocationType, l.LocationCode, l.LocationName, l.WarehouseId, w.WarehouseName };
172:                 var nodes = await db.WarehouseLocations.AsNoTracking().Where(x => x.IsActive && x.WarehouseId == warehouse).Select(x => new { x.Id, x.ParentLocationId }).ToListAsync(ct);
174:                 do { grew = false; foreach (var n in nodes) if (n.ParentLocationId.HasValue && allowed.Contains(n.ParentLocationId.Value)) grew |= allowed.Add(n.Id); } while (grew);
175:                 query = query.Where(x => x.LocationType == "Bin" && allowed.Contains(x.Id));
176:             } else query = query.Where(x => x.LocationType != "Bin");
```

## GTec.Procurix.Web/wwwroot/js/capture-intake.js

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
72:  async function groups(){const result=await api('GroupRows?page='+groupPage);$('group-list').replaceChildren();for(const op of result.operations){const by=new Map();op.members.forEach(m=>{if(!by.has(m.groupKey))by.set(m.groupKey,[]);by.get(m.groupKey).push(m);});for(const[key,members]of by){const card=document.createElement('div');card.className='kt-card';const confidence=members.filter(x=>x.confidence!=null).map(x=>x.confidence);card.innerHTML=`<div class="kt-card-header"><h3 class="kt-card-title">${esc(key)} · ${esc(t('Type.'+members[0].groupType))} · ${members.length}</h3></div><div class="kt-card-content p-5 grid gap-4"><p>${esc(members[0].suggestedItem)} · ${esc(confidence.length?Math.min(...confidence):t('Unknown'))} · ${esc(op.execution.provider)} / ${esc(op.execution.model)} · ${esc(op.usageLogId??'')} · ${esc(op.createdAt)}</p><div class="kt-scrollable-x-auto"><table class="kt-table kt-table-border"><thead><tr><th></th><th>${esc(t('Draft'))}</th><th>${esc(t('Location'))}</th><th>${esc(t('Reason'))}</th><th>${esc(t('Decision'))}</th></tr></thead><tbody></tbody></table></div><div class="flex flex-wrap gap-2"><select data-action class="kt-select max-w-[200px]"><option value="Merge">${esc(t('Merge'))}</option><option value="ItemId">${esc(t('AssignItem'))}</option><option value="WarehouseLocationId">${esc(t('AssignLocation'))}</option><option value="BinId">${esc(t('AssignBin'))}</option><option value="Rejected">${esc(t('KeepSeparate'))}</option><option value="Removed">${esc(t('RemoveGroup'))}</option></select><input data-query class="kt-input max-w-[200px]" maxlength="200"/><button data-search class="kt-btn kt-btn-outline" type="button">${esc(t('Search'))}</button><select data-value class="kt-select max-w-[260px]"></select><input data-reason class="kt-input max-w-[260px]" maxlength="1000" placeholder="${esc(t('Reason'))}"/><label class="flex gap-2"><input data-check class="kt-checkbox" type="checkbox"/>${esc(t('HumanCheck'))}</label><button data-go class="kt-btn kt-btn-outline" type="button">${esc(t('Apply'))}</button></div></div>`;
75:    card.querySelector('[data-search]').onclick=()=>guard(async()=>{const kind={ItemId:'items',WarehouseLocationId:'locations',BinId:'bins'}[action.value];if(!kind)return;const ids=chosen().map(x=>x.warehouseLocationId);if(kind==='bins'&&(!ids.length||!ids[0]||ids.some(x=>x!==ids[0])))throw new Error(t('SameLocation'));options(value,await lookup(kind,card.querySelector('[data-query]').value,ids[0]));});
78:     else if(['ItemId','WarehouseLocationId','BinId'].includes(action.value)){if(!value.value)throw new Error(t('SelectRequired'));const outcomes=await api('Bulk',{action:'Edit',rows:selections,field:action.value,value:value.value,confirmed:true},'/Inventory/CaptureOffice/');accepted=outcomes.every(x=>x.severity!=='Error');notice(outcomes.map(x=>'#'+x.id+' '+x.message).join('\n'));}
```

## GTec.Procurix.Web/wwwroot/js/capture-office.js

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
49:  function renderComparison(){$('office-ai-apply-all').disabled=!current.canEdit||!permissions.AiSingle||ai?.status!=='Completed';const body=$('office-compare').querySelector('tbody');body.replaceChildren();const before=current.fieldSnapshot,d=current.draft,r=ai?.result||{};[['ItemId','itemId',r.itemName],['Quantity','quantity',r.quantity],['UnitId','unitId',r.unit],['Specification','specification',r.specification],['WarehouseLocationId','warehouseLocationId',null],['BinId','binId',null],['Note','note',r.note]].forEach(([field,key,value])=>{const tr=document.createElement('tr');tr.innerHTML=`<td>${esc(t('Field.'+field))}</td><td>${esc(before[key])}</td><td>${esc(value??t('Unknown'))}</td><td>${esc(key.endsWith('Id')?(refs.get('edit-'+key)?.name??d[key]):d[key])}</td><td></td>`;if(value!=null&&ai?.status==='Completed'&&permissions.AiSingle&&current.canEdit&&!['WarehouseLocationId','BinId'].includes(field)){const b=document.createElement('button');b.type='button';b.className='kt-btn kt-btn-outline kt-btn-sm';b.textContent=t('Apply');b.disabled=d[key]!=null&&d[key]!=='';b.onclick=()=>guard(async()=>{const execution=ai,itemId=$('ai-candidate')?.value?Number($('ai-candidate').value):null;if(dirty())await saveDraft();await api('AiApply/'+execution.id,{version:current.version,field,itemId,officeReview:true},true);await openDraft(d.id,false);if(!full)await loadPage();});tr.lastElementChild.append(b);}body.append(tr);});if(r.items?.length){const select=document.createElement('select');select.id='ai-candidate';select.className='kt-select';select.add(new Option(t('AiSelect'),''));r.items.forEach(x=>select.add(new Option(x.code+' · '+x.name,x.id)));const tr=document.createElement('tr');const td=document.createElement('td');td.colSpan=5;td.append(select);tr.append(td);body.append(tr);}}
```

## GTec.Procurix.Web/wwwroot/pwa/js/capture-mobile.js

本版保留；相關 Bin/Location 用途依 Phase 2 清單處理。

```text
69:         setPicked('default-bin', s.currentBinId ? { id: s.currentBinId, name: context.binName } : null);
279:                 locationId: s.primaryWarehouseLocationId, locationCardId: card.cardId, note: s.primaryLocationNote, binId: s.currentBinId, locked: s.isLocationLocked, confirmReplace: true });
```

