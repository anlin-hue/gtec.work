namespace GTec.Procurix.Web.Infrastructure;

public static class SystemVersionReader
{
    public static string Read()
    {
        try
        {
            var current = Directory.GetCurrentDirectory();
            var baseDir = AppContext.BaseDirectory;
            var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            var isDevelopment = string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase);

            // VERSION 的唯一實體來源是 Repository Root/VERSION。
            // Development / Visual Studio：優先讀 Repository Root，避免 bin/obj 中舊的複製檔造成版本顯示落後。
            // Publish / Cloud Run：優先讀發佈輸出目錄中的 VERSION（由 csproj 從 Root VERSION 複製）。
            var repositoryCandidates = new[]
            {
                Path.Combine(current, "VERSION"),
                Path.GetFullPath(Path.Combine(current, "..", "VERSION")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "VERSION"))
            };

            var publishedCandidates = new[]
            {
                Path.Combine(baseDir, "VERSION")
            };

            var candidates = isDevelopment
                ? repositoryCandidates.Concat(publishedCandidates)
                : publishedCandidates.Concat(repositoryCandidates);

            foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(path)) continue;

                var version = File.ReadAllText(path).Trim();
                if (!string.IsNullOrWhiteSpace(version))
                {
                    return version;
                }
            }
        }
        catch
        {
            // 首頁版本顯示不得影響主要功能。
        }

        return "Unknown";
    }
}
