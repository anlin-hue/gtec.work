# 661 R05 Diff Review

PASS：僅 2 個既有正式程式檔，其他 3402 個 R04 原檔逐位元相同。

Mapping 僅補 Id.ValueGeneratedOnAdd，複合 FK / 關聯 / SQL 原樣。Index 僅父容器與 scroller width utility；Table、Upload、Search、Footer、Return Anchor 原樣。

原 CSS bundle 沒有 w-0 定義；內容 flex child 改用已存在的 flex-1 / min-w-0，Card 與 scroller 補 w-full / max-w-full 限制；寬 Table 保留在內部 scroll content。未修改全域 Layout / CSS 或隱藏整頁 overflow。

R04 Storage / ErrorLog / JS / Controller / Service / Parser / SQL / Template / Batch / PWA 全部不變。

```diff
--- R04/GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs
+++ R05/GTec.Infrastructure/Persistence/Configurations/InventoryCaptureConfigurations.cs
@@ -19,6 +19,7 @@
             t.HasCheckConstraint("CK_InventoryCaptureSession_Name", "LEN(LTRIM(RTRIM([Name])))>0");
         });
         b.HasKey(x => x.Id);
+        b.Property(x => x.Id).ValueGeneratedOnAdd();
         b.Property(x => x.SessionCode).HasColumnType("nvarchar(80)").HasMaxLength(80).IsRequired();
         b.Property(x => x.Name).HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
         b.Property(x => x.IsNameManuallyEdited).HasColumnType("bit").IsRequired().HasDefaultValueSql("0");
--- R04/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml
+++ R05/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml
@@ -3,8 +3,8 @@
 var extra=Context.Request.Query.Where(x=>!new[]{"keyword","page","size"}.Contains(x.Key,StringComparer.OrdinalIgnoreCase)).ToArray();
 string PageUrl(int page){var q=Context.Request.Query.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);q["page"]=page.ToString();q["size"]=Model.Size.ToString();return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(Url.Action("Index")??"",q)+"#excel-session-list";}
 var pages=Math.Max(1,(int)Math.Ceiling(Model.Total/(double)Model.Size));}
-<div class="container-fixed min-w-0 max-w-full"><h1 class="text-xl font-medium leading-none text-mono pb-7.5">Excel 資料收集</h1><partial name="_CollectionToolbar"/>
-<div class="flex grow gap-5 lg:gap-7.5 items-stretch min-w-0 max-w-full"><partial name="_CollectionSidebar"/><div class="flex flex-col grow gap-4 w-0 min-w-0 max-w-full">
+<div class="container-fixed w-full min-w-0 max-w-full"><h1 class="text-xl font-medium leading-none text-mono pb-7.5">Excel 資料收集</h1><partial name="_CollectionToolbar"/>
+<div class="flex grow gap-5 lg:gap-7.5 items-stretch w-full min-w-0 max-w-full"><partial name="_CollectionSidebar"/><div class="flex flex-col flex-1 gap-4 min-w-0 max-w-full">
 <section id="excel-upload" class="kt-card"><div class="kt-card-header"><h2 class="kt-card-title">Excel 上傳</h2></div>
 <form method="post" asp-action="Collect" enctype="multipart/form-data" data-excel-collection-form="true" data-excel-index-url="@Url.Action("Index")">@Html.AntiForgeryToken()
 <div class="kt-card-content flex flex-col gap-3 py-4"><div class="kt-alert kt-alert-light kt-alert-destructive" data-excel-validation-summary="true" role="alert" hidden><i class="ki-filled ki-information-2"></i><div class="kt-alert-content"><div class="kt-alert-description" data-excel-summary-content="true"></div></div></div>
@@ -16,8 +16,8 @@
 <span id="collection-file-help" class="text-sm text-secondary-foreground">請使用「匯入資料」工作表，必填欄位為品名、單位、數量。</span><span id="collection-file-error" data-excel-file-error="true" class="text-sm text-destructive" role="alert"></span>
 </div><div class="flex items-center gap-2 text-sm" data-excel-upload-status="true" role="status" aria-live="polite" hidden></div>
 </div><div class="kt-card-footer justify-end gap-2.5"><button type="submit" class="kt-btn kt-btn-primary" data-excel-submit="true" disabled>上傳 Excel</button><a class="kt-btn kt-btn-outline" asp-controller="Preview" asp-action="Index">取消</a></div></form></section>
-<section id="excel-session-list" style="scroll-margin-top:110px" class="kt-card kt-card-grid gtec-datatable-scope min-w-0 max-w-full"><div class="kt-card-header flex-wrap gap-3"><h2 class="kt-card-title">收集 Session</h2><form method="get" action="@(Url.Action("Index")+"#excel-session-list")" class="flex items-center gap-2">@foreach(var pair in extra){foreach(var value in pair.Value){<input type="hidden" name="@pair.Key" value="@value"/>}}<input type="hidden" name="size" value="@Model.Size"/><input class="kt-input" name="keyword" value="@keyword" placeholder="搜尋原始檔名" aria-label="搜尋原始檔名"/><button class="kt-btn kt-btn-outline" type="submit">搜尋</button></form></div>
-<div class="kt-scrollable-x-auto gtec-datatable-scroll relative max-w-full overflow-x-auto"><table class="kt-table table-fixed text-xs" style="min-width:1550px"><colgroup><col style="width:310px"/><col style="width:240px"/><col style="width:110px"/><col style="width:170px"/><col style="width:80px"/><col style="width:80px"/><col style="width:90px"/><col style="width:80px"/><col style="width:110px"/><col style="width:80px"/></colgroup><thead><tr><th class="whitespace-nowrap sticky left-0 z-10 bg-background gtec-datatable-sticky-start min-w-[200px]">Session No.</th><th class="whitespace-nowrap min-w-[200px]">原始檔名</th><th class="whitespace-nowrap min-w-[100px]">上傳人</th><th class="whitespace-nowrap min-w-[150px]">上傳時間</th><th class="whitespace-nowrap min-w-[70px]">總列數</th><th class="whitespace-nowrap min-w-[70px]">成功</th><th class="whitespace-nowrap min-w-[80px]">Warning</th><th class="whitespace-nowrap min-w-[70px]">Error</th><th class="whitespace-nowrap min-w-[100px]">狀態</th><th class="whitespace-nowrap sticky right-0 z-10 bg-background gtec-datatable-sticky-end gtec-datatable-action-cell min-w-[70px]">操作</th></tr></thead><tbody>
+<section id="excel-session-list" style="scroll-margin-top:110px" class="kt-card kt-card-grid gtec-datatable-scope w-full min-w-0 max-w-full"><div class="kt-card-header flex-wrap gap-3"><h2 class="kt-card-title">收集 Session</h2><form method="get" action="@(Url.Action("Index")+"#excel-session-list")" class="flex items-center gap-2">@foreach(var pair in extra){foreach(var value in pair.Value){<input type="hidden" name="@pair.Key" value="@value"/>}}<input type="hidden" name="size" value="@Model.Size"/><input class="kt-input" name="keyword" value="@keyword" placeholder="搜尋原始檔名" aria-label="搜尋原始檔名"/><button class="kt-btn kt-btn-outline" type="submit">搜尋</button></form></div>
+<div class="kt-scrollable-x-auto gtec-datatable-scroll relative w-full min-w-0 max-w-full overflow-x-auto"><table class="kt-table table-fixed text-xs" style="min-width:1550px"><colgroup><col style="width:310px"/><col style="width:240px"/><col style="width:110px"/><col style="width:170px"/><col style="width:80px"/><col style="width:80px"/><col style="width:90px"/><col style="width:80px"/><col style="width:110px"/><col style="width:80px"/></colgroup><thead><tr><th class="whitespace-nowrap sticky left-0 z-10 bg-background gtec-datatable-sticky-start min-w-[200px]">Session No.</th><th class="whitespace-nowrap min-w-[200px]">原始檔名</th><th class="whitespace-nowrap min-w-[100px]">上傳人</th><th class="whitespace-nowrap min-w-[150px]">上傳時間</th><th class="whitespace-nowrap min-w-[70px]">總列數</th><th class="whitespace-nowrap min-w-[70px]">成功</th><th class="whitespace-nowrap min-w-[80px]">Warning</th><th class="whitespace-nowrap min-w-[70px]">Error</th><th class="whitespace-nowrap min-w-[100px]">狀態</th><th class="whitespace-nowrap sticky right-0 z-10 bg-background gtec-datatable-sticky-end gtec-datatable-action-cell min-w-[70px]">操作</th></tr></thead><tbody>
 @if(Model.Rows.Count==0){<tr><td colspan="10" class="text-center text-secondary-foreground py-5">@(string.IsNullOrWhiteSpace(keyword)?"尚無 Excel 資料收集紀錄":"查無符合條件的紀錄")</td></tr>}
 @foreach(var row in Model.Rows){<tr><td class="whitespace-nowrap sticky left-0 z-10 bg-background gtec-datatable-sticky-start"><a class="text-primary" asp-action="SessionDetails" asp-route-id="@row.Id">@row.SessionCode</a></td><td class="whitespace-normal break-words">@row.FileName</td><td class="whitespace-nowrap">@row.UploadedBy</td><td class="whitespace-nowrap">@OpeningPresentation.Time(row.UploadedAt)</td><td>@row.Data.Total</td><td>@row.Data.Success</td><td>@row.Data.Warning</td><td>@row.Data.Error</td><td><span class="kt-badge kt-badge-outline @(row.Status=="Failed"?"kt-badge-destructive":"kt-badge-primary")">@(row.Status=="Failed"?"無效":"已收集")</span></td><td class="sticky right-0 z-10 bg-background gtec-datatable-sticky-end gtec-datatable-action-cell"><div class="kt-menu" data-kt-menu="true"><div class="kt-menu-item" data-kt-menu-item-toggle="dropdown" data-kt-menu-item-trigger="click" data-kt-menu-item-placement="bottom-end"><button class="kt-menu-toggle kt-btn kt-btn-icon kt-btn-ghost" type="button" aria-label="操作"><i class="ki-filled ki-dots-vertical"></i></button><div class="kt-menu-dropdown kt-menu-default gtec-row-action-menu"><div class="kt-menu-item"><a class="kt-menu-link" asp-action="SessionDetails" asp-route-id="@row.Id"><span class="kt-menu-icon"><i class="ki-filled ki-eye"></i></span><span class="kt-menu-title">查看 Session</span></a></div></div></div></div></td></tr>}
 </tbody></table></div>

```
