using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Loader;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace TashkentSpire2.Launcher;

[ModInitializer(nameof(Initialize))]
public static class Bootstrap
{
    private const string ModId = "TashkentSpire2";
    private const string ImplementationName = ModId + ".Impl";

    public static void Initialize()
    {
        var version = ReleaseInfoManager.Instance.SemVer;
        var launcher = typeof(Bootstrap).Assembly;
        Assembly implementation = version switch
        {
            { Major: 0, Minor: 111 } => LoadLegacyImplementation(launcher),
            { Major: 0, Minor: 115 } => ModManager.Mods
                .Where(mod => mod.manifest?.id == ModId)
                .SelectMany(mod => mod.assemblies)
                .SingleOrDefault(assembly => assembly.GetName().Name == ImplementationName)
                ?? throw new InvalidOperationException($"[{ModId}] The game did not load the extra_dlls implementation."),
            _ => throw new NotSupportedException($"[{ModId}] Unsupported game version: {version?.ToString() ?? "unknown"}.")
        };
        var identity = implementation.GetName();
        if (identity.Name != ImplementationName || identity.Version != launcher.GetName().Version)
            throw new InvalidOperationException($"[{ModId}] Mismatched implementation {identity} for {launcher.FullName}.");

        var entry = implementation.GetType($"{ModId}.{ModId}Code.MainFile", throwOnError: true)!
            .GetMethod("Initialize", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
        if (entry == null || entry.ReturnType != typeof(void))
            throw new MissingMethodException(implementation.FullName, "static void MainFile.Initialize()");
        if (version.Minor == 111)
            ModManager.AssociateAssemblyWithMod(ModId, implementation);
        Log.Info($"[{ModId}] Game {version}, initializing {Path.GetFileName(implementation.Location)}.");
        try
        {
            entry.Invoke(null, null);
        }
        catch (TargetInvocationException exception) when (exception.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
        }
    }

    private static Assembly LoadLegacyImplementation(Assembly launcher)
    {
        // 0.111 has no extra_dlls. Only this version needs the fixed companion DLL.
        string path = Path.Combine(Path.GetDirectoryName(launcher.Location)!, ModId + ".111.dll");
        var context = AssemblyLoadContext.GetLoadContext(launcher)!;
        return context.LoadFromAssemblyPath(path);
    }
}
