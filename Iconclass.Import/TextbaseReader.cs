using System;
using System.Collections.Generic;
using System.IO;

namespace Iconclass.Import;

/// <summary>
/// A record of a textbase file: field names mapped to their values.
/// </summary>
public sealed class TextbaseRecord
{
    /// <summary>
    /// The fields, in their order of appearance. Each field has one or more
    /// values.
    /// </summary>
    public Dictionary<string, List<string>> Fields { get; } =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the first value of the specified field, or null.
    /// </summary>
    /// <param name="field">The field name.</param>
    /// <returns>Value or null.</returns>
    public string? Get(string field) =>
        Fields.TryGetValue(field, out List<string>? values) &&
        values.Count > 0 ? values[0] : null;

    /// <summary>
    /// Gets all the values of the specified field.
    /// </summary>
    /// <param name="field">The field name.</param>
    /// <returns>Values, empty if none.</returns>
    public IList<string> GetAll(string field) =>
        Fields.TryGetValue(field, out List<string>? values) ? values : [];
}

/// <summary>
/// Reader for the "textbase" format used by the Iconclass data files like
/// <c>notations.txt</c> and <c>keys.txt</c>: records are separated by a line
/// with <c>$</c>; each line is <c>FIELD value</c>; a line starting with
/// <c>; </c> adds a value to the previous field; lines starting with
/// <c>#</c> are comments.
/// </summary>
public static class TextbaseReader
{
    /// <summary>
    /// Reads all the records from the specified reader.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <returns>Records.</returns>
    /// <exception cref="ArgumentNullException">reader</exception>
    public static IEnumerable<TextbaseRecord> Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        TextbaseRecord record = new();
        string? lastField = null;
        string? line;

        while ((line = reader.ReadLine()) != null)
        {
            line = line.TrimEnd('\r', ' ', '\t');
            if (line.StartsWith('#')) continue;

            if (line == "$")
            {
                if (record.Fields.Count > 0) yield return record;
                record = new TextbaseRecord();
                lastField = null;
                continue;
            }

            int i = line.IndexOf(' ');
            if (i < 1) continue;
            string field = line[..i];
            string value = line[(i + 1)..].Trim();

            if (field == ";")
            {
                if (lastField != null) record.Fields[lastField].Add(value);
                continue;
            }

            if (!record.Fields.TryGetValue(field, out List<string>? values))
            {
                values = [];
                record.Fields[field] = values;
            }
            values.Add(value);
            lastField = field;
        }

        if (record.Fields.Count > 0) yield return record;
    }

    /// <summary>
    /// Reads all the records from the specified file (UTF-8).
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>Records.</returns>
    public static IEnumerable<TextbaseRecord> ReadFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        using StreamReader reader = new(path, System.Text.Encoding.UTF8);
        foreach (TextbaseRecord record in Read(reader))
            yield return record;
    }
}
