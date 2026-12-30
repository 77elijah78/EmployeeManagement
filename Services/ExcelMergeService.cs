using ClosedXML.Excel;
using EmployeeManagement.Helpers;
using EmployeeManagement.Models;

namespace EmployeeManagement.Services;

/// <summary>
/// Merge multiple Excel files into ONE Excel file.
/// Two modes:
///   1. Rows mode — all rows from all files appended into a single sheet.
///   2. Sheets mode — every sheet from every file copied into one workbook.
/// </summary>
public static class ExcelMergeService
{
    public class MergeRowsOptions
    {
        public int HeaderRow { get; set; } = 1;
        public bool HeaderOnce { get; set; } = true;
        public bool MatchByHeaderName { get; set; } = true;
        public bool AllSheets { get; set; } = false;
        public bool AddSourceColumn { get; set; } = false;
        public string SourceColumnName { get; set; } = "فایل منبع";
        public string SheetName { get; set; } = "Merged";
    }

    public class MergeResult
    {
        public int TotalFiles { get; set; }
        public int TotalSheets { get; set; }
        public int TotalRows { get; set; }
        public List<string> Headers { get; set; } = [];
        public string OutputPath { get; set; } = "";
    }

    public class FileInfo2
    {
        public string Path { get; set; } = "";
        public string Name { get; set; } = "";
        public int SheetCount { get; set; }
        public int RowCount { get; set; }
    }

    /// <summary>Quick scan of files: sheet count + data row count (first sheet).</summary>
    public static List<FileInfo2> ScanFiles(List<string> files, int headerRow = 1)
    {
        AuthorizationService.Demand(AppPermission.UseExcelMerge);
        var list = new List<FileInfo2>();
        foreach (var f in files)
        {
            var info = new FileInfo2 { Path = f, Name = System.IO.Path.GetFileName(f) };
            try
            {
                using var wb = new XLWorkbook(f);
                info.SheetCount = wb.Worksheets.Count;
                var ws = wb.Worksheets.FirstOrDefault();
                if (ws != null)
                {
                    int last = ws.LastRowUsed()?.RowNumber() ?? 0;
                    info.RowCount = Math.Max(0, last - headerRow);
                }
            }
            catch { info.RowCount = 0; }
            list.Add(info);
        }
        return list;
    }

    // ════════════════════════════════════════════════════════════
    //  MODE 1: all rows → one sheet
    // ════════════════════════════════════════════════════════════
    public static MergeResult MergeRowsToSingleSheet(
        List<string> files, string outputPath, MergeRowsOptions opt)
    {
        AuthorizationService.Demand(AppPermission.UseExcelMerge);
        // Compatibility wrapper — selective engine with everything included.
        var sels = new List<SheetSel>();
        foreach (var f in files)
        {
            using var wb = new XLWorkbook(f);
            var allSheets = wb.Worksheets.ToList();
            if (allSheets.Count == 0) continue;
            if (opt.AllSheets)
            {
                for (int i = 0; i < allSheets.Count; i++)
                    sels.Add(new SheetSel { File = f, SheetIndex = i, SheetName = allSheets[i].Name });
            }
            else
            {
                sels.Add(new SheetSel { File = f, SheetIndex = 0, SheetName = allSheets[0].Name });
            }
        }
        return MergeRowsSelective(sels, null, new HashSet<string>(), outputPath, opt, null);
    }

