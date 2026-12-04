# 661 R04 Diff Review

PASS：正式程式僅 5 個既有檔異動；其餘 3393 個 R03 原檔逐位元相同。無新架構、套件、測試、SQL、Migration。

Program 僅 Storage DI 條件改以既有 Cloud Run K_SERVICE 判斷；Global Error Middleware / PersistErrorLogAsync 原樣，已具備 best-effort。Local Root、Google provider、FileMaster、Excel Service、Parser、Template、UI View、Batch CRUD 原樣。

Controller 僅 Collection Actions 接共用安全 JSON helper。helper 記原始 exception ILogger，登記既有 handled queue，由 middleware 以同一 TraceId 嘗試寫 ErrorLog。

ErrorLogService 只擴充現有 redaction，防 API Key / Secret / Bearer；JS 只顯示標準訊息與 TraceId。

Cloud Run bucket 依既有有效組態，Test/Production 外部設定無從在本環境查驗，不宣稱實測。

```diff
--- R03/GTec.Infrastructure/Services/Common/ErrorLogService.cs
+++ R04/GTec.Infrastructure/Services/Common/ErrorLogService.cs
@@ -23,7 +23,8 @@
         private const int MaxRemarkLength = 500;
         private static readonly Regex[] SensitivePatterns =
         {
-            new(@"(?i)(password|pwd|access_token|refresh_token|id_token|token|client_secret|authorization|cookie|accountkey)\s*[:=]\s*([^;,\s]+)", RegexOptions.Compiled),
+            new(@"(?i)(bearer\s+)[A-Za-z0-9._\-+/=]+", RegexOptions.Compiled),
+            new(@"(?i)(password|pwd|access_token|refresh_token|id_token|token|client_secret|api[_-]?key|secret|authorization|cookie|accountkey)\s*[:=]\s*([^;,\s]+)", RegexOptions.Compiled),
             new(@"(?i)(connection\s*string\s*[:=]).+", RegexOptions.Compiled)
         };
 
--- R03/GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs
+++ R04/GTec.Procurix.Web/Areas/Inventory/Controllers/OpeningExcelImportController.cs
@@ -1,3 +1,4 @@
+using GTec.Procurix.Web.Infrastructure.Mvc;
 using GTec.Procurix.Web.Areas.Inventory.Models;
 using System.Security.Claims;
 using GTec.Application.Inventory;
@@ -20,7 +21,8 @@
         if(Request.Form.Files.Count!=1)ModelState.AddModelError("file","一次只允許上傳一個 .xlsx 檔案。");
         else if(file is null||file.Length==0)ModelState.AddModelError("file","請選擇 .xlsx 檔案。");
         else if(file.Length>10*1024*1024||!string.Equals(Path.GetExtension(file.FileName),".xlsx",StringComparison.OrdinalIgnoreCase))ModelState.AddModelError("file","只支援單一 .xlsx，最大 10 MB。");
-        if(!ModelState.IsValid)return UnprocessableEntity(new{fieldErrors=new{file="請選擇有效的單一 .xlsx，最大 10 MB。"}});
+        else if(Path.GetFileName(file.FileName.Replace('\\','/')).Length>200)ModelState.AddModelError("file","檔名不可超過 200 字元。");
+        if(!ModelState.IsValid)return UnprocessableEntity(new{fieldErrors=new{file=ModelState["file"]!.Errors[0].ErrorMessage}});
         try
         {
             await using var stream=file!.OpenReadStream();
@@ -28,13 +30,12 @@
             TempData["ExcelCollectionToast"]="Excel 收集完成；請查看資料列與驗證結果。";
             return Json(new{redirect=Url.Action(nameof(SessionDetails),new{id})+"#collection-result"});
         }
-        catch(ArgumentException ex){return UnprocessableEntity(new{fieldErrors=new{file=ex.Message}});}
-        catch(Exception ex) when(ex is not OperationCanceledException){logger.LogError(ex,"Excel collection failed");return StatusCode(500,new{message="上傳處理失敗，請稍後重試；詳細原因已記錄。"});}
+        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
     }
     [HttpGet] public IActionResult Template()
     {
         try{return File(service.CollectionTemplate(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","661_Excel資料收集空白範本.xlsx");}
-        catch(Exception ex){logger.LogError(ex,"Excel template failed");return BadRequest("範本下載失敗，請稍後重試。");}
+        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
     }
     [HttpGet] public async Task<IActionResult> SessionDetails(int id,int page=1,int size=20,string? status=null,CancellationToken ct=default)
     {
@@ -51,12 +52,12 @@
     [HttpGet] public async Task<IActionResult> Original(int id,CancellationToken ct)
     {
         try{var result=await service.CollectionOriginalAsync(id,UserId,ct);return File(result.Content,result.ContentType,result.FileName);}
-        catch(Exception ex) when(ex is not OperationCanceledException){logger.LogWarning(ex,"Excel source download failed");return BadRequest("原始檔下載失敗，請稍後重試。");}
+        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
     }
     [HttpGet] public async Task<IActionResult> Errors(int id,CancellationToken ct)
     {
         try{return File(await service.CollectionErrorsAsync(id,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"661_Excel錯誤資料_{id}.xlsx");}
-        catch(Exception ex) when(ex is not OperationCanceledException){logger.LogWarning(ex,"Excel error download failed");return BadRequest("錯誤資料下載失敗，請稍後重試。");}
+        catch(Exception ex) when(ex is not OperationCanceledException){return this.TechnicalError(ex);}
     }
     private string UserId=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("請重新登入。");
     private string Error(Exception ex)
--- R03/GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs
+++ R04/GTec.Procurix.Web/Infrastructure/Mvc/ControllerMessageExtensions.cs
@@ -186,6 +186,24 @@
         controller.RegisterHandledException(exception);
     }
 
+    // Handled AJAX technical failures share the existing request ErrorLog pipeline.
+    // Keep the original exception server-side; return only the request trace to UI.
+    public static ObjectResult TechnicalError(this Controller controller, Exception exception)
+    {
+        var context = controller.HttpContext;
+        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
+            .CreateLogger("HandledControllerException");
+        logger.LogError(exception, "Handled technical exception. Path: {Path}. TraceId: {TraceId}",
+            context.Request.Path.Value, context.TraceIdentifier);
+        controller.RegisterHandledException(exception);
+        return controller.StatusCode(StatusCodes.Status500InternalServerError, new
+        {
+            success = false,
+            message = $"作業失敗，請稍後重試。錯誤追蹤碼：{context.TraceIdentifier}",
+            traceId = context.TraceIdentifier
+        });
+    }
+
     private static void RegisterHandledException(this Controller controller, Exception exception)
     {
         var exceptions = controller.HttpContext.Items[HandledExceptionsHttpContextKey] as List<Exception>
--- R03/GTec.Procurix.Web/Program.cs
+++ R04/GTec.Procurix.Web/Program.cs
@@ -338,9 +338,9 @@
 builder.Services.AddScoped<IErrorLogService, ErrorLogService>();
 
 builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
-// 307：Local / Development 使用本機檔案系統，不要求 Google ADC；
-// Cloud Run / 非 Development 繼續使用 Google Cloud Storage + Service Account。
-if (builder.Environment.IsDevelopment())
+// Local execution uses the existing file provider without Google ADC, even when
+// launched without a Development profile. Cloud Run always uses configured GCS.
+if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("K_SERVICE")))
 {
     builder.Services.AddScoped<ICloudStorageService, LocalFileStorageService>();
 }
--- R03/GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js
+++ R04/GTec.Procurix.Web/wwwroot/js/inventory/opening-balances.js
@@ -149,6 +149,9 @@
     'use strict';
     function initExcelCollection() {
         const toast = (message, type = 'destructive') => window.gtecShowToast?.({ type, message });
+        const technicalMessage = data => data?.traceId
+            ? `作業失敗，請稍後重試。錯誤追蹤碼：${data.traceId}`
+            : '作業失敗，請稍後重試。';
         document.querySelectorAll('[data-excel-toast]').forEach(el => toast(el.dataset.excelToast, 'success'));
         document.addEventListener('click', function (event) {
             const close = event.target.closest('[data-excel-alert-close]');
@@ -159,7 +162,11 @@
             event.preventDefault();
             try {
                 const response = await fetch(link.href, { credentials: 'same-origin' });
-                if (!response.ok || !response.headers.get('Content-Type')?.includes('spreadsheetml')) throw new Error();
+                if (!response.ok) {
+                    const data = await response.json().catch(() => null);
+                    toast(technicalMessage(data)); return;
+                }
+                if (!response.headers.get('Content-Type')?.includes('spreadsheetml')) throw new Error();
                 const blob = await response.blob(); const url = URL.createObjectURL(blob);
                 const anchor = document.createElement('a'); anchor.href = url; anchor.download = link.dataset.downloadName || 'Excel.xlsx';
                 document.body.appendChild(anchor); anchor.click(); anchor.remove(); window.setTimeout(() => URL.revokeObjectURL(url), 1000);
@@ -212,7 +219,7 @@
                     const errors = Object.values(data.fieldErrors || {}).flat();
                     if (errors.length > 1) { form.querySelector('[data-excel-summary-content]').textContent = errors.join('；'); form.querySelector('[data-excel-validation-summary]').hidden = false; }
                 }
-                else if (!response.ok) { toast(data.message || '上傳失敗，請稍後重試。'); }
+                else if (!response.ok) { toast(technicalMessage(data)); }
                 else { window.location.assign(form.dataset.excelIndexUrl + '#excel-session-list'); return; }
             } catch (_) { toast('上傳失敗，請確認連線後重試。'); }
             busy = false; submit.disabled = !input.files.length || !/\.xlsx$/i.test(input.files[0].name) || input.files[0].size === 0 || input.files[0].size > 10 * 1024 * 1024; input.disabled = false; remove.disabled = false; replace.disabled = false; drop.classList.remove('dz-processing'); status.textContent = '待重試';

```
