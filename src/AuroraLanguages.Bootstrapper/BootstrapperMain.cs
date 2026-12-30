using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace GodotPlugins.Game
{
    internal static unsafe class Main
    {
        [UnmanagedCallersOnly(EntryPoint = "godotsharp_game_main_init")]
        private static byte InitializeFromGameProject(
            nint godotDllHandle,
            nint outManagedCallbacks,
            nint unmanagedCallbacks,
            int unmanagedCallbacksSize)
        {
            try
            {
                AuroraLanguages.Bootstrapper.BootLog.Write("godotsharp_game_main_init entered.");

                string baseDir = AppContext.BaseDirectory;
                string melvorDllPath = Path.Combine(baseDir, "GamesByMalcs.Melvor2.dll");
                Assembly melvorAsm = File.Exists(melvorDllPath)
                    ? AssemblyLoadContext.GetLoadContext(typeof(Main).Assembly)!.LoadFromAssemblyPath(melvorDllPath)
                    : typeof(GamesByMalcs.Melvor2.Main).Assembly;

                Type? vanillaEntryType = melvorAsm.GetType("GodotPlugins.Game.Main", throwOnError: true);
                MethodInfo? vanillaInit = vanillaEntryType?.GetMethod(
                    "InitializeFromGameProject",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

                if (vanillaInit == null)
                {
                    AuroraLanguages.Bootstrapper.BootLog.Write("ERROR: Could not locate vanilla InitializeFromGameProject.");
                    return 0;
                }

                RuntimeHelpers.PrepareMethod(vanillaInit.MethodHandle);
                nint fnPtr = vanillaInit.MethodHandle.GetFunctionPointer();
                var initDelegate = (delegate* unmanaged<nint, nint, nint, int, byte>)fnPtr;
                byte result = initDelegate(godotDllHandle, outManagedCallbacks, unmanagedCallbacks, unmanagedCallbacksSize);

                AuroraLanguages.Bootstrapper.BootLog.Write($"Vanilla InitializeFromGameProject returned {result}.");

                if (result != 0)
                {
                    AuroraLanguages.Bootstrapper.ModDirectoryLoader.LoadAllMods(baseDir);
                }

                return result;
            }
            catch (Exception ex)
            {
                AuroraLanguages.Bootstrapper.BootLog.Write($"FATAL bootstrap exception: {ex}");
                Console.Error.WriteLine($"[AuroraBootstrapper] Fatal bootstrap exception: {ex}");
                return 0;
            }
        }
    }
}

namespace AuroraLanguages.Bootstrapper
{
    internal static class BootLog
    {
        public static void Write(string message) => Console.WriteLine($"[AuroraLanguages] {message}");
    }

    internal static class ModDirectoryLoader
    {
        // Resolve the plug-in in the game context, also when Godot hosts a collectible project.
        private static readonly AssemblyLoadContext Context =
            AssemblyLoadContext.GetLoadContext(typeof(ModDirectoryLoader).Assembly)!;
        private static bool s_loaded;

        public static void LoadAllMods(string managedDir)
        {
            if (s_loaded)
            {
                return;
            }
            s_loaded = true;

            try
            {
                List<string> activeModDirs = DiscoverExistingModDirectories(managedDir);
                if (activeModDirs.Count == 0)
                {
                    BootLog.Write($"No mods directory found relative to '{managedDir}'.");
                    return;
                }

                Context.Resolving += (_, args) =>
                {
                    string shortName = args.Name ?? string.Empty;
                    if (string.IsNullOrEmpty(shortName))
                    {
                        return null;
                    }

                    string managedCandidate = Path.Combine(managedDir, shortName + ".dll");
                    if (File.Exists(managedCandidate))
                    {
                        return Context.LoadFromAssemblyPath(managedCandidate);
                    }

                    foreach (string modsDir in activeModDirs)
                    {
                        foreach (string dll in Directory.GetFiles(modsDir, shortName + ".dll", SearchOption.AllDirectories))
                        {
                            return Context.LoadFromAssemblyPath(dll);
                        }
                    }
                    return null;
                };

                var loadedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string modsDir in activeModDirs)
                {
                    foreach (string dllPath in Directory.GetFiles(modsDir, "*.dll", SearchOption.AllDirectories))
                    {
                        string fileName = Path.GetFileName(dllPath);
                        if (fileName.EndsWith(".MMLAdapter.dll", StringComparison.OrdinalIgnoreCase) ||
                            !loadedFileNames.Add(fileName))
                        {
                            continue;
                        }

                        TryActivateModAssembly(dllPath);
                    }
                }
            }
            catch (Exception ex)
            {
                BootLog.Write($"Mod scan error: {ex}");
            }
        }

        private static List<string> DiscoverExistingModDirectories(string managedDir)
        {
            var candidates = new List<string>();
            string norm = managedDir.Replace('\\', '/').TrimEnd('/');
            int slash = norm.LastIndexOf('/');
            if (slash > 0)
            {
                string parent1 = norm[..slash];
                candidates.Add(Path.Combine(parent1, "mods"));

                int appIdx = parent1.LastIndexOf(".app/Contents", StringComparison.OrdinalIgnoreCase);
                if (appIdx > 0)
                {
                    string appDir = parent1[..(appIdx + 4)];
                    int outerSlash = appDir.LastIndexOf('/');
                    if (outerSlash > 0)
                    {
                        candidates.Add(Path.Combine(appDir[..outerSlash], "mods"));
                    }
                    candidates.Add(Path.Combine(appDir, "Contents", "MacOS", "mods"));
                    candidates.Add(Path.Combine(appDir, "Contents", "Resources", "mods"));
                }
            }

            var existing = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in candidates)
            {
                string full = Path.GetFullPath(dir);
                if (Directory.Exists(full) && seen.Add(full))
                {
                    existing.Add(full);
                }
            }
            return existing;
        }

        private static void TryActivateModAssembly(string dllPath)
        {
            try
            {
                BootLog.Write($"Loading mod assembly: {dllPath}");
                Assembly asm = Context.LoadFromAssemblyPath(dllPath);
                foreach (Type type in asm.GetExportedTypes())
                {
                    if (type.IsAbstract || type.IsInterface)
                    {
                        continue;
                    }
                    MethodInfo? zeroArgInit = type.GetMethod("OnStandaloneLoad", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
                    if (zeroArgInit != null)
                    {
                        zeroArgInit.Invoke(null, null);
                    }
                }
            }
            catch (Exception ex)
            {
                BootLog.Write($"Skipping mod '{dllPath}': {ex}");
            }
        }
    }
}
