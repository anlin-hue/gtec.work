using GTec.Procurix.Web.Areas.AgentTools.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GTec.Procurix.Web.Infrastructure.Pdf;

public sealed class VendorDiscoveryTutorialPdfGenerator(IConfiguration configuration, IWebHostEnvironment environment)
{
    private static readonly object Sync = new();
    private static bool initialized;

    public byte[] Generate(VendorDiscoveryTutorialSessionVm model)
    {
        EnsureConfigured();
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(Font()).FontSize(10).FontColor(Colors.Grey.Darken4));
                page.Header().Column(c =>
                {
                    c.Item().Text("GTec.Procurix Vendor Discovery 使用教學").Bold().FontSize(18).FontColor(Colors.Blue.Darken2);
                    c.Item().Text($"{model.ScenarioCode} {model.ScenarioName} ｜ {model.SessionNo} ｜ {model.SessionType}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });
                page.Content().PaddingTop(12).Column(c =>
                {
                    c.Spacing(10);
                    c.Item().Text("教學基準").Bold().FontSize(13);
                    c.Item().Text($"用途：{model.ScenarioPurpose}");
                    c.Item().Text($"達成效果：{model.ScenarioEffect}");
                    c.Item().Text($"流程：{model.ScenarioFlow}");
                    c.Item().Text($"進度：{model.ProgressPercent}% ｜ 綁定案件：{model.SearchNo ?? "未綁定"}");
                    foreach (var step in model.Steps)
                    {
                        c.Item().PaddingTop(6).BorderTop(1).BorderColor(Colors.Grey.Lighten2).Column(s =>
                        {
                            s.Spacing(4);
                            s.Item().Text($"Step {step.StepNo:00} · {step.Title}").Bold().FontSize(12);
                            s.Item().Text(step.Instruction);
                            s.Item().Text($"預期結果：{step.ExpectedResult}").FontColor(Colors.Grey.Darken1);
                            s.Item().Text($"狀態：{step.Status}").SemiBold();
                        });
                    }
                    if (model.Generations.Count > 0)
                    {
                        c.Item().PaddingTop(8).Text("AI 用量與成本").Bold().FontSize(13);
                        foreach (var g in model.Generations)
                            c.Item().Text($"{g.CreatedAt.ToLocalTime():yyyy/MM/dd HH:mm} ｜ {g.Provider}/{g.Model} ｜ Token {g.TotalTokens:N0} ｜ USD {(g.EstimatedCostUsd?.ToString("N4") ?? "-")} ｜ TWD {(g.EstimatedCostTwd?.ToString("N2") ?? "-")} ｜ {TimeSpan.FromMilliseconds(g.TotalDurationMs):hh\\:mm\\:ss} ｜ {g.Status}").FontSize(8);
                    }
                });
                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Grey.Medium));
                    t.Span("GTec.Procurix UAT / Tutorial ｜ Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private void EnsureConfigured()
    {
        if (initialized) return;
        lock (Sync)
        {
            if (initialized) return;
            var configured = configuration["Pdf:QuestPdfLicense"] ?? Environment.GetEnvironmentVariable("GTEC_QUESTPDF_LICENSE");
            var license = string.IsNullOrWhiteSpace(configured) ? (environment.IsDevelopment() ? "Evaluation" : null) : configured.Trim();
            QuestPDF.Settings.License = license?.ToUpperInvariant() switch
            {
                "COMMUNITY" => LicenseType.Community, "PROFESSIONAL" => LicenseType.Professional, "ENTERPRISE" => LicenseType.Enterprise, "EVALUATION" => LicenseType.Evaluation,
                null => throw new InvalidOperationException("未設定 QuestPDF 授權。"), _ => throw new InvalidOperationException($"不支援的 QuestPDF 授權：{license}")
            };
            QuestPDF.Settings.UseSystemFonts = true;
            QuestPDF.Settings.ThrowOnMissingTextGlyphs = true;
            initialized = true;
        }
    }
    private static string Font() => OperatingSystem.IsWindows() ? "Microsoft JhengHei" : "Noto Sans CJK TC";
}
