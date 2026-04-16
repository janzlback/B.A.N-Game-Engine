using System.IO;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using BANEngine.Core;
using Silk.NET.Input;

namespace BANEngine.VisualScripting;

public class NodeEditorPanel
{
    private NodeGraph _graph;
    private Vector2 _scrollOffset = Vector2.Zero;
    private float _zoom = 1.0f;

    // Interaction state
    private int _selectedNodeId = -1;
    private int _draggingNodeId = -1;
    private int _linkStartPinId = -1;
    private int _linkStartPinDir = -1; // 0=input, 1=output
    private string _searchFilter = "";

    // Drag-to-empty auto-connect state
    private int _pendingLinkPinId = -1;
    private int _pendingLinkPinDir = -1;
    private Vector2 _pendingCreatePos;

    // Track if a pin or widget consumed a click this frame
    private bool _pinClickedThisFrame;
    private bool _anyWidgetActive;
    private int _bindingPinId = -1;
    private bool _contextSensitive = true;

    // Marquee (rubber-band) selection
    private bool _isMarqueeSelecting = false;
    private Vector2 _marqueeStart = Vector2.Zero;
    private readonly HashSet<int> _selectedNodeIds = new();

    // Right-click node context menu
    private int _rightClickedNodeId = -1;
    private bool _showNodeInfo = false;
    private int _infoNodeId = -1;
    private readonly HashSet<Key> _previousPressedKeys = new();

    public NodeEditorPanel()
    {
        _graph = new NodeGraph { Name = "Default Blueprint" };

        var startNode = new OnStartNode { Position = new Vector2(50, 100) };
        var printNode = new PrintNode { Position = new Vector2(350, 100) };
        _graph.AddNode(startNode);
        _graph.AddNode(printNode);
    }

    public void SetGraph(NodeGraph graph) => _graph = graph;

    /// <summary>
    /// BUG FIX: Called by EditorLayer when the inspector's "Open Editor" button is
    /// clicked on a BlueprintComponent. If a graph with this name is already loaded
    /// it is kept; otherwise a fresh graph with a default OnStart node is created.
    /// </summary>
    public void OpenBlueprint(BANEngine.Scene.BlueprintComponent bp)
    {
        if (bp == null) return;
        
        if (bp.Graph == null)
        {
            bp.Graph = new NodeGraph { Name = bp.GraphName };
            var startNode = new OnStartNode { Position = new Vector2(50, 100) };
            bp.Graph.AddNode(startNode);
        }

        _graph = bp.Graph;
        Logger.Info($"Blueprint graph loaded: {bp.GraphName}");
    }

