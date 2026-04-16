using System.Numerics;
using System.Text.Json;
using BANEngine.Core;

namespace BANEngine.VisualScripting;

// ─── Pin Types ────────────────────────────────────────────────────
public enum PinType
{
    Flow,       // Execution flow (white)
    Bool,       // Boolean (red)
    Int,        // Integer (cyan)
    Float,      // Float (green)
    String,     // String (magenta)
    Vector3,    // Vector3 (yellow)
    Object,     // Object reference (blue)
}

public enum PinDirection
{
    Input,
    Output
}

public class Pin
{
    public int Id { get; set; }
    public string Name { get; set; }
    public PinType Type { get; set; }
    public PinDirection Direction { get; set; }
    public object Value { get; set; }
    public Node Owner { get; set; }

    public uint GetColor() => Type switch
    {
        PinType.Flow => 0xFFFFFFFF,    // White
        PinType.Bool => 0xFF3333CC,     // Red
        PinType.Int => 0xFFCCCC33,      // Cyan
        PinType.Float => 0xFF33CC33,    // Green
        PinType.String => 0xFFCC33CC,   // Magenta
        PinType.Vector3 => 0xFF33CCCC,  // Yellow
        PinType.Object => 0xFF3366CC,   // Blue
        _ => 0xFFAAAAAA
    };
}

// ─── Link ─────────────────────────────────────────────────────────
public class NodeLink
{
    public int Id { get; set; }
    public int OutputPinId { get; set; }
    public int InputPinId { get; set; }
}

// ─── Base Node ────────────────────────────────────────────────────
public abstract class Node
{
    private static int _nextId = 1;
    private static int _nextPinId = 1000;

    public static void SyncIdCounters(int maxNodeId, int maxPinId)
    {
        _nextId = Math.Max(_nextId, maxNodeId + 1);
        _nextPinId = Math.Max(_nextPinId, maxPinId + 1);
    }

    public int Id { get; set; }
    public string Title { get; set; }
    public string Category { get; set; }
    public Vector2 Position { get; set; }
    public Vector2 Size { get; set; } = new(220, 100);
    public List<Pin> Inputs { get; } = new();
    public List<Pin> Outputs { get; } = new();

    public virtual string Description => $"Node of type \"{Category}\" — connects inputs to outputs to perform its operation.";

    public uint HeaderColor { get; set; } = 0xFF663322;

    protected Node(string title, string category)
    {
        Id = _nextId++;
        Title = title;
        Category = category;
    }

    protected Pin AddInput(string name, PinType type, object defaultValue = null)
    {
        var pin = new Pin
        {
            Id = _nextPinId++,
            Name = name,
            Type = type,
            Direction = PinDirection.Input,
            Value = defaultValue,
            Owner = this
        };
        Inputs.Add(pin);
        return pin;
    }

    protected Pin AddOutput(string name, PinType type)
    {
        var pin = new Pin
        {
            Id = _nextPinId++,
            Name = name,
            Type = type,
            Direction = PinDirection.Output,
            Owner = this
        };
        Outputs.Add(pin);
        return pin;
    }

    public abstract void Execute(NodeGraph graph);

    public virtual IEnumerable<int> GetNextFlowOutputPinIds(NodeGraph graph)
    {
        foreach (var pin in Outputs)
        {
            if (pin.Type == PinType.Flow)
                yield return pin.Id;
        }
    }
}

// ─── Node Graph ───────────────────────────────────────────────────
public class NodeGraph
{
    public string Name { get; set; } = "New Graph";
    public BANEngine.Scene.Entity Context { get; set; }
    public BANEngine.Scene.GameScene SceneRef { get; set; }
    public List<Node> Nodes { get; } = new();
    public List<NodeLink> Links { get; } = new();
    private readonly Dictionary<int, object> _pinValues = new();
    private readonly HashSet<int> _executingNodes = new();

    private int _nextLinkId = 1;

    public void AddNode(Node node)
    {
        Nodes.Add(node);
    }

    public void RemoveNode(int nodeId)
    {
        Nodes.RemoveAll(n => n.Id == nodeId);
        Links.RemoveAll(l =>
        {
            var outPin = FindPin(l.OutputPinId);
            var inPin = FindPin(l.InputPinId);
            return outPin?.Owner?.Id == nodeId || inPin?.Owner?.Id == nodeId;
        });
    }

    public void AddLink(int outputPinId, int inputPinId)
    {
        // Validate types match (or flow)
        var outPin = FindPin(outputPinId);
        var inPin = FindPin(inputPinId);
        if (outPin == null || inPin == null) return;
        bool outIsFlow = outPin.Type == PinType.Flow;
        bool inIsFlow = inPin.Type == PinType.Flow;
        if (outIsFlow != inIsFlow) return; // Never allow flow<->data links
        if (!outIsFlow && outPin.Type != inPin.Type) return; // Data pins must match exactly

        // Remove existing link to input pin (only one input)
        Links.RemoveAll(l => l.InputPinId == inputPinId);

        Links.Add(new NodeLink
        {
            Id = _nextLinkId++,
            OutputPinId = outputPinId,
            InputPinId = inputPinId
        });
    }

