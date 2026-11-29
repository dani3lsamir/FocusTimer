using System.Text;

namespace FocusTimer.Core;

/// <summary>CSV mínimo según RFC 4180 (comillas, comas y saltos de línea dentro de campos).</summary>
public static class Csv
{
    public static string Escape(string value)
    {
        value ??= "";
        bool needsQuotes = value.Length > 0 &&
            (value.IndexOfAny([',', '"', '\r', '\n']) >= 0 || char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]));
        return needsQuotes ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    public static string FormatRow(IEnumerable<string> fields) => string.Join(",", fields.Select(Escape));

    /// <summary>
    /// Lee UNA línea física. Devuelve false si quedó una comilla sin cerrar (fila cortada a medias),
    /// así una fila dañada no arrastra a las siguientes.
    /// </summary>
    public static bool TryParseLine(string line, out List<string> fields)
    {
        fields = [];
        var field = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (inQuotes)
            {
                if (ch != '"') field.Append(ch);
                else if (i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i++; }
                else inQuotes = false;
            }
            else if (ch == '"' && field.Length == 0) inQuotes = true;
            else if (ch == ',') { fields.Add(field.ToString()); field.Clear(); }
            else field.Append(ch);
        }
        fields.Add(field.ToString());
        return !inQuotes;
    }

    /// <summary>Lee todas las filas. Tolera CRLF/LF y una última línea sin salto.</summary>
    public static IEnumerable<List<string>> Parse(TextReader reader)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false, any = false;
        int c;
        while ((c = reader.Read()) != -1)
        {
            char ch = (char)c;
            any = true;
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"') { reader.Read(); field.Append('"'); }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }
            switch (ch)
            {
                case '"':
                    // Solo abre comillas al inicio del campo; una comilla suelta en medio es texto.
                    if (field.Length == 0) inQuotes = true; else field.Append(ch);
                    break;
                case ',': row.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n':
                    row.Add(field.ToString()); field.Clear();
                    yield return row;
                    row = []; any = false;
                    break;
                default: field.Append(ch); break;
            }
        }
        if (any)
        {
            row.Add(field.ToString());
            yield return row;
        }
    }
}
