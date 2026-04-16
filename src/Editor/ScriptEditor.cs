using System.Numerics;
using ImGuiNET;
using BANEngine.Core;
using BANEngine.Scripting;

namespace BANEngine.Editor;

/// <summary>
/// Embedded C# script editor with syntax highlighting, compile, save/load.
/// </summary>
public class ScriptEditorPanel
{
    private string _code = @"using BANEngine.Scripting;
using BANEngine.Scene;
using System.Numerics;

public class MyScript : BanBehaviour
{
    public float speed = 5.0f;
    public float rotationSpeed = 90.0f;

    public override void Start()
    {
        BanDebug.Log($""Script started on {Name}"");
    }

    public override void Update()
    {
        // Rotate the object
        var rot = Transform.Rotation;
        rot.Y += rotationSpeed * 0.016f;
        Transform.Rotation = rot;
    }
}
";

    private string _filePath = "";
    private string _fileName = "NewScript.cs";
    private bool _isDirty;
    private bool _isCompiled;
    private string _compileOutput = "";
    private List<string> _compileErrors = new();
    private ScriptEngine _scriptEngine;
    private string _projectPath = "";

    // File browser state
    private string _browseDir = "";
    private List<string> _availableScripts = new();

    public ScriptEditorPanel(string projectPath)
    {
        _projectPath = projectPath;
        _scriptEngine = new ScriptEngine();

        // Ensure scripts directory exists
        string scriptsDir = Path.Combine(projectPath, "scripts");
        if (!Directory.Exists(scriptsDir))
            Directory.CreateDirectory(scriptsDir);

        _browseDir = scriptsDir;
        RefreshScriptList();
    }

    /// <summary>
    /// Open a script file in the editor. Called from AssetBrowser or other panels.
    /// </summary>
    public void OpenScript(string path)
    {
        if (!File.Exists(path))
        {
            Logger.Error($"Script file not found: {path}");
            return;
        }

        LoadScript(path);
        Logger.Info($"Opened script: {Path.GetFileName(path)}");
    }

    public void OnGUI()
    {
        if (ImGui.Begin("Script Editor"))
        {
            DrawToolbar();
            ImGui.Separator();

            // Split: left = file list, right = editor
            float fileListWidth = 180;

            // File list panel
            ImGui.BeginChild("FileList", new Vector2(fileListWidth, -ImGui.GetFrameHeightWithSpacing() * 4), ImGuiChildFlags.Border);
            DrawFileList();
            ImGui.EndChild();

            ImGui.SameLine();

            // Code editor panel
            ImGui.BeginChild("CodeEditor", new Vector2(0, -ImGui.GetFrameHeightWithSpacing() * 4));
            DrawCodeEditor();
            ImGui.EndChild();

            // Compile output panel
            ImGui.Separator();
            DrawCompileOutput();
        }
        ImGui.End();
    }

    private void DrawToolbar()
    {
        // File name
        ImGui.TextColored(new Vector4(0.7f, 0.9f, 1, 1), _fileName);
        if (_isDirty) { ImGui.SameLine(); ImGui.Text("*"); }

        ImGui.SameLine(200);

        // New
        if (ImGui.Button("New"))
        {
            _code = @"using BANEngine.Scripting;
using BANEngine.Scene;
using System.Numerics;

public class NewScript : BanBehaviour
{
    public override void Start()
    {
        BanDebug.Log(""Hello from script!"");
    }

    public override void Update()
    {
        // Your code here
    }
}
";
            _fileName = "NewScript.cs";
            _filePath = "";
            _isDirty = true;
            _isCompiled = false;
            _compileErrors.Clear();
            _compileOutput = "";
        }

        ImGui.SameLine();

        // Save
        if (ImGui.Button("Save"))
        {
            SaveScript();
        }

        ImGui.SameLine();

        // Compile
        var compileColor = _isCompiled
            ? new Vector4(0.2f, 0.7f, 0.2f, 1)
            : new Vector4(0.9f, 0.5f, 0.1f, 1);
        ImGui.PushStyleColor(ImGuiCol.Button, compileColor);
        if (ImGui.Button("Compile"))
        {
            CompileScript();
        }
        ImGui.PopStyleColor();

        ImGui.SameLine();

        // Status
        if (_isCompiled)
        {
            ImGui.TextColored(new Vector4(0.2f, 0.9f, 0.2f, 1), "OK");
        }
        else if (_compileErrors.Count > 0)
        {
            ImGui.TextColored(new Vector4(0.9f, 0.3f, 0.3f, 1),
                $"{_compileErrors.Count} error(s)");
        }
    }

