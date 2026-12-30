using System;
using System.Reflection;

namespace Aurora.Shared;

/// <summary>Shared by value across package assemblies. Only call on the engine thread.</summary>
internal sealed class LocalizationOwner : IDisposable
{
    private readonly string key;
    private readonly Tuple<string, Action> claim;

    private LocalizationOwner(string key, string role, Action stop)
    {
        this.key = key;
        claim = Tuple.Create(role, stop);
        AppDomain.CurrentDomain.SetData(key, claim);
    }

    internal static LocalizationOwner? Claim(ulong tree, Assembly module, Action stop)
    {
        string? role = null;
        foreach (var item in module.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (item.Key != "Aurora.Localization") continue;
            if (role != null) return null;
            role = item.Value;
        }
        return Claim(tree, module.GetName().Name, role, stop);
    }

    internal static LocalizationOwner? Claim(ulong tree, string? name, string? role, Action stop)
    {
        if ((name, role) is not (("AuroraLanguages.Core", "standalone-v1") or
                                 ("AuroraSuite.Core", "suite-v1"))) return null;
        string key = "Aurora.Localization.v1." + tree;
        var domain = AppDomain.CurrentDomain;
        object? previous = domain.GetData(key);
        if (previous != null)
        {
            if (role != "suite-v1" || previous is not Tuple<string,Action> owner ||
                owner.Item1 != "standalone-v1") return null;
            owner.Item2();
            var current = domain.GetData(key);
            if (current != null && !ReferenceEquals(current, previous)) return null;
        }
        return new LocalizationOwner(key, role, stop);
    }

    public void Dispose()
    {
        var domain = AppDomain.CurrentDomain;
        if (ReferenceEquals(domain.GetData(key), claim)) domain.SetData(key, null);
    }
}
