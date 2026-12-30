using AuroraLanguages.Core;
using MelvorModLoader;

namespace AuroraLanguages.MMLAdapter;

public sealed class LanguagesMod : IMod
{
    public void OnLoad(ModContext ctx)
    {
        Entry.Initialize(msg => ctx.Log(msg));
    }
}