    // ════════════════════════════════════════════════════════════
    //  MODE 2: all sheets → one workbook (each sheet preserved)
    // ════════════════════════════════════════════════════════════
    public static MergeResult MergeSheetsToOneWorkbook(
        List<string> files, string outputPath, bool copyFormatting = true)
    {
        AuthorizationService.Demand(AppPermission.UseExcelMerge);
        if (files == null || files.Count == 0)
            throw new Exception("No files selected.");

        var result = new MergeResult { TotalFiles = files.Count, OutputPath = outputPath };
        using var outWb = new XLWorkbook();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int totalRows = 0, totalSheets = 0;

        foreach (var file in files)
        {
            string fileBase = System.IO.Path.GetFileNameWithoutExtension(file);
            using var srcWb = new XLWorkbook(file);

            foreach (var srcWs in srcWb.Worksheets)
            {
                totalSheets++;
                // Unique sheet name: FileName_SheetName (max 31 chars)
                string baseName = $"{fileBase}_{srcWs.Name}";
                string name = SanitizeSheetName(baseName);
                int dup = 2;
                while (usedNames.Contains(name))
                {
                    string suffix = $"_{dup}";
                    string cut = name.Length + suffix.Length > 31
                        ? name[..(31 - suffix.Length)] : name;
                    name = cut + suffix;
                    dup++;
                }
                usedNames.Add(name);

                var dstWs = outWb.Worksheets.Add(name);
                dstWs.RightToLeft = srcWs.RightToLeft;

                var used = srcWs.RangeUsed();
                if (used == null) continue;

                int minR = used.RangeAddress.FirstAddress.RowNumber;
                int maxR = used.RangeAddress.LastAddress.RowNumber;
                int minC = used.RangeAddress.FirstAddress.ColumnNumber;
                int maxC = used.RangeAddress.LastAddress.ColumnNumber;

                totalRows += Math.Max(0, maxR - minR);

                // Copy column widths + row heights
                for (int c = minC; c <= maxC; c++)
                {
                    try { dstWs.Column(c).Width = srcWs.Column(c).Width; } catch { }
                }
                for (int r = minR; r <= maxR; r++)
                {
                    try { dstWs.Row(r).Height = srcWs.Row(r).Height; } catch { }
                }

                // Copy cells
                for (int r = minR; r <= maxR; r++)
                {
                    for (int c = minC; c <= maxC; c++)
                    {
                        var src = srcWs.Cell(r, c);
                        var dst = dstWs.Cell(r, c);
                        try
                        {
                            if (src.HasFormula) dst.SetSafeText("=" + src.FormulaA1);
                            else if (src.DataType == XLDataType.Text) dst.SetSafeText(src.GetString());
                            else dst.Value = src.Value;
                        }
                        catch { dst.SetSafeText(src.GetString()); }

                        if (copyFormatting)
                        {
                            try
                            {
                                dst.Style.Font.Bold = src.Style.Font.Bold;
                                dst.Style.Font.Italic = src.Style.Font.Italic;
                                dst.Style.Font.FontSize = src.Style.Font.FontSize;
                                dst.Style.Font.FontName = src.Style.Font.FontName;
                                dst.Style.Font.FontColor = src.Style.Font.FontColor;
                                dst.Style.Fill.BackgroundColor = src.Style.Fill.BackgroundColor;
                                dst.Style.Alignment.Horizontal = src.Style.Alignment.Horizontal;
                                dst.Style.Alignment.Vertical = src.Style.Alignment.Vertical;
                                dst.Style.NumberFormat.Format = src.Style.NumberFormat.Format;
                            }
                            catch { }
                        }
                    }
                }

                // Merged ranges
                try
                {
                    foreach (var m in srcWs.MergedRanges)
                    {
                        var a = m.RangeAddress;
                        dstWs.Range(a.FirstAddress.RowNumber, a.FirstAddress.ColumnNumber,
                                    a.LastAddress.RowNumber, a.LastAddress.ColumnNumber).Merge();
                    }
                }
                catch { }
            }
        }

        result.TotalSheets = totalSheets;
        result.TotalRows = totalRows;
        ExcelOutputLayout.ApplyPersianLayout(outWb);
        outWb.SaveAs(outputPath);
        return result;
    }

    // ════════════════════════════════════════════════════════════
    //  SELECTIVE MERGE — pick sheets, columns and rows + append mode
    // ════════════════════════════════════════════════════════════
    public class SheetSel { public string File = ""; public int SheetIndex; public string SheetName = ""; }

    public class SheetScan { public string Name = ""; public int Index; public List<string> Headers = []; public int RowCount; }

    public record PreviewRowRec(string Key, string File, string Sheet, int RowNum, List<string> Values);

    private record RowRec(string Key, string File, string Sheet, int RowNum, Dictionary<string, string> Map, string Src);

    /// <summary>Scan all sheets of a file: names, headers, data row counts.</summary>
    public static List<SheetScan> ScanSheets(string file, int headerRow)
    {
        AuthorizationService.Demand(AppPermission.UseExcelMerge);
        var list = new List<SheetScan>();
        using var wb = new XLWorkbook(file);
        var allSheets = wb.Worksheets.ToList();
        for (int i = 0; i < allSheets.Count; i++)
        {
            var ws = allSheets[i];
            var sc = new SheetScan { Name = ws.Name, Index = i };
            int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            for (int c = 1; c <= lastCol; c++)
            {
                string h = ws.Cell(headerRow, c).GetString().Trim();
                if (h == "") h = $"Column{c}";
                sc.Headers.Add(h);
            }
            sc.RowCount = Math.Max(0, lastRow - headerRow);
            list.Add(sc);
        }
        return list;
    }

