using System.Numerics;
using ImGuiNET;
using BANEngine.Core;
using BANEngine.Scene;

namespace BANEngine.Editor;

public class AssetBrowserPanel
{
    private string _currentPath;
    private readonly string _rootPath;
    private readonly List<FileSystemEntry> _entries = new();
    private string _selectedFile = "";
    private float _iconSize = 80;

    // Rename state
    private bool _isRenaming;
    private string _renameBuffer = "";
    private string _renamingFile = "";
    // Events
    public event Action<string> OnOpenScript;
    public event Action<string> OnOpenScene;

    public struct FileSystemEntry
    {
        public string Name;
        public string FullPath;
        public bool IsDirectory;
        public string Extension;
        public long Size;
    }

    public AssetBrowserPanel(string projectPath)
    {
        _rootPath = Path.Combine(projectPath, "assets");
        if (!Directory.Exists(_rootPath))
            Directory.CreateDirectory(_rootPath);

        // Also ensure scripts directory exists
        var scriptsDir = Path.Combine(projectPath, "scripts");
        if (!Directory.Exists(scriptsDir))
            Directory.CreateDirectory(scriptsDir);

        _currentPath = _rootPath;
        RefreshEntries();
    }

    public void OnGUI()
    {
        if (ImGui.Begin("Asset Browser"))
        {
            // Navigation bar
            DrawNavigationBar();

            ImGui.Separator();

            // Split: folder tree on left, files on right
            if (ImGui.BeginTable("AssetBrowserLayout", 2, ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerV))
            {
                ImGui.TableSetupColumn("Tree", ImGuiTableColumnFlags.WidthFixed, 200);
                ImGui.TableSetupColumn("Content", ImGuiTableColumnFlags.WidthStretch);

                ImGui.TableNextRow();

                // Left: folder tree
                ImGui.TableSetColumnIndex(0);
                if (ImGui.BeginChild("FolderTree"))
                {
                    DrawFolderTree(_rootPath);
                }
                ImGui.EndChild();

                // Right: file grid
                ImGui.TableSetColumnIndex(1);
                if (ImGui.BeginChild("FileGrid"))
                {
                    DrawFileGrid();
                }
                ImGui.EndChild();

                ImGui.EndTable();
            }
        }
        ImGui.End();
    }

