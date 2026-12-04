// Program.cs

using GTec.Procurix.Web.Localization;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore;
using GTec.Application.Settings;
using Microsoft.AspNetCore.Identity.UI.Services;
using GTec.Infrastructure.Services.Mail;
using GTec.Application.Project;
using GTec.Application.Masters;
using GTec.Application.GeneralAssets;
using GTec.Application.Iso;
using GTec.Application.Documents;
using GTec.Infrastructure.Services.Project;
using GTec.Infrastructure.Services.Masters;
using GTec.Infrastructure.Services.GeneralAssets;
using GTec.Infrastructure.Services.Iso;
using GTec.Infrastructure.Services.Documents;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Authentication.Cookies;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Infrastructure.Services.Common;
using GTec.Application.Storage;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Services.Storage;
using Microsoft.AspNetCore.WebUtilities;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using GTec.Procurix.Web.Authorization;
using GTec.Procurix.Web.Infrastructure.Mvc;
using System.Security.Claims;
using Microsoft.Extensions.FileProviders;
using GTec.Procurix.Web.Infrastructure.Pdf;

var builder = WebApplication.CreateBuilder(args);
// R06 Desktop master mutations reuse existing DB, audit and storage services.
builder.Services.AddScoped<GTec.Infrastructure.Services.Products.ProductSkuCrudService>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Products.ProductSkuPhotoService>();
builder.Services.AddScoped<GTec.Application.Inventory.IWarehouseMaterialPhotoAccess, GTec.Procurix.Web.Authorization.WarehouseMaterialPhotoAccess>();
builder.Services.AddScoped<GTec.Application.Inventory.IWarehouseMaterialPhotoService, GTec.Infrastructure.Services.Inventory.WarehouseMaterialPhotoService>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Inventory.MaterialRequestCartService>();
// Cloud Run uses its existing Secret Manager bindings. Local runs support secure
// optional config and User Secrets in all environment names; Env and CLI still win.
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("K_SERVICE")))
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
    builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);
    builder.Configuration.AddEnvironmentVariables();
    if(args.Length>0)builder.Configuration.AddCommandLine(args);
}
builder.Services.AddScoped<GTec.Application.AI.IAiProviderRuntimeResolver, GTec.Infrastructure.Services.AI.AiProviderRuntimeResolver>();

// --- 1. 資料庫設定 ---
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// Data Protection：正式環境與 Windows 本機沿用 SQL Server Key Ring。
// Visual Studio 的 Linux Docker Development 使用容器內開發用 Key Ring，
// 避免本機 Docker 在產生 Antiforgery / Identity Cookie 時因跨環境 Key Ring 發生 CryptographicException。
// Cloud Run 非 Development，因此仍維持原 SQL Server Key Ring，不影響正式／測試部署既有加密資料。
var dataProtectionBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("GTec.Procurix");

if (builder.Environment.IsDevelopment() && OperatingSystem.IsLinux())
{
    var developmentKeyPath = Path.Combine(Path.GetTempPath(), "GTec.Procurix", "DataProtection-Keys");
    Directory.CreateDirectory(developmentKeyPath);
    dataProtectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(developmentKeyPath));
}
else
{
    dataProtectionBuilder.PersistKeysToDbContext<ApplicationDbContext>();
}

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionAuthorizationPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddScoped<IProjectAuthorizationService, ProjectAuthorizationService>();
builder.Services.AddScoped<IProjectResourceResolver, ProjectResourceResolver>();
builder.Services.AddScoped<IProjectPagePermissionService, ProjectPagePermissionService>();
builder.Services.AddScoped<IProjectDataScopeService, ProjectDataScopeService>();
builder.Services.AddScoped<IProjectRowScopeResolver, ProjectRowScopeResolver>();

// --- 2. Identity 基礎設定 ---
builder.Services.AddDefaultIdentity<User>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

// Application Cookie：正式登入後的主要 Cookie。
// Cloud Run / 正式網域一律使用 HTTPS Secure Cookie。
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Error/403";
    options.Cookie.Name = "__Host-GTec.Procurix.Auth";
    options.Cookie.Path = "/";
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;

    // 登入逾時：使用者連續 4 小時未操作後，Authentication Cookie 失效並要求重新登入。
    // SlidingExpiration 會在使用者持續操作時自動延長期限，避免工作途中被登出。
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
    options.SlidingExpiration = true;

    // 已登入但沒有權限時直接回傳 403，交由 StatusCodePages 統一使用 /Error/403。
    // 避免 Cookie middleware 302 到 Identity 預設 AccessDenied 頁而失去系統 Layout。
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

// External Cookie：Google OAuth 回呼後，ASP.NET Core Identity 暫存外部登入資訊。
// iPadOS / Safari 對跨站回呼 Cookie 較嚴格，需明確設定 SameSite=None + Secure。
builder.Services.ConfigureExternalCookie(options =>
{
    options.Cookie.Name = "__Host-GTec.Procurix.External";
    options.Cookie.Path = "/";
    options.Cookie.SameSite = SameSiteMode.None;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Cookie Policy：避免 SameSite 被全域政策覆蓋。
builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.MinimumSameSitePolicy = SameSiteMode.Unspecified;
    options.Secure = CookieSecurePolicy.Always;
});

