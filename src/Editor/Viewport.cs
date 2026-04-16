using System.Numerics;
using ImGuiNET;
using BANEngine.Core;
using BANEngine.Scene;
using BANEngine.Rendering;

namespace BANEngine.Editor;

public enum GizmoMode
{
    Translate,
    Rotate,
    Scale
}

public class EditorViewport : IDisposable
{
    private readonly EditorCamera _camera;
    private Framebuffer _framebuffer;

    private Vector2 _viewportSize = new(800, 600);
    private Vector2 _viewportPos;
    private bool _isHovered;
    private bool _isFocused;
    private bool _isFlying; // True when right-click is held for FPS movement

    // Gizmo
    public GizmoMode CurrentGizmoMode { get; set; } = GizmoMode.Translate;

    // Scene reference for gizmo interaction
    private GameScene _scene;

    public EditorCamera Camera => _camera;
    public Framebuffer Framebuffer => _framebuffer;
    public Vector2 ViewportSize => _viewportSize;
    public Vector2 ViewportPos => _viewportPos;
    public bool IsHovered => _isHovered;
    public bool IsFocused => _isFocused;

    public EditorViewport(Silk.NET.OpenGL.GL gl)
    {
        _camera = new EditorCamera();
        _framebuffer = new Framebuffer(gl, 800, 600);
    }

    public void SetScene(GameScene scene) => _scene = scene;

    public void OnGUI(ToolbarPanel toolbar)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.Begin("Scene", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
        {
            _isHovered = ImGui.IsWindowHovered();
            _isFocused = ImGui.IsWindowFocused();

            var size = ImGui.GetContentRegionAvail();
            if (size.X > 0 && size.Y > 0)
            {
                if (size.X != _viewportSize.X || size.Y != _viewportSize.Y)
                {
                    _viewportSize = size;
                    _framebuffer.Resize((int)size.X, (int)size.Y);
                    _camera.AspectRatio = size.X / size.Y;
                }

                _viewportPos = ImGui.GetCursorScreenPos();

                // Display the framebuffer texture (flipped UVs for OpenGL)
                ImGui.Image(
                    (IntPtr)_framebuffer.ColorTexture,
                    _viewportSize,
                    new Vector2(0, 1),  // UV top-left (flipped)
                    new Vector2(1, 0)   // UV bottom-right (flipped)
                );

                // --- INTEGRATED TOOLBAR ---
                if (toolbar != null)
                {
                    float toolbarWidth = 160;
                    ImGui.SetCursorScreenPos(_viewportPos + new Vector2((_viewportSize.X - toolbarWidth) * 0.5f, 5));
                    toolbar.DrawToolbarControls(_viewportSize.X);
                }
                // --------------------------

                // Handle camera input when hovering viewport
                if (_isHovered)
                    HandleCameraInput();

                // Drop target for assets
                if (ImGui.BeginDragDropTarget())
                {
                    var payload = ImGui.AcceptDragDropPayload("ASSET_PATH");
                    unsafe
                    {
                        if (payload.NativePtr != null)
                        {
                            Logger.Info("Asset dropped into viewport");
                        }
                    }
                    ImGui.EndDragDropTarget();
                }
            }

            // Overlay info - top left
            var drawList = ImGui.GetWindowDrawList();
            var overlayPos = _viewportPos + new Vector2(10, 10);
            drawList.AddText(overlayPos, ImGui.GetColorU32(new Vector4(1, 1, 1, 0.5f)),
                $"FPS: {Time.FPS:F0}  |  {_viewportSize.X:F0}x{_viewportSize.Y:F0}");

            // Gizmo mode indicator - top right
            string gizmoText = CurrentGizmoMode switch
            {
                GizmoMode.Translate => "[W] Translate",
                GizmoMode.Rotate => "[E] Rotate",
                GizmoMode.Scale => "[R] Scale",
                _ => ""
            };
            var gizmoColor = CurrentGizmoMode switch
            {
                GizmoMode.Translate => new Vector4(0.2f, 0.8f, 0.2f, 0.9f),
                GizmoMode.Rotate => new Vector4(0.2f, 0.5f, 1.0f, 0.9f),
                GizmoMode.Scale => new Vector4(1.0f, 0.7f, 0.1f, 0.9f),
                _ => new Vector4(1, 1, 1, 0.5f)
            };
            var gizmoTextSize = ImGui.CalcTextSize(gizmoText);
            drawList.AddText(_viewportPos + new Vector2(_viewportSize.X - gizmoTextSize.X - 10, 10),
                ImGui.GetColorU32(gizmoColor), gizmoText);

            // Flying indicator
            if (_isFlying)
            {
                string flyText = "FLY MODE (WASD + Mouse)";
                var flyTextSize = ImGui.CalcTextSize(flyText);
                drawList.AddText(
                    _viewportPos + new Vector2((_viewportSize.X - flyTextSize.X) * 0.5f, 10),
                    ImGui.GetColorU32(new Vector4(1, 0.8f, 0.2f, 0.9f)), flyText);
            }

            // Controls help - bottom left
            string helpText = "RMB+WASD: Fly | MMB: Pan | Scroll: Zoom | Alt+LMB: Orbit | F: Focus";
            drawList.AddText(_viewportPos + new Vector2(10, _viewportSize.Y - 22),
                ImGui.GetColorU32(new Vector4(1, 1, 1, 0.3f)), helpText);
        }
        ImGui.End();
        ImGui.PopStyleVar();
    }