    private void DrawNavigationBar()
    {
        // Back button
        if (ImGui.Button("<"))
        {
            var parent = Directory.GetParent(_currentPath);
            if (parent != null && _currentPath != _rootPath)
            {
                _currentPath = parent.FullName;
                RefreshEntries();
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Home"))
        {
            _currentPath = _rootPath;
            RefreshEntries();
        }

        ImGui.SameLine();
        if (ImGui.Button("Refresh"))
            RefreshEntries();

        // Breadcrumb path
        ImGui.SameLine();
        string relativePath = Path.GetRelativePath(_rootPath, _currentPath);
        ImGui.Text($"assets/{relativePath.Replace('\\', '/')}");

        // Import button
        ImGui.SameLine(ImGui.GetWindowWidth() - 160);
        if (ImGui.Button("Import Asset"))
        {
            Logger.Info("Import dialog would open here (use drag-and-drop for now)");
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(60);
        ImGui.SliderFloat("##iconSize", ref _iconSize, 40, 150, "");
    }

    private void DrawFolderTree(string path)
    {
        try
        {
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name)) name = "assets";

            var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;
            if (_currentPath == path)
                flags |= ImGuiTreeNodeFlags.Selected;

            bool hasSubDirs = false;
            try { hasSubDirs = Directory.GetDirectories(path).Length > 0; }
            catch { }

            if (!hasSubDirs)
                flags |= ImGuiTreeNodeFlags.Leaf;

            bool open = ImGui.TreeNodeEx($"[F] {name}###{path}", flags);

            if (ImGui.IsItemClicked())
            {
                _currentPath = path;
                RefreshEntries();
            }

            if (open)
            {
                try
                {
                    foreach (var dir in Directory.GetDirectories(path))
                        DrawFolderTree(dir);
                }
                catch { }
                ImGui.TreePop();
            }
        }
        catch { }
    }

    private void DrawFileGrid()
    {
        float panelWidth = ImGui.GetContentRegionAvail().X;
        int columns = Math.Max(1, (int)(panelWidth / (_iconSize + 16)));

        // Context menu on empty space (right-click)
        if (ImGui.BeginPopupContextWindow("AssetContextMenu"))
        {
            if (ImGui.BeginMenu("Create"))
            {
                if (ImGui.MenuItem("[S]  C# Script"))
                {
                    CreateNewScript();
                }

                if (ImGui.MenuItem("[F]  Folder"))
                {
                    CreateNewFolder();
                }

                if (ImGui.MenuItem("[Shader]  Shader"))
                {
                    CreateNewShader();
                }

                if (ImGui.MenuItem("[Scene]  Scene"))
                {
                    CreateNewScene();
                }

                if (ImGui.MenuItem("[BP]  Blueprint"))
                {
                    CreateNewBlueprint();
                }

                if (ImGui.MenuItem("[Anim]  Animation"))
                {
                    CreateNewAnimation();
                }

                ImGui.EndMenu();
            }

            ImGui.Separator();

            if (ImGui.MenuItem("Refresh")) RefreshEntries();

            if (!string.IsNullOrEmpty(_selectedFile) && File.Exists(_selectedFile))
            {
                ImGui.Separator();

                if (ImGui.MenuItem("Rename"))
                {
                    _isRenaming = true;
                    _renamingFile = _selectedFile;
                    _renameBuffer = Path.GetFileName(_selectedFile);
                }

                if (ImGui.MenuItem("Delete"))
                {
                    try
                    {
                        File.Delete(_selectedFile);
                        _selectedFile = "";
                        RefreshEntries();
                        Logger.Info("File deleted");
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Delete failed: {ex.Message}");
                    }
                }
            }

            ImGui.EndPopup();
        }

        // Rename popup
        if (_isRenaming)
        {
            ImGui.OpenPopup("RenameAsset");
            _isRenaming = false;
        }

        bool renameOpen = true;
        if (ImGui.BeginPopupModal("RenameAsset", ref renameOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.Text("New name:");
            ImGui.SetNextItemWidth(300);
            if (ImGui.InputText("##rename", ref _renameBuffer, 256, ImGuiInputTextFlags.EnterReturnsTrue))
            {
                RenameFile(_renamingFile, _renameBuffer);
                ImGui.CloseCurrentPopup();
            }
            if (ImGui.Button("OK", new Vector2(100, 0)))
            {
                RenameFile(_renamingFile, _renameBuffer);
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("Cancel", new Vector2(100, 0)))
                ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }

        if (ImGui.BeginTable("FileGridTable", columns))
        {
            foreach (var entry in _entries)
            {
                ImGui.TableNextColumn();
                DrawFileEntry(entry);
            }
            ImGui.EndTable();
        }
    }

    private void DrawFileEntry(FileSystemEntry entry)
    {
        ImGui.PushID(entry.FullPath);

        bool isSelected = _selectedFile == entry.FullPath;
        var icon = GetFileIcon(entry);
        var iconColor = GetFileColor(entry);

        // File button
        ImGui.PushStyleColor(ImGuiCol.Button, isSelected
            ? new Vector4(0.2f, 0.4f, 0.7f, 0.4f)
            : new Vector4(0, 0, 0, 0));

        if (ImGui.Button($"{icon}\n{TruncateName(entry.Name, 12)}",
            new Vector2(_iconSize, _iconSize + 20)))
        {
            _selectedFile = entry.FullPath;
        }

        ImGui.PopStyleColor();

        // Double-click to open
        if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
        {
            if (entry.IsDirectory)
            {
                _currentPath = entry.FullPath;
                RefreshEntries();
            }
            else
            {
                HandleFileOpen(entry);
            }
        }

        // Per-file context menu (right-click on file)
        if (ImGui.BeginPopupContextItem($"FileCtx_{entry.FullPath}"))
        {
            if (!entry.IsDirectory && entry.Extension.ToLower() == ".cs")
            {
                if (ImGui.MenuItem("[Edit]  Open in Script Editor"))
                {
                    OnOpenScript?.Invoke(entry.FullPath);
                }
                ImGui.Separator();
            }

            if (ImGui.MenuItem("Rename"))
            {
                _isRenaming = true;
                _renamingFile = entry.FullPath;
                _renameBuffer = entry.Name;
            }

            if (ImGui.MenuItem("Delete"))
            {
                try
                {
                    if (entry.IsDirectory)
                        Directory.Delete(entry.FullPath, true);
                    else
                        File.Delete(entry.FullPath);
                    RefreshEntries();
                    Logger.Info($"Deleted: {entry.Name}");
                }
                catch (Exception ex)
                {
                    Logger.Error($"Delete failed: {ex.Message}");
                }
            }

            ImGui.EndPopup();
        }

        // Drag source for files
        if (!entry.IsDirectory && ImGui.BeginDragDropSource())
        {
            // Encode path as UTF-8 bytes for the payload
            unsafe
            {
                var pathBytes = System.Text.Encoding.UTF8.GetBytes(entry.FullPath + "\0");
                fixed (byte* ptr = pathBytes)
                {
                    ImGui.SetDragDropPayload("ASSET_PATH", (IntPtr)ptr, (uint)pathBytes.Length);
                }
            }
            ImGui.Text($"[Move] {entry.Name}");
            ImGui.EndDragDropSource();
        }

        // Tooltip
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.Text(entry.Name);
            if (!entry.IsDirectory)
                ImGui.Text($"Size: {FormatSize(entry.Size)}");
            ImGui.Text($"Type: {(entry.IsDirectory ? "Folder" : entry.Extension.ToUpper())}");
            if (!entry.IsDirectory && entry.Extension.ToLower() == ".cs")
                ImGui.TextColored(new Vector4(0.5f, 0.8f, 0.5f, 1), "Double-click to open in Script Editor");
            ImGui.EndTooltip();
        }

        ImGui.PopID();
    }

    // ═══════════════════════════════════════════════════════════════
    //  FILE OPERATIONS
    // ═══════════════════════════════════════════════════════════════

    private void HandleFileOpen(FileSystemEntry entry)
    {
        string ext = entry.Extension.ToLower();
        switch (ext)
        {
            case ".cs":
                Logger.Info($"Opening script: {entry.Name}");
                OnOpenScript?.Invoke(entry.FullPath);
                break;
            case ".scene":
                Logger.Info($"Opening scene: {entry.Name}");
                OnOpenScene?.Invoke(entry.FullPath);
                break;
            case ".json":
                Logger.Info($"Opening json: {entry.Name}");
                break;
            default:
                Logger.Info($"Opening: {entry.Name}");
                break;
        }
    }

    private void CreateNewScript()
    {
        string scriptName = "NewScript";
        string scriptPath = Path.Combine(_currentPath, $"{scriptName}.cs");
        int i = 1;
        while (File.Exists(scriptPath))
        {
            scriptName = $"NewScript{i++}";
            scriptPath = Path.Combine(_currentPath, $"{scriptName}.cs");
        }

        string template = $@"using BANEngine.Scripting;
using BANEngine.Scene;
using System.Numerics;

public class {scriptName} : BanBehaviour
{{
    public float speed = 5.0f;

    public override void Start()
    {{
        BanDebug.Log($""{{Name}} started!"");
    }}

    public override void Update()
    {{
        // Your code here
        var pos = Transform.Position;
        // pos.X += speed * Time.DeltaTime;
        // Transform.Position = pos;
    }}
}}
";
        try
        {
            File.WriteAllText(scriptPath, template);
            RefreshEntries();
            _selectedFile = scriptPath;
            Logger.Success($"Created script: {scriptName}.cs");

            // Auto-open in script editor
            OnOpenScript?.Invoke(scriptPath);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to create script: {ex.Message}");
        }
    }

    private void CreateNewFolder()
    {
        string newDir = Path.Combine(_currentPath, "New Folder");
        int i = 1;
        while (Directory.Exists(newDir))
            newDir = Path.Combine(_currentPath, $"New Folder ({i++})");
        Directory.CreateDirectory(newDir);
        RefreshEntries();
        Logger.Info("Created new folder");
    }

    private void CreateNewShader()
    {
        string name = "NewShader";
        string path = Path.Combine(_currentPath, $"{name}.glsl");
        int i = 1;
        while (File.Exists(path))
        {
            name = $"NewShader{i++}";
            path = Path.Combine(_currentPath, $"{name}.glsl");
        }

        string template = @"#version 330 core

// ── Vertex Shader ──
#ifdef VERTEX
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aTexCoords;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;

out vec3 vNormal;
out vec2 vTexCoords;

void main() {
    vNormal = mat3(transpose(inverse(uModel))) * aNormal;
    vTexCoords = aTexCoords;
    gl_Position = uProjection * uView * uModel * vec4(aPos, 1.0);
}
#endif

// ── Fragment Shader ──
#ifdef FRAGMENT
in vec3 vNormal;
in vec2 vTexCoords;
out vec4 FragColor;

void main() {
    vec3 N = normalize(vNormal);
    float light = max(dot(N, normalize(vec3(1, 1, 1))), 0.15);
    FragColor = vec4(vec3(light), 1.0);
}
#endif
";
        File.WriteAllText(path, template);
        RefreshEntries();
        Logger.Success($"Created shader: {name}.glsl");
    }

    private void CreateNewScene()
    {
        string name = "NewScene";
        string path = Path.Combine(_currentPath, $"{name}.scene");
        int i = 1;
        while (File.Exists(path))
        {
            name = $"NewScene{i++}";
            path = Path.Combine(_currentPath, $"{name}.scene");
        }
        File.WriteAllText(path, "{}");
        RefreshEntries();
        Logger.Success($"Created scene: {name}.scene");
    }

    private void CreateNewBlueprint()
    {
        string name = "NewBlueprint";
        string path = Path.Combine(_currentPath, $"{name}.bp");
        int i = 1;
        while (File.Exists(path))
        {
            name = $"NewBlueprint{i++}";
            path = Path.Combine(_currentPath, $"{name}.bp");
        }
        File.WriteAllText(path, "{}");
        RefreshEntries();
        Logger.Success($"Created blueprint: {name}.bp");
    }

    private void CreateNewAnimation()
    {
        string name = "NewAnimation";
        string path = Path.Combine(_currentPath, $"{name}.anim.json");
        int i = 1;
        while (File.Exists(path))
        {
            name = $"NewAnimation{i++}";
            path = Path.Combine(_currentPath, $"{name}.anim.json");
        }

        string template = @"{
  ""duration"": 2.0,
  ""keyframes"": [
    {
      ""time"": 0.0,
      ""position"": [0.0, 0.0, 0.0],
      ""rotation"": [0.0, 0.0, 0.0],
      ""scale"": [1.0, 1.0, 1.0]
    },
    {
      ""time"": 1.0,
      ""position"": [0.0, 1.0, 0.0],
      ""rotation"": [0.0, 180.0, 0.0],
      ""scale"": [1.0, 1.0, 1.0]
    },
    {
      ""time"": 2.0,
      ""position"": [0.0, 0.0, 0.0],
      ""rotation"": [0.0, 360.0, 0.0],
      ""scale"": [1.0, 1.0, 1.0]
    }
  ]
}";
        File.WriteAllText(path, template);
        RefreshEntries();
        Logger.Success($"Created animation: {name}.anim.json");
    }

