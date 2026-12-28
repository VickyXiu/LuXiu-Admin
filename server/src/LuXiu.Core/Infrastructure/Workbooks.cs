using MiniExcelLib;
using MiniExcelLib.Csv;
using MiniExcelLib.OpenXml;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace LuXiu.Core;

/// <summary>统一的工作表编解码和文件名、媒体类型约定。</summary>
public static class Workbooks
{
    /// <summary>Excel 工作簿类型。</summary>
    public const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static object Cell(object? value)
    {
        if (value is int or double or decimal or bool) return value;
        var text = value is DateTime time ? time.ToString("O") : value?.ToString() ?? "";
        if (text.TrimStart() is ['=' or '+' or '-' or '@', ..] || text is ['\r' or '\t' or '\n', ..]) text = "'" + text;
        return text;
    }

    /// <summary>输出带表头的 Excel 或带 BOM 的 UTF-8 CSV，防止公式注入。</summary>
    public static FileContentResult Export(string? format, string name, string[] headers, IEnumerable<object?[]> rows)
    {
        var data = rows.Take(10001).ToList();
        if (data.Count > 10000) throw new Fault(ErrorCodes.ExportLimit);
        var csv = string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);
        if (!csv && format != null && !format.Equals("xlsx", StringComparison.OrdinalIgnoreCase))
            throw new Fault(ErrorCodes.SheetInvalid);
        var table = new System.Data.DataTable();
        // 租户可编辑表头译文，在公式转义后消除重名，保留所有列。
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in headers)
        {
            var title = (string)Cell(header);
            var unique = title;
            for (var n = 2; !used.Add(unique); n++) unique = $"{title} ({n})";
            table.Columns.Add(unique, typeof(object));
        }
        foreach (var row in data) table.Rows.Add(row.Select(Cell).ToArray());
        using var output = new MemoryStream();
        if (csv)
        {
            MiniExcelV2.Exporters.GetCsvExporter().Export(output, table, configuration: new CsvConfiguration
            {
                AlwaysQuote = true, NewLine = "\r\n",
                StreamWriterFunc = stream => new StreamWriter(stream, Encoding.UTF8, leaveOpen: true)
            });
            return new FileContentResult(output.ToArray(), "text/csv; charset=utf-8") { FileDownloadName = name + ".csv" };
        }
        MiniExcelV2.Exporters.GetOpenXmlExporter().Export(output, table);
        return new FileContentResult(output.ToArray(), Excel) { FileDownloadName = name + ".xlsx" };
    }

    /// <summary>读取受限大小的首个工作表，仅接受普通单元格。</summary>
    internal static List<ImportRow> Import(IFormFile file, string[] headers, int limit, Func<string, string> columnKey)
    {
        try
        {
            using var input = file.OpenReadStream();
            using var buffer = new MemoryStream();
            input.CopyTo(buffer);
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Read, true))
            {
                if (zip.Entries.Count > 512 || zip.Entries.Sum(e => e.Length) > 32 * 1024 * 1024)
                    throw new Fault(ErrorCodes.SheetInvalid);
                foreach (var part in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/") && e.Name.EndsWith(".xml")))
                {
                    using var xml = XmlReader.Create(part.Open(), new() { DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null, CloseInput = true, MaxCharactersInDocument = 16000000 });
                    while (xml.Read())
                        if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "f") throw new Fault(ErrorCodes.SheetInvalid);
                }
            }
            buffer.Position = 0;
            var result = new List<ImportRow>();
            var line = 0;
            foreach (IDictionary<string, object> cells in MiniExcelV2.Importers.GetOpenXmlImporter().Query(buffer, hasHeaderRow: false))
            {
                line++;
                var values = headers.Select((_, i) => cells.TryGetValue(((char)('A' + i)).ToString(), out var cell)
                    ? cell?.ToString()?.Trim() ?? "" : "").ToArray();
                if (cells.Any(k => (k.Key.Length > 1 || k.Key[0] >= 'A' + headers.Length) && k.Value != null))
                    throw new Fault(ErrorCodes.ImportFormatInvalid);
                if (line == 1)
                {
                    if (!values.Select(columnKey).SequenceEqual(headers)) throw new Fault(ErrorCodes.ImportFormatInvalid);
                    continue;
                }
                if (values.All(string.IsNullOrWhiteSpace)) continue;
                if (result.Count >= limit) throw new Fault(ErrorCodes.ImportRowsInvalid, ("max", limit));
                result.Add(new(line, "", true, "", headers.Zip(values).ToDictionary(x => x.First, x => x.Second)));
            }
            if (result.Count == 0) throw new Fault(ErrorCodes.ImportRowsInvalid, ("max", limit));
            return result;
        }
        catch (Fault) { throw; }
        catch (Exception) { throw new Fault(ErrorCodes.SheetInvalid); }
    }
}
