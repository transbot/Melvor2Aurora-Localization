using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AuroraLanguages.Core;

/// <summary>Read stock-language errata. A literal backslash-n must stay distinct from a line break.</summary>
internal static class NativeSheet
{
    private static string Decode(string cell) =>
        Regex.Replace(cell, @"\\([\\n])", static m => m.Groups[1].Value == "n" ? "\n" : "\\");

    internal static IEnumerable<string[]> Read(string resource, string header, int keyCount)
    {
        using var source = typeof(NativeSheet).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"Missing {resource}");
        using var table = new StreamReader(source, new UTF8Encoding(false, true));
        if (table.ReadLine() != header)
            throw new InvalidDataException($"Unexpected columns in {resource}");
        int count = header.Split('\t').Length;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int line = 1;
        while (table.ReadLine() is { } row)
        {
            ++line;
            var fields = row.Split('\t');
            if (fields.Length != count || Array.Exists(fields, string.IsNullOrWhiteSpace) ||
                !seen.Add(string.Join("\t", fields, 0, keyCount)))
                throw new InvalidDataException($"Invalid translation row {line} in {resource}");
            yield return Array.ConvertAll(fields, Decode);
        }
    }

    internal static readonly Lazy<IReadOnlyDictionary<string, string>> English = new(() =>
        Read("Aurora.English.tsv", "msgid\ten_GB", 1).ToDictionary(t => t[0], t => t[1], StringComparer.Ordinal));
}
