using System.Numerics;

namespace BANEngine.Rendering;

public class Material
{
    public Vector4 AlbedoColor { get; set; } = new(0.8f, 0.8f, 0.8f, 1.0f);
    public Texture AlbedoTexture { get; set; }
    public float Metallic { get; set; } = 0.0f;
    public float Roughness { get; set; } = 0.5f;
    public float AmbientOcclusion { get; set; } = 1.0f;
    public Vector2 Tiling { get; set; } = Vector2.One;
    public Vector2 Offset { get; set; } = Vector2.Zero;

    public void Apply(Shader shader)
    {
        shader.SetVec4("uAlbedoColor", AlbedoColor);
        shader.SetFloat("uMetallic", Metallic);
        shader.SetFloat("uRoughness", Roughness);
        shader.SetFloat("uAO", AmbientOcclusion);
        shader.SetVec2("uTiling", Tiling);
        shader.SetVec2("uOffset", Offset);

        if (AlbedoTexture != null)
        {
            shader.SetInt("uHasTexture", 1);
            AlbedoTexture.Bind(Silk.NET.OpenGL.TextureUnit.Texture0);
            shader.SetInt("uAlbedoMap", 0);
        }
        else
        {
            shader.SetInt("uHasTexture", 0);
        }
    }
}

public class MaterialLibrary
{
    private readonly Dictionary<string, Material> _materials = new();

    public Material GetOrCreate(string name)
    {
        if (!_materials.TryGetValue(name, out var mat))
        {
            mat = new Material();
            _materials[name] = mat;
        }
        return mat;
    }

    public Material Default => GetOrCreate("Default");
}