    private void HandleCameraInput()
    {
        var io = ImGui.GetIO();
        bool rightMouseHeld = ImGui.IsMouseDown(ImGuiMouseButton.Right);

        _isFlying = rightMouseHeld;

        // ── FPS FLY MODE (Right-click held + WASD) ──
        if (rightMouseHeld)
        {
            float speed = _camera.FlySpeed * Time.DeltaTime;
            if (io.KeyShift) speed *= 3.0f; // Sprint

            float forward = 0, right = 0, up = 0;
            if (ImGui.IsKeyDown(ImGuiKey.W) || ImGui.IsKeyDown(ImGuiKey.Z)) forward += 1;
            if (ImGui.IsKeyDown(ImGuiKey.S)) forward -= 1;
            if (ImGui.IsKeyDown(ImGuiKey.D)) right += 1;
            if (ImGui.IsKeyDown(ImGuiKey.A) || ImGui.IsKeyDown(ImGuiKey.Q)) right -= 1;
            if (ImGui.IsKeyDown(ImGuiKey.E) || ImGui.IsKeyDown(ImGuiKey.Space)) up += 1;
            if (ImGui.IsKeyDown(ImGuiKey.C) || ImGui.IsKeyDown(ImGuiKey.LeftCtrl)) up -= 1;

            if (forward != 0 || right != 0 || up != 0)
                _camera.FlyMove(forward, right, up, speed);

            // Look around with mouse while right-click held
            if (ImGui.IsMouseDragging(ImGuiMouseButton.Right))
            {
                var delta = io.MouseDelta;
                _camera.LookAround(delta.X, delta.Y);
            }
        }
        else
        {
            // ── GIZMO MODE SHORTCUTS (only when NOT flying) ──
            if (!io.WantTextInput)
            {
                if (ImGui.IsKeyPressed(ImGuiKey.W) || ImGui.IsKeyPressed(ImGuiKey.Z)) CurrentGizmoMode = GizmoMode.Translate;
                if (ImGui.IsKeyPressed(ImGuiKey.E)) CurrentGizmoMode = GizmoMode.Rotate;
                if (ImGui.IsKeyPressed(ImGuiKey.R)) CurrentGizmoMode = GizmoMode.Scale;

                // F to focus on selected entity
                if (ImGui.IsKeyPressed(ImGuiKey.F) && _scene?.SelectedEntity != null)
                {
                    _camera.FocusOn(_scene.SelectedEntity.Transform.Position, 5.0f);
                }
            }

            // Alt + Left Mouse = Orbit
            if (io.KeyAlt && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                var delta = io.MouseDelta;
                _camera.Orbit(delta.X, delta.Y);
            }
        }

        // ── ALWAYS AVAILABLE CONTROLS ──

        // Scroll zoom
        if (io.MouseWheel != 0)
        {
            _camera.Zoom(io.MouseWheel);
        }

        // Middle mouse = Pan
        if (ImGui.IsMouseDragging(ImGuiMouseButton.Middle))
        {
            var delta = io.MouseDelta;
            _camera.Pan(delta.X, delta.Y);
        }
    }

    public void Dispose()
    {
        _framebuffer?.Dispose();
    }
}