// --- 3. Google Workspace 認證 ---
// 不設定 DefaultChallengeScheme，避免一般授權流程直接被 Google middleware 攔截。
// 預設 GWS 登入由 /Identity/Account/Login 主動 Challenge Google；本機登入仍可保留 localLogin=true。
builder.Services.AddAuthentication()
.AddGoogle(options =>
{
    options.ClientId = builder.Configuration["Authentication:Google:ClientId"];
    options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
    options.CallbackPath = "/signin-google";
    options.SignInScheme = IdentityConstants.ExternalScheme;
    options.SaveTokens = false;

    options.ClaimActions.MapJsonKey("picture", "picture");
    options.ClaimActions.MapJsonKey("name", "name");
    options.ClaimActions.MapJsonKey("given_name", "given_name");
    options.ClaimActions.MapJsonKey("family_name", "family_name");
    options.ClaimActions.MapJsonKey("hd", "hd");

    // Google OAuth Correlation Cookie：
    // 用來驗證 Google 回呼是否為同一次登入流程。
    // 若 iPadOS / Safari 第一次回來找不到此 Cookie，會出現 Correlation failed。
    options.CorrelationCookie.Name = "__Host-GTec.Procurix.Google.Correlation";
    options.CorrelationCookie.Path = "/";
    options.CorrelationCookie.SameSite = SameSiteMode.None;
    options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
    options.CorrelationCookie.HttpOnly = true;
    options.CorrelationCookie.IsEssential = true;

    options.Events = new OAuthEvents
    {
        OnRedirectToAuthorizationEndpoint = context =>
        {
            var hostedDomain = builder.Configuration["Authentication:Google:HostedDomain"];
            var authorizationUri = BuildGoogleAuthorizationUri(context.RedirectUri, hostedDomain);

            context.Response.Redirect(authorizationUri);
            return Task.CompletedTask;
        },
        OnRemoteFailure = context =>
        {
            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("GoogleOAuth");

            var failureMessage = context.Failure?.Message ?? "No failure message";
            var failureType = context.Failure?.GetType().FullName ?? "No failure type";

            logger.LogError(context.Failure,
                "Google OAuth remote failure. FailureType: {FailureType}. FailureMessage: {FailureMessage}. Path: {Path}. QueryString: {QueryString}. UserAgent: {UserAgent}. Referer: {Referer}",
                failureType,
                failureMessage,
                context.Request.Path.Value,
                context.Request.QueryString.Value,
                context.Request.Headers.UserAgent.ToString(),
                context.Request.Headers.Referer.ToString());

            Console.Error.WriteLine($"[GoogleOAuth][RemoteFailure] {failureType}: {failureMessage} | Path={context.Request.Path.Value} | Query={context.Request.QueryString.Value} | UA={context.Request.Headers.UserAgent}");

            context.HandleResponse();

            var redirectUrl = "/Identity/Account/Login?localLogin=true&oauthError=" + Uri.EscapeDataString(failureMessage);
            context.Response.Redirect(redirectUrl);
            return Task.CompletedTask;
        },
        OnTicketReceived = context =>
        {
            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("GoogleOAuth");

            var email = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                ?? context.Principal?.FindFirst("email")?.Value
                ?? "unknown";

            var hostedDomain = context.Principal?.FindFirst("hd")?.Value ?? "none";

            logger.LogInformation("Google OAuth ticket received. Email: {Email}. HostedDomain: {HostedDomain}. Path: {Path}",
                email,
                hostedDomain,
                context.Request.Path.Value);

            return Task.CompletedTask;
        }
    };
});

// --- 4. 其他服務註冊 ---
builder.Services.AddMemoryCache();
builder.Services.AddScoped<PdfPreviewStore>();
builder.Services.AddScoped<PdfPreviewActionFilter>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.AgentTools.Services.VendorDiscoveryTutorialContextFilter>();
builder.Services.AddGlobalLocalization();
builder.Services.AddScoped<ILocalizedMessages, LocalizedMessages>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<PdfPreviewActionFilter>();
    options.Filters.Add<GTec.Procurix.Web.Infrastructure.ProductionTestingGuardFilter>();
    options.Filters.Add<GTec.Procurix.Web.Infrastructure.AiRuntimeExceptionFilter>();
}).AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(GTec.Procurix.Web.SharedResource)));
builder.Services.AddRazorPages().AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(GTec.Procurix.Web.SharedResource)));
builder.Services.AddScoped<GTec.Procurix.Web.Areas.OperationManuals.Services.IOperationManualContentService, GTec.Procurix.Web.Areas.OperationManuals.Services.OperationManualContentService>();
builder.Services.AddSingleton<GTec.Procurix.Web.Areas.OperationManuals.Services.IOperationManualSearchService, GTec.Procurix.Web.Areas.OperationManuals.Services.OperationManualSearchService>();

builder.Services.AddScoped<GTec.Application.Procurement.PR.IPurchaseRequestService, GTec.Infrastructure.Services.Procurement.PR.PurchaseRequestService>();
builder.Services.AddScoped<IProjectAmountSummaryService, ProjectAmountSummaryService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<GTec.Application.Project.IProjectWorkflowFormService, GTec.Infrastructure.Services.Project.ProjectWorkflowFormService>();