    /// <summary>Collect data rows from selected sheets into memory.</summary>
    private static (List<string> master, List<RowRec> rows, int totalSheets) CollectRows(
        List<SheetSel> sheets, MergeRowsOptions opt, HashSet<string>? excluded)
    {
        var master = new List<string>();
        var midx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<RowRec>();
        int totalSheets = 0;
        bool positionalLock = false;

        foreach (var grp in sheets.GroupBy(s => s.File))
        {
            using var wb = new XLWorkbook(grp.Key);
            var allSheets = wb.Worksheets.ToList();
            foreach (var sel in grp)
            {
                if (sel.SheetIndex < 0 || sel.SheetIndex >= allSheets.Count) continue;
                var ws = allSheets[sel.SheetIndex];
                totalSheets++;
                int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
                int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
                if (lastCol == 0 || lastRow <= opt.HeaderRow) continue;

                var sheetHeaders = new List<string>();
                for (int c = 1; c <= lastCol; c++)
                {
                    string h = ws.Cell(opt.HeaderRow, c).GetString().Trim();
                    if (h == "") h = $"Column{c}";
                    sheetHeaders.Add(h);
                }

                if (opt.MatchByHeaderName)
                {
                    foreach (var h in sheetHeaders)
                        if (!midx.ContainsKey(h)) { midx[h] = master.Count; master.Add(h); }
                }
                else if (!positionalLock)
                {
                    foreach (var h in sheetHeaders)
                        if (!midx.ContainsKey(h)) { midx[h] = master.Count; master.Add(h); }
                    positionalLock = true;
                }

                string srcName = System.IO.Path.GetFileName(grp.Key);
                for (int r = opt.HeaderRow + 1; r <= lastRow; r++)
                {
                    string key = grp.Key + "\u0001" + sel.SheetIndex + "\u0001" + r;
                    if (excluded != null && excluded.Contains(key)) continue;

                    bool empty = true;
                    for (int c = 1; c <= lastCol; c++)
                        if (!string.IsNullOrWhiteSpace(ws.Cell(r, c).GetString())) { empty = false; break; }
                    if (empty) continue;

                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (opt.MatchByHeaderName)
                    {
                        for (int c = 1; c <= lastCol; c++)
                            map[sheetHeaders[c - 1]] = GetCellText(ws, r, c);
                    }
                    else
                    {
                        for (int c = 1; c <= lastCol && c - 1 < master.Count; c++)
                            map[master[c - 1]] = GetCellText(ws, r, c);
                    }
                    rows.Add(new RowRec(key, srcName, ws.Name, r, map, srcName));
                }
            }
        }
        return (master, rows, totalSheets);
    }

    /// <summary>Preview first N rows of a selective merge (in memory).</summary>
    public static (List<string> headers, List<PreviewRowRec> rows, int totalRows, int totalSheets)
        PreviewRowsDetailed(List<SheetSel> sheets, MergeRowsOptions opt,
            HashSet<string>? onlyColumns, int maxPreview = 500)
    {
        AuthorizationService.Demand(AppPermission.UseExcelMerge);
        var (master, all, totalSheets) = CollectRows(sheets, opt, null);
        var finalHeaders = onlyColumns == null
            ? new List<string>(master)
            : master.Where(h => onlyColumns.Contains(h)).ToList();

        var rows = new List<PreviewRowRec>();
        foreach (var t in all.Take(maxPreview))
        {
            var vals = finalHeaders.Select(h => t.Map.TryGetValue(h, out var v) ? v : "").ToList();
            if (opt.AddSourceColumn) vals.Add(t.Src);
            rows.Add(new PreviewRowRec(t.Key, t.File, t.Sheet, t.RowNum, vals));
        }
        if (opt.AddSourceColumn) finalHeaders.Add(opt.SourceColumnName);
        return (finalHeaders, rows, all.Count, totalSheets);
    }

