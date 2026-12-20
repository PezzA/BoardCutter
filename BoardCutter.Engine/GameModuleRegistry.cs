using System.Reflection;
using System.Runtime.Loader;

using BoardCutter.Games.Abstractions;

namespace BoardCutter.Engine;

/// <summary>The installed game modules, by tag.</summary>
public sealed class GameModuleRegistry
{
    private readonly Dictionary<string, IGameModule> _modules;

    public GameModuleRegistry(IEnumerable<IGameModule> modules)
    {
        _modules = new Dictionary<string, IGameModule>(StringComparer.Ordinal);

        foreach (var module in modules)
        {
            if (!_modules.TryAdd(module.Info.Tag, module))
            {
                throw new InvalidOperationException(
                    $"Duplicate game tag '{module.Info.Tag}': {_modules[module.Info.Tag].GetType().FullName} and {module.GetType().FullName}");
            }
        }
    }

    public IReadOnlyCollection<IGameModule> Modules => _modules.Values;

    public IReadOnlyList<GameInfo> GameTypes => _modules.Values.Select(m => m.Info).OrderBy(i => i.DisplayName).ToList();

    public bool TryGet(string tag, out IGameModule module) => _modules.TryGetValue(tag, out module!);
}

/// <summary>Finds <see cref="IGameModule"/> implementations in game assemblies.</summary>
public static class GameModuleDiscovery
{
    /// <summary>
    /// True for <c>BoardCutter.Games.*.dll</c>, excluding the contract, test-support and test assemblies.
    /// </summary>
    public static bool IsGameAssemblyFile(string fileName)
    {
        var name = Path.GetFileName(fileName);
        return name.StartsWith("BoardCutter.Games.", StringComparison.Ordinal)
               && name.EndsWith(".dll", StringComparison.Ordinal)
               && name is not "BoardCutter.Games.Abstractions.dll" and not "BoardCutter.Games.Testing.dll"
               && !name.EndsWith(".Tests.dll", StringComparison.Ordinal);
    }

    /// <summary>Load the game assemblies in <paramref name="directory"/> and create their modules.</summary>
    public static IReadOnlyList<IGameModule> Discover(string directory)
    {
        var assemblies = Directory.EnumerateFiles(directory, "BoardCutter.Games.*.dll")
            .Where(IsGameAssemblyFile)
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => AssemblyLoadContext.Default.LoadFromAssemblyName(AssemblyName.GetAssemblyName(f)));

        return Discover(assemblies);
    }

    /// <summary>Create every public, concrete <see cref="IGameModule"/> with a parameterless constructor.</summary>
    public static IReadOnlyList<IGameModule> Discover(IEnumerable<Assembly> assemblies) =>
        assemblies
            .SelectMany(a => a.GetExportedTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(IGameModule).IsAssignableFrom(t)
                        && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (IGameModule)Activator.CreateInstance(t)!)
            .ToList();
}
