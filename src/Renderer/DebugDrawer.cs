using System.Numerics;
using Silk.NET.OpenGL;
using BANEngine.Core;

namespace BANEngine.Rendering;

public class DebugLine
{
    public Vector3 Start;
    public Vector3 End;
    public Vector4 Color;
    public float Duration;
}

public static class DebugDrawer
{
    private static List<DebugLine> _lines = new();
    private static uint _vao;
    private static uint _vbo;
    private static Shader _shader;
    private static GL _gl;
    private static bool _initialized = false;

    public static unsafe void Init(GL gl)
    {
        _gl = gl;
        _initialized = true;

        string vs = @"
#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec4 aColor;
out vec4 vColor;
uniform mat4 uViewProjection;
void main() {
    vColor = aColor;
    gl_Position = uViewProjection * vec4(aPos, 1.0);
}";

        string fs = @"
#version 330 core
in vec4 vColor;
out vec4 FragColor;
void main() {
    FragColor = vColor;
}";

        _shader = new Shader(_gl, vs, fs);
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();

        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);

        // Max 1000 lines (2000 vertices)
        _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(2000 * 7 * sizeof(float)), null, BufferUsageARB.DynamicDraw);

        _gl.EnableVertexAttribArray(0);
        unsafe { _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 7 * sizeof(float), (void*)0); }

        _gl.EnableVertexAttribArray(1);
        unsafe { _gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, 7 * sizeof(float), (void*)(3 * sizeof(float))); }

        _gl.BindVertexArray(0);
    }

    public static void DrawLine(Vector3 start, Vector3 end, Vector4 color, float duration = 0f)
    {
        _lines.Add(new DebugLine { Start = start, End = end, Color = color, Duration = duration });
    }

    public static unsafe void Render(Matrix4x4 viewProjection, float deltaTime)
    {
        if (!_initialized || _lines.Count == 0) return;

        // Cap to 1000 lines to prevent buffer overflow
        var activeLines = _lines.Take(1000).ToList();

        _gl.Disable(EnableCap.DepthTest); // Ensure debug lines are always on top
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        _shader.Use();
        _shader.SetMat4("uViewProjection", viewProjection);

        var vertices = new List<float>();
        foreach (var line in activeLines)
        {
            vertices.AddRange(new[] { line.Start.X, line.Start.Y, line.Start.Z, line.Color.X, line.Color.Y, line.Color.Z, line.Color.W });
            vertices.AddRange(new[] { line.End.X, line.End.Y, line.End.Z, line.Color.X, line.Color.Y, line.Color.Z, line.Color.W });
        }

        var data = vertices.ToArray();
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        unsafe
        {
            fixed (float* ptr = data)
            {
                _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(data.Length * sizeof(float)), ptr);
            }
        }

        _gl.DrawArrays(Silk.NET.OpenGL.PrimitiveType.Lines, 0, (uint)(activeLines.Count * 2));
        _gl.BindVertexArray(0);
        _gl.Enable(EnableCap.DepthTest); // Restore depth testing

        // Update durations and remove expired lines
        for (int i = _lines.Count - 1; i >= 0; i--)
        {
            if (_lines[i].Duration <= 0f)
                _lines.RemoveAt(i);
            else
                _lines[i].Duration -= deltaTime;
        }
    }

    public static void Clear()
    {
        // Don't clear lines with duration > 0
        _lines.RemoveAll(l => l.Duration <= 0f);
    }
}