    public void RemoveLink(int linkId)
    {
        Links.RemoveAll(l => l.Id == linkId);
    }

    public Pin FindPin(int pinId)
    {
        foreach (var node in Nodes)
        {
            foreach (var pin in node.Inputs)
                if (pin.Id == pinId) return pin;
            foreach (var pin in node.Outputs)
                if (pin.Id == pinId) return pin;
        }
        return null;
    }

    public Node FindPinOwner(int pinId)
    {
        return FindPin(pinId)?.Owner;
    }

    // Get value flowing into a pin
    public T GetInputValue<T>(int inputPinId, T defaultValue = default)
    {
        var link = Links.FirstOrDefault(l => l.InputPinId == inputPinId);
        if (link != null)
        {
            // Execute the source node first to make sure the value is up to date
            var sourceNode = FindPinOwner(link.OutputPinId);
            var sourcePin = FindPin(link.OutputPinId);
            if (sourceNode != null && sourcePin != null && sourcePin.Type != PinType.Flow && !_executingNodes.Contains(sourceNode.Id))
                sourceNode.Execute(this);

            if (_pinValues.TryGetValue(link.OutputPinId, out var val))
            {
                if (val is T directVal)
                    return directVal;
                try { return (T)Convert.ChangeType(val, typeof(T)); }
                catch { return defaultValue; }
            }
        }

        var pin = FindPin(inputPinId);
        if (pin?.Value != null)
        {
            if (pin.Value is T directPinVal)
                return directPinVal;
            try { return (T)Convert.ChangeType(pin.Value, typeof(T)); }
            catch { return defaultValue; }
        }

        return defaultValue;
    }

    public void SetOutputValue(int outputPinId, object value)
    {
        _pinValues[outputPinId] = value;
    }

    // ─── Serialization ───────────────────────────────────────────────

    public Dictionary<string, object> Serialize()
    {
        var data = new Dictionary<string, object>
        {
            ["name"] = Name,
            ["nodes"] = Nodes.Select(n => SerializeNode(n)).ToList(),
            ["links"] = Links.Select(l => new Dictionary<string, object>
            {
                ["id"] = l.Id,
                ["outPin"] = l.OutputPinId,
                ["inPin"] = l.InputPinId
            }).ToList()
        };
        return data;
    }

    private Dictionary<string, object> SerializeNode(Node node)
    {
        var data = new Dictionary<string, object>
        {
            ["title"] = node.Title,
            ["category"] = node.Category,
            ["id"] = node.Id,
            ["posX"] = node.Position.X,
            ["posY"] = node.Position.Y,
            ["inputs"] = node.Inputs.Select(p => new Dictionary<string, object>
            {
                ["id"] = p.Id,
                ["name"] = p.Name,
                ["value"] = p.Value?.ToString()
            }).ToList(),
            ["outputs"] = node.Outputs.Select(p => new Dictionary<string, object>
            {
                ["id"] = p.Id,
                ["name"] = p.Name
            }).ToList()
        };
        return data;
    }