builder.Services.AddScoped<IProjectMemberService, ProjectMemberService>();
builder.Services.AddScoped<IProjectProgressService, ProjectProgressService>();
builder.Services.AddScoped<IProjectContractService, ProjectContractService>();
builder.Services.AddScoped<IProjectContractChangeService, ProjectContractChangeService>();
builder.Services.AddScoped<IProjectContractBillingService, ProjectContractBillingService>();
builder.Services.AddScoped<IProjectContractValuationService, ProjectContractValuationService>();
builder.Services.AddScoped<IProjectContractFileService, ProjectContractFileService>();
builder.Services.AddScoped<IProjectBusinessAttachmentService, ProjectBusinessAttachmentService>();
builder.Services.AddScoped<IProjectDocumentService, ProjectDocumentService>();
builder.Services.AddScoped<IProjectPhotoService, ProjectPhotoService>();
builder.Services.AddScoped<IProjectPhotoAlbumService, ProjectPhotoAlbumService>();
builder.Services.AddScoped<IProjectBudgetService, ProjectBudgetService>();
builder.Services.AddScoped<IProjectReportService, ProjectReportService>();
builder.Services.AddScoped<IProjectFinanceService, ProjectFinanceService>();
builder.Services.AddScoped<IProjectProgressTemplateService, ProjectProgressTemplateService>();
builder.Services.AddScoped<ICompanyService, CompanyService>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IVendorService, VendorService>();
builder.Services.AddScoped<GTec.Application.AgentTools.IVendorDiscoveryService, GTec.Infrastructure.Services.AgentTools.VendorDiscoveryService>();
builder.Services.AddScoped<GTec.Application.AgentTools.IVendorSearchSourceCatalog, GTec.Infrastructure.Services.AgentTools.SystemSettingVendorSearchSourceCatalog>();
builder.Services.AddScoped<GTec.Infrastructure.Services.AgentTools.WebSearchProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider>(sp => sp.GetRequiredService<GTec.Infrastructure.Services.AgentTools.WebSearchProvider>());
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.GcisProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.TeemaProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.TmbaProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.TpcaProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.MetalAssociationProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.TeeiaProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.TamiProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProvider, GTec.Infrastructure.Services.AgentTools.LightingAssociationProvider>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchProviderRouter, GTec.Infrastructure.Services.AgentTools.SupplierSearchProviderRouter>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchPlanner, GTec.Infrastructure.Services.AgentTools.SupplierSearchPlanner>();
builder.Services.AddScoped<GTec.Application.AgentTools.ISupplierSearchPipeline, GTec.Infrastructure.Services.AgentTools.SupplierSearchPipeline>();
builder.Services.AddScoped<GTec.Application.AgentTools.ICompanyRegistryLookupService, GTec.Infrastructure.Services.AgentTools.CompanyRegistryLookupService>();
builder.Services.AddScoped<GTec.Application.AgentTools.IVendorDiscoveryExportService, GTec.Infrastructure.Services.AgentTools.VendorDiscoveryExportService>();
builder.Services.AddSingleton<VendorDiscoveryPdfGenerator>();
builder.Services.AddSingleton<VendorDiscoveryTutorialPdfGenerator>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.AgentTools.Services.VendorDiscoveryTutorialRuntime>();
builder.Services.AddSingleton<GTec.Procurix.Web.Areas.AgentTools.Services.VendorDiscoveryTutorialUiAdapter>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.AgentTools.Services.VendorDiscoveryTutorialAutoFillService>();
builder.Services.AddHostedService<GTec.Procurix.Web.Areas.AgentTools.Services.VendorDiscoveryWorker>();
builder.Services.AddScoped<ICodeListService, CodeListService>();
builder.Services.AddScoped<IAssetService, AssetService>();
builder.Services.AddScoped<IGeneralAssetService, GeneralAssetService>();
builder.Services.AddScoped<IAssetMovementService, AssetMovementService>();
builder.Services.AddScoped<IAssetFileService, AssetFileService>();
builder.Services.AddScoped<IAssetInventoryService, AssetInventoryService>();
builder.Services.AddScoped<IAssetMaintenanceService, AssetMaintenanceService>();
builder.Services.AddScoped<IAssetLoanService, AssetLoanService>();
builder.Services.AddScoped<IAssetDisposalService, AssetDisposalService>();
builder.Services.AddScoped<ISoftwareAssetService, SoftwareAssetService>();
builder.Services.AddScoped<ISoftwareAssetImportService, SoftwareAssetImportService>();
builder.Services.AddScoped<ICurrencyService, CurrencyService>();
builder.Services.AddScoped<IUnitMasterService, UnitMasterService>();
builder.Services.AddScoped<GTec.Application.Pwa.IPwaUserUiPreferenceService, GTec.Infrastructure.Services.Pwa.PwaUserUiPreferenceService>();
builder.Services.AddScoped<GTec.Procurix.Web.Services.PwaWebPushKeyService>();
builder.Services.AddScoped<IInternalDocumentCategoryService, InternalDocumentCategoryService>();
builder.Services.AddScoped<IInternalDocumentService, InternalDocumentService>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Documents.Services.SopSupportBatchService>();
builder.Services.AddScoped<IInternalDocumentVersionService, InternalDocumentVersionService>();
builder.Services.AddScoped<IInternalDocumentAccessService, InternalDocumentAccessService>();
builder.Services.AddScoped<IIsoDocumentCategoryService, IsoDocumentCategoryService>();
builder.Services.AddScoped<IIsoDocumentService, IsoDocumentService>();
builder.Services.AddScoped<IIsoFormService, IsoFormService>();
builder.Services.AddScoped<IIsoDocumentVersionService, IsoDocumentVersionService>();
builder.Services.AddScoped<IIsoDashboardService, IsoDashboardService>();
builder.Services.AddScoped<IIsoFormDownloadService, IsoFormDownloadService>();
builder.Services.AddScoped<IIsoDownloadFileNameService, IsoDownloadFileNameService>();
builder.Services.AddScoped<IIsoRecordDocumentService, IsoRecordDocumentService>();
builder.Services.AddScoped<IIsoRecordDocumentVersionService, IsoRecordDocumentVersionService>();
builder.Services.AddScoped<IIsoRecordDocumentPermissionService, IsoRecordDocumentPermissionService>();
builder.Services.AddScoped<IIsoRecordDocumentDefaultPermissionService, IsoRecordDocumentDefaultPermissionService>();
builder.Services.AddScoped<IIsoRecordArchiveService, IsoRecordArchiveService>();
builder.Services.AddScoped<IIsoRecordAccessService, IsoRecordAccessService>();
builder.Services.AddScoped<IIsoRecordDocumentDownloadService, IsoRecordDocumentDownloadService>();
builder.Services.AddScoped<IIsoRecordDocumentDownloadLogService, IsoRecordDocumentDownloadLogService>();
builder.Services.AddScoped<IIsoRecordDashboardService, IsoRecordDashboardService>();
builder.Services.AddScoped<IGoogleWorkspaceEmployeeSource, GoogleAdminSdkEmployeeSource>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IUserAccessLogService, UserAccessLogService>();
builder.Services.AddScoped<IErrorLogService, ErrorLogService>();

builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
// Local execution uses the existing file provider without Google ADC, even when
// launched without a Development profile. Cloud Run always uses configured GCS.
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("K_SERVICE")))
{
    builder.Services.AddScoped<ICloudStorageService, LocalFileStorageService>();
}
else
{
    builder.Services.AddScoped<ICloudStorageService, GoogleCloudStorageService>();
}
builder.Services.AddScoped<IFileStorageAppService, FileStorageAppService>();

builder.Services.Configure<MailSettings>(builder.Configuration.GetSection("MailSettings"));
builder.Services.AddTransient<IEmailSender, EmailSender>();

builder.Services.AddScoped<GTec.Application.Inventory.IExcelCollectionDeleteService, GTec.Infrastructure.Services.Inventory.ExcelCollectionDeleteService>();
builder.Services.AddScoped<GTec.Application.Inventory.IOpeningExcelImportService, GTec.Infrastructure.Services.Inventory.OpeningExcelImportService>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Inventory.OpeningSourceDeletionService>();
builder.Services.AddScoped<GTec.Application.Inventory.IMaterialMatchingService, GTec.Infrastructure.Services.Inventory.MaterialMatchingService>();
builder.Services.AddScoped<GTec.Application.Inventory.IMaterialReviewService, GTec.Infrastructure.Services.Inventory.MaterialReviewService>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Inventory.Services.CaptureOfficeQuery>();
builder.Services.Configure<GTec.Application.Inventory.Capture.CaptureAiBatchOptions>(builder.Configuration.GetSection("InventoryCapture:AiBatch"));
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Inventory.Services.CaptureOfficeAiBatchService>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Inventory.Services.CaptureHandwrittenService>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Inventory.Capture.CaptureImportDraftService>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Inventory.Services.CaptureOfficeOperations>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Inventory.Capture.CaptureOfficeAggregateService>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Pwa.Services.CaptureAiService>();
builder.Services.AddScoped<GTec.Procurix.Web.Areas.Pwa.Services.CaptureAiProviderClient>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICapturePwaService, GTec.Infrastructure.Services.Inventory.Capture.CapturePwaService>();
// 653: one capture core for PWA and future Office Web.
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureAccessService, GTec.Procurix.Web.Areas.Pwa.Services.CaptureAccessService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureAuditService, GTec.Infrastructure.Services.Inventory.Capture.CaptureAuditService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureValidationService, GTec.Infrastructure.Services.Inventory.Capture.CaptureValidationService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureSessionService, GTec.Infrastructure.Services.Inventory.Capture.CaptureSessionService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureDraftService, GTec.Infrastructure.Services.Inventory.Capture.CaptureDraftService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureStateService, GTec.Infrastructure.Services.Inventory.Capture.CaptureStateService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICapturePhotoService, GTec.Infrastructure.Services.Inventory.Capture.CapturePhotoService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureLocationCardService, GTec.Infrastructure.Services.Inventory.Capture.CaptureLocationCardService>();
builder.Services.AddScoped<GTec.Application.Inventory.IOpeningImageImportService, GTec.Infrastructure.Services.Inventory.OpeningImageImportService>();
builder.Services.AddScoped<GTec.Application.Inventory.IOpeningImageAiRecognizer, GTec.Procurix.Web.Areas.Inventory.Services.OpeningImageAiRecognizer>();
builder.Services.AddScoped<GTec.Procurix.Web.Infrastructure.DocumentNameTranslationService>();
builder.Services.AddScoped<GTec.Procurix.Web.Infrastructure.DocumentDashboards.ModuleDashboardQuery>();
builder.Services.AddScoped<GTec.Procurix.Web.Infrastructure.IAiVisionExecutionService, GTec.Procurix.Web.Infrastructure.AiVisionExecutionService>();

builder.Services.AddScoped<GTec.Procurix.Web.Areas.Inventory.Models.InventoryCodeDisplay>();
builder.Services.AddScoped<GTec.Application.Inventory.IInventoryOpeningQueryService, GTec.Infrastructure.Services.Inventory.InventoryOpeningQueryService>();
builder.Services.AddScoped<GTec.Application.Inventory.IInventoryFoundationService, GTec.Infrastructure.Services.Inventory.InventoryFoundationService>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Inventory.SingleReceiveService>();
builder.Services.AddScoped<GTec.Infrastructure.Services.Inventory.InventoryAdminService>();
builder.Services.AddScoped<GTec.Application.Inventory.IWarehouseBinService, GTec.Infrastructure.Services.Inventory.WarehouseBinService>();
builder.Services.AddScoped<GTec.Application.Inventory.IInventoryLocationValidationService, GTec.Infrastructure.Services.Inventory.InventoryLocationValidationService>();
builder.Services.AddScoped<GTec.Application.Inventory.IInventoryStorageMessages, GTec.Procurix.Web.Inventory.InventoryStorageMessages>();
builder.Services.Configure<GTec.Application.Inventory.InventoryPolicyOptions>(builder.Configuration.GetSection(GTec.Application.Inventory.InventoryPolicyOptions.SectionName));
builder.Services.AddScoped<GTec.Application.Inventory.IInventoryOperationPolicy, GTec.Infrastructure.Services.Inventory.InventoryOperationPolicy>();
builder.Services.AddScoped<GTec.Application.Inventory.IInventoryTestOperationService, GTec.Infrastructure.Services.Inventory.InventoryTestOperationService>();

