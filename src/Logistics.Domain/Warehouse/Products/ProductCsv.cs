using System.Globalization;
using System.Text;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Warehouse.Products;

/// <summary>
/// Un rând din importul fișelor (<see cref="ProductCsv.Read"/>): rândul din fișier (de la 1, cu
/// antetul) și ce s-a dat în el, ca în <see cref="ProductSheet"/>; null = celula lipsește sau e goală.
/// La rotație, gol ("") înseamnă „înapoi la cea implicită” (în fișier: „implicit”).
/// </summary>
public sealed record ProductRow(
    int Line,
    string Code,
    string? Name,
    string? Unit,
    int? PalletLength,
    int? PalletWidth,
    int? PalletHeight,
    decimal? PalletWeight,
    int? PerPallet,
    string? Rotation = null,
    bool? Stackable = null);

/// <summary>
/// Fișele produselor ca CSV, pentru Excel și ERP: antetul
/// <c>cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil;rotatie</c>,
/// cu „;” și virgula zecimală (cum le scrie Excel în română); se citește și cu „,” (atunci zecimalele
/// cu punct). Măsurile sunt ale paletului plin. Coloanele se recunosc după nume, în orice ordine;
/// lipsește doar „cod” nu se poate. O celulă goală nu șterge ce era în fișă. La „stivuibil”, da sau
/// nu; la „rotatie”, cheia regulii (fefo, fifo …, <see cref="StockRotation"/>) sau „implicit”
/// (regula din Setări). Coloanele de dinainte, cu măsurile unei bucăți (lungime_mm …), sunt refuzate:
/// citite ca ale paletului, ar da altă capacitate.
/// </summary>
public static class ProductCsv
{
    public static readonly string[] Columns = ["cod", "denumire", "um", "lungime_palet_mm", "latime_palet_mm", "inaltime_palet_mm", "greutate_palet_kg", "buc_pe_palet", "stivuibil", "rotatie"];

    /// <summary>Coloanele de dinainte, cu măsurile unei bucăți (nu mai sunt în fișă).</summary>
    private static readonly string[] UnitColumns = ["lungime_mm", "lungime", "latime_mm", "latime", "inaltime_mm", "inaltime", "greutate_kg", "greutate"];

    /// <summary>În coloana „rotatie”: regula implicită (din Setări).</summary>
    public const string DefaultRotation = "implicit";

    /// <summary>În coloana „stivuibil”.</summary>
    public const string Yes = "da";

    public const string No = "nu";

    /// <summary>Cel mult atâtea rânduri într-un import.</summary>
    public const int MaxRows = 20_000;

