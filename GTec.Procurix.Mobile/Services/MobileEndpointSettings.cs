namespace GTec.Procurix.Mobile.Services;

/// <summary>
/// GTec Hub Mobile 預設連線網址。
/// 執行期間可由 PwaPage 的 URL 面板切換或輸入自訂網址；此處只提供預設與快速選項。
/// </summary>
public static class MobileEndpointSettings
{
    public enum EnvironmentType
    {
        Test,
        Production
    }

    // ============================================================
    // App 尚未保存自訂 URL 時使用的預設環境。
    // ============================================================
    public const EnvironmentType CurrentEnvironment = EnvironmentType.Test;

    // PWA
    public const string TestPwaUrl =
        "https://test-procurix-web-82480500079.asia-east1.run.app/Pwa/Home";

    public const string ProductionPwaUrl =
        "https://intranet.gtecsi.com.tw/Pwa/Home";

    // API Base URL（不要加 /pwa）
    public const string TestApiBaseUrl =
        "https://test-procurix-web-82480500079.asia-east1.run.app/";

    public const string ProductionApiBaseUrl =
        "https://intranet.gtecsi.com.tw/";

    public static string EnvironmentName =>
        CurrentEnvironment == EnvironmentType.Production ? "Production" : "Test";

    public static string PwaUrl =>
        CurrentEnvironment == EnvironmentType.Production ? ProductionPwaUrl : TestPwaUrl;

    public static string ApiBaseUrl =>
        CurrentEnvironment == EnvironmentType.Production ? ProductionApiBaseUrl : TestApiBaseUrl;
}
