using Microsoft.AspNetCore.Hosting;

namespace GTec.Procurix.Web.Areas.OperationManuals.Services;

internal static class OperationManualPathResolver
{
    public static string GetMarkdownPath(IWebHostEnvironment environment, string systemKey)
    {
        var relativePath = Path.Combine(
            "OperationManuals",
            systemKey,
            "index.md");

        var contentRootPath = Path.Combine(environment.ContentRootPath, relativePath);
        if (File.Exists(contentRootPath))
        {
            return contentRootPath;
        }

        // Cloud Run / Docker 的執行目錄可能與 ContentRootPath 不同，
        // publish 檔案固定放在應用程式基底目錄，因此再以 BaseDirectory 後援。
        var applicationBasePath = Path.Combine(AppContext.BaseDirectory, relativePath);
        if (File.Exists(applicationBasePath))
        {
            return applicationBasePath;
        }

        // 回傳主要預期路徑，讓既有錯誤紀錄顯示可直接查驗的實體位置。
        return contentRootPath;
    }
}