    /// <summary>
    /// Merge selected sheets/columns/rows into one sheet.
    /// onlyColumns = null → all columns. excludedKeys → skipped rows.
    /// appendBasePath → append into that file instead of creating fresh.
    /// </summary>
    public static MergeResult MergeRowsSelective(
        List<SheetSel> sheets, HashSet<string>? onlyColumns, HashSet<string> excludedKeys,
        string outputPath, MergeRowsOptions opt, string? appendBasePath)
    {
        AuthorizationService.Demand(AppPermission.UseExcelMerge);
        var (master, rows, totalSheets) = CollectRows(sheets, opt, excludedKeys);
        var wanted = onlyColumns == null
            ? new List<string>(master)
            : master.Where(h => onlyColumns.Contains(h)).ToList();

        if (string.IsNullOrEmpty(appendBasePath))
        {
            var outHeaders = new List<string>(wanted);
            if (opt.AddSourceColumn) outHeaders.Add(opt.SourceColumnName);

            using var outWb = new XLWorkbook();
            var outWs = outWb.Worksheets.Add(SanitizeSheetName(opt.SheetName));
            outWs.RightToLeft = true;

            WriteHeaderRow(outWs, 1, outHeaders, opt);
            outWs.Row(1).Height = 30;

            int r = 2;
            string prevGroup = "";
            bool firstGroup = true;
            foreach (var row in rows)
            {
                string group = row.File + "\u0001" + row.Sheet;
                if (!opt.HeaderOnce && !firstGroup && group != prevGroup)
                {
                    for (int c = 0; c < outHeaders.Count; c++)
                        outWs.Cell(r, c + 1).SetSafeText(outHeaders[c]);
                    outWs.Row(r).Style.Font.Bold = true;
                    outWs.Row(r).Style.Fill.BackgroundColor = XLColor.FromArgb(230, 238, 250);
                    r++;
                }
                firstGroup = false;
                prevGroup = group;

                for (int c = 0; c < outHeaders.Count; c++)
                {
                    string h = outHeaders[c];
                    string v = (opt.AddSourceColumn && string.Equals(h, opt.SourceColumnName, StringComparison.OrdinalIgnoreCase))
                        ? row.Src
                        : (row.Map.TryGetValue(h, out var vv) ? vv : "");
                    WriteCellValue(outWs.Cell(r, c + 1), v);
                }
                if ((r % 2) == 1)
                    outWs.Row(r).Style.Fill.BackgroundColor = XLColor.FromArgb(245, 247, 250);
                r++;
            }

            int dataEnd = r - 1;
            if (dataEnd >= 1 && outHeaders.Count > 0)
            {
                var range = outWs.Range(1, 1, dataEnd, outHeaders.Count);
                range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                range.Style.Border.OutsideBorderColor = XLColor.FromArgb(200, 200, 200);
                range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                range.Style.Border.InsideBorderColor = XLColor.FromArgb(220, 220, 220);
            }
            outWs.Columns().AdjustToContents();
            foreach (var col in outWs.ColumnsUsed())
            {
                if (col.Width < 12) col.Width = 12;
                if (col.Width > 50) col.Width = 50;
            }
            outWs.SheetView.FreezeRows(1);
            ExcelOutputLayout.ApplyPersianLayout(outWb);
            outWb.SaveAs(outputPath);

            return new MergeResult
            {
                TotalFiles = sheets.Select(s => s.File).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                TotalSheets = totalSheets, TotalRows = rows.Count,
                Headers = outHeaders, OutputPath = outputPath,
            };
        }
        else
        {
            // ── APPEND into existing file ──
            using var outWb = new XLWorkbook(appendBasePath);
            if (outWb.Worksheets.Count == 0)
                outWb.Worksheets.Add(SanitizeSheetName(opt.SheetName));
            var outWs = outWb.Worksheets.FirstOrDefault(w =>
                    string.Equals(w.Name, opt.SheetName, StringComparison.OrdinalIgnoreCase))
                ?? outWb.Worksheets.First();

            int lastCol = outWs.LastColumnUsed()?.ColumnNumber() ?? 0;
            var baseHeaders = new List<string>();
            for (int c = 1; c <= lastCol; c++)
            {
                string h = outWs.Cell(opt.HeaderRow, c).GetString().Trim();
                if (h == "") h = $"Column{c}";
                baseHeaders.Add(h);
            }
            var bidx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < baseHeaders.Count; i++)
                if (!bidx.ContainsKey(baseHeaders[i])) bidx[baseHeaders[i]] = i;

            void ExtendHeader(string h, bool gray)
            {
                bidx[h] = baseHeaders.Count;
                baseHeaders.Add(h);
                var cell = outWs.Cell(opt.HeaderRow, baseHeaders.Count);
                cell.SetSafeText(h);
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontSize = 11;
                if (gray)
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(80, 80, 80);
                    cell.Style.Font.FontColor = XLColor.White;
                }
                else if (lastCol > 0)
                {
                    var s0 = outWs.Cell(opt.HeaderRow, 1).Style;
                    cell.Style.Fill.BackgroundColor = s0.Fill.BackgroundColor;
                    cell.Style.Font.FontColor = s0.Font.FontColor;
                }
                else
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
                    cell.Style.Font.FontColor = XLColor.White;
                }
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            foreach (var h in wanted)
                if (!bidx.ContainsKey(h)) ExtendHeader(h, false);
            if (opt.AddSourceColumn && !bidx.ContainsKey(opt.SourceColumnName))
                ExtendHeader(opt.SourceColumnName, true);