    // numele acceptate pentru fiecare coloană (fără diacritice, cu litere mici)
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["cod"] = "cod", ["code"] = "cod", ["cod_produs"] = "cod",
        ["denumire"] = "denumire", ["nume"] = "denumire", ["produs"] = "denumire",
        ["um"] = "um", ["unitate"] = "um",
        ["lungime_palet_mm"] = "lungime_palet_mm", ["lungime_palet"] = "lungime_palet_mm",
        ["latime_palet_mm"] = "latime_palet_mm", ["latime_palet"] = "latime_palet_mm",
        ["inaltime_palet_mm"] = "inaltime_palet_mm", ["inaltime_palet"] = "inaltime_palet_mm",
        ["greutate_palet_kg"] = "greutate_palet_kg", ["greutate_palet"] = "greutate_palet_kg",
        ["buc_pe_palet"] = "buc_pe_palet", ["pe_palet"] = "buc_pe_palet", ["buc_palet"] = "buc_pe_palet",
        ["stivuibil"] = "stivuibil", ["se_stivuieste"] = "stivuibil",
        ["rotatie"] = "rotatie", ["rotatia"] = "rotatie", ["rotation"] = "rotatie", ["regula_rotatie"] = "rotatie",
    };

    /// <summary>Fișele, cu antetul, pentru Excel.</summary>
    public static string Write(IEnumerable<ProductSheet> sheets)
    {
        var text = new StringBuilder();
        text.Append(string.Join(';', Columns)).Append("\r\n");
        foreach (var sheet in sheets)
        {
            string[] cells =
            [
                sheet.Code,
                sheet.Name,
                sheet.Unit,
                Whole(sheet.PalletLength),
                Whole(sheet.PalletWidth),
                Whole(sheet.PalletHeight),
                sheet.PalletWeight is { } weight ? Quantities.Normalized(weight).ToString("0.###", RomanianFormat.Culture) : "",
                Whole(sheet.PerPallet),
                sheet.Stackable switch { true => Yes, false => No, null => "" },
                sheet.Rotation ?? "",
            ];
            text.Append(string.Join(';', cells.Select(Quote))).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>Rândurile unui fișier, sau ce nu e bun în el (rândul și mesajul; cel mult 20).</summary>
    public static (IReadOnlyList<ProductRow> Rows, IReadOnlyList<string> Errors) Read(string text)
    {
        var lines = Lines(text.TrimStart('﻿')).ToList();
        if (lines.Count == 0 || lines[0].Text.Trim().Length == 0)
        {
            return ([], ["Fișierul e gol: pune pe primul rând antetul (cod;denumire;um;…)."]);
        }

        var separator = lines[0].Text.Contains(';', StringComparison.Ordinal) ? ';' : ',';
        var decimals = separator == ';' ? RomanianFormat.Culture : CultureInfo.InvariantCulture;
        var header = Split(lines[0].Text, separator).Select(Normalize).ToList();
        var at = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < header.Count; i++)
        {
            if (Aliases.TryGetValue(header[i], out var column))
            {
                at.TryAdd(column, i);
            }
        }
        if (!at.ContainsKey("cod"))
        {
            return ([], [$"Antetul nu are coloana „cod” ({string.Join(';', Columns)})."]);
        }
        if (header.FirstOrDefault(UnitColumns.Contains) is { } unitColumn)
        {
            return ([], [$"Coloana „{unitColumn}” era a unei bucăți: fișa are acum paletul plin (lungime_palet_mm, latime_palet_mm, inaltime_palet_mm, greutate_palet_kg). Schimbă antetul și măsurile."]);
        }

        List<ProductRow> rows = [];
        List<string> errors = [];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (number, line) in lines.Skip(1))
        {
            if (line.Trim().Length == 0)
            {
                continue;
            }
            if (rows.Count >= MaxRows)
            {
                errors.Add($"Cel mult {RomanianFormat.Count(MaxRows)} de produse într-un import: împarte fișierul.");
                break;
            }
            var cells = Split(line, separator);
            string? Cell(string column) => at.TryGetValue(column, out var i) && i < cells.Count && cells[i].Trim().Length > 0 ? cells[i].Trim() : null;
            var problems = new List<string>();
            int? Integer(string column)
            {
                var cell = Cell(column);
                if (cell is null)
                {
                    return null;
                }
                // „1.200” cu „;” (cum scrie Excel în română): punctul desparte miile
                var digits = (separator == ';' ? cell.Replace(".", "", StringComparison.Ordinal) : cell).Replace(" ", "", StringComparison.Ordinal);
                if (int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                {
                    return value;
                }
                problems.Add($"„{cell}” la {column} nu e un număr întreg");
                return null;
            }

            var code = Cell("cod") ?? "";
            var row = new ProductRow(
                number,
                code,
                Cell("denumire"),
                Cell("um")?.ToUpperInvariant(),
                Integer("lungime_palet_mm"),
                Integer("latime_palet_mm"),
                Integer("inaltime_palet_mm"),
                Weight(Cell("greutate_palet_kg"), decimals, problems),
                Integer("buc_pe_palet"),
                Rotation(Cell("rotatie"), problems),
                Stackable(Cell("stivuibil"), problems));
            if (code.Length == 0)
            {
                problems.Add("lipsește codul");
            }
            else if (!seen.Add(code))
            {
                problems.Add($"codul {code} apare de două ori");
            }
            if (problems.Count > 0)
            {
                errors.Add($"Rândul {number}: {string.Join("; ", problems)}.");
                if (errors.Count >= 20)
                {
                    break;
                }
                continue;
            }
            rows.Add(row);
        }

        return (rows, errors);
    }

    /// <summary>Cheia regulii („FIFO” → „fifo”), "" pentru „implicit”, null pentru o celulă goală.</summary>
    private static string? Rotation(string? cell, List<string> problems)
    {
        if (cell is null)
        {
            return null;
        }
        if (string.Equals(cell, DefaultRotation, StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }
        if (StockRotation.Find(cell) is { } rule)
        {
            return rule.Key;
        }
        problems.Add($"„{cell}” la rotatie nu e o regulă ({StockRotation.Keys} sau {DefaultRotation})");
        return null;
    }

    private static bool? Stackable(string? cell, List<string> problems)
    {
        if (cell is null)
        {
            return null;
        }
        if (string.Equals(cell, Yes, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (string.Equals(cell, No, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        problems.Add($"„{cell}” la stivuibil nu e {Yes} sau {No}");
        return null;
    }

    private static decimal? Weight(string? cell, CultureInfo culture, List<string> problems)
    {
        if (cell is null)
        {
            return null;
        }
        if (decimal.TryParse(cell, NumberStyles.Number, culture, out var value))
        {
            return value;
        }
        problems.Add($"„{cell}” la greutate_palet_kg nu e un număr (zecimalele cu {(culture == CultureInfo.InvariantCulture ? "punct" : "virgulă")})");
        return null;
    }

    private static string Whole(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static string Quote(string cell) =>
        cell.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : cell;

    private static string Normalize(string name) => AsciiLower(name.Trim().Trim('"')).Replace(' ', '_');

    private static string AsciiLower(string text)
    {
        var normalized = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return new string([.. normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]);
    }

    /// <summary>Rândurile textului, cu numărul lor; un câmp între ghilimele poate trece pe rândul următor.</summary>
    private static IEnumerable<(int Number, string Text)> Lines(string text)
    {
        var current = new StringBuilder();
        var quoted = false;
        var number = 1;
        var start = 1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                quoted = !quoted;
            }
            if (!quoted && (c == '\n' || c == '\r'))
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
                yield return (start, current.ToString());
                current.Clear();
                number++;
                start = number;
                continue;
            }
            if (c == '\n')
            {
                number++;
            }
            current.Append(c);
        }
        if (current.Length > 0)
        {
            yield return (start, current.ToString());
        }
    }

    private static List<string> Split(string line, char separator)
    {
        List<string> cells = [];
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == separator)
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else
            {
                cell.Append(c);
            }
        }
        cells.Add(cell.ToString());

        return cells;
    }
}
