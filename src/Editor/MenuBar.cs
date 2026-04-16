using System.Numerics;
using ImGuiNET;
using BANEngine.Core;
using BANEngine.Scene;

namespace BANEngine.Editor;

public class MenuBarPanel
{
    private GameScene _scene;
    private bool _showAbout;
    private bool _showDemoWindow;

    // Panel visibility
    public bool ShowHierarchy = true;
    public bool ShowInspector = true;
    public bool ShowConsole = true;
    public bool ShowAssetBrowser = true;
    public bool ShowViewport = true;
    public bool ShowGame = true;
    public bool ShowNodeEditor = false;
    public bool ShowScriptEditor = false;
    public bool ShowAnimation = false;

    public event Action OnNewScene;
    public event Action OnOpenScene;
    public event Action OnSaveScene;

    public void SetScene(GameScene scene) => _scene = scene;

    public void OnGUI()
    {
        if (ImGui.BeginMainMenuBar())
        {
            if (ImGui.BeginMenu("File"))
            {
                if (ImGui.MenuItem("New Scene", "Ctrl+N"))
                    OnNewScene?.Invoke();

                if (ImGui.MenuItem("Open Scene...", "Ctrl+O"))
                    OnOpenScene?.Invoke();

                if (ImGui.MenuItem("Save Scene", "Ctrl+S"))
                    OnSaveScene?.Invoke();

                if (ImGui.MenuItem("Save Scene As...", "Ctrl+Shift+S"))
                    OnSaveScene?.Invoke();

                ImGui.Separator();

                if (ImGui.MenuItem("Exit", "Alt+F4"))
                    Environment.Exit(0);

                ImGui.EndMenu();
            }

            if (ImGui.BeginMenu("Edit"))
            {
                if (ImGui.MenuItem("Undo", "Ctrl+Z", false, false)) { }
                if (ImGui.MenuItem("Redo", "Ctrl+Y", false, false)) { }
                ImGui.Separator();
                if (ImGui.MenuItem("Preferences...")) { }
                if (ImGui.MenuItem("Project Settings...")) { }
                ImGui.EndMenu();
            }

            if (ImGui.BeginMenu("GameObject"))
            {
                if (ImGui.MenuItem("Create Empty", "Ctrl+Shift+N"))
                    _scene?.CreateEntity("Empty");

                ImGui.Separator();

                if (ImGui.BeginMenu("3D Object"))
                {
                    if (ImGui.MenuItem("Cube"))
                        _scene?.CreatePrimitive("Cube", PrimitiveType.Cube);
                    if (ImGui.MenuItem("Sphere"))
                        _scene?.CreatePrimitive("Sphere", PrimitiveType.Sphere);
                    if (ImGui.MenuItem("Plane"))
                        _scene?.CreatePrimitive("Plane", PrimitiveType.Plane);
                    if (ImGui.MenuItem("Cylinder"))
                        _scene?.CreatePrimitive("Cylinder", PrimitiveType.Cylinder);
                    ImGui.EndMenu();
                }

                if (ImGui.BeginMenu("Light"))
                {
                    if (ImGui.MenuItem("Directional Light"))
                        _scene?.CreateLight("Directional Light", LightType.Directional);
                    if (ImGui.MenuItem("Point Light"))
                        _scene?.CreateLight("Point Light", LightType.Point);
                    if (ImGui.MenuItem("Spot Light"))
                        _scene?.CreateLight("Spot Light", LightType.Spot);
                    ImGui.EndMenu();
                }

                if (ImGui.MenuItem("Camera"))
                    _scene?.CreateCamera("Camera");

                ImGui.EndMenu();
            }

            if (ImGui.BeginMenu("Component"))
            {
                if (ImGui.MenuItem("Add Script") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<ScriptComponent>();
                if (ImGui.MenuItem("Add Blueprint") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<BlueprintComponent>();
                ImGui.Separator();
                if (ImGui.MenuItem("Mesh Renderer") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<MeshRendererComponent>();
                if (ImGui.MenuItem("Rigidbody") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<RigidbodyComponent>();
                if (ImGui.MenuItem("Box Collider") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<BoxColliderComponent>();
                if (ImGui.MenuItem("Sphere Collider") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<SphereColliderComponent>();
                if (ImGui.MenuItem("Sprite Renderer") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<SpriteRendererComponent>();
                if (ImGui.MenuItem("Audio Source") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<AudioSourceComponent>();
                if (ImGui.MenuItem("Capsule Collider") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<CapsuleColliderComponent>();
                if (ImGui.MenuItem("Character Controller") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<CharacterControllerComponent>();
                if (ImGui.MenuItem("Animator") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<AnimatorComponent>();
                if (ImGui.MenuItem("Nav Agent") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<NavAgentComponent>();
                if (ImGui.MenuItem("Particle Emitter") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<ParticleEmitterComponent>();
                if (ImGui.MenuItem("Trail Renderer") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<TrailRendererComponent>();
                if (ImGui.MenuItem("Health") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<HealthComponent>();
                if (ImGui.MenuItem("Interactable") && _scene?.SelectedEntity != null)
                    _scene.SelectedEntity.AddComponent<InteractableComponent>();
                ImGui.EndMenu();
            }

            if (ImGui.BeginMenu("Window"))
            {
                ImGui.MenuItem("Scene", null, ref ShowViewport);
                ImGui.MenuItem("Game", null, ref ShowGame);
                ImGui.MenuItem("Hierarchy", null, ref ShowHierarchy);
                ImGui.MenuItem("Inspector", null, ref ShowInspector);
                ImGui.MenuItem("Console", null, ref ShowConsole);
                ImGui.MenuItem("Asset Browser", null, ref ShowAssetBrowser);
                ImGui.MenuItem("Visual Scripting", null, ref ShowNodeEditor);
                ImGui.MenuItem("Script Editor", null, ref ShowScriptEditor);
                ImGui.MenuItem("Animation", null, ref ShowAnimation);
                ImGui.Separator();
                ImGui.MenuItem("ImGui Demo", null, ref _showDemoWindow);
                ImGui.EndMenu();
            }

            if (ImGui.BeginMenu("Help"))
            {
                if (ImGui.MenuItem("About BAN Engine"))
                    _showAbout = true;
                ImGui.EndMenu();
            }

            // Right-aligned info
            float fps = Time.FPS;
            string fpsText = $"FPS: {fps:F0} | Entities: {_scene?.GetAllEntities().Count ?? 0}";
            float textWidth = ImGui.CalcTextSize(fpsText).X;
            ImGui.SetCursorPosX(ImGui.GetWindowWidth() - textWidth - 10);
            ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1), fpsText);

            ImGui.EndMainMenuBar();
        }

        // About popup
        if (_showAbout)
        {
            ImGui.OpenPopup("About BAN Engine");
            _showAbout = false;
        }

        bool p_open = true;
        if (ImGui.BeginPopupModal("About BAN Engine", ref p_open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.Text("BAN Engine v0.1.0");
            ImGui.Separator();
            ImGui.Text("A 3D Game Engine built from scratch");
            ImGui.Text("C# | .NET 8 | OpenGL | ImGui");
            ImGui.Spacing();
            if (ImGui.Button("OK", new Vector2(120, 0)))
                ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }

        if (_showDemoWindow)
            ImGui.ShowDemoWindow(ref _showDemoWindow);
    }
}