    public static NodeGraph Deserialize(System.Text.Json.JsonElement root)
    {
        var graph = new NodeGraph();
        if (root.TryGetProperty("name", out var nameProp)) graph.Name = nameProp.GetString();

        var idMap = new Dictionary<int, Node>();
        var pinMap = new Dictionary<int, Pin>();

        if (root.TryGetProperty("nodes", out var nodesProp))
        {
            foreach (var nodeElem in nodesProp.EnumerateArray())
            {
                if (!nodeElem.TryGetProperty("title", out var titleProp)) continue;
                string title = titleProp.GetString();
                
                Node node = null;
                foreach (var cat in NodeRegistry.Categories)
                {
                    var entry = cat.Value.FirstOrDefault(e => e.Name == title);
                    if (entry.Factory != null)
                    {
                        node = entry.Factory();
                        break;
                    }
                }

                if (node == null)
                {
                    Logger.Warn($"Node type not found in registry: {title}");
                    continue;
                }

                if (nodeElem.TryGetProperty("id", out var idProp)) node.Id = idProp.GetInt32();
                
                float px = 0, py = 0;
                if (nodeElem.TryGetProperty("posX", out var pxp)) px = pxp.GetSingle();
                if (nodeElem.TryGetProperty("posY", out var pyp)) py = pyp.GetSingle();
                node.Position = new Vector2(px, py);
                
                graph.Nodes.Add(node);
                idMap[node.Id] = node;
                Logger.Info($"    Created node: {node.Title} (ID: {node.Id})");

                // Load pin IDs and values
                if (nodeElem.TryGetProperty("inputs", out var inputsElem))
                {
                    var inputList = inputsElem.EnumerateArray().ToList();
                    for (int i = 0; i < Math.Min(node.Inputs.Count, inputList.Count); i++)
                    {
                        var p = node.Inputs[i];
                        var pElem = inputList[i];
                        if (pElem.TryGetProperty("id", out var pidProp))
                        {
                            p.Id = pidProp.GetInt32();
                            pinMap[p.Id] = p;
                        }

                        if (pElem.TryGetProperty("value", out var valProp))
                        {
                            string valStr = valProp.ValueKind == JsonValueKind.String ? valProp.GetString() : valProp.ToString();
                            if (valStr != null)
                            {
                                p.Value = p.Type switch {
                                    PinType.Float => float.TryParse(valStr, out var f) ? f : p.Value,
                                    PinType.Int => int.TryParse(valStr, out var iv) ? iv : p.Value,
                                    PinType.Bool => bool.TryParse(valStr, out var b) ? b : p.Value,
                                    PinType.Vector3 => ParseVector3(valStr),
                                    _ => valStr
                                };
                            }
                        }
                    }
                }

                if (nodeElem.TryGetProperty("outputs", out var outputsElem))
                {
                    var outputList = outputsElem.EnumerateArray().ToList();
                    for (int i = 0; i < Math.Min(node.Outputs.Count, outputList.Count); i++)
                    {
                        var p = node.Outputs[i];
                        if (outputList[i].TryGetProperty("id", out var pidProp))
                        {
                            p.Id = pidProp.GetInt32();
                            pinMap[p.Id] = p;
                        }
                    }
                }
                else 
                {
                    foreach (var p in node.Outputs) pinMap[p.Id] = p;
                }
            }
        }

        if (root.TryGetProperty("links", out var linksProp))
        {
            foreach (var linkElem in linksProp.EnumerateArray())
            {
                if (linkElem.TryGetProperty("outPin", out var outProp) && linkElem.TryGetProperty("inPin", out var inProp))
                {
                    int outId = outProp.GetInt32();
                    int inId = inProp.GetInt32();
                    int linkId = linkElem.TryGetProperty("id", out var lidp) ? lidp.GetInt32() : 0;
                    
                    graph.Links.Add(new NodeLink {
                        Id = linkId,
                        OutputPinId = outId,
                        InputPinId = inId
                    });
                }
            }
        }

        // Sync ID counters to prevent collisions with existing scene data
        int maxN = graph.Nodes.Count > 0 ? graph.Nodes.Max(n => n.Id) : 0;
        int maxP = 0;
        foreach (var n in graph.Nodes)
        {
            if (n.Inputs.Count > 0) maxP = Math.Max(maxP, n.Inputs.Max(p => p.Id));
            if (n.Outputs.Count > 0) maxP = Math.Max(maxP, n.Outputs.Max(p => p.Id));
        }
        Node.SyncIdCounters(maxN, maxP);

        return graph;
    }

    private static Vector3 ParseVector3(string s)
    {
        // Simple format like "(0, 0, 0)"
        try {
            s = s.Trim('(', ')', ' ');
            var parts = s.Split(',').Select(float.Parse).ToArray();
            return new Vector3(parts[0], parts[1], parts[2]);
        } catch { return Vector3.Zero; }
    }

    // Execute from an event node
    public void ExecuteFrom(Node startNode)
    {
        if (_executingNodes.Contains(startNode.Id))
            return;

        _executingNodes.Add(startNode.Id);
        startNode.Execute(this);

        // Follow flow outputs (node-specific routing, e.g. Branch true/false)
        foreach (var outputPinId in startNode.GetNextFlowOutputPinIds(this))
        {
            foreach (var link in Links.Where(l => l.OutputPinId == outputPinId))
            {
                var nextNode = FindPinOwner(link.InputPinId);
                if (nextNode != null)
                    ExecuteFrom(nextNode);
            }
        }
        _executingNodes.Remove(startNode.Id);
    }
}

// ─── Global Event System ──────────────────────────────────────────
public static class GlobalEvents
{
    private static readonly Dictionary<string, List<Node>> _listeners = new();
    private static readonly Dictionary<Node, NodeGraph> _nodeToGraph = new();

    public static void Register(string eventName, Node node, NodeGraph graph)
    {
        if (string.IsNullOrEmpty(eventName)) return;
        if (!_listeners.ContainsKey(eventName))
            _listeners[eventName] = new List<Node>();
        
        if (!_listeners[eventName].Contains(node))
        {
            _listeners[eventName].Add(node);
            _nodeToGraph[node] = graph;
        }
    }

    public static void Unregister(Node node)
    {
        foreach (var list in _listeners.Values)
            list.Remove(node);
        _nodeToGraph.Remove(node);
    }

    public static void Trigger(string eventName)
    {
        if (string.IsNullOrEmpty(eventName) || !_listeners.TryGetValue(eventName, out var list))
            return;

        // Use a copy to avoid concurrent modification if a trigger creates new listeners
        var targets = list.ToList();
        foreach (var node in targets)
        {
            if (_nodeToGraph.TryGetValue(node, out var graph))
            {
                graph.ExecuteFrom(node);
            }
        }
    }

    public static List<string> GetNames()
    {
        return _listeners.Keys.OrderBy(k => k).ToList();
    }

    public static void Clear()
    {
        _listeners.Clear();
        _nodeToGraph.Clear();
    }
}
