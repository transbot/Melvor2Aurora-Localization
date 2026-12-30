using System.Collections.Generic;
using System.IO;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>Apply only exact message/context pairs. A dash preserves the game's translation.</summary>
internal static class ChineseCorrections
{
    internal static IEnumerable<(string Context, string Key, string Value)> Read(bool traditional)
    {
        foreach (var cells in NativeSheet.Read("Aurora.Chinese.tsv", "context\tmsgid\tzh_CN\tzh_TW", 2))
        {
            if (cells[0] is not ("default" or "PluralName"))
                throw new InvalidDataException($"Unknown Chinese context {cells[0]}");
            string message = cells[traditional ? 3 : 2];
            if (message != "-") yield return (cells[0] == "default" ? "" : cells[0], cells[1], message);
        }
    }

    internal static void Install(Translation resource, bool traditional)
    {
        foreach (var (context, key, message) in Read(traditional))
        {
            // The item may share a name with a dungeon or a combat passive.
            // Similarly, a Clear button must never replace the weather entry.
            if (context == "PluralName")
                resource.AddPluralMessage(key, new[] { message }, context);
            else
                resource.AddMessage(key, message);
        }
    }
}
