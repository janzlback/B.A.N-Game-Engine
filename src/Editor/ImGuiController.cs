using System.Numerics;
using System.Runtime.CompilerServices;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using BANEngine.Core;

namespace BANEngine.Editor;

/// <summary>
/// Full ImGui backend controller for Silk.NET + OpenGL 3.3+
/// Handles font atlas, shaders, input mapping, and rendering.
/// </summary>
public class ImGuiController : IDisposable
{
    private GL _gl;
    private IView _view;
    private IInputContext _input;
    private IKeyboard _keyboard;
    private IMouse _mouse;

    private uint _shaderProgram;
    private uint _vao, _vbo, _ebo;
    private uint _fontTexture;
    private int _attribLocTex, _attribLocProjMtx;

    private bool _frameBegun;
    private readonly List<char> _pressedChars = new();

    public ImGuiController(GL gl, IView view, IInputContext input)
    {
        _gl = gl;
        _view = view;
        _input = input;

        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);

        var io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        io.ConfigWindowsMoveFromTitleBarOnly = true;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;

        // Setup display
        io.DisplaySize = new Vector2(_view.Size.X, _view.Size.Y);
        io.DisplayFramebufferScale = Vector2.One;

        CreateShader();
        CreateFontTexture();
        CreateBuffers();
        SetupInput();
        SetupTheme();