    private void RenameFile(string oldPath, string newName)
    {
        try
        {
            string dir = Path.GetDirectoryName(oldPath);
            string newPath = Path.Combine(dir, newName);
            if (File.Exists(oldPath))
                File.Move(oldPath, newPath);
            else if (Directory.Exists(oldPath))
                Directory.Move(oldPath, newPath);
            RefreshEntries();
            Logger.Info($"Renamed to: {newName}");
        }
        catch (Exception ex)
        {
            Logger.Error($"Rename failed: {ex.Message}");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  HELPERS
    // ═══════════════════════════════════════════════════════════════

    private string GetFileIcon(FileSystemEntry entry)
    {
        if (entry.IsDirectory) return "[Folder]";
        if (entry.Name.EndsWith(".anim.json", StringComparison.OrdinalIgnoreCase)) return "[Anim]";
        return entry.Extension.ToLower() switch
        {
            ".fbx" or ".obj" or ".gltf" or ".glb" or ".dae" => "[Model]",
            ".png" or ".jpg" or ".jpeg" or ".tga" or ".bmp" or ".hdr" => "[Image]",
            ".cs" => "[Script]",
            ".shader" or ".vert" or ".frag" or ".glsl" => "[Shader]",
            ".wav" or ".mp3" or ".ogg" => "[Audio]",
            ".json" or ".xml" or ".yaml" => "[Config]",
            ".scene" => "[Scene]",
            ".bp" => "[BP]",
            _ => "[File]"
        };
    }

    private Vector4 GetFileColor(FileSystemEntry entry)
    {
        if (entry.IsDirectory) return new Vector4(0.9f, 0.8f, 0.3f, 1);
        if (entry.Name.EndsWith(".anim.json", StringComparison.OrdinalIgnoreCase)) return new Vector4(0.9f, 0.6f, 0.2f, 1);
        return entry.Extension.ToLower() switch
        {
            ".cs" => new Vector4(0.3f, 0.7f, 0.3f, 1),
            ".fbx" or ".obj" => new Vector4(0.3f, 0.6f, 0.9f, 1),
            ".png" or ".jpg" => new Vector4(0.9f, 0.4f, 0.6f, 1),
            ".bp" => new Vector4(0.3f, 0.6f, 1.0f, 1),
            _ => new Vector4(0.7f, 0.7f, 0.7f, 1)
        };
    }

    private void RefreshEntries()
    {
        _entries.Clear();

        try
        {
            foreach (var dir in Directory.GetDirectories(_currentPath))
            {
                _entries.Add(new FileSystemEntry
                {
                    Name = Path.GetFileName(dir),
                    FullPath = dir,
                    IsDirectory = true,
                    Extension = ""
                });
            }

            foreach (var file in Directory.GetFiles(_currentPath))
            {
                var info = new FileInfo(file);
                _entries.Add(new FileSystemEntry
                {
                    Name = Path.GetFileName(file),
                    FullPath = file,
                    IsDirectory = false,
                    Extension = info.Extension,
                    Size = info.Length
                });
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to read directory: {ex.Message}");
        }
    }

    private string TruncateName(string name, int maxLen)
    {
        if (name.Length <= maxLen) return name;
        return name[..(maxLen - 3)] + "...";
    }

    private string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }
}
