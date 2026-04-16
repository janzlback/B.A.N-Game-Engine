using System.Numerics;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using BANEngine.Core;
using BANEngine.Scene;

namespace BANEngine.Scripting;

// ─── Base class for user scripts (like Unity's MonoBehaviour) ─────
public abstract class BanBehaviour
{
    public Entity Entity { get; internal set; }
    public TransformComponent Transform => Entity?.Transform;
    public string Name => Entity?.Name ?? "Unknown";

    public virtual void Start() { }
    public virtual void Update() { }
    public virtual void LateUpdate() { }
    public virtual void OnDestroy() { }
    public virtual void OnEnable() { }
    public virtual void OnDisable() { }
    public virtual void OnCollisionEnter(Entity other) { }
    public virtual void OnTriggerEnter(Entity other) { }
}

// ─── Static helpers available in scripts ──────────────────────────
public static class BanInput
{
    private static readonly HashSet<int> _keysDown = new();

    public static bool GetKey(int keyCode) => _keysDown.Contains(keyCode);
    public static bool GetKeyDown(int keyCode) => _keysDown.Contains(keyCode); // Simplified

    internal static void SetKeyState(int keyCode, bool down)
    {
        if (down) _keysDown.Add(keyCode);
        else _keysDown.Remove(keyCode);
    }

    internal static void Clear() => _keysDown.Clear();
}

public static class BanDebug
{
    public static void Log(string message) => Logger.Info($"[Script] {message}");
    public static void LogWarning(string message) => Logger.Warn($"[Script] {message}");
    public static void LogError(string message) => Logger.Error($"[Script] {message}");
}

// ─── Script Engine (Roslyn-based C# compiler) ────────────────────
public class ScriptEngine
{
    private readonly List<BanBehaviour> _activeScripts = new();
    private readonly Dictionary<string, Assembly> _compiledAssemblies = new();
    private readonly List<MetadataReference> _baseReferences;

    public IReadOnlyList<BanBehaviour> ActiveScripts => _activeScripts;

    public ScriptEngine()
    {
        // Collect necessary assembly references for script compilation
        _baseReferences = new List<MetadataReference>();

        // Core .NET assemblies
        var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?.Split(Path.PathSeparator);
        if (trustedAssemblies != null)
        {
            foreach (var asm in trustedAssemblies)
            {
                try
                {
                    _baseReferences.Add(MetadataReference.CreateFromFile(asm));
                }
                catch { /* Skip inaccessible assemblies */ }
            }
        }

        Logger.Success("Script engine initialized (Roslyn C# compiler)");
    }

    /// <summary>
    /// Compile a C# script file and return the types that inherit from BanBehaviour.
    /// </summary>
    public List<Type> CompileScript(string filePath)
    {
        Logger.Info($"Compiling script: {Path.GetFileName(filePath)}");

        try
        {
            string code = File.ReadAllText(filePath);
            return CompileCode(code, Path.GetFileNameWithoutExtension(filePath));
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to read script: {ex.Message}");
            return new List<Type>();
        }
    }

    public List<Type> CompileCode(string code, string assemblyName = "UserScript")
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(code);

        var compilation = CSharpCompilation.Create(
            assemblyName + "_" + Guid.NewGuid().ToString("N")[..8],
            new[] { syntaxTree },
            _baseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithOptimizationLevel(OptimizationLevel.Debug)
        );

        using var ms = new MemoryStream();
        var result = compilation.Emit(ms);

        if (!result.Success)
        {
            foreach (var diag in result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
            {
                Logger.Error($"  Compile error: {diag.GetMessage()}");
            }
            return new List<Type>();
        }

        ms.Seek(0, SeekOrigin.Begin);
        var assembly = Assembly.Load(ms.ToArray());
        _compiledAssemblies[assemblyName] = assembly;

        // Find all BanBehaviour subclasses
        var behaviourTypes = assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(BanBehaviour)) && !t.IsAbstract)
            .ToList();

        Logger.Success($"Compiled: {assemblyName} ({behaviourTypes.Count} behaviours found)");
        return behaviourTypes;
    }

    /// <summary>
    /// Instantiate a behaviour and attach it to an entity.
    /// </summary>
    public BanBehaviour InstantiateBehaviour(Type behaviourType, Entity entity)
    {
        var instance = (BanBehaviour)Activator.CreateInstance(behaviourType);
        instance.Entity = entity;
        _activeScripts.Add(instance);
        return instance;
    }

    /// <summary>
    /// Call Start() on all active scripts.
    /// </summary>
    public void StartAll()
    {
        foreach (var script in _activeScripts)
        {
            try { script.Start(); }
            catch (Exception ex) { Logger.Error($"Script Start error: {ex.Message}"); }
        }
    }

    /// <summary>
    /// Call Update() on all active scripts.
    /// </summary>
    public void UpdateAll()
    {
        foreach (var script in _activeScripts.ToList())
        {
            try { script.Update(); }
            catch (Exception ex) { Logger.Error($"Script Update error: {ex.Message}"); }
        }
    }

    /// <summary>
    /// Get serializable fields from a behaviour type (public fields or [SerializeField]).
    /// </summary>
    public static Dictionary<string, (Type Type, object Value)> GetScriptFields(Type behaviourType)
    {
        var fields = new Dictionary<string, (Type, object)>();
        var instance = Activator.CreateInstance(behaviourType);

        foreach (var field in behaviourType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.FieldType == typeof(float) || field.FieldType == typeof(int) ||
                field.FieldType == typeof(string) || field.FieldType == typeof(bool) ||
                field.FieldType == typeof(Vector3) || field.FieldType == typeof(Vector2))
            {
                fields[field.Name] = (field.FieldType, field.GetValue(instance));
            }
        }

        return fields;
    }

    public void StopAll()
    {
        foreach (var script in _activeScripts)
        {
            try { script.OnDestroy(); }
            catch { }
        }
        _activeScripts.Clear();
    }

    /// <summary>
    /// Compile all .cs files in a directory.
    /// </summary>
    public void CompileAllInDirectory(string directory)
    {
        if (!Directory.Exists(directory)) return;

        foreach (var file in Directory.GetFiles(directory, "*.cs"))
        {
            CompileScript(file);
        }
    }
}
