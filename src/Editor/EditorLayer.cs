using System.Numerics;
using ImGuiNET;
using Silk.NET.OpenGL;
using BANEngine.Core;
using BANEngine.Scene;
using BANEngine.Rendering;
using BANEngine.Scripting;
using BANEngine.Assets;
using System.Linq;
using System.Windows.Forms;

namespace BANEngine.Editor;

public class EditorLayer : IDisposable
{
    private readonly GL _gl;
    private readonly Renderer3D _renderer;
    private readonly Grid _grid;
    private readonly GizmoRenderer _gizmo;

    // Panels
    private readonly EditorViewport _viewport;
    private readonly GameViewportPanel _gameViewport;
    private readonly SceneHierarchyPanel _hierarchy;
    private readonly InspectorPanel _inspector;
    private readonly ConsolePanel _console;
    private readonly ToolbarPanel _toolbar;
    private readonly MenuBarPanel _menuBar;
    private readonly AssetBrowserPanel _assetBrowser;
    private readonly VisualScripting.NodeEditorPanel _nodeEditor;
    private readonly ScriptEditorPanel _scriptEditor;
    private readonly AnimationWindow _animationWindow;

    // Scripting
    private readonly ScriptEngine _scriptEngine;
    private readonly ModelImporter _modelImporter;

    // Scene
    private GameScene _scene;
    private string _sceneSnapshot = null; // JSON snapshot taken at Play, restored at Stop

    private bool _firstFrame = true;