    private void DrawFileList()
    {
        ImGui.TextColored(new Vector4(0.6f, 0.6f, 0.6f, 1), "Scripts");
        ImGui.Separator();

        if (ImGui.Button("Refresh", new Vector2(-1, 0)))
        {
            RefreshScriptList();
        }

        ImGui.Spacing();

        foreach (var scriptPath in _availableScripts)
        {
            string name = Path.GetFileName(scriptPath);
            bool isSelected = scriptPath == _filePath;

            if (isSelected)
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.3f, 0.7f, 1, 1));

            if (ImGui.Selectable(name, isSelected))
            {
                LoadScript(scriptPath);
            }

            if (isSelected)
                ImGui.PopStyleColor();
        }
    }

    private void DrawCodeEditor()
    {
        // Line numbers + code editor
        var avail = ImGui.GetContentRegionAvail();

        // Use multiline text input as the editor
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.08f, 0.08f, 0.1f, 1));
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.9f, 0.9f, 0.85f, 1));

        // Use a monospace-friendly style
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 8));

        if (ImGui.InputTextMultiline("##code", ref _code, 65536, avail,
            ImGuiInputTextFlags.AllowTabInput))
        {
            _isDirty = true;
            _isCompiled = false;
        }

        ImGui.PopStyleVar();
        ImGui.PopStyleColor(2);

        // Keyboard shortcuts
        var io = ImGui.GetIO();
        if (io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.S))
        {
            SaveScript();
        }
        if (io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.B))
        {
            CompileScript();
        }
    }

    private void DrawCompileOutput()
    {
        ImGui.BeginChild("CompileOutput", Vector2.Zero, ImGuiChildFlags.Border);

        if (_compileErrors.Count > 0)
        {
            foreach (var error in _compileErrors)
            {
                ImGui.TextColored(new Vector4(1, 0.3f, 0.3f, 1), $"ERROR: {error}");
            }
        }
        else if (!string.IsNullOrEmpty(_compileOutput))
        {
            ImGui.TextColored(new Vector4(0.3f, 1, 0.3f, 1), _compileOutput);
        }
        else
        {
            ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1),
                "Press 'Compile' or Ctrl+B to compile | Ctrl+S to save");
        }

        ImGui.EndChild();
    }

    private void SaveScript()
    {
        if (string.IsNullOrEmpty(_filePath))
        {
            _filePath = Path.Combine(_browseDir, _fileName);
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath));
            File.WriteAllText(_filePath, _code);
            _isDirty = false;
            _fileName = Path.GetFileName(_filePath);
            Logger.Success($"Script saved: {_filePath}");
            RefreshScriptList();
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save: {ex.Message}");
        }
    }

    private void LoadScript(string path)
    {
        try
        {
            _code = File.ReadAllText(path);
            _filePath = path;
            _fileName = Path.GetFileName(path);
            _isDirty = false;
            _isCompiled = false;
            _compileErrors.Clear();
            _compileOutput = "";
            Logger.Info($"Loaded script: {_fileName}");
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to load: {ex.Message}");
        }
    }

    private void CompileScript()
    {
        _compileErrors.Clear();
        _compileOutput = "";

        try
        {
            // Save first if dirty
            if (_isDirty) SaveScript();

            var types = _scriptEngine.CompileCode(_code, Path.GetFileNameWithoutExtension(_fileName));

            if (types.Count > 0)
            {
                _isCompiled = true;
                _compileOutput = $"Compilation successful! Found {types.Count} behaviour(s): " +
                    string.Join(", ", types.Select(t => t.Name));
                Logger.Success(_compileOutput);
            }
            else
            {
                _compileOutput = "Compiled but no BanBehaviour classes found.";
            }
        }
        catch (Exception ex)
        {
            _compileErrors.Add(ex.Message);
            Logger.Error($"Compilation failed: {ex.Message}");
        }
    }

    private void RefreshScriptList()
    {
        _availableScripts.Clear();

        // Scan scripts directory
        if (Directory.Exists(_browseDir))
        {
            _availableScripts.AddRange(
                Directory.GetFiles(_browseDir, "*.cs", SearchOption.AllDirectories)
                    .OrderBy(f => f));
        }

        // Also scan assets directory for .cs files
        string assetsDir = Path.Combine(_projectPath, "assets");
        if (Directory.Exists(assetsDir))
        {
            _availableScripts.AddRange(
                Directory.GetFiles(assetsDir, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !_availableScripts.Contains(f))
                    .OrderBy(f => f));
        }
    }
}
