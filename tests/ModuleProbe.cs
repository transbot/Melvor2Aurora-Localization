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
        if (args.Length == 0) { OwnershipTests.Run(); return; }
        var context = new AssemblyLoadContext("isolated", isCollectible:true);
        string managed = Path.GetFullPath(args[0]);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(managed, "Aurora.Bootstrapper.dll"));
        var paths = assembly.GetType("Aurora.Bootstrapper.ModDirectoryLoader",true)!
            .GetMethod("ModulesPath",BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException("ModulesPath");
        string sample = Path.Combine(managed, "Example");
        foreach (string dir in new[] {Path.Combine(sample, "data_Game"),
                 Path.Combine(sample, "Example.app","Contents","Resources","data_Game")})
            if (!Equals(paths.Invoke(null, new object[]{dir}), Path.Combine(sample,"mods")))
                throw new InvalidDataException("Incorrect package root");
        if (args.Length == 2)
        {
            string files = Path.GetFullPath(args[1]);
            context.Resolving += (_, id) =>
            {
                string candidate = Path.Combine(files, id.Name + ".dll");
                return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
            };
            var game = context.LoadFromAssemblyPath(Path.Combine(files,"GamesByMalcs.Melvor2.dll"));
            var resolve = assembly.GetType("GodotPlugins.Game.Main", true)!
                .GetMethod("FindGameEntry", BindingFlags.NonPublic | BindingFlags.Static)!;
            if (resolve.Invoke(null, new object[] { game.GetType("GodotPlugins.Game.Main", true)! }) == null ||
                resolve.Invoke(null, new object[] { typeof(Entry) }) != null)
                throw new InvalidDataException("Unexpected game entry signature");
            Console.WriteLine("PASS game entry signature");
            return;
        }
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
