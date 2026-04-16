using System.Numerics;
using ImGuiNET;
using BANEngine.Scene;
using BANEngine.Core;

namespace BANEngine.Editor;

public class SceneHierarchyPanel
{
    private GameScene _scene;
    private Entity _renaming;
    private string _renameBuffer = "";
    private string _searchBuffer = "";
    public event Action<string> OnImportModelRequested;

    public void SetScene(GameScene scene) => _scene = scene;

    public void OnGUI()
    {
        if (ImGui.Begin("Hierarchy"))
        {
            if (_scene == null) { ImGui.End(); return; }

            // Search filter
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##search", "Search...", ref _searchBuffer, 256);
            ImGui.Separator();

            // Entity tree
            foreach (var entity in _scene.GetRootEntities())
            {
                DrawEntityNode(entity);
            }

            // Right-click on empty space
            if (ImGui.BeginPopupContextWindow("HierarchyContextMenu", ImGuiPopupFlags.MouseButtonRight | ImGuiPopupFlags.NoOpenOverItems))
            {
                DrawCreateMenu();
                ImGui.EndPopup();
            }

            // Click on empty space to deselect
            if (ImGui.IsWindowHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !ImGui.IsAnyItemHovered())
            {
                _scene.SelectedEntity = null;
            }

            // Drop target for the whole window (unparenting / model import)
            float availHeight = ImGui.GetContentRegionAvail().Y;
            if (availHeight < 50) availHeight = 50; 
            ImGui.Dummy(new Vector2(ImGui.GetWindowWidth(), availHeight));

            if (ImGui.BeginDragDropTarget())
            {
                // 1. Unparenting
                var entityPayload = ImGui.AcceptDragDropPayload("ENTITY_ID");
                unsafe
                {
                    if (entityPayload.NativePtr != null)
                    {
                        uint droppedId = *(uint*)entityPayload.Data;
                        var droppedEntity = _scene.GetEntity(droppedId);
                        if (droppedEntity != null && droppedEntity.Parent != null)
                        {
                            var worldBefore = droppedEntity.Transform.WorldMatrix;
                            droppedEntity.SetParent(null);
                            droppedEntity.Transform.ApplyWorldMatrix(worldBefore);
                            Logger.Info($"Unparented {droppedEntity.Name}");
                        }
                    }
                }

                // 2. Importing Models from Asset Browser
                var assetPayload = ImGui.AcceptDragDropPayload("ASSET_PATH");
                unsafe
                {
                    if (assetPayload.NativePtr != null)
                    {
                        string path = System.Text.Encoding.UTF8.GetString(
                            (byte*)assetPayload.Data, (int)assetPayload.DataSize).TrimEnd('\0');
                        
                        string ext = System.IO.Path.GetExtension(path).ToLower();
                        if (ext == ".fbx" || ext == ".obj" || ext == ".glb" || ext == ".gltf")
                        {
                            OnImportModelRequested?.Invoke(path);
                        }
                    }
                }
                ImGui.EndDragDropTarget();
            }
        }
        ImGui.End();
    }

    private void DrawEntityNode(Entity entity)
    {
        var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;

        if (_scene.SelectedEntity == entity)
            flags |= ImGuiTreeNodeFlags.Selected;

        if (entity.Children.Count == 0)
            flags |= ImGuiTreeNodeFlags.Leaf;

        // Icon based on components
        string icon = GetEntityIcon(entity);
        bool opened = ImGui.TreeNodeEx($"{icon} {entity.Name}###{entity.ID}", flags);

        // Selection
        if (ImGui.IsItemClicked())
        {
            _scene.SelectedEntity = entity;
        }

        // Context menu
        if (ImGui.BeginPopupContextItem())
        {
            if (ImGui.MenuItem("\uf044  Rename"))
            {
                _renaming = entity;
                _renameBuffer = entity.Name;
            }
            if (ImGui.MenuItem("\uf0c5  Duplicate"))
            {
                DuplicateEntity(entity);
            }
            ImGui.Separator();
            DrawCreateMenu();
            ImGui.Separator();
            if (ImGui.MenuItem("\uf1f8  Delete"))
            {
                _scene.DestroyEntity(entity.ID);
                if (_scene.SelectedEntity == entity)
                    _scene.SelectedEntity = null;
            }
            ImGui.EndPopup();
        }

        // Drag source
        if (ImGui.BeginDragDropSource())
        {
            uint id = entity.ID;
            unsafe
            {
                ImGui.SetDragDropPayload("ENTITY_ID", (IntPtr)(&id), sizeof(uint));
            }
            ImGui.Text(entity.Name);
            ImGui.EndDragDropSource();
        }

        // Drop target (reparenting)
        if (ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload("ENTITY_ID");
            unsafe
            {
                if (payload.NativePtr != null)
                {
                    uint droppedId = *(uint*)payload.Data;
                    var droppedEntity = _scene.GetEntity(droppedId);
                    if (droppedEntity != null && droppedEntity != entity)
                    {
                        // To keep the object at the same world position, we capture its current world matrix
                        // before the change, then apply it back after the parent change.
                        var worldBefore = droppedEntity.Transform.WorldMatrix;
                        droppedEntity.SetParent(entity);
                        droppedEntity.Transform.ApplyWorldMatrix(worldBefore);

                        Logger.Info($"Reparented {droppedEntity.Name} to {entity.Name}");
                    }
                }
            }
            ImGui.EndDragDropTarget();
        }

        if (opened)
        {
            foreach (var child in entity.Children.ToList())
                DrawEntityNode(child);
            ImGui.TreePop();
        }
    }

