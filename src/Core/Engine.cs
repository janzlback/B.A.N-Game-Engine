using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using BANEngine.Editor;

namespace BANEngine.Core;

public class Engine
{
    public static Engine Instance { get; private set; }
    
    public IWindow MainWindow => _window;
    public IInputContext Input => _input;

    private IWindow _window;
    private GL _gl;
    private IInputContext _input;
    private ImGuiController _imguiController;
    private EditorLayer _editor;

    public void Run()
    {
        var options = WindowOptions.Default;
        options.Size = new Vector2D<int>(1920, 1080);
        options.Title = "BAN Engine v0.1.0";
        options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3));
        options.VSync = true;
        options.WindowBorder = WindowBorder.Resizable;
        options.WindowState = WindowState.Maximized;

        Instance = this;

        _window = Window.Create(options);

        _window.Load += OnLoad;
        _window.Update += OnUpdate;
        _window.Render += OnRender;
        _window.Closing += OnClose;
        _window.FramebufferResize += OnResize;

        Logger.Info("Starting window...");
        _window.Run();
    }

    private void OnLoad()
    {
        _gl = GL.GetApi(_window);
        _input = _window.CreateInput();

        Logger.Info($"OpenGL: {_gl.GetStringS(StringName.Version)}");
        Logger.Info($"Renderer: {_gl.GetStringS(StringName.Renderer)}");
        Logger.Info($"Vendor: {_gl.GetStringS(StringName.Vendor)}");

        // Initialize ImGui
        _imguiController = new ImGuiController(_gl, _window, _input);

        // Initialize Editor
        string projectPath = AppDomain.CurrentDomain.BaseDirectory;
        _editor = new EditorLayer(_gl, projectPath);

        Logger.Success("BAN Engine loaded successfully!");
        Logger.Info("Controls: Right-click drag = Orbit | Middle-click drag = Pan | Scroll = Zoom");
        Logger.Info("Alt + Left-click drag = Orbit | Right-click hierarchy = Create objects");
    }

    private void OnUpdate(double deltaTime)
    {
        Time.Update(deltaTime);
        _editor?.Update(Time.DeltaTime);
    }

    private void OnRender(double deltaTime)
    {
        // Clear main framebuffer
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)_window.Size.X, (uint)_window.Size.Y);
        _gl.ClearColor(0.1f, 0.1f, 0.12f, 1.0f);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        // Begin ImGui frame
        _imguiController.Update(Time.DeltaTime);

        // Render editor (3D scene to FBO + ImGui panels)
        _editor?.Render();

        // Restore main framebuffer state before ImGui renders
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)_window.Size.X, (uint)_window.Size.Y);

        // Render ImGui draw data to screen
        _imguiController.Render();
    }

    private void OnResize(Vector2D<int> size)
    {
        _gl.Viewport(0, 0, (uint)size.X, (uint)size.Y);
    }

    private void OnClose()
    {
        Logger.Info("Shutting down...");
        _editor?.Dispose();
        _imguiController?.Dispose();
        _input?.Dispose();
    }
}