    public EditorLayer(GL gl, string projectPath)
    {
        _gl = gl;
        _renderer = new Renderer3D(gl);
        _grid = new Grid(gl);
        _gizmo = new GizmoRenderer(gl);

        _viewport    = new EditorViewport(gl);
        _gameViewport = new GameViewportPanel(gl);
        _hierarchy   = new SceneHierarchyPanel();
        _inspector   = new InspectorPanel();
        _console     = new ConsolePanel();
        _toolbar     = new ToolbarPanel();
        _menuBar     = new MenuBarPanel();
        _assetBrowser = new AssetBrowserPanel(projectPath);
        _nodeEditor  = new VisualScripting.NodeEditorPanel();
        _scriptEditor = new ScriptEditorPanel(projectPath);
        _animationWindow = new AnimationWindow();
        _scriptEngine = new ScriptEngine();
        _modelImporter = new ModelImporter(gl, _renderer);
        
        DebugDrawer.Init(gl);

        _scene = new GameScene();
        _scene.CreateDefaultScene();

        _hierarchy.SetScene(_scene);
        _inspector.SetScene(_scene);
        _menuBar.SetScene(_scene);
        _viewport.SetScene(_scene);
        _animationWindow.SetScene(_scene);

        // Auto switch to Game view on Play
        _toolbar.OnPlay += () => 
        {
            ImGui.SetWindowFocus("Game");

            var hasPlayerController = _scene.GetEntitiesWithComponent<PlayerControllerComponent>().Any();
            if (hasPlayerController)
            {
                var mouse = Engine.Instance.Input.Mice[0];
                var windowSize = Engine.Instance.MainWindow.Size;
                mouse.Position = new Vector2(windowSize.X / 2f, windowSize.Y / 2f);
                mouse.Cursor.CursorMode = Silk.NET.Input.CursorMode.Raw;
            }

            if (_sceneSnapshot == null)
            {
                // Snapshot the scene so Stop can restore it
                _sceneSnapshot = _scene.Serialize();
                _scene.ExecuteStarts();
            }
        };

        _toolbar.OnStop += () => 
        {
            ImGui.SetWindowFocus("Scene");
            Engine.Instance.Input.Mice[0].Cursor.CursorMode = Silk.NET.Input.CursorMode.Normal;

            // Restore the scene to its pre-play state
            if (_sceneSnapshot != null)
            {
                _scene = GameScene.LoadFromJson(_sceneSnapshot);
                _sceneSnapshot = null;
                _hierarchy.SetScene(_scene);
                _inspector.SetScene(_scene);
                _menuBar.SetScene(_scene);
                _viewport.SetScene(_scene);
                _animationWindow.SetScene(_scene);
            }
        };

        _toolbar.OnStep += () =>
        {
            if (_toolbar.CurrentMode == PlayMode.Paused)
            {
                _scene.UpdateGameplay(0.016f);
                _scriptEngine.UpdateAll();
            }
        };

        // ─── Menu events ─────────────────────────────────────────────────
        _menuBar.OnNewScene += () =>
        {
            _scene = new GameScene();
            _scene.CreateDefaultScene();
            _hierarchy.SetScene(_scene);
            _inspector.SetScene(_scene);
            _menuBar.SetScene(_scene);
            _viewport.SetScene(_scene);
            _animationWindow.SetScene(_scene);
        };

        _menuBar.OnSaveScene += () =>
        {
            string path = Path.Combine(projectPath, "assets", "scenes", "scene.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            _scene.SaveToFile(path);
        };

        _menuBar.OnOpenScene += () =>
        {
            OpenSceneFromDialog();
        };

        // ─── Asset Browser → Script Editor ───────────────────────────────
        _assetBrowser.OnOpenScript += (path) =>
        {
            _scriptEditor.OpenScript(path);
            _menuBar.ShowScriptEditor = true;
            Logger.Info($"Opening script in editor: {Path.GetFileName(path)}");
        };

        _assetBrowser.OnOpenScene += (path) =>
        {
            _scene = GameScene.LoadFromFile(path);
            _hierarchy.SetScene(_scene);
            _inspector.SetScene(_scene);
            _menuBar.SetScene(_scene);
            _viewport.SetScene(_scene);
            _animationWindow.SetScene(_scene);
            Logger.Info($"Loaded scene from browser: {Path.GetFileName(path)}");
        };

        _hierarchy.OnImportModelRequested += (path) =>
        {
            ImportModelIntoScene(path);
        };

        // ─── Inspector → Blueprint editor ────────────────────────────────
        // BUG FIX: "Open Editor" button in the blueprint inspector now actually
        // reveals the Visual Scripting panel and loads the correct graph.
        _inspector.OnOpenBlueprintEditor += (bp) =>
        {
            _menuBar.ShowNodeEditor = true;
            _nodeEditor.OpenBlueprint(bp);
            Logger.Info($"Opened blueprint editor: {bp.GraphName}");
        };

        // ─── Inspector → Script compilation ──────────────────────────────
        // BUG FIX: wire the "Compile" button in the script inspector to the
        // Roslyn-based ScriptEngine so compilation actually happens.
        _inspector.OnCompileScript += (script) =>
        {
            var types = _scriptEngine.CompileScript(script.ScriptPath);
            script.IsCompiled = types.Count > 0;

            if (script.IsCompiled)
            {
                // Expose public fields of the first matching behaviour type
                var behaviourType = types.FirstOrDefault(t =>
                    string.Equals(t.Name, script.ClassName, StringComparison.OrdinalIgnoreCase))
                    ?? types.FirstOrDefault();

                if (behaviourType != null)
                {
                    var fields = ScriptEngine.GetScriptFields(behaviourType);
                    foreach (var kv in fields)
                        script.Properties[kv.Key] = kv.Value.Value?.ToString() ?? "";

                    Logger.Success($"Script compiled: {script.ClassName} ({fields.Count} properties exposed)");
                }
            }
            else
            {
                Logger.Error($"Compilation failed for: {script.ClassName}");
            }
        };

        Logger.Success("Editor initialized");
    }

    private void ImportModelIntoScene(string path)
    {
        var imported = _modelImporter.Import(path);
        if (imported == null || imported.Meshes.Count == 0)
        {
            Logger.Warn($"Model import failed or empty: {path}");
            return;
        }

        var root = _scene.CreateEntity(imported.Name);
        int idx = 1;
        foreach (var m in imported.Meshes)
        {
            var child = _scene.CreateEntity(string.IsNullOrWhiteSpace(m.Name) ? $"Mesh {idx++}" : m.Name);
            child.SetParent(root);
            var mr = child.AddComponent<MeshRendererComponent>();
            mr.MeshType = BANEngine.Scene.PrimitiveType.Custom;
            mr.MeshId = m.MeshId;
            mr.Color = m.Color;
        }

        _scene.SelectedEntity = root;
        Logger.Success($"Imported model in scene: {imported.Name} ({imported.Meshes.Count} mesh(es))");
    }

    private void OpenSceneFromDialog()
    {
        try
        {
            using var dlg = new OpenFileDialog();
            dlg.Title = "Open Scene";
            dlg.Filter = "Scene JSON (*.json)|*.json|All Files (*.*)|*.*";
            dlg.FilterIndex = 1;
            dlg.RestoreDirectory = true;

            if (dlg.ShowDialog() == DialogResult.OK && File.Exists(dlg.FileName))
            {
                _scene = GameScene.LoadFromFile(dlg.FileName);
                _hierarchy.SetScene(_scene);
                _inspector.SetScene(_scene);
                _menuBar.SetScene(_scene);
                _viewport.SetScene(_scene);
                _animationWindow.SetScene(_scene);
                Logger.Success($"Loaded scene: {Path.GetFileName(dlg.FileName)}");
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Open Scene failed: {ex.Message}");
        }
    }

    public void Update(float deltaTime)
    {
        if (_toolbar.CurrentMode == PlayMode.Playing)
        {
            // Escape unlocks cursor to allow stopping
            var kb = Engine.Instance.Input.Keyboards[0];
            if (kb.IsKeyPressed(Silk.NET.Input.Key.Escape))
            {
                Engine.Instance.Input.Mice[0].Cursor.CursorMode = Silk.NET.Input.CursorMode.Normal;
            }

            _scene.UpdateGameplay(deltaTime);
            _scriptEngine.UpdateAll();
        }

        // Handle gizmo input - continue even if mouse leaves viewport during drag (like Unity)
        if (_scene?.SelectedEntity != null)
        {
            var io = ImGui.GetIO();
            _gizmo.HandleInput(
                _scene.SelectedEntity,
                _viewport.Camera,
                _viewport.CurrentGizmoMode,
                io.MousePos,
                _viewport.ViewportPos,
                _viewport.ViewportSize,
                _viewport.IsHovered);
        }
    }

    public void Render()
    {
        // ─── Render 3D scene to framebuffer ──────────────────────────────
        _viewport.Framebuffer.Bind();

        _gl.Enable(EnableCap.DepthTest);
        _renderer.Clear(0.18f, 0.18f, 0.20f);

        var vp = _viewport.Camera.ViewProjectionMatrix;
        _grid.Draw(vp);

        uint selectedId = _scene.SelectedEntity?.ID ?? 0;

        // BUG FIX: pass the scene FBO + dimensions to RenderScene so the shadow
        // pass can restore the correct framebuffer and viewport afterwards.
        _renderer.RenderScene(
            _scene, _viewport.Camera, selectedId,
            _viewport.Framebuffer.FBO,
            (uint)_viewport.Framebuffer.Width,
            (uint)_viewport.Framebuffer.Height);

        if (_scene.SelectedEntity != null)
            _gizmo.Draw(_scene.SelectedEntity, _viewport.Camera, _viewport.CurrentGizmoMode);

        _viewport.Framebuffer.Unbind();

        SetupDockspace();
    }

    private void SetupDockspace()
    {
        var windowFlags = ImGuiWindowFlags.NoDocking |
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse |
            ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNavFocus;

        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.WorkPos);
        ImGui.SetNextWindowSize(viewport.WorkSize);
        ImGui.SetNextWindowViewport(viewport.ID);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0.0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0.0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);

        ImGui.Begin("DockSpace", windowFlags);
        ImGui.PopStyleVar(3);

        uint dockspaceId = ImGui.GetID("MainDockSpace");
        ImGui.DockSpace(dockspaceId, Vector2.Zero, ImGuiDockNodeFlags.None);

        if (_firstFrame)
        {
            _firstFrame = false;
            SetupDefaultLayout(dockspaceId);
        }

        ImGui.End();

        _menuBar.OnGUI();

        if (_menuBar.ShowHierarchy)     _hierarchy.OnGUI();
        if (_menuBar.ShowInspector)     _inspector.OnGUI();
        if (_menuBar.ShowConsole)       _console.OnGUI();
        if (_menuBar.ShowAssetBrowser)  _assetBrowser.OnGUI();
        if (_menuBar.ShowNodeEditor)    _nodeEditor.OnGUI();
        if (_menuBar.ShowScriptEditor)  _scriptEditor.OnGUI();
        if (_menuBar.ShowAnimation)    _animationWindow.OnGUI();
        if (_menuBar.ShowViewport)      _viewport.OnGUI(_toolbar);
        if (_menuBar.ShowGame)          _gameViewport.OnGUI(_scene, _renderer, _toolbar.CurrentMode);
    }

