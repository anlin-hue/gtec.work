using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace GTec.Infrastructure.Services.Project
{
    internal static class SimpleXlsxBuilder
    {
        public static byte[] BuildSingleSheet(string sheetName, IReadOnlyList<IReadOnlyList<object?>> rows)
        {
            using var stream = new MemoryStream();
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                WriteText(archive, "[Content_Types].xml", ContentTypesXml());
                WriteText(archive, "_rels/.rels", RootRelsXml());
                WriteText(archive, "xl/workbook.xml", WorkbookXml(sheetName));
                WriteText(archive, "xl/_rels/workbook.xml.rels", WorkbookRelsXml());
                WriteText(archive, "xl/styles.xml", StylesXml());
                WriteText(archive, "xl/worksheets/sheet1.xml", WorksheetXml(rows));
            }

            return stream.ToArray();
        }

        private static void WriteText(ZipArchive archive, string entryName, string content)
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Fastest);
            using var entryStream = entry.Open();
            using var writer = new StreamWriter(entryStream, new UTF8Encoding(false));
            writer.Write(content.TrimStart());
        }

        private static string WorksheetXml(IReadOnlyList<IReadOnlyList<object?>> rows)
        {
            var settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                OmitXmlDeclaration = false,
                Indent = false
            };

            using var stream = new MemoryStream();
            using (var writer = XmlWriter.Create(stream, settings))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("worksheet", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");
                writer.WriteStartElement("sheetViews");
                writer.WriteStartElement("sheetView");
                writer.WriteAttributeString("workbookViewId", "0");
                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteStartElement("sheetData");

                for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
                {
                    writer.WriteStartElement("row");
                    writer.WriteAttributeString("r", (rowIndex + 1).ToString(CultureInfo.InvariantCulture));

                    var row = rows[rowIndex];
                    for (var colIndex = 0; colIndex < row.Count; colIndex++)
                    {
                        WriteCell(writer, row[colIndex], rowIndex + 1, colIndex + 1, rowIndex == 0);
                    }

                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteEndDocument();
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private static void WriteCell(XmlWriter writer, object? value, int rowIndex, int colIndex, bool isHeader)
        {
            writer.WriteStartElement("c");
            writer.WriteAttributeString("r", GetCellReference(rowIndex, colIndex));
            writer.WriteAttributeString("s", isHeader ? "1" : "0");

            if (value is null)
            {
                writer.WriteAttributeString("t", "inlineStr");
                writer.WriteStartElement("is");
                writer.WriteElementString("t", string.Empty);
                writer.WriteEndElement();
                writer.WriteEndElement();
                return;
            }

            if (value is int or long or decimal or double or float)
            {
                writer.WriteStartElement("v");
                writer.WriteString(Convert.ToString(value, CultureInfo.InvariantCulture));
                writer.WriteEndElement();
                writer.WriteEndElement();
                return;
            }

            writer.WriteAttributeString("t", "inlineStr");
            writer.WriteStartElement("is");
            writer.WriteElementString("t", Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        private static string GetCellReference(int rowIndex, int colIndex)
        {
            var dividend = colIndex;
            var columnName = string.Empty;

            while (dividend > 0)
            {
                var modulo = (dividend - 1) % 26;
                columnName = Convert.ToChar('A' + modulo) + columnName;
                dividend = (dividend - modulo) / 26;
            }

            return columnName + rowIndex.ToString(CultureInfo.InvariantCulture);
        }

        private static string ContentTypesXml() => """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
              <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
              <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            </Types>
            """;

        private static string RootRelsXml() => """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """;

        private static string WorkbookXml(string sheetName)
        {
            var escapedSheetName = EscapeAttribute(string.IsNullOrWhiteSpace(sheetName) ? "Report" : sheetName.Trim());
            if (escapedSheetName.Length > 31)
            {
                escapedSheetName = escapedSheetName[..31];
            }

            return $"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets>
                    <sheet name="{escapedSheetName}" sheetId="1" r:id="rId1"/>
                  </sheets>
                </workbook>
                """;
        }

        private static string WorkbookRelsXml() => """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
            </Relationships>
            """;

        private static string StylesXml() => """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <fonts count="2">
                <font><sz val="11"/><name val="Calibri"/></font>
                <font><b/><sz val="11"/><name val="Calibri"/></font>
              </fonts>
              <fills count="1"><fill><patternFill patternType="none"/></fill></fills>
              <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
              <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
              <cellXfs count="2">
                <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0"/>
              </cellXfs>
            </styleSheet>
            """;

        private static string EscapeAttribute(string value)
        {
            return value
                .Replace("&", "&amp;", StringComparison.Ordinal)
                .Replace("\"", "&quot;", StringComparison.Ordinal)
                .Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal);
        }
    }
}
