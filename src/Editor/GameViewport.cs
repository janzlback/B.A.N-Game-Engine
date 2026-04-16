using ImGuiNET;
using Silk.NET.OpenGL;
using System.Numerics;
using BANEngine.Scene;
using BANEngine.Rendering;
using BANEngine.Core;
using BANEngine.VisualScripting;

namespace BANEngine.Editor;

public class GameViewportPanel : IDisposable
{
    private readonly GL _gl;
    public BANEngine.Rendering.Framebuffer Framebuffer { get; private set; }
    public Vector2 ViewportSize { get; private set; } = new Vector2(800, 600);
    public bool IsHovered { get; private set; }
    public bool IsFocused { get; private set; }

    public GameViewportPanel(GL gl)
    {
        _gl = gl;
        Framebuffer = new BANEngine.Rendering.Framebuffer(_gl, 800, 600);
    }

    public void OnGUI(GameScene scene, Renderer3D renderer, PlayMode playMode)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.Begin("Game", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

        IsHovered = ImGui.IsWindowHovered();
        IsFocused = ImGui.IsWindowFocused();

        var viewportPanelSize = ImGui.GetContentRegionAvail();
        if (viewportPanelSize.X > 0 && viewportPanelSize.Y > 0 &&
            (viewportPanelSize.X != ViewportSize.X || viewportPanelSize.Y != ViewportSize.Y))
        {
            Framebuffer.Resize((int)viewportPanelSize.X, (int)viewportPanelSize.Y);
            ViewportSize = viewportPanelSize;
        }

        // Render game scene
        if (scene != null)
        {
            var cameraEntity = scene.GetEntitiesWithComponent<CameraComponent>().FirstOrDefault();
            if (cameraEntity != null)
            {
                var camComp = cameraEntity.GetComponent<CameraComponent>();
                var transform = cameraEntity.Transform;
                
                // Create a temporary EditorCamera-like structure just for rendering
                // We actually just need View and Projection matrices.
                // It's cleaner to let Renderer3D accept direct matrices, but for now we can mock an EditorCamera
                // or add an overload to RenderScene.
                // Wait, RenderScene takes EditorCamera. I can create a Temporary EditorCamera.
                // Trick the EditorCamera into having the exact view matrix of the Game Camera
                var gameCam = new EditorCamera { 
                    AspectRatio = ViewportSize.X / ViewportSize.Y,
                    FOV = camComp.FieldOfView,
                    NearPlane = camComp.NearPlane,
                    FarPlane = camComp.FarPlane
                };

                var worldMat = transform.WorldMatrix;
                gameCam.Position = worldMat.Translation;

                // Use Transform.Forward directly — extracting from WorldMatrix rows
                // is wrong when scale != 1 because the rows aren't normalized.
                gameCam.Target = gameCam.Position + transform.Forward;

                Framebuffer.Bind();
                _gl.Enable(EnableCap.DepthTest);
                renderer.Clear(camComp.ClearColor.X, camComp.ClearColor.Y, camComp.ClearColor.Z);

                renderer.RenderScene(scene, gameCam, 0, Framebuffer.FBO, (uint)Framebuffer.Width, (uint)Framebuffer.Height);
                DebugDrawer.Render(gameCam.ViewProjectionMatrix, BANEngine.Core.Time.DeltaTime);

                Framebuffer.Unbind();
            }
            else
            {
                // No camera
                Framebuffer.Bind();
                renderer.Clear(0.0f, 0.0f, 0.0f);
                Framebuffer.Unbind();
                
                var size = ImGui.CalcTextSize("No Camera");
                var cursor = ImGui.GetCursorPos();
                ImGui.SetCursorPos(new Vector2(
                    (ViewportSize.X - size.X) * 0.5f,
                    (ViewportSize.Y - size.Y) * 0.5f));
                ImGui.TextColored(new Vector4(1, 0, 0, 1), "No Camera");
                ImGui.SetCursorPos(cursor);
            }
        }

        ImGui.Image((nint)Framebuffer.ColorTexture, ViewportSize, new Vector2(0, 1), new Vector2(1, 0));

        // ─── Interaction Prompt ───
        if (scene != null && playMode == PlayMode.Playing)
        {
            // Use a mock graph just for the SceneRef/Context (needed by TryGetLookTarget)
            var mockGraph = new NodeGraph { SceneRef = scene };
            if (NodeGameplayUtils.TryGetLookTarget(mockGraph, 5.0f, out var target))
            {
                if (target.HasComponent<InteractableComponent>())
                {
                    var interactable = target.GetComponent<InteractableComponent>();
                    if (interactable.IsEnabled)
                    {
                        var prompt = $"{interactable.Prompt} [{interactable.InteractionKey}]";
                        var size = ImGui.CalcTextSize(prompt);
                        var drawList = ImGui.GetWindowDrawList();
                        var windowPos = ImGui.GetWindowPos();
                        
                        // Center of viewport
                        var center = windowPos + ViewportSize * 0.5f;
                        center.Y += 50; // Offset downwards slightly
                        
                        // Background rect
                        var pad = new Vector2(10, 5);
                        drawList.AddRectFilled(center - size * 0.5f - pad, center + size * 0.5f + pad, 
                            ImGui.GetColorU32(new Vector4(0, 0, 0, 0.6f)), 4.0f);
                        
                        // Text
                        drawList.AddText(center - size * 0.5f, 0xFFFFFFFF, prompt);
                    }
                }
            }
            
            // Crosshair
            var crossSize = 10f;
            var crossColor = 0xAAFFFFFF;
            var vCenter = ImGui.GetWindowPos() + ViewportSize * 0.5f;
            var dl = ImGui.GetWindowDrawList();
            dl.AddLine(vCenter - new Vector2(crossSize, 0), vCenter + new Vector2(crossSize, 0), crossColor, 1.5f);
            dl.AddLine(vCenter - new Vector2(0, crossSize), vCenter + new Vector2(0, crossSize), crossColor, 1.5f);
        }

        ImGui.End();
        ImGui.PopStyleVar();
    }

    public void Dispose()
    {
        Framebuffer?.Dispose();
    }
}
