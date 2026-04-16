using System.Numerics;
using BANEngine.Core;
using BANEngine.Rendering;

namespace BANEngine.Assets;

public class AssetManager
{
    private readonly Silk.NET.OpenGL.GL _gl;
    private readonly Renderer3D _renderer;
    private readonly ModelImporter _modelImporter;

    // Caches
    private readonly Dictionary<string, Texture> _textures = new();
    private readonly Dictionary<string, ImportedModel> _models = new();
    private readonly Dictionary<string, Material> _materials = new();

    public string ProjectPath { get; }
    public string AssetsPath => Path.Combine(ProjectPath, "assets");
    public string ModelsPath => Path.Combine(AssetsPath, "models");
    public string TexturesPath => Path.Combine(AssetsPath, "textures");
    public string ScenesPath => Path.Combine(AssetsPath, "scenes");
    public string ScriptsPath => Path.Combine(ProjectPath, "scripts");

    public AssetManager(Silk.NET.OpenGL.GL gl, Renderer3D renderer, string projectPath)
    {
        _gl = gl;
        _renderer = renderer;
        ProjectPath = projectPath;
        _modelImporter = new ModelImporter(gl, renderer);

        // Create default directories
        EnsureDirectories();
    }

    private void EnsureDirectories()
    {
        Directory.CreateDirectory(AssetsPath);
        Directory.CreateDirectory(ModelsPath);
        Directory.CreateDirectory(TexturesPath);
        Directory.CreateDirectory(ScenesPath);
        Directory.CreateDirectory(ScriptsPath);
        Logger.Info("Asset directories created");
    }

    // ── Texture Management ────────────────────────────────────────
    private Texture _errorTexture;

    private Texture GetErrorTexture()
    {
        if (_errorTexture != null) return _errorTexture;
        
        // Create a 1x1 magenta texture as fallback
        byte[] pixels = { 255, 0, 255, 255 }; // RGBA
        _errorTexture = new Texture(_gl, 1, 1, pixels);
        return _errorTexture;
    }

    public Texture LoadTexture(string path)
    {
        if (string.IsNullOrEmpty(path)) return GetErrorTexture();

        if (_textures.TryGetValue(path, out var cached))
            return cached;

        try
        {
            if (!File.Exists(path))
            {
                Logger.Warn($"Texture file not found: {path}");
                return GetErrorTexture();
            }

            var texture = new Texture(_gl, path);
            _textures[path] = texture;
            return texture;
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to load texture: {ex.Message}");
            return GetErrorTexture();
        }
    }

    // ── Model Management ──────────────────────────────────────────
    public ImportedModel LoadModel(string path)
    {
        if (_models.TryGetValue(path, out var cached))
            return cached;

        var model = _modelImporter.Import(path);
        if (model != null)
            _models[path] = model;
        return model;
    }

    // ── File Type Detection ───────────────────────────────────────
    public static bool IsModelFile(string path)
    {
        var ext = Path.GetExtension(path).ToLower();
        return ext is ".fbx" or ".obj" or ".gltf" or ".glb" or ".dae" or ".3ds" or ".blend" or ".stl";
    }

    public static bool IsTextureFile(string path)
    {
        var ext = Path.GetExtension(path).ToLower();
        return ext is ".png" or ".jpg" or ".jpeg" or ".tga" or ".bmp" or ".hdr" or ".gif";
    }

    public static bool IsScriptFile(string path)
    {
        return Path.GetExtension(path).ToLower() == ".cs";
    }

    public static bool IsSceneFile(string path)
    {
        return Path.GetExtension(path).ToLower() is ".json" or ".scene";
    }

    // ── Import Asset ──────────────────────────────────────────────
    public void ImportAsset(string sourcePath, string destFolder = null)
    {
        destFolder ??= AssetsPath;
        string destPath = Path.Combine(destFolder, Path.GetFileName(sourcePath));

        try
        {
            File.Copy(sourcePath, destPath, true);
            Logger.Success($"Imported asset: {Path.GetFileName(sourcePath)}");

            if (IsModelFile(destPath))
                LoadModel(destPath);
            else if (IsTextureFile(destPath))
                LoadTexture(destPath);
        }
        catch (Exception ex)
        {
            Logger.Error($"Import failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        foreach (var tex in _textures.Values)
            tex?.Dispose();
    }
}
