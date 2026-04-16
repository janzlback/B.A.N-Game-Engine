using System.Numerics;
using Silk.NET.OpenGL;
using BANEngine.Core;

namespace BANEngine.Rendering;

public class Shader : IDisposable
{
    private readonly GL _gl;
    public uint Handle { get; }

    private readonly Dictionary<string, int> _uniformCache = new();

    public Shader(GL gl, string vertexSource, string fragmentSource)
    {
        _gl = gl;

        uint vs = CompileShader(ShaderType.VertexShader, vertexSource);
        uint fs = CompileShader(ShaderType.FragmentShader, fragmentSource);

        Handle = _gl.CreateProgram();
        _gl.AttachShader(Handle, vs);
        _gl.AttachShader(Handle, fs);
        _gl.LinkProgram(Handle);

        _gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out int status);
        if (status == 0)
        {
            string log = _gl.GetProgramInfoLog(Handle);
            Logger.Error($"Shader link error: {log}");
        }

        _gl.DeleteShader(vs);
        _gl.DeleteShader(fs);
    }

    private uint CompileShader(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);

        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
        if (status == 0)
        {
            string log = _gl.GetShaderInfoLog(shader);
            Logger.Error($"Shader compile error ({type}): {log}");
        }

        return shader;
    }

    public void Use() => _gl.UseProgram(Handle);

    private int GetLocation(string name)
    {
        if (_uniformCache.TryGetValue(name, out int loc))
            return loc;

        loc = _gl.GetUniformLocation(Handle, name);
        _uniformCache[name] = loc;
        return loc;
    }

    public void SetInt(string name, int value)
    {
        _gl.Uniform1(GetLocation(name), value);
    }

    public void SetFloat(string name, float value)
    {
        _gl.Uniform1(GetLocation(name), value);
    }

    public void SetVec2(string name, Vector2 value)
    {
        _gl.Uniform2(GetLocation(name), value.X, value.Y);
    }

    public void SetVec3(string name, Vector3 value)
    {
        _gl.Uniform3(GetLocation(name), value.X, value.Y, value.Z);
    }

    public void SetVec4(string name, Vector4 value)
    {
        _gl.Uniform4(GetLocation(name), value.X, value.Y, value.Z, value.W);
    }

    public unsafe void SetMat4(string name, Matrix4x4 value)
    {
        _gl.UniformMatrix4(GetLocation(name), 1, false, (float*)&value);
    }

    public static Shader LoadFromFiles(GL gl, string vertexPath, string fragmentPath)
    {
        string vs = File.ReadAllText(vertexPath);
        string fs = File.ReadAllText(fragmentPath);
        return new Shader(gl, vs, fs);
    }

    public void Dispose()
    {
        _gl.DeleteProgram(Handle);
    }
}
