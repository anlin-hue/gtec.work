# 661 R02 Changed Files Diff Review

PASS：僅 3 個既有 UI 檔異動。其餘 3385 個原檔逐位元一致。

Backend、Parser、SQL 661_01、Template、Session Details、Storage、Batch CRUD、Sidebar 共用腳本與 Layout 均原樣。無新測試專案、平行架構、第三方套件或 CSS 檔。

上傳成功僅由前端導向 Index 第一頁與清單 anchor，讓新紀錄可見；清單原本搜尋、分頁、Page Size 的 QueryString 保留機制不變。

單一 scoped style 沿用 dropzone 官方既有間距變數與專案 spacing token，無新增 CSS pattern。

```diff
--- 661/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml
+++ 661_R02/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/Index.cshtml
@@ -1,28 +1,27 @@
 @model GTec.Application.Inventory.ExcelCollectionPage
 @{ViewData["Title"]="Excel 資料收集";Layout="~/Views/Shared/_Layout.cshtml";var keyword=(string?)ViewBag.Keyword;
 var extra=Context.Request.Query.Where(x=>!new[]{"keyword","page","size"}.Contains(x.Key,StringComparer.OrdinalIgnoreCase)).ToArray();
-string PageUrl(int page){var q=Context.Request.Query.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);q["page"]=page.ToString();q["size"]=Model.Size.ToString();return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(Url.Action("Index")??"",q)+"#excel-sessions";}
+string PageUrl(int page){var q=Context.Request.Query.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);q["page"]=page.ToString();q["size"]=Model.Size.ToString();return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(Url.Action("Index")??"",q)+"#excel-session-list";}
 var pages=Math.Max(1,(int)Math.Ceiling(Model.Total/(double)Model.Size));}
 <div class="container-fixed min-w-0 max-w-full"><h1 class="text-xl font-medium leading-none text-mono pb-7.5">Excel 資料收集</h1><partial name="_CollectionToolbar"/>
-<div class="flex grow gap-5 lg:gap-7.5 items-stretch min-w-0 max-w-full"><partial name="_CollectionSidebar"/><div class="flex flex-col grow gap-5 lg:gap-7.5 w-0 min-w-0 max-w-full">
+<div class="flex grow gap-5 lg:gap-7.5 items-stretch min-w-0 max-w-full"><partial name="_CollectionSidebar"/><div class="flex flex-col grow gap-4 w-0 min-w-0 max-w-full">
 <section id="excel-upload" class="kt-card"><div class="kt-card-header"><h2 class="kt-card-title">Excel 上傳</h2></div>
-<form method="post" asp-action="Collect" enctype="multipart/form-data" data-excel-collection-form="true">@Html.AntiForgeryToken()
-<div class="kt-card-content flex flex-col gap-5"><div class="kt-alert kt-alert-light kt-alert-destructive" data-excel-validation-summary="true" role="alert" hidden><i class="ki-filled ki-information-2"></i><div class="kt-alert-content"><div class="kt-alert-description" data-excel-summary-content="true"></div></div></div>
-<div class="kt-alert kt-alert-light kt-alert-primary" data-excel-alert="true"><i class="ki-filled ki-information-2"></i><div class="kt-alert-content"><div class="kt-alert-description">只收集原始 Excel 與待整理資料，不建立批次、正式主檔或庫存。Warehouse 留到入庫前整理。</div></div><button type="button" class="kt-alert-close" data-excel-alert-close="true" aria-label="關閉"><i class="ki-filled ki-cross"></i></button></div>
+<form method="post" asp-action="Collect" enctype="multipart/form-data" data-excel-collection-form="true" data-excel-index-url="@Url.Action("Index")">@Html.AntiForgeryToken()
+<div class="kt-card-content flex flex-col gap-3 py-4"><div class="kt-alert kt-alert-light kt-alert-destructive" data-excel-validation-summary="true" role="alert" hidden><i class="ki-filled ki-information-2"></i><div class="kt-alert-content"><div class="kt-alert-description" data-excel-summary-content="true"></div></div></div>
+<div class="kt-alert kt-alert-light kt-alert-primary" data-excel-alert="true"><i class="ki-filled ki-information-2"></i><div class="kt-alert-content"><div class="kt-alert-description">上傳 Excel 原始資料，系統只進行格式檢查與資料收集，不會建立批次或正式庫存。</div></div><button type="button" class="kt-alert-close" data-excel-alert-close="true" aria-label="關閉"><i class="ki-filled ki-cross"></i></button></div>
 <div class="kt-form-item flex flex-col gap-2.5"><label for="collection-file" class="kt-form-label">原始 Excel 檔案 <span class="text-destructive">*</span></label>
-<div class="file-upload"><div class="dropzone" data-excel-drop="true" role="button" tabindex="0" aria-label="選擇或拖放 Excel 檔案"><input type="file" name="file" id="collection-file" class="hidden" accept=".xlsx" aria-describedby="collection-file-help collection-file-error"/>
-<div class="dropzone-message"><div class="dropzone-message-icon"><i class="ki-filled ki-file-up"></i></div><div class="dropzone-message-text"><span class="dropzone-message-title">選擇或拖放 Excel</span><span class="dropzone-message-description">單檔 .xlsx，最大 10 MB</span></div><button type="button" class="kt-btn kt-btn-outline">選擇／替換檔案</button></div></div></div>
-<div class="flex flex-wrap items-center gap-3"><span data-excel-file-info="true" class="text-sm text-secondary-foreground">尚未選擇檔案</span><button type="button" class="kt-btn kt-btn-sm kt-btn-outline" data-excel-remove="true" hidden><i class="ki-filled ki-cross"></i>移除</button></div>
-<span id="collection-file-help" class="text-sm text-secondary-foreground">讀取「匯入資料」第 1 列 Header；必須有品名、單位、數量，欄位順序不限。最多 2000 資料列／100 欄。</span><span id="collection-file-error" data-excel-file-error="true" class="text-sm text-destructive" role="alert"></span>
-</div><div class="flex items-center gap-2 text-sm" data-excel-upload-status="true" role="status" aria-live="polite">待上傳</div>
-</div><div class="kt-card-footer justify-end gap-2.5"><button type="submit" class="kt-btn kt-btn-primary" data-excel-submit="true">上傳 Excel</button><a class="kt-btn kt-btn-outline" asp-controller="Preview" asp-action="Index">取消</a></div></form></section>
-<section id="excel-sessions" style="scroll-margin-top:110px" class="kt-card kt-card-grid gtec-datatable-scope min-w-0 max-w-full"><div class="kt-card-header flex-wrap gap-3"><h2 class="kt-card-title">收集 Session</h2><form method="get" action="@(Url.Action("Index")+"#excel-sessions")" class="flex items-center gap-2">@foreach(var pair in extra){foreach(var value in pair.Value){<input type="hidden" name="@pair.Key" value="@value"/>}}<input type="hidden" name="size" value="@Model.Size"/><input class="kt-input" name="keyword" value="@keyword" placeholder="搜尋原始檔名" aria-label="搜尋原始檔名"/><button class="kt-btn kt-btn-outline" type="submit">搜尋</button></form></div>
-@if(Model.Total==0){<div class="kt-card-content flex flex-col items-center gap-4 py-10"><i class="ki-filled ki-file-sheet text-3xl text-muted-foreground"></i><p>尚無 Excel 資料收集紀錄</p><div class="flex flex-wrap gap-2"><a class="kt-btn kt-btn-outline" asp-action="Template" data-excel-download="true" data-download-name="661_Excel資料收集空白範本.xlsx">下載空白範本</a><a class="kt-btn kt-btn-primary" href="#excel-upload">上傳第一份 Excel</a></div></div>}
+<div class="file-upload" style="--dz-padding:calc(var(--spacing) * 3);--dz-message-gap:calc(var(--spacing) * 2)"><div class="dropzone" data-excel-drop="true" role="button" tabindex="0" aria-label="選擇或拖放 Excel 檔案"><input type="file" name="file" id="collection-file" class="hidden" accept=".xlsx" aria-describedby="collection-file-help collection-file-error"/>
+<div class="dropzone-message"><div class="dropzone-message-icon"><i class="ki-filled ki-file-up"></i></div><div class="dropzone-message-text"><span class="dropzone-message-title">拖曳 Excel 到這裡</span><button type="button" class="kt-btn kt-btn-sm kt-btn-outline">或選擇檔案</button><span class="dropzone-message-desc">.xlsx｜單檔｜最大 10 MB</span></div></div></div></div>
+<div class="flex flex-wrap items-center gap-2" data-excel-file-summary="true" hidden><span data-excel-file-info="true" class="text-sm text-secondary-foreground break-all"></span><button type="button" class="kt-btn kt-btn-sm kt-btn-outline" data-excel-replace="true">替換</button><button type="button" class="kt-btn kt-btn-sm kt-btn-outline" data-excel-remove="true"><i class="ki-filled ki-cross"></i>移除</button></div>
+<span id="collection-file-help" class="text-sm text-secondary-foreground">請使用「匯入資料」工作表，必填欄位為品名、單位、數量。</span><span id="collection-file-error" data-excel-file-error="true" class="text-sm text-destructive" role="alert"></span>
+</div><div class="flex items-center gap-2 text-sm" data-excel-upload-status="true" role="status" aria-live="polite" hidden></div>
+</div><div class="kt-card-footer justify-end gap-2.5"><button type="submit" class="kt-btn kt-btn-primary" data-excel-submit="true" disabled>上傳 Excel</button><a class="kt-btn kt-btn-outline" asp-controller="Preview" asp-action="Index">取消</a></div></form></section>
+<section id="excel-session-list" style="scroll-margin-top:110px" class="kt-card kt-card-grid gtec-datatable-scope min-w-0 max-w-full"><div class="kt-card-header flex-wrap gap-3"><h2 class="kt-card-title">收集 Session</h2><form method="get" action="@(Url.Action("Index")+"#excel-session-list")" class="flex items-center gap-2">@foreach(var pair in extra){foreach(var value in pair.Value){<input type="hidden" name="@pair.Key" value="@value"/>}}<input type="hidden" name="size" value="@Model.Size"/><input class="kt-input" name="keyword" value="@keyword" placeholder="搜尋原始檔名" aria-label="搜尋原始檔名"/><button class="kt-btn kt-btn-outline" type="submit">搜尋</button></form></div>
+@if(Model.Total==0){<div class="kt-card-content flex flex-col items-center gap-2 py-4"><i class="ki-filled ki-file-sheet text-xl text-muted-foreground"></i><p>尚無 Excel 資料收集紀錄</p><p class="text-sm text-secondary-foreground">上傳 Excel 後，收集結果會顯示在這裡。</p><div class="flex flex-wrap gap-2"><a class="kt-btn kt-btn-primary" href="#excel-upload">上傳第一份 Excel</a></div></div>}
 else{<div class="kt-scrollable-x-auto gtec-datatable-scroll relative max-w-full overflow-x-auto"><table class="kt-table table-fixed text-xs" style="min-width:1550px"><colgroup><col style="width:310px"/><col style="width:240px"/><col style="width:110px"/><col style="width:170px"/><col style="width:80px"/><col style="width:80px"/><col style="width:90px"/><col style="width:80px"/><col style="width:110px"/><col style="width:80px"/></colgroup><thead><tr><th class="whitespace-nowrap sticky left-0 z-10 bg-background gtec-datatable-sticky-start min-w-[200px]">Session No.</th><th class="whitespace-nowrap min-w-[200px]">原始檔名</th><th class="whitespace-nowrap min-w-[100px]">上傳人</th><th class="whitespace-nowrap min-w-[150px]">上傳時間</th><th class="whitespace-nowrap min-w-[70px]">總列數</th><th class="whitespace-nowrap min-w-[70px]">成功</th><th class="whitespace-nowrap min-w-[80px]">Warning</th><th class="whitespace-nowrap min-w-[70px]">Error</th><th class="whitespace-nowrap min-w-[100px]">狀態</th><th class="whitespace-nowrap sticky right-0 z-10 bg-background gtec-datatable-sticky-end gtec-datatable-action-cell min-w-[70px]">操作</th></tr></thead><tbody>
-@foreach(var row in Model.Rows){<tr><td class="whitespace-nowrap sticky left-0 z-10 bg-background gtec-datatable-sticky-start"><a class="text-primary" asp-action="SessionDetails" asp-route-id="@row.Id">@row.SessionCode</a></td><td class="whitespace-normal break-words">@row.FileName</td><td class="whitespace-nowrap">@row.UploadedBy</td><td class="whitespace-nowrap">@OpeningPresentation.Time(row.UploadedAt)</td><td>@row.Data.Total</td><td>@row.Data.Success</td><td>@row.Data.Warning</td><td>@row.Data.Error</td><td><span class="kt-badge kt-badge-outline @(row.Status=="Failed"?"kt-badge-destructive":"kt-badge-primary")">@(row.Status=="Failed"?"無效":"已收集")</span></td><td class="sticky right-0 z-10 bg-background gtec-datatable-sticky-end gtec-datatable-action-cell"><div class="kt-menu" data-kt-menu="true"><div class="kt-menu-item" data-kt-menu-item-toggle="dropdown" data-kt-menu-item-trigger="click" data-kt-menu-item-placement="bottom-end"><button class="kt-menu-toggle kt-btn kt-btn-icon kt-btn-ghost" type="button" aria-label="操作"><i class="ki-filled ki-dots-vertical"></i></button><div class="kt-menu-dropdown kt-menu-default gtec-row-action-menu"><div class="kt-menu-item"><a class="kt-menu-link" asp-action="SessionDetails" asp-route-id="@row.Id"><span class="kt-menu-icon"><i class="ki-filled ki-eye"></i></span><span class="kt-menu-title">查看 Session</span></a></div><div class="kt-menu-item"><a class="kt-menu-link" asp-action="Original" asp-route-id="@row.Id" data-excel-download="true" data-download-name="@row.FileName"><span class="kt-menu-icon"><i class="ki-filled ki-file-down"></i></span><span class="kt-menu-title">下載原始檔</span></a></div></div></div></div></td></tr>}
+@foreach(var row in Model.Rows){<tr><td class="whitespace-nowrap sticky left-0 z-10 bg-background gtec-datatable-sticky-start"><a class="text-primary" asp-action="SessionDetails" asp-route-id="@row.Id">@row.SessionCode</a></td><td class="whitespace-normal break-words">@row.FileName</td><td class="whitespace-nowrap">@row.UploadedBy</td><td class="whitespace-nowrap">@OpeningPresentation.Time(row.UploadedAt)</td><td>@row.Data.Total</td><td>@row.Data.Success</td><td>@row.Data.Warning</td><td>@row.Data.Error</td><td><span class="kt-badge kt-badge-outline @(row.Status=="Failed"?"kt-badge-destructive":"kt-badge-primary")">@(row.Status=="Failed"?"無效":"已收集")</span></td><td class="sticky right-0 z-10 bg-background gtec-datatable-sticky-end gtec-datatable-action-cell"><div class="kt-menu" data-kt-menu="true"><div class="kt-menu-item" data-kt-menu-item-toggle="dropdown" data-kt-menu-item-trigger="click" data-kt-menu-item-placement="bottom-end"><button class="kt-menu-toggle kt-btn kt-btn-icon kt-btn-ghost" type="button" aria-label="操作"><i class="ki-filled ki-dots-vertical"></i></button><div class="kt-menu-dropdown kt-menu-default gtec-row-action-menu"><div class="kt-menu-item"><a class="kt-menu-link" asp-action="SessionDetails" asp-route-id="@row.Id"><span class="kt-menu-icon"><i class="ki-filled ki-eye"></i></span><span class="kt-menu-title">查看 Session</span></a></div></div></div></div></td></tr>}
 </tbody></table></div>
-<form method="get" action="@(Url.Action("Index")+"#excel-sessions")" class="kt-card-footer flex-wrap justify-between gap-3">@foreach(var pair in extra){foreach(var value in pair.Value){<input type="hidden" name="@pair.Key" value="@value"/>}}<input type="hidden" name="keyword" value="@keyword"/><label class="flex items-center gap-2">每頁<select name="size" class="kt-select w-20" onchange="this.form.submit()">@foreach(var size in new[]{10,20,50,100}){<option value="@size" selected="@(size==Model.Size)">@size</option>}</select></label><div class="flex items-center gap-2 text-sm"><span>共 @Model.Total 筆，第 @Model.Page / @pages 頁</span>@if(Model.Page>1){<a class="kt-btn kt-btn-sm kt-btn-outline" href="@PageUrl(Model.Page-1)">上一頁</a>}@if(Model.Page<pages){<a class="kt-btn kt-btn-sm kt-btn-outline" href="@PageUrl(Model.Page+1)">下一頁</a>}</div></form>}
+<form method="get" action="@(Url.Action("Index")+"#excel-session-list")" class="kt-card-footer flex-wrap justify-between gap-3">@foreach(var pair in extra){foreach(var value in pair.Value){<input type="hidden" name="@pair.Key" value="@value"/>}}<input type="hidden" name="keyword" value="@keyword"/><label class="flex items-center gap-2">每頁<select name="size" class="kt-select w-20" onchange="this.form.submit()">@foreach(var size in new[]{10,20,50,100}){<option value="@size" selected="@(size==Model.Size)">@size</option>}</select></label><div class="flex items-center gap-2 text-sm"><span>共 @Model.Total 筆，第 @Model.Page / @pages 頁</span>@if(Model.Page>1){<a class="kt-btn kt-btn-sm kt-btn-outline" href="@PageUrl(Model.Page-1)">上一頁</a>}@if(Model.Page<pages){<a class="kt-btn kt-btn-sm kt-btn-outline" href="@PageUrl(Model.Page+1)">下一頁</a>}</div></form>}
 </section>
-<section id="collection-result" class="kt-card"><div class="kt-card-header"><h2 class="kt-card-title">匯入結果</h2></div><div class="kt-card-content flex flex-col gap-3">@if(Model.Rows.FirstOrDefault() is {} latest){<p>本頁最新 Session：@latest.FileName</p><p class="text-sm">Total @latest.Data.Total ／ Success @latest.Data.Success ／ Warning @latest.Data.Warning ／ Error @latest.Data.Error</p><a class="kt-btn kt-btn-outline self-start" asp-action="SessionDetails" asp-route-id="@latest.Id" asp-fragment="collection-result">查看完整結果</a>}else{<p class="text-sm text-secondary-foreground">上傳完成後可查看驗證結果與錯誤資料。</p>}</div></section>
 </div></div></div>
 @section Scripts{<script src="~/js/inventory/opening-balances.js" asp-append-version="true"></script>}
--- 661/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/_CollectionSidebar.cshtml
+++ 661_R02/GTec.Procurix.Web/Areas/Inventory/Views/OpeningExcelImport/_CollectionSidebar.cshtml
@@ -1,4 +1,4 @@
-@{var detail=ViewData["CollectionDetails"] is true;var links=detail?new[]{("collection-session","Session 資訊"),("collection-file","檔案資訊"),("collection-result","匯入結果"),("collection-rows","資料明細")}:new[]{("excel-upload","Excel 上傳"),("excel-sessions","收集 Session"),("collection-result","匯入結果")};}
+@{var detail=ViewData["CollectionDetails"] is true;var links=detail?new[]{("collection-session","Session 資訊"),("collection-file","檔案資訊"),("collection-result","匯入結果"),("collection-rows","資料明細")}:new[]{("excel-upload","Excel 上傳"),("excel-session-list","收集 Session")};}
 <aside class="hidden lg:block w-[230px] shrink-0 self-start" data-gtec-page-sidebar-shell="true"><div class="w-[230px] sticky top-[calc(var(--header-height,80px)+1rem)] self-start" data-gtec-page-sidebar-sticky="true"><div class="text-sm font-semibold px-2.5 py-2.5 mb-1">Excel 資料收集</div>
 <div class="flex flex-col grow relative before:absolute before:left-[15px] before:top-0 before:bottom-0 before:border-l before:border-border" data-kt-scrollspy="true" data-kt-scrollspy-offset="110px" data-kt-scrollspy-target="body" data-gtec-page-sidebar-auto-action="false">
 @for(var n=0;n<links.Length;n++){<a class="flex items-center rounded-lg pl-6 pr-2.5 py-2.5 gap-3.5 @(n==0?"active":"") border border-transparent text-sm text-foreground hover:text-primary kt-scrollspy-active:bg-secondary-active kt-scrollspy-active:text-primary" data-kt-scrollspy-anchor="true" href="#@links[n].Item1"><span class="flex w-1.5 relative before:absolute before:top-0 before:size-1.5 before:rounded-full before:-translate-x-2/4 before:-translate-y-2/4 kt-scrollspy-active:before:bg-primary"></span>@links[n].Item2</a>}
--- 661/GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js
+++ 661_R02/GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js
@@ -169,18 +169,25 @@
         const input = form.querySelector('input[type="file"]'); const drop = form.querySelector('[data-excel-drop]');
         const info = form.querySelector('[data-excel-file-info]'); const error = form.querySelector('[data-excel-file-error]');
         const remove = form.querySelector('[data-excel-remove]'); const submit = form.querySelector('[data-excel-submit]');
-        const status = form.querySelector('[data-excel-upload-status]'); let busy = false;
+        const status = form.querySelector('[data-excel-upload-status]');
+        const fileSummary = form.querySelector('[data-excel-file-summary]');
+        const replace = form.querySelector('[data-excel-replace]'); let busy = false;
         function validate() {
             const file = input.files[0];
             error.textContent = !file ? '請選擇 .xlsx 檔案。' : input.files.length !== 1 || !/\.xlsx$/i.test(file.name) ? '只支援單一 .xlsx。' : file.size === 0 || file.size > 10 * 1024 * 1024 ? '檔案須大於 0 且不可超過 10 MB。' : '';
             input.setAttribute('aria-invalid', error.textContent ? 'true' : 'false');
+            submit.disabled = busy || !!error.textContent;
             return !error.textContent;
         }
         function showFile() {
-            const file = input.files[0]; info.textContent = file ? `${file.name} · ${(file.size / 1024).toFixed(1)} KB` : '尚未選擇檔案';
-            remove.hidden = !file; status.textContent = '待上傳'; if (file) validate(); else error.textContent = '';
+            const file = input.files[0]; info.textContent = file ? `${file.name} · ${(file.size / 1024).toFixed(1)} KB` : '';
+            fileSummary.hidden = !file; status.hidden = true;
+            form.querySelector('[data-excel-validation-summary]').hidden = true;
+            if (file) validate(); else { error.textContent = ''; input.setAttribute('aria-invalid', 'false'); submit.disabled = true; }
         }
         input.addEventListener('change', showFile);
+        replace.addEventListener('click', event => { event.preventDefault(); if (!busy) input.click(); });
+        showFile();
         drop.addEventListener('click', event => { if (!busy && event.target !== input) input.click(); });
         drop.addEventListener('keydown', event => { if (!busy && event.target === drop && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); input.click(); } });
         drop.addEventListener('dragover', event => { event.preventDefault(); if (!busy) drop.classList.add('dz-drag-hover'); });
@@ -195,8 +202,8 @@
             event.preventDefault(); if (busy) return;
             if (!validate()) { drop.focus(); return; }
             form.querySelector('[data-excel-validation-summary]').hidden = true;
-            const payload = new FormData(form); busy = true; submit.disabled = true; input.disabled = true; remove.disabled = true;
-            drop.classList.add('dz-processing'); status.innerHTML = '<i class="ki-filled ki-loading animate-spin" aria-hidden="true"></i><span>上傳／解析中，請稍候…</span>';
+            const payload = new FormData(form); busy = true; submit.disabled = true; input.disabled = true; remove.disabled = true; replace.disabled = true;
+            drop.classList.add('dz-processing'); status.hidden = false; status.innerHTML = '<i class="ki-filled ki-loading animate-spin" aria-hidden="true"></i><span>上傳／解析中，請稍候…</span>';
             try {
                 const response = await fetch(form.action, { method: 'POST', body: payload, credentials: 'same-origin', headers: { 'Accept': 'application/json' } });
                 const data = await response.json();
@@ -206,9 +213,9 @@
                     if (errors.length > 1) { form.querySelector('[data-excel-summary-content]').textContent = errors.join('；'); form.querySelector('[data-excel-validation-summary]').hidden = false; }
                 }
                 else if (!response.ok) { toast(data.message || '上傳失敗，請稍後重試。'); }
-                else { window.location.assign(data.redirect); return; }
+                else { window.location.assign(form.dataset.excelIndexUrl + '#excel-session-list'); return; }
             } catch (_) { toast('上傳失敗，請確認連線後重試。'); }
-            busy = false; submit.disabled = false; input.disabled = false; remove.disabled = false; drop.classList.remove('dz-processing'); status.textContent = '待重試';
+            busy = false; submit.disabled = !input.files.length || !/\.xlsx$/i.test(input.files[0].name) || input.files[0].size === 0 || input.files[0].size > 10 * 1024 * 1024; input.disabled = false; remove.disabled = false; replace.disabled = false; drop.classList.remove('dz-processing'); status.textContent = '待重試';
         });
     }
     if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initExcelCollection, { once: true });

```
