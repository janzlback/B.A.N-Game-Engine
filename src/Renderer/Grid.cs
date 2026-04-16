using System.Numerics;
using Silk.NET.OpenGL;

namespace BANEngine.Rendering;

public class Grid : IDisposable
{
    private readonly GL _gl;
    private uint _vao;
    private uint _vbo;
    private Shader _shader;
    private int _vertexCount;

    public Grid(GL gl)
    {
        _gl = gl;
        CreateGrid();
        CreateShader();
    }

    private void CreateGrid()
    {
        var lines = new List<float>();
        int gridSize = 50;
        float step = 1.0f;

        for (int i = -gridSize; i <= gridSize; i++)
        {
            float f = i * step;
            float r, g, b;

            if (i == 0)
            {
                // Blue Z-axis
                r = 0.3f; g = 0.3f; b = 0.9f;
            }
            else
            {
                // Grid lines
                r = 0.3f; g = 0.3f; b = 0.3f;
                if (i % 5 == 0) { r = 0.4f; g = 0.4f; b = 0.4f; }
            }

            // Line along Z (varies x)
            lines.AddRange(new[] { f, 0, -gridSize * step, r, g, b });
            lines.AddRange(new[] { f, 0, gridSize * step, r, g, b });

            if (i == 0)
            {
                // Red X-axis
                r = 0.9f; g = 0.3f; b = 0.3f;
            }
            else
            {
                r = 0.3f; g = 0.3f; b = 0.3f;
                if (i % 5 == 0) { r = 0.4f; g = 0.4f; b = 0.4f; }
            }

            // Line along X (varies z)
            lines.AddRange(new[] { -gridSize * step, 0, f, r, g, b });
            lines.AddRange(new[] { gridSize * step, 0, f, r, g, b });
        }

        // Y-axis line (green)
        lines.AddRange(new[] { 0f, 0f, 0f, 0.3f, 0.9f, 0.3f });
        lines.AddRange(new[] { 0f, 5f, 0f, 0.3f, 0.9f, 0.3f });

        _vertexCount = lines.Count / 6;

        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();

        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);

        var data = lines.ToArray();
        unsafe
        {
            fixed (float* ptr = data)
            {
                _gl.BufferData(BufferTargetARB.ArrayBuffer,
                    (nuint)(data.Length * sizeof(float)), ptr, BufferUsageARB.StaticDraw);
            }
        }

        // Position
        _gl.EnableVertexAttribArray(0);
        unsafe { _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)0); }

        // Color
        _gl.EnableVertexAttribArray(1);
        unsafe { _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)(3 * sizeof(float))); }

        _gl.BindVertexArray(0);
    }

    private void CreateShader()
    {
        string vs = @"
#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aColor;
out vec3 vColor;
out float vDist;
uniform mat4 uViewProjection;
void main() {
    vColor = aColor;
    gl_Position = uViewProjection * vec4(aPos, 1.0);
    vDist = length(aPos.xz);
}";

        string fs = @"
#version 330 core
in vec3 vColor;
in float vDist;
out vec4 FragColor;
void main() {
    float fade = 1.0 - smoothstep(20.0, 50.0, vDist);
    FragColor = vec4(vColor, fade * 0.8);
}";

        _shader = new Shader(_gl, vs, fs);
    }

    public void Draw(Matrix4x4 viewProjection)
    {
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.Enable(EnableCap.LineSmooth);

        _shader.Use();
        _shader.SetMat4("uViewProjection", viewProjection);

        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(Silk.NET.OpenGL.PrimitiveType.Lines, 0, (uint)_vertexCount);
        _gl.BindVertexArray(0);

        _gl.Disable(EnableCap.LineSmooth);
    }

    public void Dispose()
    {
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _shader?.Dispose();
    }
}
