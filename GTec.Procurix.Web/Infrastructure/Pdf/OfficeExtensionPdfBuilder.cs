using System.Net;
using System.Text;
using GTec.Procurix.Web.Areas.Masters.Models;

namespace GTec.Procurix.Web.Infrastructure.Pdf;

public static class OfficeExtensionPdfBuilder
{
    public static string BuildDirectory(
        IReadOnlyList<OfficeExtensionListItemViewModel> items,
        IReadOnlyList<OfficeDirectoryViewModel> offices)
    {
        var groups = items.GroupBy(x => new { x.OfficeCode, x.OfficeName, x.LocationName }).ToList();
        var sb = new StringBuilder();
        AppendHead(sb, "吉大工程股份有限公司｜分機表", landscape: false);
        sb.Append("<body><main class='page-shell'>");
        sb.Append("<header class='report-header'><div class='brand'>吉大工程股份有限公司</div><div class='report-title'>公司分機表</div><div class='report-meta'>更新時間：")
          .Append(DateTime.Now.ToString("yyyy/MM/dd HH:mm")).Append("</div></header>");

        foreach (var group in groups)
        {
            sb.Append("<section class='office-block'><div class='office-heading'><span class='office-code'>")
              .Append(E(group.Key.OfficeCode)).Append("</span><span>")
              .Append(E(group.Key.OfficeName));
            if (!string.IsNullOrWhiteSpace(group.Key.LocationName))
                sb.Append("（").Append(E(group.Key.LocationName)).Append("）");
            sb.Append("</span></div><table><thead><tr><th class='ext-col'>分機</th><th>姓名／名稱</th><th>部門</th><th>職稱</th><th>座位</th><th>備註</th></tr></thead><tbody>");

            foreach (var item in group.Where(x => x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.ExtensionNo))
            {
                sb.Append("<tr><td class='ext'>#").Append(E(item.ExtensionNo)).Append("</td><td>")
                  .Append(E(item.EmployeeName ?? item.DisplayName ?? "—")).Append("</td><td>")
                  .Append(E(item.DepartmentName ?? "—")).Append("</td><td>")
                  .Append(E(item.JobTitle ?? "—")).Append("</td><td>")
                  .Append(E(SeatText(item))).Append("</td><td>")
                  .Append(E(item.Description ?? "")).Append("</td></tr>");
            }
            sb.Append("</tbody></table></section>");
        }

        sb.Append("<footer class='directory-footer'><div class='footer-title'>辦公室資訊</div>");
        foreach (var office in offices)
        {
            sb.Append("<div class='office-info-row'><div><b>辦公室</b><span>")
              .Append(E(office.OfficeName));
            if (!string.IsNullOrWhiteSpace(office.LocationName)) sb.Append("（").Append(E(office.LocationName)).Append("）");
            sb.Append("</span></div><div><b>電話</b><span>").Append(E(office.Phone ?? "—"))
              .Append("</span></div><div><b>傳真</b><span>").Append(E(office.Fax ?? "—"))
              .Append("</span></div><div class='address'><b>地址</b><span>").Append(E(office.Address ?? "—"))
              .Append("</span></div></div>");
        }
        sb.Append("</footer></main></body></html>");
        return sb.ToString();
    }

