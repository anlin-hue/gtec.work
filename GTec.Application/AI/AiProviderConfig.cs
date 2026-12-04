namespace GTec.Application.AI;

public sealed class AiProviderConfig
    {
        public AiProviderConfig() { }
        public AiProviderConfig(string code, string name, string model, string baseUrl, bool enabled, bool isDefault, int priority, bool supportsWebSearch, bool supportsStructuredOutput, int timeoutSeconds, decimal? inputCostPerMillionUsd, decimal? cachedInputCostPerMillionUsd, decimal? outputCostPerMillionUsd, string apiKeySettingPath, string apiKeyEnvironmentVariable, string? remark)
        { Code=code;Name=name;Model=model;BaseUrl=baseUrl;Enabled=enabled;IsDefault=isDefault;Priority=priority;SupportsWebSearch=supportsWebSearch;SupportsStructuredOutput=supportsStructuredOutput;TimeoutSeconds=timeoutSeconds;InputCostPerMillionUsd=inputCostPerMillionUsd;CachedInputCostPerMillionUsd=cachedInputCostPerMillionUsd;OutputCostPerMillionUsd=outputCostPerMillionUsd;ApiKeySettingPath=apiKeySettingPath;ApiKeyEnvironmentVariable=apiKeyEnvironmentVariable;Remark=remark; }
        public string Code { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public string Model { get; set; } = string.Empty; public string BaseUrl { get; set; } = string.Empty;
        public bool SupportsVision { get; set; }
        public bool Enabled { get; set; } public bool IsDefault { get; set; } public int Priority { get; set; } public bool SupportsWebSearch { get; set; } public bool SupportsStructuredOutput { get; set; }
        public int TimeoutSeconds { get; set; } = 90; public decimal? InputCostPerMillionUsd { get; set; } public decimal? CachedInputCostPerMillionUsd { get; set; } public decimal? OutputCostPerMillionUsd { get; set; }
        public string ApiKeySettingPath { get; set; } = string.Empty; public string ApiKeyEnvironmentVariable { get; set; } = string.Empty; public string? Remark { get; set; }
    }

