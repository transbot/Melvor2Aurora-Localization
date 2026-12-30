using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AuroraLanguages.Core;

/// <summary>One UTF-8 row per interface or scene key, one column per supported locale.</summary>
internal static class InterfaceSheet
{
    internal static readonly FrozenDictionary<string, FrozenDictionary<string, string>> Languages = Load();

    private static FrozenDictionary<string, FrozenDictionary<string, string>> Load()
    {
        using var source = typeof(InterfaceSheet).Assembly.GetManifestResourceStream("Aurora.Interface.tsv")
            ?? throw new InvalidDataException("Missing Aurora.Interface.tsv");
        using var reader = new StreamReader(source, new UTF8Encoding(false, true));
        var header = reader.ReadLine()?.Split('\t') ?? Array.Empty<string>();
        if (!header.SequenceEqual(Language.All.Select(language => language.Code).Prepend("key")))
            throw new InvalidDataException("Unexpected interface language columns");

        var columns = Language.All.Select(_ => new Dictionary<string, string>(StringComparer.Ordinal)).ToArray();
        int line = 1;
        while (reader.ReadLine() is { } row)
        {
            ++line;
            var cells = row.Split('\t');
            if (cells.Length != header.Length || cells.Any(string.IsNullOrWhiteSpace) || columns[0].ContainsKey(cells[0]))
                throw new InvalidDataException($"Invalid interface row {line}");
            for (int i = 0; i < columns.Length; i++)
                columns[i].Add(cells[0], cells[i + 1]);
        }

        if (!columns[0].ContainsKey("language.self") ||
            columns.Select(c => c["language.self"]).Distinct(StringComparer.Ordinal).Count() != columns.Length)
            throw new InvalidDataException("Missing or ambiguous language names");
        return header.Skip(1).Zip(columns).ToFrozenDictionary(
            pair => pair.First, pair => pair.Second.ToFrozenDictionary(StringComparer.Ordinal), StringComparer.OrdinalIgnoreCase);
    }
}