    public static string BuildSeatMap(IReadOnlyList<OfficeExtensionListItemViewModel> items)
    {
        var groups = items.GroupBy(x => new { x.OfficeCode, x.OfficeName, x.LocationName }).ToList();
        var sb = new StringBuilder();
        AppendHead(sb, "吉大工程股份有限公司｜座位表", landscape: true);
        sb.Append("<body>");
        foreach (var group in groups)
        {
            sb.Append("<main class='seat-page'><header class='seat-report-header'><div><div class='brand'>吉大工程股份有限公司</div><div class='report-title'>座位分機表</div></div><div class='office-badge'>")
              .Append(E(group.Key.OfficeCode)).Append("｜").Append(E(group.Key.OfficeName));
            if (!string.IsNullOrWhiteSpace(group.Key.LocationName)) sb.Append("（").Append(E(group.Key.LocationName)).Append("）");
            sb.Append("</div></header><div class='seat-grid'>");

            foreach (var item in group.Where(x => x.IsActive).OrderBy(x => x.SeatRow ?? 999).ThenBy(x => x.SeatColumn ?? 999).ThenBy(x => x.SortOrder))
            {
                var unassigned = !item.EmployeeId.HasValue;
                sb.Append("<article class='seat-card").Append(unassigned ? " unassigned" : " assigned").Append("'>")
                  .Append("<div class='seat-top'><div class='seat-ext'>#").Append(E(item.ExtensionNo)).Append("</div><div class='seat-label'>")
                  .Append(E(item.SeatLabel ?? (item.SeatRow.HasValue && item.SeatColumn.HasValue ? $"R{item.SeatRow} C{item.SeatColumn}" : "尚未設定座位")))
                  .Append("</div></div><div class='seat-body'>")
                  .Append(Field("部門", item.DepartmentName ?? "部門", unassigned))
                  .Append(Field("職稱", item.JobTitle ?? "職稱", unassigned))
                  .Append(Field("人名", item.EmployeeName ?? item.DisplayName ?? "人名", unassigned))
                  .Append("</div></article>");
            }

            sb.Append("</div><footer class='seat-footer'>座位分機表｜未指派分機以灰色 Placeholder 顯示</footer></main>");
        }
        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static void AppendHead(StringBuilder sb, string title, bool landscape)
    {
        sb.Append("<!doctype html><html lang='zh-Hant'><head><meta charset='utf-8'><title>").Append(E(title)).Append("</title><style>")
          .Append("@page{size:A4 ").Append(landscape ? "landscape" : "portrait").Append(";margin:").Append(landscape ? "9mm" : "11mm 11mm 31mm").Append(";}")
          .Append("*{box-sizing:border-box}html,body{margin:0;padding:0;color:#141414;font-family:'Noto Sans CJK TC','Noto Sans TC','Microsoft JhengHei','PingFang TC',Arial,sans-serif;font-size:10.5pt}")
          .Append(".page-shell,.seat-page{width:100%}.report-header,.seat-report-header{border:1.4px solid #262626;padding:10px 12px;margin-bottom:10px;display:flex;align-items:flex-end;justify-content:space-between}.brand{font-weight:800;font-size:15pt;letter-spacing:.2px}.report-title{font-weight:800;font-size:20pt;margin-top:2px}.report-meta{font-size:8.5pt;color:#555}.office-block{border:1.2px solid #3f3f3f;margin:0 0 10px;break-inside:avoid}.office-heading{display:flex;align-items:center;gap:8px;padding:7px 9px;border-bottom:1.2px solid #3f3f3f;background:#f2f2f2;font-weight:800;font-size:11.5pt}.office-code{display:inline-block;border:1px solid #555;padding:2px 6px;background:#fff}table{width:100%;border-collapse:collapse;table-layout:fixed}th,td{border-right:1px solid #777;border-bottom:1px solid #888;padding:5px 6px;vertical-align:middle;word-break:break-word}th:last-child,td:last-child{border-right:0}tbody tr:last-child td{border-bottom:0}th{font-weight:800;background:#fafafa;text-align:left}.ext-col{width:58px}.ext{font-weight:800;white-space:nowrap}.directory-footer{position:fixed;left:11mm;right:11mm;bottom:7mm;border:1.2px solid #3f3f3f;background:#fff}.footer-title{padding:4px 7px;font-weight:800;border-bottom:1px solid #777;background:#f2f2f2}.office-info-row{display:grid;grid-template-columns:1.2fr .8fr .8fr 2.2fr;border-bottom:1px solid #aaa}.office-info-row:last-child{border-bottom:0}.office-info-row>div{padding:3px 6px;border-right:1px solid #aaa;display:flex;gap:5px}.office-info-row>div:last-child{border-right:0}.office-info-row b{white-space:nowrap}.office-info-row span{min-width:0}.seat-page{break-after:page}.seat-page:last-child{break-after:auto}.seat-report-header{margin-bottom:8px}.office-badge{border:1.2px solid #333;padding:6px 10px;font-weight:800;font-size:12pt;background:#f4f4f4}.seat-grid{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:7px}.seat-card{border:1.25px solid #4a4a4a;min-height:118px;break-inside:avoid;background:#fff}.seat-card.assigned{border-width:1.7px}.seat-card.unassigned{border-color:#9b9b9b}.seat-top{display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid #888;padding:6px 7px;background:#f7f7f7}.seat-ext{font-size:14pt;font-weight:900}.seat-label{font-size:8pt;color:#555;text-align:right}.seat-body{padding:6px 7px;display:grid;gap:5px}.seat-field{display:grid;grid-template-columns:36px 1fr;align-items:baseline}.seat-field .label{font-size:8.5pt;color:#555}.seat-field .value{font-weight:700}.seat-field.placeholder .value{font-weight:400;color:#999}.seat-footer{border:1px solid #777;border-top:0;margin-top:8px;padding:4px 7px;text-align:right;font-size:8pt;color:#666}")
          .Append("</style></head>");
    }

    private static string Field(string label, string value, bool placeholder) =>
        $"<div class='seat-field{(placeholder ? " placeholder" : string.Empty)}'><span class='label'>{E(label)}</span><span class='value'>{E(value)}</span></div>";

    private static string SeatText(OfficeExtensionListItemViewModel item) =>
        item.SeatLabel ?? (item.SeatRow.HasValue && item.SeatColumn.HasValue ? $"R{item.SeatRow} C{item.SeatColumn}" : "—");

    private static string E(string value) => WebUtility.HtmlEncode(value);
}
