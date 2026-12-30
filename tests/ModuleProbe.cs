using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace AuroraProbe.Core;

// A second package with no game dependencies. Its only observable effect is one activation line.
public static class Entry
{
    public static void OnStandaloneLoad() => Console.WriteLine("PROBE activated");

    public static void Main(string[] args)
    {
        var context = new AssemblyLoadContext("isolated", isCollectible:true);
        string managed = Path.GetFullPath(args[0]);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(managed, "Aurora.Bootstrapper.dll"));
        var run = assembly.GetType("Aurora.Bootstrapper.ModDirectoryLoader", true)!
            .GetMethod("LoadAllMods")!;
        run.Invoke(null, new object[] { managed });
        run.Invoke(null, new object[] { managed });
    }
}

public static class UnrelatedEntry
{
    public static void OnStandaloneLoad() => throw new Exception("unexpected entry point");
}
