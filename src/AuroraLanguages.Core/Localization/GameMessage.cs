using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AuroraLanguages.Core;

/// <summary>
/// Match only exact (context, singular, plural) triples from the installed game's own
/// gettext catalogue. A renamed or newly added message keeps the native fallback.
/// </summary>
internal sealed record GameMessage(string Id, string Context, string Singular, string? Plural)
{
    internal static List<GameMessage> Parse(string source)
    {
        var messages = new List<GameMessage>();
        using var input = new StringReader(source);
        string context = "", singular = "";
        string? plural = null, field = null;
        void Finish()
        {
            if (singular.Length > 0)
            {
                var bytes = Encoding.UTF8.GetBytes(string.Concat(context, "\0", singular, "\0", plural));
                string id = Convert.ToHexString(SHA256.HashData(bytes).AsSpan(0, 16));
                messages.Add(new GameMessage(id, context, singular, plural));
            }
            field = plural = null;
            context = singular = "";
        }

        while (input.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length == 0) { Finish(); continue; }
            if (line[0] == '#') continue;
            if (line[0] != '"')
            {
                int end = line.IndexOf(' ');
                field = end > 0 ? line[..end] : null;
                if (field is not ("msgid" or "msgctxt" or "msgid_plural")) field = null;
                if (field == null) continue;
                line = line[(end + 1)..].TrimStart();
            }
            if (field == null) continue;
            string fragment = JsonSerializer.Deserialize<string>(line) ?? "";
            switch (field)
            {
                case "msgctxt": context += fragment; break;
                case "msgid": singular += fragment; break;
                case "msgid_plural": plural = (plural ?? "") + fragment; break;
            }
        }
        Finish();
        return messages;
    }

    internal static string CreateCatalogue(Language language, IReadOnlyList<GameMessage> source,
        Dictionary<string, string[]> translations, out int count)
    {
        var output = new StringBuilder(source.Count * 130);
        output.Append("msgid \"\"\nmsgstr \"\"\n")
            .Append("\"Language: ").Append(language.Code).Append("\\n\"\n")
            .Append("\"Content-Type: text/plain; charset=UTF-8\\n\"\n")
            .Append("\"Plural-Forms: nplurals=").Append(language.PluralCount)
            .Append("; plural=").Append(language.PluralRule).Append(";\\n\"\n\n");
        count = 0;
        foreach (var entry in source)
        {
            if (!translations.TryGetValue(entry.Id, out var forms) ||
                forms.Length != (entry.Plural == null ? 1 : language.PluralCount) ||
                Array.Exists(forms, string.IsNullOrEmpty)) continue;

            if (entry.Context.Length > 0) WriteField("msgctxt", entry.Context);
            WriteField("msgid", entry.Singular);
            if (entry.Plural == null) WriteField("msgstr", forms[0]);
            else
            {
                WriteField("msgid_plural", entry.Plural);
                for (int i = 0; i < forms.Length; i++) WriteField($"msgstr[{i}]", forms[i]);
            }
            output.Append('\n');
            count++;
        }
        return output.ToString();

        void WriteField(string field, string value)
        {
            output.Append(field).Append(" \"")
                .Append(value.Replace("\\", "\\\\").Replace("\"", "\\\"")
                    .Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t"))
                .Append("\"\n");
        }
    }
}
