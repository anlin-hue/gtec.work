using GTec.Application.AgentTools;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GTec.Procurix.Web.Infrastructure.Pdf;

/// <summary>
/// Pure .NET PDF generator for Vendor Discovery reports.
/// This generator does not launch Edge/Chrome/Chromium and is safe for ASP.NET / Cloud Run usage.
/// PDF preview remains handled by the existing PdfPreviewActionFilter + PDF.js pipeline.
/// </summary>
public sealed class VendorDiscoveryPdfGenerator(IConfiguration configuration, IWebHostEnvironment environment)
{
    private static readonly object QuestPdfInitLock = new();
    private static bool _questPdfInitialized;

    public byte[] GenerateCandidate(VendorComparisonExportDto model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var candidate = model.Candidates.Single();
        EnsureQuestPdfConfigured();

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style
                    .FontFamily(ResolveFontFamily())
                    .FontSize(9)
                    .FontColor(Colors.Grey.Darken4));

                page.Header().Element(container => ComposeHeader(container, model, candidate));
                page.Content().PaddingTop(10).Column(column =>
                {
                    column.Spacing(10);
                    column.Item().Element(container => Section(container, "公司基本資料"));
                    column.Item().Element(container => ComposeBasicInfo(container, candidate));

                    column.Item().Element(container => Section(container, "公司登記資料"));
                    column.Item().Element(container => ComposeRegistry(container, candidate.RegistrySnapshot));

                    column.Item().Element(container => Section(container, "評分分析"));
                    column.Item().Element(container => ComposeScoreChart(container, model, candidate));
                    column.Item().Element(container => ComposeScores(container, model, candidate));

                    column.Item().Element(container => Section(container, "規格符合明細"));
                    column.Item().Element(container => ComposeSpecifications(container, model, candidate));

                    column.Item().Element(container => Section(container, "公開來源與佐證"));
                    column.Item().Element(container => ComposeEvidence(container, candidate));

                    column.Item().Element(container => Section(container, "人工決策"));
                    column.Item().Element(container => ComposeDecision(container, candidate));

                    column.Item().Element(container => Section(container, "紙本討論區"));
                    column.Item().Element(ComposeSignatureArea);
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(7).FontColor(Colors.Grey.Medium));
                    text.Span($"{model.SearchNo} ｜ Execution #{model.ExecutionSequence} ｜ {model.GeneratedAt:yyyy/MM/dd HH:mm} ｜ Page ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }


    public byte[] GenerateComparison(VendorComparisonExportDto model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Candidates.Count is < 2 or > 5)
            throw new InvalidOperationException("候選供應商比較必須包含 2～5 家。");

        EnsureQuestPdfConfigured();

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(22);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style
                    .FontFamily(ResolveFontFamily())
                    .FontSize(8)
                    .FontColor(Colors.Grey.Darken4));

                page.Header().Column(column =>
                {
                    column.Spacing(3);
                    column.Item().Text("候選供應商比較報告").Bold().FontSize(20).FontColor(Colors.Blue.Darken2);
                    column.Item().Text($"{model.SearchNo} ｜ 第 {model.ExecutionSequence} 次執行 ｜ {model.RequirementName} ｜ {Value(model.ProjectDisplay)}")
                        .FontSize(8).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingTop(10).Column(column =>
                {
                    column.Spacing(10);
                    column.Item().Element(container => Section(container, "候選供應商比較"));
                    column.Item().Element(container => ComposeComparisonOverview(container, model));

                    column.Item().Element(container => Section(container, "規格比較"));
                    column.Item().Element(container => ComposeComparisonSpecifications(container, model));

                    column.Item().Element(container => Section(container, "公開來源與佐證摘要"));
                    column.Item().Element(container => ComposeComparisonEvidence(container, model));

                    column.Item().Element(container => Section(container, "人工決策"));
                    column.Item().Element(container => ComposeComparisonDecisions(container, model));

                    column.Item().Element(container => Section(container, "紙本討論區"));
                    column.Item().Element(ComposeSignatureArea);
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(7).FontColor(Colors.Grey.Medium));
                    text.Span($"{model.SearchNo} ｜ 第 {model.ExecutionSequence} 次執行 ｜ {model.GeneratedAt:yyyy/MM/dd HH:mm} ｜ Page ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void ComposeComparisonOverview(IContainer container, VendorComparisonExportDto model)
    {
        var rows = new (string Label, Func<VendorComparisonCandidateDto, string> Value)[]
        {
            ("公司名稱", x => x.Name),
            ("統一編號", x => Value(x.TaxId)),
            ("總分", x => x.TotalScore.ToString("0.00")),
            ("規格符合度", x => x.SpecificationScore.ToString("0.00")),
            ("既有供應商", x => x.ExistingVendorScore.ToString("0.00")),
            ("來源可信度", x => x.SourceReliabilityScore.ToString("0.00")),
            ("資格能力", x => x.QualificationScore.ToString("0.00")),
            ("服務地區", x => x.ServiceAreaScore.ToString("0.00")),
            ("品牌／授權", x => x.BrandAuthorizationScore.ToString("0.00")),
            ("調查狀態", x => Value(x.QualificationStatus)),
            ("人工決策", x => Value(x.DecisionStatus)),
            ("網站", x => Value(x.Website))
        };

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(86);
                foreach (var _ in model.Candidates) columns.RelativeColumn();
            });

            HeaderCell(table, "比較項目");
            foreach (var candidate in model.Candidates) HeaderCell(table, candidate.Name);

            foreach (var row in rows)
            {
                LabelCell(table, row.Label);
                foreach (var candidate in model.Candidates) BodyCell(table, row.Value(candidate));
            }
        });
    }

    private static void ComposeComparisonSpecifications(IContainer container, VendorComparisonExportDto model)
    {
        if (model.Specifications.Count == 0)
        {
            container.Text("本次搜尋未設定規格確認項目。").FontColor(Colors.Grey.Darken1);
            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(28);
                columns.RelativeColumn(2);
                columns.ConstantColumn(52);
                foreach (var _ in model.Candidates) columns.RelativeColumn(2);
            });

            HeaderCell(table, "#");
            HeaderCell(table, "規格內容");
            HeaderCell(table, "類型");
            foreach (var candidate in model.Candidates) HeaderCell(table, candidate.Name);

            var index = 0;
            foreach (var specification in model.Specifications)
            {
                index++;
                BodyCell(table, index.ToString());
                BodyCell(table, specification.Specification);
                BodyCell(table, Value(specification.Type));

                foreach (var candidate in model.Candidates)
                {
                    var match = candidate.SpecificationMatches.FirstOrDefault(x => x.SpecificationId == specification.Id);
                    var text = match is null
                        ? "待確認 / 0"
                        : $"{Value(match.Status)} / {match.Score:0.##}\n{Value(match.Reason)}";
                    BodyCell(table, text);
                }
            }
        });
    }

    private static void ComposeComparisonEvidence(IContainer container, VendorComparisonExportDto model)
    {
        container.Column(column =>
        {
            column.Spacing(8);
            foreach (var candidate in model.Candidates)
            {
                column.Item().Text(candidate.Name).SemiBold().FontSize(9).FontColor(Colors.Blue.Darken2);
                if (candidate.Evidence.Count == 0)
                {
                    column.Item().Text("目前沒有 Evidence。").FontColor(Colors.Grey.Darken1);
                    continue;
                }

                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2);
                        columns.RelativeColumn();
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(4);
                    });
                    HeaderCell(table, "來源名稱");
                    HeaderCell(table, "類型");
                    HeaderCell(table, "URL");
                    HeaderCell(table, "摘要");
                    foreach (var evidence in candidate.Evidence.Take(8))
                    {
                        BodyCell(table, evidence.IsPrimary ? $"★ {Value(evidence.Name)}" : Value(evidence.Name));
                        BodyCell(table, Value(evidence.SourceType));
                        BodyCell(table, Value(evidence.Url));
                        BodyCell(table, Value(evidence.Summary));
                    }
                });
            }
        });
    }

    private static void ComposeComparisonDecisions(IContainer container, VendorComparisonExportDto model)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                columns.RelativeColumn();
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
            });
            HeaderCell(table, "供應商");
            HeaderCell(table, "人工決策");
            HeaderCell(table, "備註");
            HeaderCell(table, "聯絡資料");
            foreach (var candidate in model.Candidates)
            {
                BodyCell(table, candidate.Name);
                BodyCell(table, Value(candidate.DecisionStatus));
                BodyCell(table, Value(candidate.DecisionNote));
                BodyCell(table, $"{Value(candidate.Phone)}\n{Value(candidate.Email)}");
            }
        });
    }

    internal void EnsureQuestPdfConfigured()
    {
        if (_questPdfInitialized)
            return;

        lock (QuestPdfInitLock)
        {
            if (_questPdfInitialized)
                return;

            var configured = configuration["Pdf:QuestPdfLicense"]
                ?? Environment.GetEnvironmentVariable("GTEC_QUESTPDF_LICENSE");

            // Development/testing can use QuestPDF's Evaluation license. Production must declare
            // the organisation's actual eligible license in configuration/environment.
            var licenseName = string.IsNullOrWhiteSpace(configured)
                ? (environment.IsDevelopment() ? "Evaluation" : null)
                : configured.Trim();

            QuestPDF.Settings.License = licenseName?.ToUpperInvariant() switch
            {
                "COMMUNITY" => LicenseType.Community,
                "PROFESSIONAL" => LicenseType.Professional,
                "ENTERPRISE" => LicenseType.Enterprise,
                "EVALUATION" => LicenseType.Evaluation,
                null => throw new InvalidOperationException(
                    "未設定 QuestPDF 授權。請設定 Pdf:QuestPdfLicense 或 GTEC_QUESTPDF_LICENSE 為 Community、Professional、Enterprise；非正式開發/測試可使用 Evaluation。"),
                _ => throw new InvalidOperationException(
                    $"不支援的 QuestPDF 授權設定：{licenseName}。允許值：Community、Professional、Enterprise、Evaluation。")
            };

            // PDF 內容包含繁體中文。Windows 使用微軟正黑體，Cloud Run Linux 使用 Docker 內的 Noto CJK。
            QuestPDF.Settings.UseSystemFonts = true;
            QuestPDF.Settings.ThrowOnMissingTextGlyphs = true;
            _questPdfInitialized = true;
        }
    }

    internal static string ResolveFontFamily()
        => OperatingSystem.IsWindows() ? "Microsoft JhengHei" : "Noto Sans CJK TC";

    private static void ComposeHeader(IContainer container, VendorComparisonExportDto model, VendorComparisonCandidateDto candidate)
    {
        container.Column(column =>
        {
            column.Spacing(3);
            column.Item().Text("候選供應商調查報告").Bold().FontSize(20).FontColor(Colors.Blue.Darken2);
            column.Item().Text($"{candidate.Name}").SemiBold().FontSize(13);
            column.Item().Text($"{model.SearchNo} ｜ Execution #{model.ExecutionSequence} ｜ {model.RequirementName} ｜ {Value(model.ProjectDisplay)}")
                .FontSize(8).FontColor(Colors.Grey.Darken1);
        });
    }

    private static void Section(IContainer container, string title)
    {
        container
            .PaddingTop(4)
            .PaddingBottom(3)
            .BorderBottom(1)
            .BorderColor(Colors.Blue.Medium)
            .Text(title)
            .Bold()
            .FontSize(12)
            .FontColor(Colors.Blue.Darken2);
    }

    private static void ComposeBasicInfo(IContainer container, VendorComparisonCandidateDto c)
    {
        KeyValueTable(container, new (string Label, string Value)[]
        {
            ("完整公司名稱", c.Name),
            ("簡稱", Value(c.ShortName)),
            ("候選來源", Value(c.SourceType)),
            ("統一編號", Value(c.TaxId)),
            ("公司登記狀態", Value(c.RegistrationStatus)),
            ("地址", Value(c.Address)),
            ("電話", Value(c.Phone)),
            ("Email", Value(c.Email)),
            ("網站", Value(c.Website)),
            ("主要產品／服務", Value(c.MainProductsServices)),
            ("資格狀態", Value(c.QualificationStatus)),
            ("Agent 調查摘要", Value(c.AgentReason))
        });
    }

    private static void ComposeRegistry(IContainer container, VendorCandidateRegistrySnapshotDto? r)
    {
        if (r is null)
        {
            container.Text("尚未建立公司登記 Snapshot。")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        KeyValueTable(container, new (string Label, string Value)[]
        {
            ("查詢來源", Value(r.SourceName)),
            ("登記名稱", Value(r.RegisteredName)),
            ("統一編號", Value(r.BusinessNo)),
            ("公司狀態", Value(r.CompanyStatus)),
            ("公司類型", Value(r.CompanyType)),
            ("負責人", Value(r.ResponsiblePerson)),
            ("登記地址", Value(r.RegisteredAddress)),
            ("資本額", Money(r.CapitalAmount)),
            ("實收資本額", Money(r.PaidInCapitalAmount)),
            ("設立日期", Date(r.EstablishmentDate)),
            ("最後核准日期", Date(r.LastApprovedDate)),
            ("驗證狀態", Value(r.VerificationStatus)),
            ("比對分數", r.MatchScore.HasValue ? $"{r.MatchScore:0.##}" : "—"),
            ("比對說明", Value(r.MatchReason)),
            ("調閱時間", r.RetrievedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm")),
            ("來源網址", Value(r.SourceUrl))
        });
    }

    private static void ComposeScoreChart(IContainer container, VendorComparisonExportDto model, VendorComparisonCandidateDto c)
    {
        var w = model.WeightSnapshot;
        var rows = new (string Name, decimal Score, decimal Weight)[]
        {
            ("規格符合度", c.SpecificationScore, w.SpecificationWeight),
            ("既有供應商", c.ExistingVendorScore, w.ExistingVendorWeight),
            ("來源可信度", c.SourceReliabilityScore, w.SourceReliabilityWeight),
            ("資格能力", c.QualificationScore, w.QualificationWeight),
            ("服務地區", c.ServiceAreaScore, w.ServiceAreaWeight),
            ("品牌／授權", c.BrandAuthorizationScore, w.BrandAuthorizationWeight)
        };

        container
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(10)
            .Column(column =>
            {
                column.Spacing(6);
                column.Item().Text("評分構面圖（0–100）")
                    .SemiBold()
                    .FontSize(9)
                    .FontColor(Colors.Grey.Darken2);

                foreach (var item in rows)
                {
                    var score = Math.Clamp(item.Score, 0m, 100m);
                    column.Item().Row(row =>
                    {
                        row.ConstantItem(82).Text(item.Name).FontSize(8);
                        row.RelativeItem().PaddingHorizontal(6).Height(9).Row(bar =>
                        {
                            if (score > 0)
                                bar.RelativeItem((float)score).Height(9).Background(Colors.Blue.Medium);

                            if (score < 100)
                                bar.RelativeItem((float)(100m - score)).Height(9).Background(Colors.Grey.Lighten3);
                        });
                        row.ConstantItem(95).AlignRight().Text($"{score:0.##}  /  權重 {item.Weight:0.##}%").FontSize(8);
                    });
                }

                column.Item().AlignRight().Text($"總分 {c.TotalScore:0.00}")
                    .Bold()
                    .FontSize(9)
                    .FontColor(Colors.Blue.Darken2);
            });
    }

    private static void ComposeScores(IContainer container, VendorComparisonExportDto model, VendorComparisonCandidateDto c)
    {
        var w = model.WeightSnapshot;
        var rows = new (string Name, decimal Score, decimal Weight)[]
        {
            ("規格符合度", c.SpecificationScore, w.SpecificationWeight),
            ("既有供應商", c.ExistingVendorScore, w.ExistingVendorWeight),
            ("來源可信度", c.SourceReliabilityScore, w.SourceReliabilityWeight),
            ("資格能力", c.QualificationScore, w.QualificationWeight),
            ("服務地區", c.ServiceAreaScore, w.ServiceAreaWeight),
            ("品牌／授權", c.BrandAuthorizationScore, w.BrandAuthorizationWeight)
        };

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                columns.RelativeColumn();
                columns.RelativeColumn();
                columns.RelativeColumn();
            });

            HeaderCell(table, "構面");
            HeaderCell(table, "原始分數");
            HeaderCell(table, "權重");
            HeaderCell(table, "加權結果");

            foreach (var row in rows)
            {
                BodyCell(table, row.Name);
                BodyCell(table, row.Score.ToString("0.00"));
                BodyCell(table, $"{row.Weight:0.##}%");
                BodyCell(table, (row.Score * row.Weight / 100m).ToString("0.00"));
            }

            TotalCell(table, "總分", 3);
            TotalCell(table, c.TotalScore.ToString("0.00"));
        });
    }

    private static void ComposeSpecifications(IContainer container, VendorComparisonExportDto model, VendorComparisonCandidateDto candidate)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(32);
                columns.RelativeColumn(3);
                columns.RelativeColumn();
                columns.RelativeColumn();
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
            });

            HeaderCell(table, "#");
            HeaderCell(table, "規格內容");
            HeaderCell(table, "類型");
            HeaderCell(table, "狀態／分數");
            HeaderCell(table, "理由");
            HeaderCell(table, "佐證");

            var index = 0;
            foreach (var specification in model.Specifications)
            {
                index++;
                var match = candidate.SpecificationMatches.FirstOrDefault(x => x.SpecificationId == specification.Id);
                BodyCell(table, index.ToString());
                BodyCell(table, specification.Specification);
                BodyCell(table, Value(specification.Type));
                BodyCell(table, match is null ? "待確認" : $"{Value(match.Status)} / {match.Score:0.##}");
                BodyCell(table, Value(match?.Reason));
                BodyCell(table, Value(match?.Evidence));
            }
        });
    }

    private static void ComposeEvidence(IContainer container, VendorComparisonCandidateDto c)
    {
        if (c.Evidence.Count == 0)
        {
            container.Text("目前沒有 Evidence。")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                columns.RelativeColumn();
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.RelativeColumn();
            });

            HeaderCell(table, "來源名稱");
            HeaderCell(table, "類型");
            HeaderCell(table, "URL");
            HeaderCell(table, "摘要");
            HeaderCell(table, "查證時間");

            foreach (var e in c.Evidence)
            {
                BodyCell(table, e.IsPrimary ? $"★ {Value(e.Name)}" : Value(e.Name));
                BodyCell(table, Value(e.SourceType));
                BodyCell(table, Value(e.Url));
                BodyCell(table, Value(e.Summary));
                BodyCell(table, e.VerifiedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm"));
            }
        });
    }

    private static void ComposeDecision(IContainer container, VendorComparisonCandidateDto c)
    {
        KeyValueTable(container, new (string Label, string Value)[]
        {
            ("人工決策", Value(c.DecisionStatus)),
            ("決策備註", Value(c.DecisionNote))
        });
    }

    private static void ComposeSignatureArea(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(90);
                columns.RelativeColumn();
            });

            LabelCell(table, "討論備註");
            table.Cell().MinHeight(70).Element(Cell).Text(string.Empty);
            LabelCell(table, "日期");
            table.Cell().Element(Cell).Text(string.Empty);
            LabelCell(table, "簽名");
            table.Cell().MinHeight(55).Element(Cell).Text(string.Empty);
        });
    }

    private static void KeyValueTable(IContainer container, IEnumerable<(string Label, string Value)> rows)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(110);
                columns.RelativeColumn();
            });

            foreach (var row in rows)
            {
                LabelCell(table, row.Label);
                table.Cell().Element(Cell).Text(row.Value).BreakAnywhere();
            }
        });
    }

    private static void HeaderCell(TableDescriptor table, string text)
        => table.Cell().Element(Header).Text(text).SemiBold();

    private static void BodyCell(TableDescriptor table, string text)
        => table.Cell().Element(Cell).Text(text).BreakAnywhere();

    private static void LabelCell(TableDescriptor table, string text)
        => table.Cell().Element(Label).Text(text).SemiBold();

    private static void TotalCell(TableDescriptor table, string text, uint columnSpan = 1)
        => table.Cell().ColumnSpan(columnSpan).Element(Total).Text(text).SemiBold();

    private static IContainer Header(IContainer container)
        => container.Background(Colors.Blue.Lighten4).Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(5);

    private static IContainer Cell(IContainer container)
        => container.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(5);

    private static IContainer Label(IContainer container)
        => Cell(container).Background(Colors.Grey.Lighten4);

    private static IContainer Total(IContainer container)
        => container.Background(Colors.Grey.Lighten3).BorderTop(1).BorderColor(Colors.Grey.Medium).Padding(5);

    private static string Value(string? value)
        => string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();

    private static string Date(DateTime? value)
        => value.HasValue ? value.Value.ToString("yyyy/MM/dd") : "—";

    private static string Money(decimal? value)
        => value.HasValue ? value.Value.ToString("N0") : "—";
}