    [System.Runtime.InteropServices.DllImport("cimgui", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    public static extern void igDockBuilderRemoveNode(uint node_id);
    [System.Runtime.InteropServices.DllImport("cimgui", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    public static extern void igDockBuilderAddNode(uint node_id, ImGuiDockNodeFlags flags);
    [System.Runtime.InteropServices.DllImport("cimgui", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    public static extern void igDockBuilderSetNodeSize(uint node_id, Vector2 size);
    [System.Runtime.InteropServices.DllImport("cimgui", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    public static extern uint igDockBuilderSplitNode(uint node_id, ImGuiDir split_dir, float size_ratio_for_node_at_dir, out uint out_id_at_dir, out uint out_id_at_opposite_dir);
    [System.Runtime.InteropServices.DllImport("cimgui", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    public unsafe static extern void igDockBuilderDockWindow(byte* window_name, uint node_id);
    [System.Runtime.InteropServices.DllImport("cimgui", CallingConvention = System.Runtime.InteropServices.CallingConvention.Cdecl)]
    public static extern void igDockBuilderFinish(uint node_id);

    private unsafe void SetupDefaultLayout(uint dockspaceId)
    {
        igDockBuilderRemoveNode(dockspaceId);
        igDockBuilderAddNode(dockspaceId, ImGuiDockNodeFlags.None);
        igDockBuilderSetNodeSize(dockspaceId, ImGui.GetMainViewport().WorkSize);

        uint dockMainId = dockspaceId;
        uint dockLeftId, dockRightId, dockBottomId;

        igDockBuilderSplitNode(dockMainId, ImGuiDir.Left,  0.18f, out dockLeftId,   out dockMainId);
        igDockBuilderSplitNode(dockMainId, ImGuiDir.Right, 0.22f, out dockRightId,  out dockMainId);
        igDockBuilderSplitNode(dockMainId, ImGuiDir.Down,  0.28f, out dockBottomId, out dockMainId);

        byte[] hierarchyStr    = System.Text.Encoding.UTF8.GetBytes("Hierarchy\0");
        byte[] inspectorStr    = System.Text.Encoding.UTF8.GetBytes("Inspector\0");
        byte[] consoleStr      = System.Text.Encoding.UTF8.GetBytes("Console\0");
        byte[] assetBrowserStr = System.Text.Encoding.UTF8.GetBytes("Asset Browser\0");
        byte[] sceneStr        = System.Text.Encoding.UTF8.GetBytes("Scene\0");
        byte[] gameStr         = System.Text.Encoding.UTF8.GetBytes("Game\0");
        byte[] nodeEditorStr   = System.Text.Encoding.UTF8.GetBytes("Visual Scripting\0");
        byte[] scriptEditorStr = System.Text.Encoding.UTF8.GetBytes("Script Editor\0");
        byte[] animationStr    = System.Text.Encoding.UTF8.GetBytes("\uf008  Animation\0");

        fixed (byte* ptr = hierarchyStr)    igDockBuilderDockWindow(ptr, dockLeftId);
        fixed (byte* ptr = inspectorStr)    igDockBuilderDockWindow(ptr, dockRightId);
        fixed (byte* ptr = consoleStr)      igDockBuilderDockWindow(ptr, dockBottomId);
        fixed (byte* ptr = assetBrowserStr) igDockBuilderDockWindow(ptr, dockBottomId);
        fixed (byte* ptr = scriptEditorStr) igDockBuilderDockWindow(ptr, dockBottomId);
        fixed (byte* ptr = nodeEditorStr)   igDockBuilderDockWindow(ptr, dockBottomId);
        fixed (byte* ptr = animationStr)    igDockBuilderDockWindow(ptr, dockBottomId);
        fixed (byte* ptr = sceneStr)        igDockBuilderDockWindow(ptr, dockMainId);
        fixed (byte* ptr = gameStr)         igDockBuilderDockWindow(ptr, dockMainId);

        igDockBuilderFinish(dockspaceId);
    }

    public void Dispose()
    {
        _scriptEngine?.StopAll();
        _renderer?.Dispose();
        _grid?.Dispose();
        _viewport?.Dispose();
        _gameViewport?.Dispose();
        _gizmo?.Dispose();
    }
}
