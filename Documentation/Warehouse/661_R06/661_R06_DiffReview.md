# 661 R06 Diff Review

PASS：僅兩個既有檔、各一處變更；其餘 3408 個 R05 原檔逐位元相同。

ImportFile PageCount 0→1；Batch PageCount=0 不變。Index 僅 Content Column 局部 overflow-x:hidden；table、Upload、Search、Footer、sidebar、Layout、CSS 全部原樣。R05 Identity / R04 ErrorLog / Storage 保留。無 SQL / Migration / 新測試或平行架構。

```diff
--- R05/GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs
+++ R06/GTec.Infrastructure/Services/Inventory/OpeningExcelImportService.cs
@@ -126,7 +126,7 @@
             buffer.Position=0;
             uploaded=await files.UploadAsync(new(){Content=buffer,OriginalFileName=fileName,ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",FileSizeBytes=buffer.Length,Prefix="inventory/excel-collection",ModuleCode="INVENTORY",ReferenceType="CAPTURE_EXCEL",ReferenceId=session.Id.ToString(CultureInfo.InvariantCulture),FileCategory="documents",SourceType="IMPORT",AccessScope="PRIVATE",UserId=actor,ReportCompensationFailure=true},ct);
             var master=await db.FileMasters.SingleAsync(x=>x.Id==uploaded.FileMasterId,ct);master.Checksum=hash;
-            db.CaptureImportFiles.Add(new(){BatchId=import.Id,FileMasterId=uploaded.FileMasterId,OriginalFilename=fileName,ContentType=master.ContentType,FileSize=buffer.Length,FileHash=hash,PageCount=0});
+            db.CaptureImportFiles.Add(new(){BatchId=import.Id,FileMasterId=uploaded.FileMasterId,OriginalFilename=fileName,ContentType=master.ContentType,FileSize=buffer.Length,FileHash=hash,PageCount=1});
             var staged=new List<(ExcelCollectionRow Row,InventoryCaptureDraft Draft)>();
             foreach(var row in data.Rows.Where(x=>x.ValidationStatus!="Error"))
             {
--- R05/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml
+++ R06/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml
@@ -4,7 +4,7 @@
 string PageUrl(int page){var q=Context.Request.Query.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);q["page"]=page.ToString();q["size"]=Model.Size.ToString();return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(Url.Action("Index")??"",q)+"#excel-session-list";}
 var pages=Math.Max(1,(int)Math.Ceiling(Model.Total/(double)Model.Size));}
 <div class="container-fixed w-full min-w-0 max-w-full"><h1 class="text-xl font-medium leading-none text-mono pb-7.5">Excel 資料收集</h1><partial name="_CollectionToolbar"/>
-<div class="flex grow gap-5 lg:gap-7.5 items-stretch w-full min-w-0 max-w-full"><partial name="_CollectionSidebar"/><div class="flex flex-col flex-1 gap-4 min-w-0 max-w-full">
+<div class="flex grow gap-5 lg:gap-7.5 items-stretch w-full min-w-0 max-w-full"><partial name="_CollectionSidebar"/><div class="flex flex-col flex-1 gap-4 min-w-0 max-w-full" style="overflow-x:hidden">
 <section id="excel-upload" class="kt-card"><div class="kt-card-header"><h2 class="kt-card-title">Excel 上傳</h2></div>
 <form method="post" asp-action="Collect" enctype="multipart/form-data" data-excel-collection-form="true" data-excel-index-url="@Url.Action("Index")">@Html.AntiForgeryToken()
 <div class="kt-card-content flex flex-col gap-3 py-4"><div class="kt-alert kt-alert-light kt-alert-destructive" data-excel-validation-summary="true" role="alert" hidden><i class="ki-filled ki-information-2"></i><div class="kt-alert-content"><div class="kt-alert-description" data-excel-summary-content="true"></div></div></div>

```
