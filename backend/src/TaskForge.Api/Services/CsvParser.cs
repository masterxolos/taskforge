using System.Text;

namespace TaskForge.Api.Services;

/// <summary>
/// Minimal RFC 4180 CSV okuyucu/yazıcı: tırnaklı alanlar, "" kaçışı, CRLF/LF satır sonları,
/// başındaki BOM. Dış bağımlılık yok; import/export uçları bunu kullanır.
/// </summary>
public static class CsvParser
{
    /// <summary>CSV metnini satır/satır alan listesine ayırır. Boş satırlar atlanır.</summary>
    public static List<List<string>> Parse(string content)
    {
        var rows = new List<List<string>>();
        if (string.IsNullOrEmpty(content)) return rows;

        // BOM'u yut (Excel "UTF-8 CSV" dışa aktarımlarında görülür).
        if (content.Length > 0 && content[0] == '\uFEFF') content = content[1..];

        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var fieldHasContent = false;

        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    // "" -> literal " ; tek " -> tırnak bloğu biter.
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    fieldHasContent = true;
                    break;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    fieldHasContent = false;
                    break;
                case '\r':
                    if (i + 1 < content.Length && content[i + 1] == '\n') i++;
                    EndField(row, field, ref fieldHasContent);
                    AddRowIfAny(rows, row);
                    row = new List<string>();
                    break;
                case '\n':
                    EndField(row, field, ref fieldHasContent);
                    AddRowIfAny(rows, row);
                    row = new List<string>();
                    break;
                default:
                    field.Append(c);
                    fieldHasContent = true;
                    break;
            }
        }

        // Son satır (satır sonu olmadan bitmişse).
        EndField(row, field, ref fieldHasContent);
        AddRowIfAny(rows, row);

        return rows;
    }

    private static void EndField(List<string> row, StringBuilder field, ref bool hasContent)
    {
        row.Add(field.ToString());
        field.Clear();
        hasContent = false;
    }

    private static void AddRowIfAny(List<List<string>> rows, List<string> row)
    {
        if (row.Count == 1 && string.IsNullOrWhiteSpace(row[0])) return; // tamamen boş satır
        rows.Add(row);
    }

    /// <summary>Bir alanı CSV güvenli hale getirir (virgül/tırnak/satır sonu kaçışı).</summary>
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    /// <summary>
    /// Dışa aktarılan hücre =, +, -, @, sekme ya da satır başı ile başlıyorsa Excel/Sheets onu formül olarak
    /// çalıştırabilir (CSV formula injection). Başına ' eklenerek düz metin olarak açılması sağlanır.
    /// </summary>
    public static string? GuardFormula(string? value) =>
        !string.IsNullOrEmpty(value) && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? "'" + value
            : value;

    /// <summary>Bir satırı dışa aktarım için CSV metnine çevirir (formül enjeksiyonuna karşı korumalı).</summary>
    public static string FormatRow(IEnumerable<string?> fields) =>
        string.Join(',', fields.Select(f => Escape(GuardFormula(f))));
}