builder.Services.AddScoped<GTec.Application.Inventory.Lookup.IStockLookupAccess, GTec.Procurix.Web.Authorization.StockLookupAccess>();
builder.Services.AddScoped<GTec.Application.Inventory.Lookup.IStockLookupService, GTec.Infrastructure.Services.Inventory.StockLookupService>();
builder.Services.AddScoped<GTec.Application.Inventory.Lookup.IItemLookupService, GTec.Infrastructure.Services.Inventory.ItemLookupService>();
builder.Services.AddScoped<GTec.Application.Inventory.Capture.ICaptureFormalReceiveService, GTec.Infrastructure.Services.Inventory.Capture.CaptureFormalReceiveService>();
builder.Services.AddScoped<GTec.Procurix.Web.Infrastructure.Pdf.InventoryReceivePdfGenerator>();

var app = builder.Build();

// 431：430 新增 prj.ProjectBidBoqItem，但既有專案未有通用 T-SQL Startup Runner。
// 在應用程式接受請求前，以 idempotent SQL 確保 BOQ 明細 Schema 已存在；
// Local / Test / Cloud Run 共用，不使用 EF Migration。
await EnsureBidBoqSchemaAsync(app.Services);
await EnsureBidCostItemBoqSchemaAsync(app.Services);
await EnsureTemporaryStorageSchemaAsync(app.Services);
await EnsureUnitMasterSchemaAsync(app.Services);

// --- 5. Cloud Run 代理標頭設定 ---
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};

forwardedOptions.KnownIPNetworks.Clear();
forwardedOptions.KnownProxies.Clear();

app.UseForwardedHeaders(forwardedOptions);

// --- 6. HTTP Request Pipeline ---
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseHsts();
}

// 標準錯誤頁：500 例外與 400 / 401 / 403 / 404 / 405 / 503 等狀態碼統一導向 ErrorController。
app.UseExceptionHandler("/Error/500");
app.UseStatusCodePagesWithReExecute("/Error/{0}");

// --- 6-1. 全域例外記錄 ---
// 放在 UseExceptionHandler 之後、UseAuthentication 之前。
// 若 /signin-google middleware 直接拋例外，Cloud Run Logs 會看得到真正原因。
app.Use(async (context, next) =>
{
    try
    {
        await next();

        if (context.Items[ControllerMessageExtensions.HandledExceptionsHttpContextKey]
            is IReadOnlyCollection<Exception> handledExceptions)
        {
            foreach (var handledException in handledExceptions)
            {
                await PersistErrorLogAsync(
                    app.Services,
                    context,
                    handledException,
                    handled: true,
                    source: "HandledControllerException");
            }
        }
    }
    catch (OperationCanceledException ex) when (context.RequestAborted.IsCancellationRequested)
    {
        // 瀏覽器切頁、重新整理、關閉分頁或 Picker 發出新查詢時，
        // ASP.NET Core 會取消原請求；EF Core 因此可能拋出 TaskCanceledException。
        // 這不是系統錯誤，不寫入 500 錯誤紀錄，也不重新拋出。
        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("RequestCancellation");

        logger.LogDebug(ex,
            "Request was cancelled by the client. Path: {Path}. QueryString: {QueryString}. TraceId: {TraceId}",
            context.Request.Path.Value,
            context.Request.QueryString.Value,
            context.TraceIdentifier);

        if (!context.Response.HasStarted)
        {
            // 499 為常用的 Client Closed Request 狀態碼；不會進入 500 錯誤頁。
            context.Response.Clear();
            context.Response.StatusCode = 499;
        }
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("GlobalException");

        logger.LogError(ex,
            "Unhandled exception. Path: {Path}. TraceId: {TraceId}",
            context.Request.Path.Value,
            context.TraceIdentifier);

        Console.Error.WriteLine($"[GlobalException] {ex.GetType().FullName}: {ex.Message} | Path={context.Request.Path.Value} | TraceId={context.TraceIdentifier}");

        await PersistErrorLogAsync(
            app.Services,
            context,
            ex,
            handled: false,
            source: "UnhandledRequestException");

        // 非用戶端取消的真正例外繼續交給 UseExceptionHandler，顯示標準 500 頁。
        throw;
    }
});

// PWA 定位功能：允許同源頁面使用 Geolocation API，禁止其他來源嵌入後取得位置。
app.Use(async (context, next) =>
{
    context.Response.Headers["Permissions-Policy"] = "geolocation=(self), camera=(self)";
    await next();
});

app.UseHttpsRedirection();

// Metronic Demo 1 開發參考站：僅 Development 環境公開。
// ThemeReference 位於 Web 專案外，正式環境不掛載、不對外提供。
if (app.Environment.IsDevelopment())
{
    var themeReferencePath = Path.GetFullPath(Path.Combine(
        app.Environment.ContentRootPath,
        "..",
        "ThemeReference",
        "metronic-9.5.0",
        "demo1"));

    if (Directory.Exists(themeReferencePath))
    {
        var themeReferenceProvider = new PhysicalFileProvider(themeReferencePath);
        const string themeReferenceRequestPath = "/theme-reference/demo1";

        app.UseDefaultFiles(new DefaultFilesOptions
        {
            FileProvider = themeReferenceProvider,
            RequestPath = themeReferenceRequestPath
        });

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = themeReferenceProvider,
            RequestPath = themeReferenceRequestPath
        });
    }
}

app.UseStaticFiles();

app.UseRouting();

// Cookie Policy 必須在 Authentication 前面。
app.UseCookiePolicy();

app.UseAuthentication();
// Saved profile needs the authenticated principal; culture must precede authorization/MVC.
app.UseRequestLocalization();
app.UseAuthorization();

