using System.Numerics;
using Silk.NET.OpenGL;

namespace BANEngine.Rendering;

public struct Vertex
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector2 TexCoords;

    public Vertex(Vector3 pos, Vector3 normal, Vector2 uv)
    {
        Position = pos;
        Normal = normal;
        TexCoords = uv;
    }
}

public class Mesh : IDisposable
{
    private readonly GL _gl;
    public uint VAO { get; private set; }
    public uint VBO { get; private set; }
    public uint EBO { get; private set; }
    public int IndexCount { get; private set; }
    public int VertexCount { get; private set; }

    public Mesh(GL gl, Vertex[] vertices, uint[] indices)
    {
        _gl = gl;
        VertexCount = vertices.Length;
        IndexCount = indices.Length;
        Setup(vertices, indices);
    }

    private unsafe void Setup(Vertex[] vertices, uint[] indices)
    {
        VAO = _gl.GenVertexArray();
        VBO = _gl.GenBuffer();
        EBO = _gl.GenBuffer();

        _gl.BindVertexArray(VAO);

        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, VBO);
        fixed (Vertex* ptr = vertices)
        {
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(Vertex)), ptr, BufferUsageARB.StaticDraw);
        }

        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, EBO);
        fixed (uint* ptr = indices)
        {
            _gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(indices.Length * sizeof(uint)), ptr, BufferUsageARB.StaticDraw);
        }

        uint stride = (uint)sizeof(Vertex);

        // Position
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);

        // Normal
        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));

        // TexCoords
        _gl.EnableVertexAttribArray(2);
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));

        _gl.BindVertexArray(0);
    }

    public void Draw()
    {
        _gl.BindVertexArray(VAO);
        unsafe { _gl.DrawElements(Silk.NET.OpenGL.PrimitiveType.Triangles, (uint)IndexCount, DrawElementsType.UnsignedInt, null); }
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        _gl.DeleteVertexArray(VAO);
        _gl.DeleteBuffer(VBO);
        _gl.DeleteBuffer(EBO);
    }

    // ── Primitive Factories ───────────────────────────────────────

    public static Mesh CreateCube(GL gl)
    {
        var vertices = new Vertex[]
        {
            // Front face
            new(new(-0.5f, -0.5f,  0.5f), new(0, 0, 1), new(0, 0)),
            new(new( 0.5f, -0.5f,  0.5f), new(0, 0, 1), new(1, 0)),
            new(new( 0.5f,  0.5f,  0.5f), new(0, 0, 1), new(1, 1)),
            new(new(-0.5f,  0.5f,  0.5f), new(0, 0, 1), new(0, 1)),
            // Back face
            new(new( 0.5f, -0.5f, -0.5f), new(0, 0, -1), new(0, 0)),
            new(new(-0.5f, -0.5f, -0.5f), new(0, 0, -1), new(1, 0)),
            new(new(-0.5f,  0.5f, -0.5f), new(0, 0, -1), new(1, 1)),
            new(new( 0.5f,  0.5f, -0.5f), new(0, 0, -1), new(0, 1)),
            // Top face
            new(new(-0.5f,  0.5f,  0.5f), new(0, 1, 0), new(0, 0)),
            new(new( 0.5f,  0.5f,  0.5f), new(0, 1, 0), new(1, 0)),
            new(new( 0.5f,  0.5f, -0.5f), new(0, 1, 0), new(1, 1)),
            new(new(-0.5f,  0.5f, -0.5f), new(0, 1, 0), new(0, 1)),
            // Bottom face
            new(new(-0.5f, -0.5f, -0.5f), new(0, -1, 0), new(0, 0)),
            new(new( 0.5f, -0.5f, -0.5f), new(0, -1, 0), new(1, 0)),
            new(new( 0.5f, -0.5f,  0.5f), new(0, -1, 0), new(1, 1)),
            new(new(-0.5f, -0.5f,  0.5f), new(0, -1, 0), new(0, 1)),
            // Right face
            new(new( 0.5f, -0.5f,  0.5f), new(1, 0, 0), new(0, 0)),
            new(new( 0.5f, -0.5f, -0.5f), new(1, 0, 0), new(1, 0)),
            new(new( 0.5f,  0.5f, -0.5f), new(1, 0, 0), new(1, 1)),
            new(new( 0.5f,  0.5f,  0.5f), new(1, 0, 0), new(0, 1)),
            // Left face
            new(new(-0.5f, -0.5f, -0.5f), new(-1, 0, 0), new(0, 0)),
            new(new(-0.5f, -0.5f,  0.5f), new(-1, 0, 0), new(1, 0)),
            new(new(-0.5f,  0.5f,  0.5f), new(-1, 0, 0), new(1, 1)),
            new(new(-0.5f,  0.5f, -0.5f), new(-1, 0, 0), new(0, 1)),
        };

        var indices = new uint[]
        {
             0,  1,  2,  2,  3,  0, // Front
             4,  5,  6,  6,  7,  4, // Back
             8,  9, 10, 10, 11,  8, // Top
            12, 13, 14, 14, 15, 12, // Bottom
            16, 17, 18, 18, 19, 16, // Right
            20, 21, 22, 22, 23, 20, // Left
        };

        return new Mesh(gl, vertices, indices);
    }

    public static Mesh CreatePlane(GL gl)
    {
        var vertices = new Vertex[]
        {
            new(new(-0.5f, 0, -0.5f), new(0, 1, 0), new(0, 0)),
            new(new( 0.5f, 0, -0.5f), new(0, 1, 0), new(1, 0)),
            new(new( 0.5f, 0,  0.5f), new(0, 1, 0), new(1, 1)),
            new(new(-0.5f, 0,  0.5f), new(0, 1, 0), new(0, 1)),
        };

        var indices = new uint[] { 0, 1, 2, 2, 3, 0 };

        return new Mesh(gl, vertices, indices);
    }

    public static Mesh CreateSphere(GL gl, int segments = 32, int rings = 16)
    {
        var vertices = new List<Vertex>();
        var indices = new List<uint>();

        for (int y = 0; y <= rings; y++)
        {
            for (int x = 0; x <= segments; x++)
            {
                float xSeg = (float)x / segments;
                float ySeg = (float)y / rings;
                float xPos = MathF.Cos(xSeg * 2.0f * MathF.PI) * MathF.Sin(ySeg * MathF.PI);
                float yPos = MathF.Cos(ySeg * MathF.PI);
                float zPos = MathF.Sin(xSeg * 2.0f * MathF.PI) * MathF.Sin(ySeg * MathF.PI);

                var pos = new Vector3(xPos, yPos, zPos) * 0.5f;
                var normal = Vector3.Normalize(new Vector3(xPos, yPos, zPos));
                var uv = new Vector2(xSeg, ySeg);
                vertices.Add(new Vertex(pos, normal, uv));
            }
        }

        for (int y = 0; y < rings; y++)
        {
            for (int x = 0; x < segments; x++)
            {
                uint i0 = (uint)(y * (segments + 1) + x);
                uint i1 = (uint)(i0 + segments + 1);

                indices.Add(i0);
                indices.Add(i1);
                indices.Add(i0 + 1);

                indices.Add(i1);
                indices.Add(i1 + 1);
                indices.Add(i0 + 1);
            }
        }

        return new Mesh(gl, vertices.ToArray(), indices.ToArray());
    }

    public static Mesh CreateCylinder(GL gl, int segments = 32)
    {
        var vertices = new List<Vertex>();
        var indices = new List<uint>();
        float halfH = 0.5f;

        // Side
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * MathF.PI * 2;
            float x = MathF.Cos(angle) * 0.5f;
            float z = MathF.Sin(angle) * 0.5f;
            var normal = Vector3.Normalize(new Vector3(x, 0, z));
            float u = (float)i / segments;

            vertices.Add(new Vertex(new(x, -halfH, z), normal, new(u, 0)));
            vertices.Add(new Vertex(new(x, halfH, z), normal, new(u, 1)));
        }

        for (int i = 0; i < segments; i++)
        {
            uint idx = (uint)(i * 2);
            indices.Add(idx);
            indices.Add(idx + 1);
            indices.Add(idx + 2);
            indices.Add(idx + 1);
            indices.Add(idx + 3);
            indices.Add(idx + 2);
        }

        // Top cap center
        uint topCenter = (uint)vertices.Count;
        vertices.Add(new Vertex(new(0, halfH, 0), Vector3.UnitY, new(0.5f, 0.5f)));
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * MathF.PI * 2;
            float x = MathF.Cos(angle) * 0.5f;
            float z = MathF.Sin(angle) * 0.5f;
            vertices.Add(new Vertex(new(x, halfH, z), Vector3.UnitY, new(x + 0.5f, z + 0.5f)));
        }
        for (int i = 0; i < segments; i++)
        {
            indices.Add(topCenter);
            indices.Add(topCenter + (uint)i + 1);
            indices.Add(topCenter + (uint)i + 2);
        }

        // Bottom cap center
        uint botCenter = (uint)vertices.Count;
        vertices.Add(new Vertex(new(0, -halfH, 0), -Vector3.UnitY, new(0.5f, 0.5f)));
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * MathF.PI * 2;
            float x = MathF.Cos(angle) * 0.5f;
            float z = MathF.Sin(angle) * 0.5f;
            vertices.Add(new Vertex(new(x, -halfH, z), -Vector3.UnitY, new(x + 0.5f, z + 0.5f)));
        }
        for (int i = 0; i < segments; i++)
        {
            indices.Add(botCenter);
            indices.Add(botCenter + (uint)i + 2);
            indices.Add(botCenter + (uint)i + 1);
        }

        return new Mesh(gl, vertices.ToArray(), indices.ToArray());
    }

    public static Mesh CreateCone(GL gl, int segments = 32)
    {
        var vertices = new List<Vertex>();
        var indices = new List<uint>();
        float halfH = 0.5f;

        // Base center
        uint botCenter = 0;
        vertices.Add(new Vertex(new(0, -halfH, 0), -Vector3.UnitY, new(0.5f, 0.5f)));

        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * MathF.PI * 2;
            float x = MathF.Cos(angle) * 0.5f;
            float z = MathF.Sin(angle) * 0.5f;
            vertices.Add(new Vertex(new(x, -halfH, z), -Vector3.UnitY, new(x + 0.5f, z + 0.5f)));
        }

        for (int i = 0; i < segments; i++)
        {
            indices.Add(botCenter);
            indices.Add(botCenter + (uint)i + 2);
            indices.Add(botCenter + (uint)i + 1);
        }

        uint sideStart = (uint)vertices.Count;
        // Tip
        vertices.Add(new Vertex(new(0, halfH, 0), Vector3.UnitY, new(0.5f, 1f)));
        
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * MathF.PI * 2;
            float x = MathF.Cos(angle) * 0.5f;
            float z = MathF.Sin(angle) * 0.5f;
            var normal = Vector3.Normalize(new Vector3(x, 0.5f, z));
            vertices.Add(new Vertex(new(x, -halfH, z), normal, new((float)i / segments, 0)));
        }

        for (int i = 0; i < segments; i++)
        {
            indices.Add(sideStart);
            indices.Add(sideStart + (uint)i + 1);
            indices.Add(sideStart + (uint)i + 2);
        }

        return new Mesh(gl, vertices.ToArray(), indices.ToArray());
    }
}