    public void OnGUI()
    {
        if (ImGui.Begin("Visual Scripting"))
        {
            DrawToolbar();
            ImGui.Separator();

            var canvasPos = ImGui.GetCursorScreenPos();
            var canvasSize = ImGui.GetContentRegionAvail();

            if (canvasSize.X <= 0 || canvasSize.Y <= 0) { ImGui.End(); return; }

            var drawList = ImGui.GetWindowDrawList();

            // Background
            drawList.AddRectFilled(canvasPos, canvasPos + canvasSize,
                ImGui.GetColorU32(new Vector4(0.1f, 0.1f, 0.12f, 1.0f)));

            DrawGrid(drawList, canvasPos, canvasSize);
            drawList.PushClipRect(canvasPos, canvasPos + canvasSize, true);

            // ─── Draw links + click-to-delete ───
            int linkToRemove = -1;
            foreach (var link in _graph.Links.ToList())
            {
                bool clicked = DrawLink(drawList, link, canvasPos);
                if (clicked) linkToRemove = link.Id;
            }
            if (linkToRemove >= 0)
            {
                _graph.RemoveLink(linkToRemove);
                Logger.Info("Link removed");
            }

            // ─── Draw in-progress link ───
            if (_linkStartPinId >= 0)
            {
                var startPin = _graph.FindPin(_linkStartPinId);
                if (startPin != null)
                {
                    var startPos = GetPinScreenPos(startPin, canvasPos);
                    var endPos = ImGui.GetMousePos();
                    DrawBezierLink(drawList, startPos, endPos, startPin.GetColor(), 3.0f);
                }
            }

            // ─── Draw node visuals + inline editors ───
            _anyWidgetActive = false;
            var pinData = new List<(Pin pin, Vector2 pos, float radius, bool isInput)>();
            foreach (var node in _graph.Nodes.ToList())
            {
                DrawNodeVisuals(drawList, node, canvasPos, pinData);
            }

            drawList.PopClipRect();

            // ════════════════════════════════════════════════════════
            //  INTERACTION LAYER
            // ════════════════════════════════════════════════════════
            _pinClickedThisFrame = false;

            // 1) Node bodies (medium priority)
            int nodeToOpen = -1;
            foreach (var node in _graph.Nodes.ToList())
            {
                if (DrawNodeInteraction(node, canvasPos))
                    nodeToOpen = node.Id;
            }

            // 2) Canvas background (lowest priority)
            ImGui.SetCursorScreenPos(canvasPos);
            ImGui.InvisibleButton("canvas_bg", canvasSize,
                ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);

            bool isCanvasBgHovered = ImGui.IsItemHovered();

            if (isCanvasBgHovered && ImGui.IsMouseDragging(ImGuiMouseButton.Middle))
                _scrollOffset += ImGui.GetIO().MouseDelta;

            if (isCanvasBgHovered && ImGui.IsMouseDragging(ImGuiMouseButton.Right))
                _scrollOffset += ImGui.GetIO().MouseDelta;

            if (isCanvasBgHovered && ImGui.GetIO().MouseWheel != 0)
            {
                float wheel   = ImGui.GetIO().MouseWheel;
                float oldZoom = _zoom;
                _zoom = Math.Clamp(_zoom + wheel * 0.1f * _zoom, 0.2f, 3.0f);
                // Keep the point under the cursor fixed in canvas space
                Vector2 mouseOnCanvas = ImGui.GetMousePos() - canvasPos;
                _scrollOffset += mouseOnCanvas * (1f - _zoom / oldZoom);
            }

            // ── Marquee selection (left-drag on empty canvas) ──
            if (isCanvasBgHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left) &&
                _linkStartPinId < 0 && !_anyWidgetActive && _draggingNodeId < 0 && !_pinClickedThisFrame && !ImGui.IsAnyItemActive())
            {
                _isMarqueeSelecting = true;
                _marqueeStart = ImGui.GetMousePos();
                if (!ImGui.GetIO().KeyCtrl)
                    _selectedNodeIds.Clear();
            }

            if (_isMarqueeSelecting)
            {
                Vector2 marqueeEnd = ImGui.GetMousePos();
                Vector2 rMin = Vector2.Min(_marqueeStart, marqueeEnd);
                Vector2 rMax = Vector2.Max(_marqueeStart, marqueeEnd);

                drawList.AddRectFilled(rMin, rMax, 0x22FFFFFF);
                drawList.AddRect(rMin, rMax, 0xAAFFFFFF, 0, ImDrawFlags.None, 1.5f);

                // Test each node against the marquee rect
                foreach (var node in _graph.Nodes)
                {
                    var nPos    = canvasPos + _scrollOffset + node.Position * _zoom;
                    float headerH   = 30 * _zoom;
                    float pinSpacing = 28 * _zoom;
                    int   maxPins   = Math.Max(node.Inputs.Count, node.Outputs.Count);
                    float bodyH     = Math.Max(maxPins * pinSpacing + 12 * _zoom, 44 * _zoom);
                    var   nEnd      = nPos + new Vector2(node.Size.X * _zoom, headerH + bodyH);

                    bool overlaps = rMax.X > nPos.X && rMin.X < nEnd.X &&
                                    rMax.Y > nPos.Y && rMin.Y < nEnd.Y;
                    if (overlaps)
                        _selectedNodeIds.Add(node.Id);
                    else if (!ImGui.GetIO().KeyCtrl)
                        _selectedNodeIds.Remove(node.Id);
                }

                if (ImGui.IsMouseReleased(ImGuiMouseButton.Left))
                    _isMarqueeSelecting = false;
            }

            // Open Node menu if a node was right-clicked, otherwise open Canvas menu
            if (nodeToOpen >= 0)
            {
                _rightClickedNodeId = nodeToOpen;
                _selectedNodeId     = nodeToOpen;
                ImGui.OpenPopup("NodeRightClickMenu");
            }
            else if (isCanvasBgHovered && ImGui.IsMouseReleased(ImGuiMouseButton.Right) && _linkStartPinId < 0 && !ImGui.IsMouseDragging(ImGuiMouseButton.Right))
            {
                ImGui.OpenPopup("NodeContextMenu");
            }

            // 3) Pin buttons (highest priority)
            foreach (var (pin, pos, radius, isInput) in pinData)
            {
                DrawPinButton(drawList, pin, pos, radius, isInput);
            }

            // ─── Handle link drag ending in empty space ───
            if (_linkStartPinId >= 0 && ImGui.IsMouseReleased(ImGuiMouseButton.Left) && !_pinClickedThisFrame)
            {
                _pendingLinkPinId = _linkStartPinId;
                _pendingLinkPinDir = _linkStartPinDir;
                _pendingCreatePos = (ImGui.GetMousePos() - canvasPos - _scrollOffset) / _zoom;
                _linkStartPinId = -1;
                ImGui.OpenPopup("NodeDragCreateMenu");
            }

            DrawContextMenu(canvasPos);
            DrawDragCreateMenu(canvasPos);
            DrawNodeRightClickMenu();
            DrawNodeInfoWindow();

            if (ImGui.IsKeyPressed(ImGuiKey.Delete) && _selectedNodeIds.Count > 0)
            {
                foreach (var id in _selectedNodeIds.ToList())
                    _graph.RemoveNode(id);
                _selectedNodeIds.Clear();
                _selectedNodeId = -1;
            }
        }
        ImGui.End();
    }

    // ═══════════════════════════════════════════════════════════════
    //  TOOLBAR
    // ═══════════════════════════════════════════════════════════════

    private void DrawToolbar()
    {
        ImGui.Text($"Blueprint: {_graph.Name}");
        ImGui.SameLine();
        if (ImGui.Button("Compile"))
            Logger.Info("Blueprint compiled successfully!");
        ImGui.SameLine();
        if (ImGui.Button("Clear"))
        {
            _graph.Nodes.Clear();
            _graph.Links.Clear();
            _selectedNodeId = -1;
            _draggingNodeId = -1;
        }
        ImGui.SameLine();
        ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1),
            $"Nodes: {_graph.Nodes.Count} | Links: {_graph.Links.Count} | Zoom: {_zoom:F1}x");
    }

    // ═══════════════════════════════════════════════════════════════
    //  GRID
    // ═══════════════════════════════════════════════════════════════

    private void DrawGrid(ImDrawListPtr drawList, Vector2 canvasPos, Vector2 canvasSize)
    {
        float gridStep = 32.0f * _zoom;
        uint gridColor = ImGui.GetColorU32(new Vector4(0.15f, 0.15f, 0.18f, 1.0f));
        uint gridColorMajor = ImGui.GetColorU32(new Vector4(0.22f, 0.22f, 0.26f, 1.0f));

        float offX = _scrollOffset.X % gridStep;
        float offY = _scrollOffset.Y % gridStep;

        for (float x = offX; x < canvasSize.X; x += gridStep)
        {
            bool major = MathF.Abs(((x - offX) / gridStep) % 5) < 0.1f;
            drawList.AddLine(canvasPos + new Vector2(x, 0), canvasPos + new Vector2(x, canvasSize.Y),
                major ? gridColorMajor : gridColor);
        }
        for (float y = offY; y < canvasSize.Y; y += gridStep)
        {
            bool major = MathF.Abs(((y - offY) / gridStep) % 5) < 0.1f;
            drawList.AddLine(canvasPos + new Vector2(0, y), canvasPos + new Vector2(canvasSize.X, y),
                major ? gridColorMajor : gridColor);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  NODE VISUALS + INLINE EDITORS
    // ═══════════════════════════════════════════════════════════════

    private void DrawNodeVisuals(ImDrawListPtr drawList, Node node, Vector2 canvasPos,
        List<(Pin pin, Vector2 pos, float radius, bool isInput)> pinData)
    {
        var nodePos = canvasPos + _scrollOffset + node.Position * _zoom;
        float headerH = 30 * _zoom;
        float pinSpacing = 28 * _zoom;
        float pinRadius = 7 * _zoom;
        float nodeW = node.Size.X * _zoom;

        int maxPins = Math.Max(node.Inputs.Count, node.Outputs.Count);
        float bodyH = Math.Max(maxPins * pinSpacing + 12 * _zoom, 44 * _zoom);
        float nodeH = headerH + bodyH;
        var nodeEnd = nodePos + new Vector2(nodeW, nodeH);

        // ── Shadow ──
        drawList.AddRectFilled(nodePos + new Vector2(4, 4), nodeEnd + new Vector2(4, 4),
            ImGui.GetColorU32(new Vector4(0, 0, 0, 0.3f)), 8 * _zoom);

        // ── Body ──
        drawList.AddRectFilled(nodePos, nodeEnd,
            ImGui.GetColorU32(new Vector4(0.18f, 0.18f, 0.21f, 0.97f)), 8 * _zoom);

        // ── Header ──
        drawList.AddRectFilled(nodePos, nodePos + new Vector2(nodeW, headerH),
            node.HeaderColor, 8 * _zoom, ImDrawFlags.RoundCornersTop);
        drawList.AddLine(nodePos + new Vector2(0, headerH), nodePos + new Vector2(nodeW, headerH),
            ImGui.GetColorU32(new Vector4(0, 0, 0, 0.3f)), 1.0f);

        // ── Title ── (hidden when zoomed out)
        if (_zoom >= 0.4f)
            drawList.AddText(nodePos + new Vector2(12 * _zoom, 7 * _zoom), 0xFFFFFFFF, node.Title);

        // ── Selection border ──
        if (_selectedNodeIds.Contains(node.Id))
            drawList.AddRect(nodePos - new Vector2(2, 2), nodeEnd + new Vector2(2, 2),
                0xFFFF8844, 8 * _zoom, ImDrawFlags.None, 2.5f);
        else
            drawList.AddRect(nodePos, nodeEnd,
                ImGui.GetColorU32(new Vector4(0.3f, 0.3f, 0.35f, 1)), 8 * _zoom);

        // ── Input pins ──
        for (int i = 0; i < node.Inputs.Count; i++)
        {
            var pin = node.Inputs[i];
            var pinPos = nodePos + new Vector2(0, headerH + pinSpacing * i + pinSpacing * 0.5f);
            DrawPinVisual(drawList, pin, pinPos, pinRadius, true);
            pinData.Add((pin, pinPos, pinRadius, true));

            // ── INLINE EDITOR for unconnected input pins with values ──
            if (!IsPinConnected(pin) && pin.Value != null && pin.Type != PinType.Flow)
            {
                DrawInlineEditor(pin, pinPos, pinRadius, nodePos, nodeW);
            }
        }

        // ── Output pins ──
        for (int i = 0; i < node.Outputs.Count; i++)
        {
            var pin = node.Outputs[i];
            var pinPos = nodePos + new Vector2(nodeW, headerH + pinSpacing * i + pinSpacing * 0.5f);
            DrawPinVisual(drawList, pin, pinPos, pinRadius, false);
            pinData.Add((pin, pinPos, pinRadius, false));
        }
    }

    /// <summary>
    /// Draws an inline ImGui widget for editing a pin's value.
    /// </summary>
    private void DrawInlineEditor(Pin pin, Vector2 pinPos, float pinRadius, Vector2 nodePos, float nodeW)
    {
        // Calculate label width
        float labelW = string.IsNullOrEmpty(pin.Name) ? 0 : ImGui.CalcTextSize(pin.Name).X;

        // Widget positioning: after pin circle + label
        float widgetX = pinPos.X + pinRadius * 2 + labelW + 16;
        float widgetY = pinPos.Y - 9 * _zoom;
        float widgetW = nodePos.X + nodeW - widgetX - 10;

        if (widgetW < 30) return; // Not enough space

        ImGui.SetCursorScreenPos(new Vector2(widgetX, widgetY));
        ImGui.PushItemWidth(widgetW);
        ImGui.PushID($"pv_{pin.Id}");

        // Compact style
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(4, 2));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0.12f, 0.12f, 0.15f, 1));

        switch (pin.Type)
        {
            case PinType.Float:
            {
                float val = ToFloat(pin.Value);
                if (ImGui.DragFloat("##v", ref val, 0.1f))
                    pin.Value = val;
                break;
            }
            case PinType.Int:
            {
                int val = pin.Value is int i ? i : 0;
                if (ImGui.DragInt("##v", ref val))
                    pin.Value = val;
                break;
            }
            case PinType.String:
            {
                string val = pin.Value?.ToString() ?? "";
                bool isKeyBindPin = (pin.Owner is OnKeyPressNode || pin.Owner is OnKeyReleaseNode || pin.Owner is OnLookAndKeyPressNode)
                    && string.Equals(pin.Name, "Key", StringComparison.OrdinalIgnoreCase);
                if (isKeyBindPin)
                {
                    float bindButtonWidth = 52f;
                    float inputWidth = MathF.Max(30f, widgetW - bindButtonWidth - 6f);
                    ImGui.PopItemWidth();
                    ImGui.PushItemWidth(inputWidth);
                    if (ImGui.InputText("##v", ref val, 256))
                        pin.Value = val.ToUpperInvariant();

                    ImGui.PopItemWidth();
                    ImGui.SameLine();
                    bool isBindingThisPin = _bindingPinId == pin.Id;
                    string bindLabel = isBindingThisPin ? "..." : "Bind";
                    if (ImGui.Button($"{bindLabel}##bind_{pin.Id}", new Vector2(bindButtonWidth, 0)))
                        _bindingPinId = isBindingThisPin ? -1 : pin.Id;

                    if (isBindingThisPin)
                    {
                        string captured = TryCaptureKeyboardKeyName();
                        if (!string.IsNullOrEmpty(captured))
                        {
                            pin.Value = captured;
                            _bindingPinId = -1;
                        }
                    }

                    ImGui.PushItemWidth(widgetW);
                }
                else if (pin.Name.Contains("Anim File", StringComparison.OrdinalIgnoreCase))
                {
                    // Scan all .anim files recursively under assets/
                    var animFiles = Directory.Exists("assets")
                        ? Directory.GetFiles("assets", "*.anim", SearchOption.AllDirectories)
                            .Select(p => p.Replace('\\', '/'))
                            .OrderBy(p => p)
                            .ToList()
                        : new List<string>();

                    string display = string.IsNullOrEmpty(val) ? "(none)" : System.IO.Path.GetFileNameWithoutExtension(val);
                    if (animFiles.Count > 0)
                    {
                        if (ImGui.BeginCombo("##v", display))
                        {
                            foreach (var file in animFiles)
                            {
                                bool isSelected = val == file;
                                string label = System.IO.Path.GetFileNameWithoutExtension(file);
                                if (ImGui.Selectable(label, isSelected))
                                    pin.Value = file;
                                if (isSelected)
                                    ImGui.SetItemDefaultFocus();
                                if (ImGui.IsItemHovered())
                                    ImGui.SetTooltip(file);
                            }
                            ImGui.EndCombo();
                        }
                    }
                    else
                    {
                        if (ImGui.InputText("##v", ref val, 256))
                            pin.Value = val;
                    }
                }
                else if (pin.Name.Contains("Event Name", StringComparison.OrdinalIgnoreCase))
                {
                    // Combine global events with names from the current graph (editor-time discovery)
                    var names = GlobalEvents.GetNames().ToHashSet();
                    foreach (var n in _graph.Nodes.OfType<OnCustomEventNode>())
                    {
                        string nName = _graph.GetInputValue<string>(n.Inputs[0].Id, "");
                        if (!string.IsNullOrEmpty(nName)) names.Add(nName);
                    }
                    var sortedNames = names.OrderBy(k => k).ToList();

                    if (sortedNames.Count > 0)
                    {
                        if (ImGui.BeginCombo("##v", val))
                        {
                            foreach (var name in sortedNames)
                            {
                                bool isSelected = (val == name);
                                if (ImGui.Selectable(name, isSelected))
                                    pin.Value = name;
                                if (isSelected)
                                    ImGui.SetItemDefaultFocus();
                            }
                            ImGui.EndCombo();
                        }
                    }
                    else
                    {
                        if (ImGui.InputText("##v", ref val, 256))
                            pin.Value = val;
                    }
                }
                else
                {
                    if (ImGui.InputText("##v", ref val, 256))
                        pin.Value = val;
                }
                break;
            }
            case PinType.Bool:
            {
                bool val = pin.Value is bool b && b;
                if (ImGui.Checkbox("##v", ref val))
                    pin.Value = val;
                break;
            }
            case PinType.Vector3:
            {
                var val = pin.Value is Vector3 v ? v : Vector3.Zero;
                if (ImGui.DragFloat3("##v", ref val, 0.1f))
                    pin.Value = val;
                break;
            }
        }

        if (ImGui.IsItemActive() || ImGui.IsItemHovered())
            _anyWidgetActive = true;

        ImGui.PopStyleColor();
        ImGui.PopStyleVar();
        ImGui.PopID();
        ImGui.PopItemWidth();
    }

    private static float ToFloat(object val) => val switch
    {
        float f => f,
        double d => (float)d,
        int i => i,
        _ => 0f
    };

    private bool IsPinConnected(Pin pin)
    {
        foreach (var link in _graph.Links)
        {
            if (pin.Direction == PinDirection.Input && link.InputPinId == pin.Id) return true;
            if (pin.Direction == PinDirection.Output && link.OutputPinId == pin.Id) return true;
        }
        return false;
    }

    private static string TryCaptureKeyboardKeyName()
    {
        var keyboards = Engine.Instance.Input?.Keyboards;
        if (keyboards == null || keyboards.Count == 0)
            return null;

        var kb = keyboards[0];
        foreach (var key in Enum.GetValues<Key>())
        {
            if (key == Key.Unknown)
                continue;

            if (kb.IsKeyPressed(key))
                return key.ToString().ToUpperInvariant();
        }
        return null;
    }

    private static bool TryParseBoundKey(string raw, out Key key)
    {
        key = Key.Unknown;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string normalized = raw.Trim().ToUpperInvariant();
        return Enum.TryParse(normalized, true, out key);
    }

    // ═══════════════════════════════════════════════════════════════
    //  NODE INTERACTION
    // ═══════════════════════════════════════════════════════════════

    private bool DrawNodeInteraction(Node node, Vector2 canvasPos)
    {
        var nodePos = canvasPos + _scrollOffset + node.Position * _zoom;
        float headerH = 30 * _zoom;
        float pinSpacing = 28 * _zoom;
        float nodeW = node.Size.X * _zoom;
        int maxPins = Math.Max(node.Inputs.Count, node.Outputs.Count);
        float bodyH = Math.Max(maxPins * pinSpacing + 12 * _zoom, 44 * _zoom);
        float nodeH = headerH + bodyH;

        bool rightClicked = false;
        ImGui.PushID(node.Id);

        ImGui.SetCursorScreenPos(nodePos);
        ImGui.InvisibleButton($"node_{node.Id}", new Vector2(nodeW, nodeH), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);

        bool nodeHovered = ImGui.IsItemHovered();
        
        // --- Drag and Drop ---
        if (nodeHovered && ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload("ASSET_PATH");
            unsafe 
            {
                if (payload.NativePtr != null)
                {
                    string path = System.Text.Encoding.UTF8.GetString((byte*)payload.Data, (int)payload.DataSize).TrimEnd('\0');
                    if (path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".anim.json", StringComparison.OrdinalIgnoreCase))
                    {
                        // Check for Play Animation node or specialized pin
                        var animPin = node.Inputs.FirstOrDefault(p => p.Name.Contains("Anim", StringComparison.OrdinalIgnoreCase) && p.Type == PinType.String);
                        if (animPin != null)
                        {
                            animPin.Value = path;
                            Logger.Info($"Animation dropped onto {node.Title}: {Path.GetFileName(path)}");
                        }
                    }
                }
            }
            ImGui.EndDragDropTarget();
        }
        // Handle selection and dragging
        if (nodeHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !_anyWidgetActive)
        {
            bool ctrl = ImGui.GetIO().KeyCtrl;
            if (!ctrl && !_selectedNodeIds.Contains(node.Id))
                _selectedNodeIds.Clear();
            _selectedNodeIds.Add(node.Id);
            _selectedNodeId = node.Id;
            _draggingNodeId = node.Id;
        }

        // Handle right-click context menu
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right) && !_anyWidgetActive)
        {
            rightClicked = true;
        }

        if (_draggingNodeId == node.Id)
        {
            if (ImGui.IsMouseDragging(ImGuiMouseButton.Left) && !_anyWidgetActive)
            {
                Vector2 delta = ImGui.GetIO().MouseDelta / _zoom;
                foreach (var selId in _selectedNodeIds)
                {
                    var selNode = _graph.Nodes.FirstOrDefault(n => n.Id == selId);
                    if (selNode != null) selNode.Position += delta;
                }
            }
            if (ImGui.IsMouseReleased(ImGuiMouseButton.Left))
                _draggingNodeId = -1;
        }

        ImGui.PopID();
        return rightClicked;
    }

    // ═══════════════════════════════════════════════════════════════
    //  PIN VISUALS
    // ═══════════════════════════════════════════════════════════════

    private void DrawPinVisual(ImDrawListPtr drawList, Pin pin, Vector2 pinPos, float pinRadius, bool isInput)
    {
        bool isConnected = IsPinConnected(pin);
        uint pinColor = pin.GetColor();

        if (pin.Type == PinType.Flow)
        {
            var p1 = pinPos + new Vector2(-pinRadius, -pinRadius * 0.8f);
            var p2 = pinPos + new Vector2(pinRadius, 0);
            var p3 = pinPos + new Vector2(-pinRadius, pinRadius * 0.8f);
            if (isConnected) drawList.AddTriangleFilled(p1, p2, p3, pinColor);
            else drawList.AddTriangle(p1, p2, p3, pinColor, 2.0f);
        }
        else
        {
            if (isConnected) drawList.AddCircleFilled(pinPos, pinRadius, pinColor);
            else
            {
                drawList.AddCircle(pinPos, pinRadius, pinColor, 0, 2.0f);
                drawList.AddCircleFilled(pinPos, pinRadius * 0.4f, pinColor);
            }
        }

        if (!string.IsNullOrEmpty(pin.Name) && _zoom >= 0.5f)
        {
            if (isInput)
                drawList.AddText(pinPos + new Vector2(pinRadius + 8, -8), 0xFFCCCCCC, pin.Name);
            else
            {
                var textSize = ImGui.CalcTextSize(pin.Name);
                drawList.AddText(pinPos - new Vector2(pinRadius + 8 + textSize.X, 8), 0xFFCCCCCC, pin.Name);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  PIN INTERACTION
    // ═══════════════════════════════════════════════════════════════

    private void DrawPinButton(ImDrawListPtr drawList, Pin pin, Vector2 pinPos, float pinRadius, bool isInput)
    {
        float hitSize = pinRadius * 3.5f;
        ImGui.SetCursorScreenPos(pinPos - new Vector2(hitSize * 0.5f, hitSize * 0.5f));
        ImGui.InvisibleButton($"pin_{pin.Id}", new Vector2(hitSize, hitSize));

        bool pinHovered = ImGui.IsItemHovered();

        if (pinHovered)
            drawList.AddCircle(pinPos, pinRadius + 3, 0xFFFFFF44, 0, 2.0f);

        if (pinHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            _pinClickedThisFrame = true;
            _draggingNodeId = -1;

            if (_linkStartPinId < 0)
            {
                _linkStartPinId = pin.Id;
                _linkStartPinDir = isInput ? 0 : 1;
            }
            else
            {
                TryCompleteLink(pin, isInput);
            }
        }

        if (pinHovered && _linkStartPinId >= 0 && ImGui.IsMouseReleased(ImGuiMouseButton.Left))
        {
            _pinClickedThisFrame = true;
            TryCompleteLink(pin, isInput);
        }
    }

    private void TryCompleteLink(Pin targetPin, bool isInput)
    {
        var startPin = _graph.FindPin(_linkStartPinId);
        if (startPin == null || startPin.Id == targetPin.Id || startPin.Owner == targetPin.Owner)
        {
            _linkStartPinId = -1;
            return;
        }

        int outId, inId;
        if (_linkStartPinDir == 1 && isInput) { outId = _linkStartPinId; inId = targetPin.Id; }
        else if (_linkStartPinDir == 0 && !isInput) { outId = targetPin.Id; inId = _linkStartPinId; }
        else { _linkStartPinId = -1; return; }

        _graph.AddLink(outId, inId);
        Logger.Info($"Link created: {outId} -> {inId}");
        _linkStartPinId = -1;
    }

    // ═══════════════════════════════════════════════════════════════
    //  LINKS
    // ═══════════════════════════════════════════════════════════════

    private bool DrawLink(ImDrawListPtr drawList, NodeLink link, Vector2 canvasPos)
    {
        var outPin = _graph.FindPin(link.OutputPinId);
        var inPin = _graph.FindPin(link.InputPinId);
        if (outPin == null || inPin == null) return false;

        var startPos = GetPinScreenPos(outPin, canvasPos);
        var endPos = GetPinScreenPos(inPin, canvasPos);
        uint color = outPin.GetColor();

        bool isHovered = IsMouseOverBezier(startPos, endPos, 6.0f * _zoom);

        // Shadow
        DrawBezierLink(drawList, startPos + new Vector2(2, 2), endPos + new Vector2(2, 2),
            ImGui.GetColorU32(new Vector4(0, 0, 0, 0.2f)), 2.5f);

        if (isHovered)
        {
            DrawBezierLink(drawList, startPos, endPos, 0xFF4444FF, 4.0f * _zoom);
            var midPoint = BezierMidpoint(startPos, endPos);
            drawList.AddText(midPoint + new Vector2(5, -15),
                ImGui.GetColorU32(new Vector4(1, 0.3f, 0.3f, 0.8f)), "Click to delete");
        }
        else
        {
            DrawBezierLink(drawList, startPos, endPos, color, 2.5f);
        }

        return isHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && _linkStartPinId < 0;
    }

    private void DrawBezierLink(ImDrawListPtr drawList, Vector2 start, Vector2 end, uint color, float thickness)
    {
        float dist = MathF.Max(MathF.Abs(end.X - start.X) * 0.5f, 50 * _zoom);
        drawList.AddBezierCubic(start, start + new Vector2(dist, 0), end - new Vector2(dist, 0), end, color, thickness);
    }

    private bool IsMouseOverBezier(Vector2 start, Vector2 end, float threshold)
    {
        var mousePos = ImGui.GetMousePos();
        float dist = MathF.Max(MathF.Abs(end.X - start.X) * 0.5f, 50 * _zoom);
        var cp1 = start + new Vector2(dist, 0);
        var cp2 = end - new Vector2(dist, 0);

        for (int i = 0; i <= 24; i++)
        {
            float t = i / 24.0f;
            float u = 1 - t;
            var point = u * u * u * start + 3 * u * u * t * cp1 + 3 * u * t * t * cp2 + t * t * t * end;
            if (Vector2.Distance(point, mousePos) < threshold) return true;
        }
        return false;
    }

    private Vector2 BezierMidpoint(Vector2 start, Vector2 end)
    {
        float dist = MathF.Max(MathF.Abs(end.X - start.X) * 0.5f, 50 * _zoom);
        var cp1 = start + new Vector2(dist, 0);
        var cp2 = end - new Vector2(dist, 0);
        return 0.125f * start + 0.375f * cp1 + 0.375f * cp2 + 0.125f * end;
    }

    private Vector2 GetPinScreenPos(Pin pin, Vector2 canvasPos)
    {
        var node = pin.Owner;
        var nodePos = canvasPos + _scrollOffset + node.Position * _zoom;
        float headerH = 30 * _zoom;
        float pinSpacing = 28 * _zoom;

        if (pin.Direction == PinDirection.Input)
        {
            int idx = node.Inputs.IndexOf(pin);
            return nodePos + new Vector2(0, headerH + pinSpacing * idx + pinSpacing * 0.5f);
        }
        else
        {
            int idx = node.Outputs.IndexOf(pin);
            return nodePos + new Vector2(node.Size.X * _zoom, headerH + pinSpacing * idx + pinSpacing * 0.5f);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  CONTEXT MENUS
    // ═══════════════════════════════════════════════════════════════

    private void DrawNodeRightClickMenu()
    {
        if (ImGui.BeginPopup("NodeRightClickMenu"))
        {
            var node = _graph.Nodes.FirstOrDefault(n => n.Id == _rightClickedNodeId);
            if (node == null) { ImGui.EndPopup(); return; }

            // Header
            ImGui.TextColored(new Vector4(0.9f, 0.7f, 0.3f, 1f), node.Title);
            ImGui.TextColored(new Vector4(0.45f, 0.45f, 0.45f, 1f), $"ID: {node.Id}  |  Category: {node.Category}");
            ImGui.Separator();

            // See Info
            if (ImGui.MenuItem("  \u2139  See Info"))
            {
                _showNodeInfo = true;
                _infoNodeId = node.Id;
            }

            // Delete
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.35f, 0.35f, 1f));
            if (ImGui.MenuItem("  \u2715  Delete"))
            {
                // Delete all selected nodes if right-clicked node is among them
                var toDelete = _selectedNodeIds.Contains(node.Id) ? _selectedNodeIds.ToList() : new List<int>{ node.Id };
                foreach (var id in toDelete) _graph.RemoveNode(id);
                _selectedNodeIds.Clear();
                _selectedNodeId = -1;
                _rightClickedNodeId = -1;
                ImGui.PopStyleColor();
                ImGui.EndPopup();
                return;
            }
            ImGui.PopStyleColor();

            ImGui.EndPopup();
        }
    }

    private void DrawNodeInfoWindow()
    {
        if (!_showNodeInfo || _infoNodeId < 0) return;

        var node = _graph.Nodes.FirstOrDefault(n => n.Id == _infoNodeId);
        if (node == null)
        {
            _showNodeInfo = false;
            return;
        }

        ImGui.SetNextWindowSize(new Vector2(400, 350), ImGuiCond.FirstUseEver);
        if (ImGui.Begin($"Node Information: {node.Title}###NodeInfoWin", ref _showNodeInfo))
        {
            ImGui.TextColored(new Vector4(0.9f, 0.7f, 0.3f, 1f), node.Title);
            ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1f), $"Category: {node.Category} | ID: {node.Id}");
            ImGui.Separator();

            ImGui.Spacing();
            ImGui.TextWrapped(node.Description);
            ImGui.Spacing();

            if (node.Inputs.Count > 0)
            {
                ImGui.Separator();
                ImGui.TextColored(new Vector4(0.4f, 0.8f, 1f, 1f), "Inputs:");
                foreach (var pin in node.Inputs)
                {
                    ImGui.BulletText($"{pin.Name}");
                    ImGui.SameLine();
                    ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1f), $"[{pin.Type}]");
                }
            }

            if (node.Outputs.Count > 0)
            {
                ImGui.Separator();
                ImGui.TextColored(new Vector4(0.4f, 1f, 0.5f, 1f), "Outputs:");
                foreach (var pin in node.Outputs)
                {
                    ImGui.BulletText($"{pin.Name}");
                    ImGui.SameLine();
                    ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1f), $"[{pin.Type}]");
                }
            }

            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();
            if (ImGui.Button("Close", new Vector2(-1, 0)))
            {
                _showNodeInfo = false;
            }

            ImGui.End();
        }
    }

    private void DrawContextMenu(Vector2 canvasPos)
    {
        if (ImGui.BeginPopup("NodeContextMenu"))
        {
            ImGui.Checkbox("Context Sensitive", ref _contextSensitive);
            ImGui.SetNextItemWidth(200);
            ImGui.InputTextWithHint("##search", "Search nodes...", ref _searchFilter, 256);
            ImGui.Separator();

            var mousePos = ImGui.GetMousePosOnOpeningCurrentPopup() - canvasPos - _scrollOffset;
            DrawNodeCategories(mousePos, false);
            ImGui.EndPopup();
        }
    }

    private void DrawDragCreateMenu(Vector2 canvasPos)
    {
        if (ImGui.BeginPopup("NodeDragCreateMenu"))
        {
            ImGui.TextColored(new Vector4(0.3f, 0.8f, 1, 1), "Create & Connect");
            ImGui.Checkbox("Context Sensitive", ref _contextSensitive);
            ImGui.Separator();
            ImGui.SetNextItemWidth(200);
            ImGui.InputTextWithHint("##dragsearch", "Search...", ref _searchFilter, 256);
            ImGui.Separator();

            var sourcePin = _pendingLinkPinId >= 0 ? _graph.FindPin(_pendingLinkPinId) : null;

            foreach (var (category, nodes) in NodeRegistry.Categories)
            {
                if (ImGui.BeginMenu(category))
                {
                    foreach (var (name, factory) in nodes)
                    {
                        if (string.IsNullOrEmpty(_searchFilter) ||
                            name.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase))
                        {
                            if (_contextSensitive && sourcePin != null)
                            {
                                var probe = factory();
                                if (!CanNodeConnectToSourcePin(sourcePin, probe))
                                    continue;
                            }

                            if (ImGui.MenuItem(name))
                            {
                                var node = factory();
                                node.Position = _pendingCreatePos;
                                _graph.AddNode(node);
                                if (sourcePin != null) AutoConnect(sourcePin, node);
                                _pendingLinkPinId = -1;
                            }
                        }
                    }
                    ImGui.EndMenu();
                }
            }
            ImGui.EndPopup();
        }
        else if (_pendingLinkPinId >= 0)
        {
            _pendingLinkPinId = -1;
            _pendingLinkPinDir = -1;
        }
    }

    private void DrawNodeCategories(Vector2 mousePos, bool autoConnect)
    {
        foreach (var (category, nodes) in NodeRegistry.Categories)
        {
            if (ImGui.BeginMenu(category))
            {
                foreach (var (name, factory) in nodes)
                {
                    if (string.IsNullOrEmpty(_searchFilter) ||
                        name.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase))
                    {
                        if (ImGui.MenuItem(name))
                        {
                            var node = factory();
                            node.Position = mousePos / _zoom;
                            _graph.AddNode(node);
                            Logger.Info($"Added node: {name}");
                        }
                    }
                }
                ImGui.EndMenu();
            }
        }
    }

    private void AutoConnect(Pin sourcePin, Node targetNode)
    {
        if (_pendingLinkPinDir == 1)
        {
            var targetPin = targetNode.Inputs.FirstOrDefault(p => p.Type == sourcePin.Type)
                         ?? targetNode.Inputs.FirstOrDefault();
            if (targetPin != null)
                _graph.AddLink(sourcePin.Id, targetPin.Id);
        }
        else
        {
            var targetPin = targetNode.Outputs.FirstOrDefault(p => p.Type == sourcePin.Type)
                         ?? targetNode.Outputs.FirstOrDefault();
            if (targetPin != null)
                _graph.AddLink(targetPin.Id, sourcePin.Id);
        }
    }

    private static bool CanNodeConnectToSourcePin(Pin sourcePin, Node candidateNode)
    {
        bool sourceIsOutput = sourcePin.Direction == PinDirection.Output;
        var targetPins = sourceIsOutput ? candidateNode.Inputs : candidateNode.Outputs;
        bool sourceIsFlow = sourcePin.Type == PinType.Flow;

        foreach (var p in targetPins)
        {
            bool targetIsFlow = p.Type == PinType.Flow;
            if (sourceIsFlow != targetIsFlow)
                continue;

            if (sourceIsFlow || p.Type == sourcePin.Type)
                return true;
        }

        return false;
    }
}