app.MapRazorPages();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static async Task PersistErrorLogAsync(
    IServiceProvider rootServices,
    HttpContext context,
    Exception exception,
    bool handled,
    string source)
{
    try
    {
        await using var scope = rootServices.CreateAsyncScope();
        var errorLogService = scope.ServiceProvider.GetRequiredService<IErrorLogService>();

        await errorLogService.AddAsync(
            new ErrorLogCreateDto
            {
                Source = source,
                Exception = exception,
                RequestPath = context.Request.Path.Value,
                HttpMethod = context.Request.Method,
                // QueryString、Cookie、Header 與 Form 內容可能含敏感資料，不寫入錯誤資料庫。
                QueryString = null,
                UserId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                UserName = context.User.Identity?.Name,
                IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                UserAgent = null,
                TraceId = context.TraceIdentifier,
                Handled = handled,
                OccurredAtUtc = DateTime.UtcNow
            },
            CancellationToken.None);
    }
    catch (Exception logException)
    {
        var fallbackLogger = rootServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("ErrorLogPersistence");

        fallbackLogger.LogError(
            logException,
            "Failed to persist ErrorLog. OriginalException: {OriginalExceptionType}. TraceId: {TraceId}",
            exception.GetType().FullName,
            context.TraceIdentifier);
    }
}

static string BuildGoogleAuthorizationUri(string authorizationUri, string? hostedDomain)
{
    var uriBuilder = new UriBuilder(authorizationUri);
    var parsedQuery = QueryHelpers.ParseQuery(uriBuilder.Query);
    var query = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

    foreach (var item in parsedQuery)
    {
        query[item.Key] = item.Value.ToString();
    }

    if (query.TryGetValue("redirect_uri", out var redirectUri) &&
        !string.IsNullOrWhiteSpace(redirectUri) &&
        redirectUri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
        !redirectUri.Contains("localhost", StringComparison.OrdinalIgnoreCase))
    {
        query["redirect_uri"] = "https://" + redirectUri["http://".Length..];
    }

    query["prompt"] = "select_account";

    if (!string.IsNullOrWhiteSpace(hostedDomain))
    {
        query["hd"] = hostedDomain;
    }

    uriBuilder.Query = string.Join("&", query.Select(item =>
        UrlEncoder.Default.Encode(item.Key) + "=" + UrlEncoder.Default.Encode(item.Value ?? string.Empty)));

    return uriBuilder.Uri.ToString();
}


static async Task EnsureBidBoqSchemaAsync(IServiceProvider services)
{
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaBootstrap431");

    const string sql = @"
IF SCHEMA_ID(N'prj') IS NULL
    EXEC(N'CREATE SCHEMA prj');

IF OBJECT_ID(N'prj.ProjectBidBoqItem', N'U') IS NULL
BEGIN
    CREATE TABLE prj.ProjectBidBoqItem
    (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProjectBidBoqItem PRIMARY KEY,
        ProjectId int NOT NULL,
        SortOrder int NOT NULL CONSTRAINT DF_ProjectBidBoqItem_SortOrder DEFAULT(0),
        ItemNo nvarchar(100) NULL,
        RefItemCode nvarchar(100) NULL,
        SourceItemKey nvarchar(100) NULL,
        ItemKind nvarchar(30) NULL,
        ItemName nvarchar(1000) NOT NULL,
        Unit nvarchar(50) NULL,
        Quantity decimal(18,4) NULL,
        AdoptedUnitPrice decimal(18,4) NULL,
        AdoptedAmount decimal(18,2) NULL,
        PriceInputMode nvarchar(30) NULL,
        PriceSourceType nvarchar(50) NULL,
        PriceSourceName nvarchar(300) NULL,
        PriceSourceReference nvarchar(1000) NULL,
        PriceRemark nvarchar(1000) NULL,
        Remark nvarchar(2000) NULL,
        SourceFile nvarchar(500) NULL,
        IsActive bit NOT NULL CONSTRAINT DF_ProjectBidBoqItem_IsActive DEFAULT(1),
        CreatedAt datetime2 NOT NULL CONSTRAINT DF_ProjectBidBoqItem_CreatedAt DEFAULT(SYSUTCDATETIME()),
        CreatedById bigint NULL,
        CONSTRAINT FK_ProjectBidBoqItem_Project FOREIGN KEY(ProjectId) REFERENCES prj.Project(Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'prj.ProjectBidBoqItem', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'SourceItemKey') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD SourceItemKey nvarchar(100) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'AdoptedUnitPrice') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD AdoptedUnitPrice decimal(18,4) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'AdoptedAmount') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD AdoptedAmount decimal(18,2) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'PriceInputMode') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD PriceInputMode nvarchar(30) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'PriceSourceType') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD PriceSourceType nvarchar(50) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'PriceSourceName') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD PriceSourceName nvarchar(300) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'PriceSourceReference') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD PriceSourceReference nvarchar(1000) NULL;
    IF COL_LENGTH(N'prj.ProjectBidBoqItem', N'PriceRemark') IS NULL ALTER TABLE prj.ProjectBidBoqItem ADD PriceRemark nvarchar(1000) NULL;
END;

IF OBJECT_ID(N'prj.ProjectBidBoqItem', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'prj.ProjectBidBoqItem') AND name = N'IX_ProjectBidBoqItem_Project_Order')
    CREATE INDEX IX_ProjectBidBoqItem_Project_Order ON prj.ProjectBidBoqItem(ProjectId, IsActive, SortOrder);

IF OBJECT_ID(N'prj.ProjectBidBoqItem', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'prj.ProjectBidBoqItem') AND name = N'IX_ProjectBidBoqItem_Project_RefItemCode')
    CREATE INDEX IX_ProjectBidBoqItem_Project_RefItemCode ON prj.ProjectBidBoqItem(ProjectId, RefItemCode);