        Logger.Success("ImGui initialized with docking");
    }

    // ── Theme Setup ──────────────────────────────────────────────
    private void SetupTheme()
    {
        var style = ImGui.GetStyle();
        style.WindowRounding = 2.0f;
        style.FrameRounding = 3.0f;
        style.GrabRounding = 2.0f;
        style.TabRounding = 3.0f;
        style.ScrollbarRounding = 3.0f;
        style.WindowBorderSize = 1.0f;
        style.FrameBorderSize = 0.0f;
        style.PopupBorderSize = 1.0f;
        style.WindowPadding = new Vector2(8, 8);
        style.FramePadding = new Vector2(6, 4);
        style.ItemSpacing = new Vector2(8, 6);
        style.ItemInnerSpacing = new Vector2(6, 4);
        style.IndentSpacing = 20.0f;

        var colors = style.Colors;
        // -- Dark Unity-inspired theme --
        colors[(int)ImGuiCol.Text]                  = new Vector4(0.90f, 0.90f, 0.90f, 1.00f);
        colors[(int)ImGuiCol.TextDisabled]           = new Vector4(0.50f, 0.50f, 0.50f, 1.00f);
        colors[(int)ImGuiCol.WindowBg]               = new Vector4(0.13f, 0.13f, 0.15f, 1.00f);
        colors[(int)ImGuiCol.ChildBg]                = new Vector4(0.13f, 0.13f, 0.15f, 1.00f);
        colors[(int)ImGuiCol.PopupBg]                = new Vector4(0.10f, 0.10f, 0.12f, 0.94f);
        colors[(int)ImGuiCol.Border]                 = new Vector4(0.22f, 0.22f, 0.25f, 1.00f);
        colors[(int)ImGuiCol.BorderShadow]           = new Vector4(0.00f, 0.00f, 0.00f, 0.00f);
        colors[(int)ImGuiCol.FrameBg]                = new Vector4(0.18f, 0.18f, 0.20f, 1.00f);
        colors[(int)ImGuiCol.FrameBgHovered]         = new Vector4(0.22f, 0.22f, 0.25f, 1.00f);
        colors[(int)ImGuiCol.FrameBgActive]          = new Vector4(0.16f, 0.40f, 0.72f, 0.60f);
        colors[(int)ImGuiCol.TitleBg]                = new Vector4(0.10f, 0.10f, 0.12f, 1.00f);
        colors[(int)ImGuiCol.TitleBgActive]          = new Vector4(0.12f, 0.12f, 0.14f, 1.00f);
        colors[(int)ImGuiCol.TitleBgCollapsed]       = new Vector4(0.10f, 0.10f, 0.12f, 0.75f);
        colors[(int)ImGuiCol.MenuBarBg]              = new Vector4(0.12f, 0.12f, 0.14f, 1.00f);
        colors[(int)ImGuiCol.ScrollbarBg]            = new Vector4(0.10f, 0.10f, 0.12f, 0.53f);
        colors[(int)ImGuiCol.ScrollbarGrab]          = new Vector4(0.30f, 0.30f, 0.33f, 1.00f);
        colors[(int)ImGuiCol.ScrollbarGrabHovered]   = new Vector4(0.40f, 0.40f, 0.43f, 1.00f);
        colors[(int)ImGuiCol.ScrollbarGrabActive]    = new Vector4(0.50f, 0.50f, 0.53f, 1.00f);
        colors[(int)ImGuiCol.CheckMark]              = new Vector4(0.26f, 0.59f, 0.98f, 1.00f);
        colors[(int)ImGuiCol.SliderGrab]             = new Vector4(0.26f, 0.59f, 0.98f, 0.78f);
        colors[(int)ImGuiCol.SliderGrabActive]       = new Vector4(0.26f, 0.59f, 0.98f, 1.00f);
        colors[(int)ImGuiCol.Button]                 = new Vector4(0.22f, 0.22f, 0.25f, 1.00f);
        colors[(int)ImGuiCol.ButtonHovered]          = new Vector4(0.26f, 0.59f, 0.98f, 0.67f);
        colors[(int)ImGuiCol.ButtonActive]           = new Vector4(0.26f, 0.59f, 0.98f, 1.00f);
        colors[(int)ImGuiCol.Header]                 = new Vector4(0.22f, 0.22f, 0.25f, 1.00f);
        colors[(int)ImGuiCol.HeaderHovered]          = new Vector4(0.26f, 0.59f, 0.98f, 0.50f);
        colors[(int)ImGuiCol.HeaderActive]           = new Vector4(0.26f, 0.59f, 0.98f, 0.70f);
        colors[(int)ImGuiCol.Separator]              = new Vector4(0.22f, 0.22f, 0.25f, 1.00f);
        colors[(int)ImGuiCol.SeparatorHovered]       = new Vector4(0.26f, 0.59f, 0.98f, 0.67f);
        colors[(int)ImGuiCol.SeparatorActive]        = new Vector4(0.26f, 0.59f, 0.98f, 0.95f);
        colors[(int)ImGuiCol.ResizeGrip]             = new Vector4(0.26f, 0.59f, 0.98f, 0.20f);
        colors[(int)ImGuiCol.ResizeGripHovered]      = new Vector4(0.26f, 0.59f, 0.98f, 0.67f);
        colors[(int)ImGuiCol.ResizeGripActive]       = new Vector4(0.26f, 0.59f, 0.98f, 0.95f);
        colors[(int)ImGuiCol.Tab]                    = new Vector4(0.15f, 0.15f, 0.17f, 1.00f);
        colors[(int)ImGuiCol.TabHovered]             = new Vector4(0.26f, 0.59f, 0.98f, 0.80f);
        colors[(int)ImGuiCol.TabActive]              = new Vector4(0.20f, 0.41f, 0.68f, 1.00f);
        colors[(int)ImGuiCol.TabUnfocused]           = new Vector4(0.12f, 0.12f, 0.14f, 1.00f);
        colors[(int)ImGuiCol.TabUnfocusedActive]     = new Vector4(0.17f, 0.17f, 0.19f, 1.00f);
        colors[(int)ImGuiCol.DockingPreview]         = new Vector4(0.26f, 0.59f, 0.98f, 0.70f);
        colors[(int)ImGuiCol.DockingEmptyBg]         = new Vector4(0.10f, 0.10f, 0.10f, 1.00f);
    }

    // ── Input Setup ──────────────────────────────────────────────
    private void SetupInput()
    {
        _keyboard = _input.Keyboards.Count > 0 ? _input.Keyboards[0] : null;
        _mouse = _input.Mice.Count > 0 ? _input.Mice[0] : null;

        if (_keyboard != null)
        {
            _keyboard.KeyChar += (kb, c) => _pressedChars.Add(c);
        }
    }

    // ── Shader ───────────────────────────────────────────────────
    private void CreateShader()
    {
        string vs = @"
#version 330 core
layout(location = 0) in vec2 Position;
layout(location = 1) in vec2 UV;
layout(location = 2) in vec4 Color;
uniform mat4 ProjMtx;
out vec2 Frag_UV;
out vec4 Frag_Color;
void main() {
    Frag_UV = UV;
    Frag_Color = Color;
    gl_Position = ProjMtx * vec4(Position.xy, 0, 1);
}";
        string fs = @"
#version 330 core
in vec2 Frag_UV;
in vec4 Frag_Color;
uniform sampler2D Texture;
out vec4 Out_Color;
void main() {
    Out_Color = Frag_Color * texture(Texture, Frag_UV.st);
}";

        uint vertShader = _gl.CreateShader(ShaderType.VertexShader);
        _gl.ShaderSource(vertShader, vs);
        _gl.CompileShader(vertShader);

        uint fragShader = _gl.CreateShader(ShaderType.FragmentShader);
        _gl.ShaderSource(fragShader, fs);
        _gl.CompileShader(fragShader);

        _shaderProgram = _gl.CreateProgram();
        _gl.AttachShader(_shaderProgram, vertShader);
        _gl.AttachShader(_shaderProgram, fragShader);
        _gl.LinkProgram(_shaderProgram);

        _gl.DeleteShader(vertShader);
        _gl.DeleteShader(fragShader);

        _attribLocTex = _gl.GetUniformLocation(_shaderProgram, "Texture");
        _attribLocProjMtx = _gl.GetUniformLocation(_shaderProgram, "ProjMtx");
    }

    // ── Font Texture ─────────────────────────────────────────────
    private unsafe void CreateFontTexture()
    {
        var io = ImGui.GetIO();
        io.Fonts.AddFontDefault();
        io.Fonts.GetTexDataAsRGBA32(out byte* pixels, out int width, out int height, out int bytesPerPixel);

        _fontTexture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _fontTexture);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)width, (uint)height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        io.Fonts.SetTexID((IntPtr)_fontTexture);
        io.Fonts.ClearTexData();
    }

    // ── Buffers ──────────────────────────────────────────────────
    private void CreateBuffers()
    {
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        _ebo = _gl.GenBuffer();
    }

    // ── Frame Management ─────────────────────────────────────────
    public void Update(float deltaTime)
    {
        if (_frameBegun) ImGui.Render();

        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(_view.Size.X, _view.Size.Y);
        io.DeltaTime = deltaTime > 0 ? deltaTime : 1.0f / 60.0f;

        UpdateInput();
        ImGui.NewFrame();
        _frameBegun = true;
    }

    private void UpdateInput()
    {
        var io = ImGui.GetIO();

        if (_mouse != null)
        {
            io.AddMousePosEvent(_mouse.Position.X, _mouse.Position.Y);
            io.AddMouseButtonEvent(0, _mouse.IsButtonPressed(MouseButton.Left));
            io.AddMouseButtonEvent(1, _mouse.IsButtonPressed(MouseButton.Right));
            io.AddMouseButtonEvent(2, _mouse.IsButtonPressed(MouseButton.Middle));

            var wheel = _mouse.ScrollWheels;
            if (wheel.Count > 0)
                io.AddMouseWheelEvent(wheel[0].X, wheel[0].Y);
        }

        if (_keyboard != null)
        {
            AddKeyEvent(io, ImGuiKey.Tab, Key.Tab);
            AddKeyEvent(io, ImGuiKey.LeftArrow, Key.Left);
            AddKeyEvent(io, ImGuiKey.RightArrow, Key.Right);
            AddKeyEvent(io, ImGuiKey.UpArrow, Key.Up);
            AddKeyEvent(io, ImGuiKey.DownArrow, Key.Down);
            AddKeyEvent(io, ImGuiKey.PageUp, Key.PageUp);
            AddKeyEvent(io, ImGuiKey.PageDown, Key.PageDown);
            AddKeyEvent(io, ImGuiKey.Home, Key.Home);
            AddKeyEvent(io, ImGuiKey.End, Key.End);
            AddKeyEvent(io, ImGuiKey.Delete, Key.Delete);
            AddKeyEvent(io, ImGuiKey.Backspace, Key.Backspace);
            AddKeyEvent(io, ImGuiKey.Enter, Key.Enter);
            AddKeyEvent(io, ImGuiKey.Escape, Key.Escape);
            AddKeyEvent(io, ImGuiKey.Space, Key.Space);

            AddKeyEvent(io, ImGuiKey.A, Key.A);
            AddKeyEvent(io, ImGuiKey.C, Key.C);
            AddKeyEvent(io, ImGuiKey.V, Key.V);
            AddKeyEvent(io, ImGuiKey.X, Key.X);
            AddKeyEvent(io, ImGuiKey.Y, Key.Y);
            AddKeyEvent(io, ImGuiKey.Z, Key.Z);
            AddKeyEvent(io, ImGuiKey.S, Key.S);
            AddKeyEvent(io, ImGuiKey.D, Key.D);
            AddKeyEvent(io, ImGuiKey.W, Key.W);
            AddKeyEvent(io, ImGuiKey.Q, Key.Q);
            AddKeyEvent(io, ImGuiKey.E, Key.E);
            AddKeyEvent(io, ImGuiKey.R, Key.R);
            AddKeyEvent(io, ImGuiKey.F, Key.F);
            AddKeyEvent(io, ImGuiKey.G, Key.G);
            AddKeyEvent(io, ImGuiKey.N, Key.N);
            AddKeyEvent(io, ImGuiKey.O, Key.O);

            io.AddKeyEvent(ImGuiKey.ModCtrl, _keyboard.IsKeyPressed(Key.ControlLeft) || _keyboard.IsKeyPressed(Key.ControlRight));
            io.AddKeyEvent(ImGuiKey.ModShift, _keyboard.IsKeyPressed(Key.ShiftLeft) || _keyboard.IsKeyPressed(Key.ShiftRight));
            io.AddKeyEvent(ImGuiKey.ModAlt, _keyboard.IsKeyPressed(Key.AltLeft) || _keyboard.IsKeyPressed(Key.AltRight));
        }

        foreach (var c in _pressedChars)
            io.AddInputCharacter(c);
        _pressedChars.Clear();
    }

    private void AddKeyEvent(ImGuiIOPtr io, ImGuiKey imguiKey, Key silkKey)
    {
        io.AddKeyEvent(imguiKey, _keyboard.IsKeyPressed(silkKey));
    }

    // ── Render ───────────────────────────────────────────────────
    public unsafe void Render()
    {
        if (!_frameBegun) return;
        _frameBegun = false;

        ImGui.Render();
        var drawData = ImGui.GetDrawData();
        if (drawData.CmdListsCount == 0) return;

        // Backup GL state
        _gl.GetInteger(GetPName.ActiveTexture, out int lastActiveTexture);
        _gl.GetInteger(GetPName.CurrentProgram, out int lastProgram);
        _gl.GetInteger(GetPName.TextureBinding2D, out int lastTexture);
        _gl.GetInteger(GetPName.ArrayBufferBinding, out int lastArrayBuffer);
        _gl.GetInteger(GetPName.VertexArrayBinding, out int lastVertexArray);
        bool lastBlend = _gl.IsEnabled(EnableCap.Blend);
        bool lastCull = _gl.IsEnabled(EnableCap.CullFace);
        bool lastDepth = _gl.IsEnabled(EnableCap.DepthTest);
        bool lastScissor = _gl.IsEnabled(EnableCap.ScissorTest);

        // Setup render state
        _gl.Enable(EnableCap.Blend);
        _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
        _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha,
            BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.ScissorTest);

        _gl.Viewport(0, 0, (uint)(drawData.DisplaySize.X * drawData.FramebufferScale.X), 
                           (uint)(drawData.DisplaySize.Y * drawData.FramebufferScale.Y));

        float L = drawData.DisplayPos.X;
        float R = drawData.DisplayPos.X + drawData.DisplaySize.X;
        float T = drawData.DisplayPos.Y;
        float B = drawData.DisplayPos.Y + drawData.DisplaySize.Y;

        var orthoProjection = new Matrix4x4(
            2.0f / (R - L), 0, 0, 0,
            0, 2.0f / (T - B), 0, 0,
            0, 0, -1.0f, 0,
            (R + L) / (L - R), (T + B) / (B - T), 0, 1.0f
        );

        _gl.UseProgram(_shaderProgram);
        _gl.Uniform1(_attribLocTex, 0);
        _gl.UniformMatrix4(_attribLocProjMtx, 1, false, (float*)&orthoProjection);

        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);

        // Setup vertex layout
        uint stride = (uint)sizeof(ImDrawVert);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride,
            (void*)0);  // Position
        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride,
            (void*)8);  // UV
        _gl.EnableVertexAttribArray(2);
        _gl.VertexAttribPointer(2, 4, VertexAttribPointerType.UnsignedByte, true, stride,
            (void*)16); // Color

        var clipOff = drawData.DisplayPos;
        var clipScale = drawData.FramebufferScale;

        for (int n = 0; n < drawData.CmdListsCount; n++)
        {
            var cmdList = drawData.CmdLists[n];

            // Upload vertex/index data
            _gl.BufferData(BufferTargetARB.ArrayBuffer,
                (nuint)(cmdList.VtxBuffer.Size * sizeof(ImDrawVert)),
                (void*)cmdList.VtxBuffer.Data, BufferUsageARB.StreamDraw);

            _gl.BufferData(BufferTargetARB.ElementArrayBuffer,
                (nuint)(cmdList.IdxBuffer.Size * sizeof(ushort)),
                (void*)cmdList.IdxBuffer.Data, BufferUsageARB.StreamDraw);

            for (int cmdI = 0; cmdI < cmdList.CmdBuffer.Size; cmdI++)
            {
                var pcmd = cmdList.CmdBuffer[cmdI];

                var clipRect = new Vector4(
                    (pcmd.ClipRect.X - clipOff.X) * clipScale.X,
                    (pcmd.ClipRect.Y - clipOff.Y) * clipScale.Y,
                    (pcmd.ClipRect.Z - clipOff.X) * clipScale.X,
                    (pcmd.ClipRect.W - clipOff.Y) * clipScale.Y
                );

                if (clipRect.X < drawData.DisplaySize.X * clipScale.X &&
                    clipRect.Y < drawData.DisplaySize.Y * clipScale.Y &&
                    clipRect.Z >= 0 && clipRect.W >= 0)
                {
                    _gl.Scissor((int)clipRect.X, (int)(drawData.DisplaySize.Y * clipScale.Y - clipRect.W),
                        (uint)(clipRect.Z - clipRect.X), (uint)(clipRect.W - clipRect.Y));

                    _gl.ActiveTexture(Silk.NET.OpenGL.TextureUnit.Texture0);
                    _gl.BindTexture(TextureTarget.Texture2D, (uint)pcmd.TextureId);

                    _gl.DrawElementsBaseVertex(Silk.NET.OpenGL.PrimitiveType.Triangles,
                        pcmd.ElemCount, DrawElementsType.UnsignedShort,
                        (void*)(pcmd.IdxOffset * sizeof(ushort)), (int)pcmd.VtxOffset);
                }
            }
        }

        // Restore GL state
        _gl.BindVertexArray((uint)lastVertexArray);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, (uint)lastArrayBuffer);
        _gl.UseProgram((uint)lastProgram);
        _gl.BindTexture(TextureTarget.Texture2D, (uint)lastTexture);
        _gl.ActiveTexture((TextureUnit)lastActiveTexture);

        if (!lastBlend) _gl.Disable(EnableCap.Blend);
        if (lastCull) _gl.Enable(EnableCap.CullFace);
        if (lastDepth) _gl.Enable(EnableCap.DepthTest);
        if (!lastScissor) _gl.Disable(EnableCap.ScissorTest);
    }

    public bool WantCaptureMouse => ImGui.GetIO().WantCaptureMouse;
    public bool WantCaptureKeyboard => ImGui.GetIO().WantCaptureKeyboard;

    public void Dispose()
    {
        _gl.DeleteProgram(_shaderProgram);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteTexture(_fontTexture);
        ImGui.DestroyContext();
    }
}
