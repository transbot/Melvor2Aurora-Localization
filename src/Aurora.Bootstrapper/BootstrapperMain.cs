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
                Aurora.Bootstrapper.BootLog.Write("godotsharp_game_main_init entered.");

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
                    Aurora.Bootstrapper.BootLog.Write("ERROR: Could not locate vanilla InitializeFromGameProject.");
                    return 0;
                }

                RuntimeHelpers.PrepareMethod(vanillaInit.MethodHandle);
                nint fnPtr = vanillaInit.MethodHandle.GetFunctionPointer();
                var initDelegate = (delegate* unmanaged<nint, nint, nint, int, byte>)fnPtr;
                byte result = initDelegate(godotDllHandle, outManagedCallbacks, unmanagedCallbacks, unmanagedCallbacksSize);

                Aurora.Bootstrapper.BootLog.Write($"Vanilla InitializeFromGameProject returned {result}.");

                if (result != 0)
                {
                    _ = Aurora.Bootstrapper.Startup.ScheduleAsync(baseDir);
                }

                return result;
            }
            catch (Exception ex)
            {
                Aurora.Bootstrapper.BootLog.Write($"FATAL bootstrap exception: {ex}");
                Console.Error.WriteLine($"[AuroraBootstrapper] Fatal bootstrap exception: {ex}");
                return 0;
            }
        }
    }
}

namespace Aurora.Bootstrapper
{
    internal static class Startup
    {
        public static async System.Threading.Tasks.Task ScheduleAsync(string directory)
        {
            // Godot 4.8 creates its dispatcher after InitializeFromGameProject returns.
            // Read only managed state until it can queue work for the engine thread.
            try
            {
                for (int attempt = 0; attempt < 600; attempt++)
                {
                    await System.Threading.Tasks.Task.Delay(10).ConfigureAwait(false);
                    Godot.GodotSynchronizationContext dispatcher;
                    try { dispatcher = Godot.Dispatcher.SynchronizationContext; }
                    catch (NullReferenceException) { continue; } // Scheduler not initialized yet.
                    if (dispatcher == null) continue;
                    dispatcher.Post(_ => ModDirectoryLoader.LoadAllMods(directory), null);
                    return;
                }
                BootLog.Write("Godot dispatcher did not start.");
            }
            catch (Exception error)
            {
                BootLog.Write($"Cannot schedule Aurora modules: {error}");
            }
        }
    }

    internal static class BootLog
    {
        public static void Write(string message) => Console.WriteLine($"[Aurora] {message}");
    }

    internal static class ModDirectoryLoader
    {
        private static readonly AssemblyLoadContext Context =
            AssemblyLoadContext.GetLoadContext(typeof(ModDirectoryLoader).Assembly)!;
        private static int started;

        public static void LoadAllMods(string managedDir)
        {
            if (System.Threading.Interlocked.Exchange(ref started, 1) != 0) return;
            try
            {
                var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(managedDir));
                if (parent == null) return;
                string mods = Path.Combine(parent.FullName, "mods");
                string registry = Path.Combine(mods, "aurora-v1.txt");
                if (!File.Exists(registry) || Linked(mods) || Linked(registry)) return;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadLines(registry))
                {
                    var row = line.Split('=');
                    if (row.Length != 2 || !System.Text.RegularExpressions.Regex.IsMatch(
                            row[0], @"\AAurora[A-Za-z0-9]{1,48}\z") || !seen.Add(row[0])) continue;
                    try { Activate(mods, row[0], row[1]); }
                    catch (Exception error) { BootLog.Write($"Skipping module {row[0]}: {error.Message}"); }
                }
            }
            catch (Exception error)
            {
                BootLog.Write($"Cannot read Aurora registry: {error.Message}");
            }
        }

        private static bool Linked(string path) =>
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        private static void Activate(string mods, string id, string expected)
        {
            string folder = Path.Combine(mods, id);
            string name = id + ".Core";
            string file = Path.Combine(folder, name + ".dll");
            if (Linked(folder) || Linked(file)) throw new IOException("Linked path");
            using var input = File.OpenRead(file);
            string digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input));
            if (!digest.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Module differs from installed copy");
            if (AssemblyName.GetAssemblyName(file).Name != name)
                throw new InvalidDataException("Assembly identity mismatch");
            var assembly = Context.LoadFromAssemblyPath(file);
            var entry = assembly.GetType(name + ".Entry", throwOnError: true)!;
            var method = entry.GetMethod("OnStandaloneLoad", BindingFlags.Public | BindingFlags.Static |
                BindingFlags.DeclaredOnly, Type.EmptyTypes);
            if (method == null || method.ReturnType != typeof(void))
                throw new MissingMethodException(entry.FullName, "OnStandaloneLoad");
            method.Invoke(null, null);
            BootLog.Write($"Started {id}");
        }
    }
}