            int startRow = (outWs.LastRowUsed()?.RowNumber() ?? opt.HeaderRow) + 1;
            if (startRow <= opt.HeaderRow) startRow = opt.HeaderRow + 1;

            int n = 0;
            foreach (var row in rows)
            {
                int rr = startRow + n;
                foreach (var kv in bidx)
                {
                    string v;
                    if (opt.AddSourceColumn && string.Equals(kv.Key, opt.SourceColumnName, StringComparison.OrdinalIgnoreCase))
                        v = row.Src;
                    else if (onlyColumns != null && !onlyColumns.Contains(kv.Key))
                        v = "";
                    else
                    {
                        row.Map.TryGetValue(kv.Key, out var vv);
                        v = vv ?? "";
                    }
                    WriteCellValue(outWs.Cell(rr, kv.Value + 1), v);
                }
                n++;
            }

            ExcelOutputLayout.ApplyPersianLayout(outWb);
            outWb.SaveAs(outputPath);
            return new MergeResult
            {
                TotalFiles = sheets.Select(s => s.File).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                TotalSheets = outWb.Worksheets.Count, TotalRows = n,
                Headers = baseHeaders, OutputPath = outputPath,
            };
        }
    }

    private static void WriteHeaderRow(IXLWorksheet ws, int row, List<string> headers, MergeRowsOptions opt)
    {
        for (int i = 0; i < headers.Count; i++)
        {
            var cell = ws.Cell(row, i + 1);
            cell.SetSafeText(headers[i]);
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 11;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            bool isSrc = opt.AddSourceColumn && i == headers.Count - 1 &&
                string.Equals(headers[i], opt.SourceColumnName, StringComparison.OrdinalIgnoreCase);
            if (isSrc)
            {
                cell.Style.Fill.BackgroundColor = XLColor.FromArgb(80, 80, 80);
                cell.Style.Font.FontColor = XLColor.White;
            }
            else
            {
                cell.Style.Fill.BackgroundColor = XLColor.FromArgb(55, 120, 220);
                cell.Style.Font.FontColor = XLColor.White;
            }
        }
    }

    private static void WriteCellValue(IXLCell cell, string v)
    {
        v ??= "";
        if (double.TryParse(v, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out double d)
            && double.IsFinite(d)
            && v.Trim() != "" && !v.StartsWith("0") && v.Length < 16
            && !v.Contains("/") && !v.Contains("-") && !v.Contains(":"))
            cell.Value = d;
        else
            cell.SetSafeText(v);
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    // ── Helpers ───────────────────────────────────────────────
    private static string GetCellText(IXLWorksheet ws, int r, int c)
    {
        var cell = ws.Cell(r, c);
        try
        {
            if (cell.DataType == XLDataType.DateTime)
                return cell.GetDateTime().ToString("yyyy-MM-dd");
            if (cell.DataType == XLDataType.TimeSpan)
                return cell.GetTimeSpan().ToString();
            return cell.GetString().Trim();
        }
        catch { return cell.GetString().Trim(); }
    }

    private static string SanitizeSheetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) name = "Sheet";
        char[] bad = ['\\', '/', '?', '*', '[', ']', ':'];
        foreach (var b in bad) name = name.Replace(b, '_');
        name = name.Trim();
        if (name.Length > 31) name = name[..31];
        if (name == "") name = "Sheet";
        return name;
    }
}
