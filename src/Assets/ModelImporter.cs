using System.Numerics;
using Silk.NET.OpenGL;
using Assimp;
using BANEngine.Core;
using BANEngine.Rendering;

namespace BANEngine.Assets;

public class ModelImporter
{
    private readonly GL _gl;
    private readonly Renderer3D _renderer;

    public ModelImporter(GL gl, Renderer3D renderer)
    {
        _gl = gl;
        _renderer = renderer;
    }

    public ImportedModel Import(string filePath)
    {
        Logger.Info($"Importing model: {filePath}");

        try
        {
            var importer = new AssimpContext();
            var scene = importer.ImportFile(filePath,
                PostProcessSteps.Triangulate |
                PostProcessSteps.GenerateNormals |
                PostProcessSteps.FlipUVs |
                PostProcessSteps.CalculateTangentSpace |
                PostProcessSteps.JoinIdenticalVertices |
                PostProcessSteps.OptimizeMeshes);

            if (scene == null || scene.SceneFlags.HasFlag(SceneFlags.Incomplete) || scene.RootNode == null)
            {
                Logger.Error($"Assimp import failed: {filePath}");
                return null;
            }

            var result = new ImportedModel
            {
                Name = Path.GetFileNameWithoutExtension(filePath),
                FilePath = filePath
            };

            ProcessNode(scene.RootNode, scene, result);

            Logger.Success($"Imported model: {result.Name} ({result.Meshes.Count} meshes)");
            return result;
        }
        catch (Exception ex)
        {
            Logger.Error($"Import error: {ex.Message}");
            return null;
        }
    }

    private void ProcessNode(Node node, Assimp.Scene scene, ImportedModel result)
    {
        // Process each mesh
        for (int i = 0; i < node.MeshCount; i++)
        {
            var aiMesh = scene.Meshes[node.MeshIndices[i]];
            var mesh = ProcessMesh(aiMesh, scene);
            if (mesh != null)
            {
                uint meshId = _renderer.RegisterMesh(mesh);
                result.Meshes.Add(new ImportedMeshInfo
                {
                    Mesh = mesh,
                    MeshId = meshId,
                    Name = aiMesh.Name,
                    Color = GetMeshColor(aiMesh, scene)
                });
            }
        }

        // Process children
        for (int i = 0; i < node.ChildCount; i++)
        {
            ProcessNode(node.Children[i], scene, result);
        }
    }

    private BANEngine.Rendering.Mesh ProcessMesh(Assimp.Mesh aiMesh, Assimp.Scene scene)
    {
        var vertices = new List<Vertex>();
        var indices = new List<uint>();

        // Vertices
        for (int i = 0; i < aiMesh.VertexCount; i++)
        {
            var pos = aiMesh.Vertices[i];
            var normal = aiMesh.HasNormals ? aiMesh.Normals[i] : new Vector3D(0, 1, 0);
            var uv = aiMesh.HasTextureCoords(0) ? aiMesh.TextureCoordinateChannels[0][i] : new Vector3D(0, 0, 0);

            vertices.Add(new Vertex(
                new Vector3(pos.X, pos.Y, pos.Z),
                new Vector3(normal.X, normal.Y, normal.Z),
                new Vector2(uv.X, uv.Y)
            ));
        }

        // Indices
        for (int i = 0; i < aiMesh.FaceCount; i++)
        {
            var face = aiMesh.Faces[i];
            for (int j = 0; j < face.IndexCount; j++)
            {
                indices.Add((uint)face.Indices[j]);
            }
        }

        if (vertices.Count == 0) return null;

        return new BANEngine.Rendering.Mesh(_gl, vertices.ToArray(), indices.ToArray());
    }

    private Vector4 GetMeshColor(Assimp.Mesh aiMesh, Assimp.Scene scene)
    {
        if (aiMesh.MaterialIndex >= 0 && aiMesh.MaterialIndex < scene.MaterialCount)
        {
            var mat = scene.Materials[aiMesh.MaterialIndex];
            if (mat.HasColorDiffuse)
            {
                var c = mat.ColorDiffuse;
                return new Vector4(c.R, c.G, c.B, c.A);
            }
        }
        return new Vector4(0.7f, 0.7f, 0.7f, 1.0f);
    }
}

public class ImportedModel
{
    public string Name { get; set; }
    public string FilePath { get; set; }
    public List<ImportedMeshInfo> Meshes { get; } = new();
}

public class ImportedMeshInfo
{
    public BANEngine.Rendering.Mesh Mesh { get; set; }
    public uint MeshId { get; set; }
    public string Name { get; set; }
    public Vector4 Color { get; set; }
}