    private string GetEntityIcon(Entity entity)
    {
        if (entity.HasComponent<CameraComponent>()) return "[Cam]";
        if (entity.HasComponent<LightComponent>()) return "[Light]";
        if (entity.HasComponent<MeshRendererComponent>()) return "[Mesh]";
        if (entity.HasComponent<ScriptComponent>()) return "[Script]";
        if (entity.HasComponent<BlueprintComponent>()) return "[BP]";
        return "[Obj]";
    }

    private void DrawCreateMenu()
    {
        if (ImGui.BeginMenu("Create"))
        {
            if (ImGui.MenuItem("Empty")) _scene.CreateEntity("Empty");
            ImGui.Separator();
            if (ImGui.BeginMenu("3D Object"))
            {
                if (ImGui.MenuItem("Cube")) _scene.CreatePrimitive("Cube", PrimitiveType.Cube);
                if (ImGui.MenuItem("Sphere")) _scene.CreatePrimitive("Sphere", PrimitiveType.Sphere);
                if (ImGui.MenuItem("Plane")) _scene.CreatePrimitive("Plane", PrimitiveType.Plane);
                if (ImGui.MenuItem("Cylinder")) _scene.CreatePrimitive("Cylinder", PrimitiveType.Cylinder);
                ImGui.EndMenu();
            }
            if (ImGui.MenuItem("Camera")) _scene.CreateCamera("Camera");
            if (ImGui.BeginMenu("Light"))
            {
                if (ImGui.MenuItem("Directional Light")) _scene.CreateLight("Directional Light", LightType.Directional);
                if (ImGui.MenuItem("Point Light")) _scene.CreateLight("Point Light", LightType.Point);
                if (ImGui.MenuItem("Spot Light")) _scene.CreateLight("Spot Light", LightType.Spot);
                ImGui.EndMenu();
            }
            ImGui.EndMenu();
        }
    }

    private void DuplicateEntity(Entity entity)
    {
        var copy = _scene.CreateEntity(entity.Name + " (Copy)");
        copy.Transform.Position = entity.Transform.Position + new Vector3(1, 0, 0);
        copy.Transform.Rotation = entity.Transform.Rotation;
        copy.Transform.Scale = entity.Transform.Scale;

        // Copy components
        if (entity.HasComponent<MeshRendererComponent>())
        {
            var src = entity.GetComponent<MeshRendererComponent>();
            var dst = copy.AddComponent<MeshRendererComponent>();
            dst.MeshType = src.MeshType;
            dst.MeshId = src.MeshId;
            dst.Color = src.Color;
        }
        if (entity.HasComponent<LightComponent>())
        {
            var src = entity.GetComponent<LightComponent>();
            var dst = copy.AddComponent<LightComponent>();
            dst.Type = src.Type;
            dst.Color = src.Color;
            dst.Intensity = src.Intensity;
        }
        if (entity.HasComponent<CameraComponent>())
        {
            var src = entity.GetComponent<CameraComponent>();
            var dst = copy.AddComponent<CameraComponent>();
            dst.FieldOfView = src.FieldOfView;
        }
    }
}