";

    try
    {
        await db.Database.ExecuteSqlRawAsync(sql);
        logger.LogInformation("431 schema bootstrap verified prj.ProjectBidBoqItem.");
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "431 schema bootstrap failed for prj.ProjectBidBoqItem. Application startup aborted to avoid runtime CreateBid failures.");
        throw;
    }
}

static async Task EnsureBidCostItemBoqSchemaAsync(IServiceProvider services)
{
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<GTec.Infrastructure.Persistence.ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaBootstrap435");
    const string sql = @"
IF OBJECT_ID(N'prj.ProjectBidCostItemBoqItem', N'U') IS NULL
BEGIN
    CREATE TABLE prj.ProjectBidCostItemBoqItem
    (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProjectBidCostItemBoqItem PRIMARY KEY,
        ProjectId int NOT NULL,
        ProjectWorkflowFormId int NOT NULL,
        CostItemIndex int NOT NULL,
        BoqItemId bigint NOT NULL,
        AllocatedQuantity decimal(18,4) NULL,
        CreatedAt datetime2 NOT NULL CONSTRAINT DF_ProjectBidCostItemBoqItem_CreatedAt DEFAULT(SYSUTCDATETIME()),
        CreatedById bigint NULL,
        CONSTRAINT FK_ProjectBidCostItemBoqItem_Project FOREIGN KEY(ProjectId) REFERENCES prj.Project(Id) ON DELETE CASCADE,
        CONSTRAINT FK_ProjectBidCostItemBoqItem_Form FOREIGN KEY(ProjectWorkflowFormId) REFERENCES prj.ProjectWorkflowForm(Id),
        CONSTRAINT FK_ProjectBidCostItemBoqItem_BoqItem FOREIGN KEY(BoqItemId) REFERENCES prj.ProjectBidBoqItem(Id)
    );
END;
IF OBJECT_ID(N'prj.ProjectBidCostItemBoqItem', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'prj.ProjectBidCostItemBoqItem') AND name=N'IX_ProjectBidCostItemBoqItem_Form_CostItem')
    CREATE INDEX IX_ProjectBidCostItemBoqItem_Form_CostItem ON prj.ProjectBidCostItemBoqItem(ProjectWorkflowFormId, CostItemIndex);
IF OBJECT_ID(N'prj.ProjectBidCostItemBoqItem', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'prj.ProjectBidCostItemBoqItem') AND name=N'IX_ProjectBidCostItemBoqItem_BoqItem')
    CREATE INDEX IX_ProjectBidCostItemBoqItem_BoqItem ON prj.ProjectBidCostItemBoqItem(BoqItemId);";

    try
    {
        await db.Database.ExecuteSqlRawAsync(sql);
        logger.LogInformation("435 schema bootstrap verified prj.ProjectBidCostItemBoqItem.");
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "435 schema bootstrap failed for prj.ProjectBidCostItemBoqItem.");
        throw;
    }
}


static async Task EnsureTemporaryStorageSchemaAsync(IServiceProvider services)
{
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<GTec.Infrastructure.Persistence.ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaBootstrap437");
    const string sql = @"
IF COL_LENGTH(N'doc.FileMaster', N'StorageLifecycle') IS NULL
    ALTER TABLE [doc].[FileMaster] ADD [StorageLifecycle] nvarchar(20) NOT NULL CONSTRAINT [DF_FileMaster_StorageLifecycle_437] DEFAULT(N'FORMAL');
IF COL_LENGTH(N'doc.FileMaster', N'ExpiresAt') IS NULL
    ALTER TABLE [doc].[FileMaster] ADD [ExpiresAt] datetime2 NULL;
IF COL_LENGTH(N'doc.FileMaster', N'LastAccessedAt') IS NULL
    ALTER TABLE [doc].[FileMaster] ADD [LastAccessedAt] datetime2 NULL;
IF COL_LENGTH(N'doc.FileMaster', N'PromotedAt') IS NULL
    ALTER TABLE [doc].[FileMaster] ADD [PromotedAt] datetime2 NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'doc.FileMaster') AND name=N'IX_FileMaster_StorageLifecycle_ExpiresAt')
    CREATE INDEX [IX_FileMaster_StorageLifecycle_ExpiresAt] ON [doc].[FileMaster]([StorageLifecycle],[ExpiresAt],[IsActive]);
UPDATE [doc].[FileMaster]
SET [StorageLifecycle]=N'WORKSPACE',
    [ExpiresAt]=COALESCE([ExpiresAt], DATEADD(day,7,[CreatedAt])),
    [LastAccessedAt]=COALESCE([LastAccessedAt],[UpdatedAt],[CreatedAt])
WHERE [ReferenceType]=N'BID_AGENT_WORKSPACE' AND [IsActive]=1 AND [DeletedAt] IS NULL AND [StorageLifecycle]=N'FORMAL';
";
    try { await db.Database.ExecuteSqlRawAsync(sql); logger.LogInformation("437 temporary storage schema verified."); }
    catch (Exception ex) { logger.LogCritical(ex, "437 temporary storage schema bootstrap failed."); throw; }
}


static async Task EnsureUnitMasterSchemaAsync(IServiceProvider services)
{
    await using var scope = services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<GTec.Infrastructure.Persistence.ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaBootstrap442");

    // Verified production/test schema baseline is cmn.Unit(Id, UnitCode, UnitName, IsActive).
    // CLR properties map directly to the actual UnitCode / UnitName DB columns.
    const string alterSql = @"
IF OBJECT_ID(N'cmn.Unit', N'U') IS NULL
    THROW 54410, N'cmn.Unit 不存在，停止 Unit schema bootstrap。', 1;
IF COL_LENGTH(N'cmn.Unit', N'DisplaySymbol') IS NULL ALTER TABLE [cmn].[Unit] ADD [DisplaySymbol] nvarchar(50) NULL;
IF COL_LENGTH(N'cmn.Unit', N'Category') IS NULL ALTER TABLE [cmn].[Unit] ADD [Category] nvarchar(30) NULL;
IF COL_LENGTH(N'cmn.Unit', N'Aliases') IS NULL ALTER TABLE [cmn].[Unit] ADD [Aliases] nvarchar(1000) NULL;
IF COL_LENGTH(N'cmn.Unit', N'IsAutoCreated') IS NULL ALTER TABLE [cmn].[Unit] ADD [IsAutoCreated] bit NOT NULL CONSTRAINT [DF_cmn_Unit_IsAutoCreated_440] DEFAULT(0);
IF COL_LENGTH(N'cmn.Unit', N'OriginalValue') IS NULL ALTER TABLE [cmn].[Unit] ADD [OriginalValue] nvarchar(100) NULL;
IF COL_LENGTH(N'cmn.Unit', N'CreatedSource') IS NULL ALTER TABLE [cmn].[Unit] ADD [CreatedSource] nvarchar(50) NULL;
IF COL_LENGTH(N'cmn.Unit', N'FirstSeenAt') IS NULL ALTER TABLE [cmn].[Unit] ADD [FirstSeenAt] datetime2 NULL;
IF COL_LENGTH(N'cmn.Unit', N'FirstSeenProjectId') IS NULL ALTER TABLE [cmn].[Unit] ADD [FirstSeenProjectId] int NULL;
IF COL_LENGTH(N'cmn.Unit', N'SortOrder') IS NULL ALTER TABLE [cmn].[Unit] ADD [SortOrder] int NOT NULL CONSTRAINT [DF_cmn_Unit_SortOrder_440] DEFAULT(0);
IF COL_LENGTH(N'cmn.Unit', N'CreatedAt') IS NULL ALTER TABLE [cmn].[Unit] ADD [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_cmn_Unit_CreatedAt_440] DEFAULT(SYSUTCDATETIME());
IF COL_LENGTH(N'cmn.Unit', N'UpdatedAt') IS NULL ALTER TABLE [cmn].[Unit] ADD [UpdatedAt] datetime2 NULL;
";

    const string dataSql = @"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'cmn.Unit') AND name=N'IX_cmn_Unit_Active_Order')
    CREATE INDEX [IX_cmn_Unit_Active_Order] ON [cmn].[Unit]([IsActive],[SortOrder],[UnitCode]);
UPDATE [cmn].[Unit]
SET [DisplaySymbol]=CASE [UnitCode] WHEN N'M' THEN N'm' WHEN N'KG' THEN N'kg' WHEN N'L' THEN N'L' ELSE COALESCE(NULLIF([DisplaySymbol],N''),[UnitName]) END
WHERE [DisplaySymbol] IS NULL OR [DisplaySymbol]=N'';
UPDATE [cmn].[Unit]
SET [CreatedSource]=COALESCE([CreatedSource],N'LEGACY'),
    [Category]=COALESCE([Category],CASE [UnitCode]
      WHEN N'M' THEN N'LENGTH' WHEN N'KG' THEN N'WEIGHT' WHEN N'L' THEN N'VOLUME'
      WHEN N'PCS' THEN N'COUNT' WHEN N'EA' THEN N'COUNT' WHEN N'SET' THEN N'COUNT' WHEN N'UNIT' THEN N'COUNT'
      WHEN N'LOT' THEN N'COUNT' WHEN N'JOB' THEN N'COUNT' WHEN N'PAIR' THEN N'COUNT' WHEN N'BOX' THEN N'COUNT' WHEN N'ROLL' THEN N'COUNT' WHEN N'PKG' THEN N'COUNT' ELSE N'OTHER' END),
    [Aliases]=COALESCE(NULLIF([Aliases],N''),[UnitCode]+N'|'+[UnitName]);
IF NOT EXISTS (SELECT 1 FROM [cmn].[Unit] WHERE [UnitCode]=N'M2')
    INSERT INTO [cmn].[Unit]([UnitCode],[UnitName],[DisplaySymbol],[Category],[Aliases],[IsAutoCreated],[CreatedSource],[SortOrder],[IsActive]) VALUES(N'M2',N'平方公尺',N'm²',N'AREA',N'M2|m2|M^2|m^2|M²|m²|㎡|平方公尺|平方米',0,N'SYSTEM',110,1);
IF NOT EXISTS (SELECT 1 FROM [cmn].[Unit] WHERE [UnitCode]=N'M3')
    INSERT INTO [cmn].[Unit]([UnitCode],[UnitName],[DisplaySymbol],[Category],[Aliases],[IsAutoCreated],[CreatedSource],[SortOrder],[IsActive]) VALUES(N'M3',N'立方公尺',N'm³',N'VOLUME',N'M3|m3|M^3|m^3|M³|m³|㎥|立方公尺|立方米',0,N'SYSTEM',120,1);
IF NOT EXISTS (SELECT 1 FROM [cmn].[Unit] WHERE [UnitCode]=N'PIECE')
    INSERT INTO [cmn].[Unit]([UnitCode],[UnitName],[DisplaySymbol],[Category],[Aliases],[IsAutoCreated],[CreatedSource],[SortOrder],[IsActive]) VALUES(N'PIECE',N'只',N'只',N'COUNT',N'PIECE|只',0,N'SYSTEM',210,1);
";

    try
    {
        await db.Database.ExecuteSqlRawAsync(alterSql);
        // Separate batch is required so SQL Server recompiles after ALTER TABLE.
        await db.Database.ExecuteSqlRawAsync(dataSql);
        logger.LogInformation("442 unit master schema verified against cmn.Unit UnitCode/UnitName baseline.");
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "442 unit master schema bootstrap failed.");
        throw;
    }
}
