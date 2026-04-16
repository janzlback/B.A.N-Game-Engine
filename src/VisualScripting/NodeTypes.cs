using System.Numerics;
using BANEngine.Core;
using Silk.NET.Input;
using BANEngine.Scene;
using BANEngine.Rendering;

namespace BANEngine.VisualScripting;

// ═══════════════════════════════════════════════════════════════════
//  EVENT NODES
// ═══════════════════════════════════════════════════════════════════

public class OnStartNode : Node
{
    public OnStartNode() : base("On Start", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddOutput("", PinType.Flow);
    }
    public override string Description => "This node triggers once when the game starts or when this entity is created.";
    public override void Execute(NodeGraph graph) { }
}

public class OnUpdateNode : Node
{
    public OnUpdateNode() : base("On Update", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddOutput("", PinType.Flow);
        AddOutput("Delta Time", PinType.Float);
    }
    public override string Description => "This node triggers every single frame. Use it for constant logic like movement updates or timers.";
    public override void Execute(NodeGraph graph)
    {
        graph.SetOutputValue(Outputs[1].Id, Time.DeltaTime);
    }
}

public class OnKeyPressNode : Node
{
    public OnKeyPressNode() : base("On Key Press", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddInput("Key", PinType.String, "W");
        AddOutput("", PinType.Flow);
    }
    public override string Description => "Triggers execution when the specified keyboard key is first pressed down.";
    public override void Execute(NodeGraph graph) { }
}

public class OnKeyReleaseNode : Node
{
    public OnKeyReleaseNode() : base("On Key Release", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddInput("Key", PinType.String, "W");
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph) { }
}

public class OnLookAndKeyPressNode : Node
{
    public OnLookAndKeyPressNode() : base("On Look + Key Press", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddInput("Key", PinType.String, "E");
        AddInput("Max Distance", PinType.Float, 5f);
        AddOutput("", PinType.Flow);
        AddOutput("Entity", PinType.Object);
        AddOutput("Entity ID", PinType.Int);
    }
    public override void Execute(NodeGraph graph) { }
}

public class OnCustomEventNode : Node
{
    private bool _registered = false;
    public OnCustomEventNode() : base("On Custom Event", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddInput("Event Name", PinType.String, "MyEvent");
        AddOutput("", PinType.Flow);
    }
    public override string Description => "Triggers when a custom event with the specified name is called from anywhere else.";
    public override void Execute(NodeGraph graph) 
    {
        if (!_registered)
        {
            string name = graph.GetInputValue<string>(Inputs[0].Id, "MyEvent");
            GlobalEvents.Register(name, this, graph);
            _registered = true;
        }
    }
}

public class TriggerCustomEventNode : Node
{
    public TriggerCustomEventNode() : base("Trigger Custom Event", "Events")
    {
        HeaderColor = 0xFF2222AA;
        AddInput("", PinType.Flow);
        AddInput("Event Name", PinType.String, "MyEvent");
        AddOutput("", PinType.Flow);
    }
    public override string Description => "Triggers all 'On Custom Event' nodes with the matching name across all blueprints.";
    public override void Execute(NodeGraph graph)
    {
        string name = graph.GetInputValue<string>(Inputs[1].Id, "MyEvent");
        GlobalEvents.Trigger(name);
    }
}

// ═══════════════════════════════════════════════════════════════════
//  MATH NODES
// ═══════════════════════════════════════════════════════════════════

public class AddNode : Node
{
    public AddNode() : base("Add", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Float);
    }
    public override string Description => "Calculates the sum of two numbers (A + B).";
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a + b);
    }
}

public class SubtractNode : Node
{
    public SubtractNode() : base("Subtract", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a - b);
    }
}

public class MultiplyNode : Node
{
    public MultiplyNode() : base("Multiply", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 1f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a * b);
    }
}

public class DivideNode : Node
{
    public DivideNode() : base("Divide", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 1f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id, 1f);
        graph.SetOutputValue(Outputs[0].Id, MathF.Abs(b) < 0.0001f ? 0f : a / b);
    }
}

public class ModuloNode : Node
{
    public ModuloNode() : base("Modulo", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 1f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id, 1f);
        graph.SetOutputValue(Outputs[0].Id, MathF.Abs(b) < 0.0001f ? 0f : a % b);
    }
}

public class AbsNode : Node
{
    public AbsNode() : base("Abs", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("Value", PinType.Float, 0f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float v = graph.GetInputValue<float>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, MathF.Abs(v));
    }
}

public class MinNode : Node
{
    public MinNode() : base("Min", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, MathF.Min(a, b));
    }
}

public class MaxNode : Node
{
    public MaxNode() : base("Max", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, MathF.Max(a, b));
    }
}

public class RandomRangeNode : Node
{
    private static readonly Random _random = new();
    public RandomRangeNode() : base("Random Range", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("Min", PinType.Float, 0f);
        AddInput("Max", PinType.Float, 1f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float min = graph.GetInputValue<float>(Inputs[0].Id);
        float max = graph.GetInputValue<float>(Inputs[1].Id, 1f);
        if (max < min) (min, max) = (max, min);
        float t = (float)_random.NextDouble();
        graph.SetOutputValue(Outputs[0].Id, min + (max - min) * t);
    }
}

public class ClampNode : Node
{
    public ClampNode() : base("Clamp", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("Value", PinType.Float, 0f);
        AddInput("Min", PinType.Float, 0f);
        AddInput("Max", PinType.Float, 1f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float v = graph.GetInputValue<float>(Inputs[0].Id);
        float min = graph.GetInputValue<float>(Inputs[1].Id);
        float max = graph.GetInputValue<float>(Inputs[2].Id);
        graph.SetOutputValue(Outputs[0].Id, Math.Clamp(v, min, max));
    }
}

public class LerpNode : Node
{
    public LerpNode() : base("Lerp", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 1f);
        AddInput("T", PinType.Float, 0.5f);
        AddOutput("Result", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        float t = graph.GetInputValue<float>(Inputs[2].Id);
        graph.SetOutputValue(Outputs[0].Id, a + (b - a) * t);
    }
}

public class AddVector3Node : Node
{
    public AddVector3Node() : base("Add (Vector3)", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("A", PinType.Vector3, Vector3.Zero);
        AddInput("B", PinType.Vector3, Vector3.Zero);
        AddOutput("Result", PinType.Vector3);
    }
    public override void Execute(NodeGraph graph)
    {
        var a = graph.GetInputValue<Vector3>(Inputs[0].Id);
        var b = graph.GetInputValue<Vector3>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a + b);
    }
}

public class MakeVector3Node : Node
{
    public MakeVector3Node() : base("Make Vector3", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("X", PinType.Float, 0f);
        AddInput("Y", PinType.Float, 0f);
        AddInput("Z", PinType.Float, 0f);
        AddOutput("Result", PinType.Vector3);
    }
    public override void Execute(NodeGraph graph)
    {
        float x = graph.GetInputValue<float>(Inputs[0].Id);
        float y = graph.GetInputValue<float>(Inputs[1].Id);
        float z = graph.GetInputValue<float>(Inputs[2].Id);
        graph.SetOutputValue(Outputs[0].Id, new Vector3(x, y, z));
    }
}

public class BreakVector3Node : Node
{
    public BreakVector3Node() : base("Break Vector3", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("Vector", PinType.Vector3, Vector3.Zero);
        AddOutput("X", PinType.Float);
        AddOutput("Y", PinType.Float);
        AddOutput("Z", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        var v = graph.GetInputValue<Vector3>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, v.X);
        graph.SetOutputValue(Outputs[1].Id, v.Y);
        graph.SetOutputValue(Outputs[2].Id, v.Z);
    }
}

public class VectorLengthNode : Node
{
    public VectorLengthNode() : base("Vector Length", "Math")
    {
        HeaderColor = 0xFF22AA22;
        AddInput("Vector", PinType.Vector3, Vector3.Zero);
        AddOutput("Length", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        var v = graph.GetInputValue<Vector3>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, v.Length());
    }
}

// ═══════════════════════════════════════════════════════════════════
//  LOGIC NODES
// ═══════════════════════════════════════════════════════════════════

public class BranchNode : Node
{
    public BranchNode() : base("Branch", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("", PinType.Flow);
        AddInput("Condition", PinType.Bool, false);
        AddOutput("True", PinType.Flow);
        AddOutput("False", PinType.Flow);
    }
    public override string Description => "Routes execution based on a true/false condition. Connect something to 'True' for when the condition is met, and 'False' otherwise.";
    public override void Execute(NodeGraph graph)
    {
        bool condition = graph.GetInputValue<bool>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, condition);
        graph.SetOutputValue(Outputs[1].Id, !condition);
    }

    public override IEnumerable<int> GetNextFlowOutputPinIds(NodeGraph graph)
    {
        bool condition = graph.GetInputValue<bool>(Inputs[1].Id);
        if (condition)
            yield return Outputs[0].Id; // True
        else
            yield return Outputs[1].Id; // False
    }
}

public class CompareNode : Node
{
    public CompareNode() : base("Compare", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("A > B", PinType.Bool);
        AddOutput("A == B", PinType.Bool);
        AddOutput("A < B", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a > b);
        graph.SetOutputValue(Outputs[1].Id, Math.Abs(a - b) < 0.0001f);
        graph.SetOutputValue(Outputs[2].Id, a < b);
    }
}

public class AndNode : Node
{
    public AndNode() : base("AND", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("A", PinType.Bool, false);
        AddInput("B", PinType.Bool, false);
        AddOutput("Result", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        bool a = graph.GetInputValue<bool>(Inputs[0].Id);
        bool b = graph.GetInputValue<bool>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a && b);
    }
}

public class OrNode : Node
{
    public OrNode() : base("OR", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("A", PinType.Bool, false);
        AddInput("B", PinType.Bool, false);
        AddOutput("Result", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        bool a = graph.GetInputValue<bool>(Inputs[0].Id);
        bool b = graph.GetInputValue<bool>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a || b);
    }
}

public class NotNode : Node
{
    public NotNode() : base("NOT", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("Value", PinType.Bool, false);
        AddOutput("Result", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        bool v = graph.GetInputValue<bool>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, !v);
    }
}

public class GreaterNode : Node
{
    public GreaterNode() : base("Greater (A > B)", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a > b);
    }
}

public class LessNode : Node
{
    public LessNode() : base("Less (A < B)", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, a < b);
    }
}

public class EqualNode : Node
{
    public EqualNode() : base("Equal (A == B)", "Logic")
    {
        HeaderColor = 0xFFAA6622;
        AddInput("A", PinType.Float, 0f);
        AddInput("B", PinType.Float, 0f);
        AddOutput("Result", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        float a = graph.GetInputValue<float>(Inputs[0].Id);
        float b = graph.GetInputValue<float>(Inputs[1].Id);
        graph.SetOutputValue(Outputs[0].Id, MathF.Abs(a - b) < 0.0001f);
    }
}

// ═══════════════════════════════════════════════════════════════════
//  TRANSFORM NODES
// ═══════════════════════════════════════════════════════════════════

public class GetPositionNode : Node
{
    public GetPositionNode() : base("Get Position", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddOutput("Position", PinType.Vector3);
        AddOutput("X", PinType.Float);
        AddOutput("Y", PinType.Float);
        AddOutput("Z", PinType.Float);
    }
    public override string Description => "Retrieves the current 3D coordinates (X, Y, Z) of this entity in the world.";
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            var pos = graph.Context.Transform.Position;
            graph.SetOutputValue(Outputs[0].Id, pos);
            graph.SetOutputValue(Outputs[1].Id, pos.X);
            graph.SetOutputValue(Outputs[2].Id, pos.Y);
            graph.SetOutputValue(Outputs[3].Id, pos.Z);
        }
    }
}

public class SetPositionNode : Node
{
    public SetPositionNode() : base("Set Position", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Position", PinType.Vector3);
        AddOutput("", PinType.Flow);
    }
    public override string Description => "Directly teleport the entity to a specific 3D position.";
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            var pos = graph.GetInputValue<Vector3>(Inputs[1].Id);
            graph.Context.Transform.Position = pos;
        }
    }
}

public class SetPositionXNode : Node
{
    public SetPositionXNode() : base("Set Position X", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("X", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float x = graph.GetInputValue<float>(Inputs[1].Id);
            var pos = graph.Context.Transform.Position;
            graph.Context.Transform.Position = new Vector3(x, pos.Y, pos.Z);
        }
    }
}

public class SetPositionYNode : Node
{
    public SetPositionYNode() : base("Set Position Y", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Y", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float y = graph.GetInputValue<float>(Inputs[1].Id);
            var pos = graph.Context.Transform.Position;
            graph.Context.Transform.Position = new Vector3(pos.X, y, pos.Z);
        }
    }
}

public class SetPositionZNode : Node
{
    public SetPositionZNode() : base("Set Position Z", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Z", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float z = graph.GetInputValue<float>(Inputs[1].Id);
            var pos = graph.Context.Transform.Position;
            graph.Context.Transform.Position = new Vector3(pos.X, pos.Y, z);
        }
    }
}

public class AddToPositionXNode : Node
{
    public AddToPositionXNode() : base("Add To Position X", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Delta X", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float x = graph.GetInputValue<float>(Inputs[1].Id);
            var pos = graph.Context.Transform.Position;
            graph.Context.Transform.Position = new Vector3(pos.X + x, pos.Y, pos.Z);
        }
    }
}

public class AddToPositionYNode : Node
{
    public AddToPositionYNode() : base("Add To Position Y", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Delta Y", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float y = graph.GetInputValue<float>(Inputs[1].Id);
            var pos = graph.Context.Transform.Position;
            graph.Context.Transform.Position = new Vector3(pos.X, pos.Y + y, pos.Z);
        }
    }
}

public class AddToPositionZNode : Node
{
    public AddToPositionZNode() : base("Add To Position Z", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Delta Z", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float z = graph.GetInputValue<float>(Inputs[1].Id);
            var pos = graph.Context.Transform.Position;
            graph.Context.Transform.Position = new Vector3(pos.X, pos.Y, pos.Z + z);
        }
    }
}

public class TranslateNode : Node
{
    public TranslateNode() : base("Translate", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("X", PinType.Float, 0f);
        AddInput("Y", PinType.Float, 0f);
        AddInput("Z", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float x = graph.GetInputValue<float>(Inputs[1].Id);
            float y = graph.GetInputValue<float>(Inputs[2].Id);
            float z = graph.GetInputValue<float>(Inputs[3].Id);
            graph.Context.Transform.Position += new Vector3(x, y, z);
        }
    }
}

public class GetRotationNode : Node
{
    public GetRotationNode() : base("Get Rotation", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddOutput("Rotation", PinType.Vector3);
        AddOutput("X", PinType.Float);
        AddOutput("Y", PinType.Float);
        AddOutput("Z", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        var rot = graph.Context.Transform.Rotation;
        graph.SetOutputValue(Outputs[0].Id, rot);
        graph.SetOutputValue(Outputs[1].Id, rot.X);
        graph.SetOutputValue(Outputs[2].Id, rot.Y);
        graph.SetOutputValue(Outputs[3].Id, rot.Z);
    }
}

public class SetRotationNode : Node
{
    public SetRotationNode() : base("Set Rotation", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Rotation", PinType.Vector3, Vector3.Zero);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        var rot = graph.GetInputValue<Vector3>(Inputs[1].Id);
        graph.Context.Transform.Rotation = rot;
    }
}

public class GetScaleNode : Node
{
    public GetScaleNode() : base("Get Scale", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddOutput("Scale", PinType.Vector3);
        AddOutput("X", PinType.Float);
        AddOutput("Y", PinType.Float);
        AddOutput("Z", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        var s = graph.Context.Transform.Scale;
        graph.SetOutputValue(Outputs[0].Id, s);
        graph.SetOutputValue(Outputs[1].Id, s.X);
        graph.SetOutputValue(Outputs[2].Id, s.Y);
        graph.SetOutputValue(Outputs[3].Id, s.Z);
    }
}

public class SetScaleNode : Node
{
    public SetScaleNode() : base("Set Scale", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Scale", PinType.Vector3, Vector3.One);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        var s = graph.GetInputValue<Vector3>(Inputs[1].Id, Vector3.One);
        graph.Context.Transform.Scale = s;
    }
}

public class GetForwardNode : Node
{
    public GetForwardNode() : base("Get Forward", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddOutput("Forward", PinType.Vector3);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        graph.SetOutputValue(Outputs[0].Id, graph.Context.Transform.Forward);
    }
}

public class RotateNode : Node
{
    public RotateNode() : base("Rotate", "Transform")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("X", PinType.Float, 0f);
        AddInput("Y", PinType.Float, 0f);
        AddInput("Z", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context != null)
        {
            float x = graph.GetInputValue<float>(Inputs[1].Id);
            float y = graph.GetInputValue<float>(Inputs[2].Id);
            float z = graph.GetInputValue<float>(Inputs[3].Id);
            var rot = graph.Context.Transform.Rotation;
            graph.Context.Transform.Rotation = new Vector3(rot.X + x, rot.Y + y, rot.Z + z);
        }
    }
}

// ═══════════════════════════════════════════════════════════════════
//  DEBUG NODES
// ═══════════════════════════════════════════════════════════════════

public class PrintNode : Node
{
    private int _printCount = 0;
    public PrintNode() : base("Print", "Debug")
    {
        HeaderColor = 0xFF666666;
        AddInput("", PinType.Flow);
        AddInput("Message", PinType.String, "Hello!");
        AddInput("Max Prints", PinType.Int, 0); // 0 = unlimited
        AddOutput("", PinType.Flow);
    }
    public override string Description => "Prints a message or value to the engine console. Useful for debugging your logic. Set 'Max Prints' to a value > 0 to limit how many times it fires.";
    public override void Execute(NodeGraph graph)
    {
        int max = graph.GetInputValue<int>(Inputs[2].Id, 0);
        if (max > 0 && _printCount >= max) return;

        var val = graph.GetInputValue<object>(Inputs[1].Id, "");
        Logger.Info($"[Blueprint] {val}");
        _printCount++;
    }
}

public class FloatNode : Node
{
    public FloatNode() : base("Float", "Values")
    {
        HeaderColor = 0xFF228822;
        AddInput("Value", PinType.Float, 0f);
        AddOutput("", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        float v = graph.GetInputValue<float>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, v);
    }
}

public class StringNode : Node
{
    public StringNode() : base("String", "Values")
    {
        HeaderColor = 0xFF882288;
        AddInput("Value", PinType.String, "");
        AddOutput("", PinType.String);
    }
    public override void Execute(NodeGraph graph)
    {
        string v = graph.GetInputValue<string>(Inputs[0].Id, "");
        graph.SetOutputValue(Outputs[0].Id, v);
    }
}

public class BoolNode : Node
{
    public BoolNode() : base("Bool", "Values")
    {
        HeaderColor = 0xFFAA4422;
        AddInput("Value", PinType.Bool, false);
        AddOutput("", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        bool v = graph.GetInputValue<bool>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, v);
    }
}

public class TimeNode : Node
{
    public TimeNode() : base("Time", "Values")
    {
        HeaderColor = 0xFF2266AA;
        AddOutput("Delta Time", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        graph.SetOutputValue(Outputs[0].Id, Time.DeltaTime);
    }
}

public class IntNode : Node
{
    public IntNode() : base("Int", "Values")
    {
        HeaderColor = 0xFF886622;
        AddInput("Value", PinType.Int, 0);
        AddOutput("", PinType.Int);
    }
    public override void Execute(NodeGraph graph)
    {
        int v = graph.GetInputValue<int>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, v);
    }
}

public class Vector3Node : Node
{
    public Vector3Node() : base("Vector3", "Values")
    {
        HeaderColor = 0xFF226688;
        AddInput("Value", PinType.Vector3, Vector3.Zero);
        AddOutput("", PinType.Vector3);
    }
    public override void Execute(NodeGraph graph)
    {
        var v = graph.GetInputValue<Vector3>(Inputs[0].Id);
        graph.SetOutputValue(Outputs[0].Id, v);
    }
}

public class IsKeyDownNode : Node
{
    public IsKeyDownNode() : base("Is Key Down", "Input")
    {
        HeaderColor = 0xFF225588;
        AddInput("Key", PinType.String, "W");
        AddOutput("Pressed", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        string keyRaw = graph.GetInputValue<string>(Inputs[0].Id, "W");
        if (Enum.TryParse<Key>(keyRaw?.Trim(), true, out var key))
        {
            var keyboards = Engine.Instance.Input?.Keyboards;
            bool pressed = keyboards != null && keyboards.Count > 0 && keyboards[0].IsKeyPressed(key);
            graph.SetOutputValue(Outputs[0].Id, pressed);
            return;
        }
        graph.SetOutputValue(Outputs[0].Id, false);
    }
}

public class ScreenCenterNode : Node
{
    public ScreenCenterNode() : base("Screen Center", "Input")
    {
        HeaderColor = 0xFF225588;
        AddOutput("X", PinType.Float);
        AddOutput("Y", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        var size = Engine.Instance.MainWindow.Size;
        graph.SetOutputValue(Outputs[0].Id, size.X * 0.5f);
        graph.SetOutputValue(Outputs[1].Id, size.Y * 0.5f);
    }
}

public class IsLookingAtObjectNode : Node
{
    public IsLookingAtObjectNode() : base("Is Looking At Object", "Input")
    {
        HeaderColor = 0xFF225588;
        AddInput("Max Distance", PinType.Float, 5f);
        AddOutput("Looking", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        float maxDist = graph.GetInputValue<float>(Inputs[0].Id, 5f);
        bool hit = NodeGameplayUtils.TryGetLookTarget(graph, maxDist, out _);
        graph.SetOutputValue(Outputs[0].Id, hit);
    }
}

public class GetLookedEntityIdNode : Node
{
    public GetLookedEntityIdNode() : base("Get Looked Entity ID", "Input")
    {
        HeaderColor = 0xFF225588;
        AddInput("Max Distance", PinType.Float, 5f);
        AddOutput("Entity ID", PinType.Int);
    }
    public override void Execute(NodeGraph graph)
    {
        float maxDist = graph.GetInputValue<float>(Inputs[0].Id, 5f);
        if (NodeGameplayUtils.TryGetLookTarget(graph, maxDist, out var target))
            graph.SetOutputValue(Outputs[0].Id, (int)target.ID);
        else
            graph.SetOutputValue(Outputs[0].Id, 0);
    }
}

public class GetLookedEntityNameNode : Node
{
    public GetLookedEntityNameNode() : base("Get Looked Entity Name", "Input")
    {
        HeaderColor = 0xFF225588;
        AddInput("Max Distance", PinType.Float, 5f);
        AddOutput("Name", PinType.String);
    }
    public override void Execute(NodeGraph graph)
    {
        float maxDist = graph.GetInputValue<float>(Inputs[0].Id, 5f);
        if (NodeGameplayUtils.TryGetLookTarget(graph, maxDist, out var target))
            graph.SetOutputValue(Outputs[0].Id, target.Name ?? "");
        else
            graph.SetOutputValue(Outputs[0].Id, "");
    }
}

public class GetHealthNode : Node
{
    public GetHealthNode() : base("Get Health", "Gameplay")
    {
        HeaderColor = 0xFF885522;
        AddInput("Target", PinType.Object, null);
        AddOutput("Current", PinType.Float);
        AddOutput("Max", PinType.Float);
        AddOutput("Percent", PinType.Float);
    }
    public override void Execute(NodeGraph graph)
    {
        var target = graph.GetInputValue<Entity>(Inputs[0].Id) ?? graph.Context;
        if (target == null || !target.HasComponent<HealthComponent>())
        {
            graph.SetOutputValue(Outputs[0].Id, 0f);
            graph.SetOutputValue(Outputs[1].Id, 0f);
            graph.SetOutputValue(Outputs[2].Id, 0f);
            return;
        }
        var h = target.GetComponent<HealthComponent>();
        float pct = h.MaxHealth > 0f ? h.CurrentHealth / h.MaxHealth : 0f;
        graph.SetOutputValue(Outputs[0].Id, h.CurrentHealth);
        graph.SetOutputValue(Outputs[1].Id, h.MaxHealth);
        graph.SetOutputValue(Outputs[2].Id, pct);
    }
}

public class ActivateNode : Node
{
    public ActivateNode() : base("Activate", "Gameplay")
    {
        HeaderColor = 0xFF228844;
        AddInput("", PinType.Flow);
        AddInput("Target", PinType.Object, null);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        var target = graph.GetInputValue<Entity>(Inputs[1].Id) ?? graph.Context;
        if (target != null)
            target.Active = true;
    }
}

public class DeactivateNode : Node
{
    public DeactivateNode() : base("Deactivate", "Gameplay")
    {
        HeaderColor = 0xFF883322;
        AddInput("", PinType.Flow);
        AddInput("Target", PinType.Object, null);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        var target = graph.GetInputValue<Entity>(Inputs[1].Id) ?? graph.Context;
        if (target != null)
            target.Active = false;
    }
}

public class SetHealthNode : Node
{
    public SetHealthNode() : base("Set Health", "Gameplay")
    {
        HeaderColor = 0xFF885522;
        AddInput("", PinType.Flow);
        AddInput("Value", PinType.Float, 100f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        if (!graph.Context.HasComponent<HealthComponent>())
            graph.Context.AddComponent<HealthComponent>();
        var h = graph.Context.GetComponent<HealthComponent>();
        h.CurrentHealth = graph.GetInputValue<float>(Inputs[1].Id, h.CurrentHealth);
    }
}

public class AddHealthNode : Node
{
    public AddHealthNode() : base("Add Health", "Gameplay")
    {
        HeaderColor = 0xFF885522;
        AddInput("", PinType.Flow);
        AddInput("Delta", PinType.Float, 0f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null) return;
        if (!graph.Context.HasComponent<HealthComponent>())
            graph.Context.AddComponent<HealthComponent>();
        var h = graph.Context.GetComponent<HealthComponent>();
        h.CurrentHealth += graph.GetInputValue<float>(Inputs[1].Id, 0f);
    }
}

// ═══════════════════════════════════════════════════════════════════
//  ANIMATION NODES
// ═══════════════════════════════════════════════════════════════════

public class PlayAnimationNode : Node
{
    public PlayAnimationNode() : base("Play Animation", "Animation")
    {
        HeaderColor = 0xFF884422;
        AddInput("", PinType.Flow);
        AddInput("Target", PinType.Object, null);
        AddInput("Anim File (.anim)", PinType.String, "assets/animations/myanim.anim");
        AddInput("Loop", PinType.Bool, true);
        AddInput("Speed", PinType.Float, 1.0f);
        AddInput("Restart", PinType.Bool, false);
        AddOutput("", PinType.Flow);
    }

    public override string Description => "Plays a .anim file on the target entity. If no target is specified, it plays on this entity. If the animation is already playing, it won't reset unless Restart is true.";

    public override void Execute(NodeGraph graph)
    {
        var target = graph.GetInputValue<Entity>(Inputs[1].Id) ?? graph.Context;
        if (target == null) return;

        if (!target.HasComponent<AnimatorComponent>())
            target.AddComponent<AnimatorComponent>();

        var anim = target.GetComponent<AnimatorComponent>();
        string newPath = graph.GetInputValue<string>(Inputs[2].Id, "");
        bool loop = graph.GetInputValue<bool>(Inputs[3].Id, true);
        float speed = graph.GetInputValue<float>(Inputs[4].Id, 1.0f);
        bool restart = graph.GetInputValue<bool>(Inputs[5].Id, false);

        bool pathChanged = anim.AnimationPath != newPath;

        if (pathChanged || restart || !anim.Playing)
        {
            anim.AnimationPath = newPath;
            anim.Time = 0f;
            anim.Playing = true;
        }

        anim.Loop = loop;
        anim.Speed = speed;
    }
}

public class StringConcatNode : Node
{
    public StringConcatNode() : base("String Concat", "String")
    {
        HeaderColor = 0xFF8844AA;
        AddInput("A", PinType.String, "");
        AddInput("B", PinType.String, "");
        AddOutput("Result", PinType.String);
    }
    public override void Execute(NodeGraph graph)
    {
        string a = graph.GetInputValue<string>(Inputs[0].Id, "");
        string b = graph.GetInputValue<string>(Inputs[1].Id, "");
        graph.SetOutputValue(Outputs[0].Id, (a ?? "") + (b ?? ""));
    }
}

public class StringContainsNode : Node
{
    public StringContainsNode() : base("String Contains", "String")
    {
        HeaderColor = 0xFF8844AA;
        AddInput("Text", PinType.String, "");
        AddInput("Search", PinType.String, "");
        AddOutput("Contains", PinType.Bool);
    }
    public override void Execute(NodeGraph graph)
    {
        string text = graph.GetInputValue<string>(Inputs[0].Id, "") ?? "";
        string search = graph.GetInputValue<string>(Inputs[1].Id, "") ?? "";
        graph.SetOutputValue(Outputs[0].Id, text.Contains(search, StringComparison.OrdinalIgnoreCase));
    }
}

public class GetEntityByIdNode : Node
{
    public GetEntityByIdNode() : base("Get Entity By ID", "Scene")
    {
        HeaderColor = 0xFF4444AA;
        AddInput("ID", PinType.Int, 0);
        AddOutput("Entity", PinType.Object);
    }
    public override void Execute(NodeGraph graph)
    {
        int id = graph.GetInputValue<int>(Inputs[0].Id);
        if (graph.SceneRef != null)
        {
            var entity = graph.SceneRef.GetEntity((uint)id);
            graph.SetOutputValue(Outputs[0].Id, entity);
        }
    }
}

public class LineTraceNode : Node
{
    public LineTraceNode() : base("Line Trace", "Physics")
    {
        HeaderColor = 0xFFAA4422;
        AddInput("", PinType.Flow);
        AddInput("Origin", PinType.Vector3, Vector3.Zero);
        AddInput("Direction", PinType.Vector3, -Vector3.UnitZ);
        AddInput("Distance", PinType.Float, 100f);
        AddOutput("", PinType.Flow);
        AddOutput("Hit", PinType.Bool);
        AddOutput("Entity", PinType.Object);
        AddOutput("HitPos", PinType.Vector3);
        AddOutput("Distance", PinType.Float);
        AddInput("Show Debug", PinType.Bool, true);
        AddInput("Duration", PinType.Float, 0.05f);
    }

    public override void Execute(NodeGraph graph)
    {
        Vector3 origin = graph.GetInputValue<Vector3>(Inputs[1].Id);
        Vector3 dir    = graph.GetInputValue<Vector3>(Inputs[2].Id);

        // Auto-origin AND auto-direction from primary camera when inputs are zero.
        // This makes the ray always pass through the camera center → screen center,
        // regardless of FOV or resolution.
        Entity autoCam = null;
        if (graph.SceneRef != null)
        {
            autoCam = graph.SceneRef.GetEntitiesWithComponent<CameraComponent>()
                .FirstOrDefault(e => e.Active && e.GetComponent<CameraComponent>().IsPrimary)
                ?? graph.SceneRef.GetEntitiesWithComponent<CameraComponent>().FirstOrDefault(e => e.Active);
        }

        if (origin.LengthSquared() < 0.000001f && autoCam != null)
            origin = autoCam.Transform.WorldMatrix.Translation;

        if (dir.LengthSquared() < 0.0001f && autoCam != null)
            dir = autoCam.Transform.Forward;

        float maxDist = graph.GetInputValue<float>(Inputs[3].Id);

        if (dir.LengthSquared() < 0.0001f) dir = -Vector3.UnitZ;
        dir = Vector3.Normalize(dir);

        Entity hitEntity = null;
        float bestT = maxDist;
        Vector3 hitPos = Vector3.Zero;

        if (graph.SceneRef != null)
        {
            foreach (var e in graph.SceneRef.GetAllEntities())
            {
                if (!e.Active || e == graph.Context) continue;
                
                Vector3 center = e.Transform.Position;
                float radius = 0.5f;
                
                if (e.HasComponent<SphereColliderComponent>()) {
                    var c = e.GetComponent<SphereColliderComponent>();
                    center += c.Center; radius = c.Radius;
                } else if (e.HasComponent<BoxColliderComponent>()) {
                    var c = e.GetComponent<BoxColliderComponent>();
                    center += c.Center;
                    // Use diagonal length for a tighter bounding sphere (matches TryGetLookTarget)
                    radius = c.Size.Length() * 0.5f;
                } else if (e.HasComponent<CapsuleColliderComponent>()) {
                    var c = e.GetComponent<CapsuleColliderComponent>();
                    center += c.Center; radius = MathF.Max(c.Radius, c.Height * 0.5f);
                }

                if (NodeGameplayUtils.RaySpherePublic(origin, dir, center, radius, out float t))
                {
                    if (t >= 0 && t < bestT)
                    {
                        bestT = t;
                        hitEntity = e;
                        hitPos = origin + dir * t;
                    }
                }
            }
        }

        graph.SetOutputValue(Outputs[1].Id, hitEntity != null);
        graph.SetOutputValue(Outputs[2].Id, hitEntity);
        graph.SetOutputValue(Outputs[3].Id, hitPos);
        graph.SetOutputValue(Outputs[4].Id, hitEntity != null ? bestT : 0f);

        // Debug visualization
        bool showDebug = graph.GetInputValue<bool>(Inputs[4].Id, true);
        float duration = graph.GetInputValue<float>(Inputs[5].Id, 0.05f);
        if (showDebug)
        {
            Vector3 endPos = hitEntity != null ? hitPos : origin + dir * maxDist;
            // Green = hit, red = miss — easy to read at a glance
            var lineColor = hitEntity != null
                ? new Vector4(0.1f, 1f, 0.1f, 1f)
                : new Vector4(1f, 0.2f, 0f, 1f);
            DebugDrawer.DrawLine(origin, endPos, lineColor, duration);
        }
    }
}

public class ApplyDamageNode : Node
{
    public ApplyDamageNode() : base("Apply Damage", "Gameplay")
    {
        HeaderColor = 0xFFAA2222;
        AddInput("", PinType.Flow);
        AddInput("Target", PinType.Object);
        AddInput("Amount", PinType.Float, 10f);
        AddOutput("", PinType.Flow);
    }
    public override void Execute(NodeGraph graph)
    {
        var target = graph.GetInputValue<Entity>(Inputs[1].Id);
        float amount = graph.GetInputValue<float>(Inputs[2].Id);

        if (target != null && target.HasComponent<HealthComponent>())
        {
            var health = target.GetComponent<HealthComponent>();
            if (!health.Invincible)
            {
                health.CurrentHealth -= amount;
                Logger.Info($"Entity {target.Name} took {amount} damage. Health: {health.CurrentHealth}/{health.MaxHealth}");
            }
        }
    }
}

// ═══════════════════════════════════════════════════════════════════
//  ENTITY NODES
// ═══════════════════════════════════════════════════════════════════

public class GetEntityPositionNode : Node
{
    public GetEntityPositionNode() : base("Get Entity Position", "Scene")
    {
        HeaderColor = 0xFF4444AA;
        AddInput("Entity ID", PinType.Int, 0);
        AddOutput("Position", PinType.Vector3);
        AddOutput("X", PinType.Float);
        AddOutput("Y", PinType.Float);
        AddOutput("Z", PinType.Float);
    }
    public override string Description => "Returns the world position of an entity found by its ID. Connect the output of 'Get Entity By ID' or any Entity ID source.";
    public override void Execute(NodeGraph graph)
    {
        int id = graph.GetInputValue<int>(Inputs[0].Id);
        if (graph.SceneRef != null)
        {
            var entity = graph.SceneRef.GetEntity((uint)id);
            if (entity != null)
            {
                var pos = entity.Transform.Position;
                graph.SetOutputValue(Outputs[0].Id, pos);
                graph.SetOutputValue(Outputs[1].Id, pos.X);
                graph.SetOutputValue(Outputs[2].Id, pos.Y);
                graph.SetOutputValue(Outputs[3].Id, pos.Z);
                return;
            }
        }
        graph.SetOutputValue(Outputs[0].Id, Vector3.Zero);
        graph.SetOutputValue(Outputs[1].Id, 0f);
        graph.SetOutputValue(Outputs[2].Id, 0f);
        graph.SetOutputValue(Outputs[3].Id, 0f);
    }
}

public class GoToEntityNode : Node
{
    public GoToEntityNode() : base("Go To Entity", "Scene")
    {
        HeaderColor = 0xFF4444AA;
        AddInput("", PinType.Flow);
        AddInput("Target Entity ID", PinType.Int, 0);
        AddInput("Speed", PinType.Float, 3f);
        AddOutput("", PinType.Flow);
        AddOutput("Reached", PinType.Bool);
        AddOutput("Distance", PinType.Float);
    }
    public override string Description => "Moves this entity toward another entity each frame. Adjust 'Speed' to control how fast it moves. Use 'Reached' to detect when it arrives.";
    public override void Execute(NodeGraph graph)
    {
        if (graph.Context == null || graph.SceneRef == null)
        {
            graph.SetOutputValue(Outputs[1].Id, false);
            graph.SetOutputValue(Outputs[2].Id, 0f);
            return;
        }

        int targetId = graph.GetInputValue<int>(Inputs[1].Id);
        float speed  = graph.GetInputValue<float>(Inputs[2].Id, 3f);

        var target = graph.SceneRef.GetEntity((uint)targetId);
        if (target == null)
        {
            graph.SetOutputValue(Outputs[1].Id, false);
            graph.SetOutputValue(Outputs[2].Id, 0f);
            return;
        }

        Vector3 myPos     = graph.Context.Transform.Position;
        Vector3 targetPos = target.Transform.Position;
        Vector3 delta     = targetPos - myPos;
        float distance    = delta.Length();

        const float stopDistance = 0.05f;

        if (distance <= stopDistance)
        {
            graph.SetOutputValue(Outputs[1].Id, true);
            graph.SetOutputValue(Outputs[2].Id, 0f);
            return;
        }

        Vector3 dir  = Vector3.Normalize(delta);
        float   step = speed * Time.DeltaTime;

        // Don't overshoot
        if (step > distance) step = distance;

        graph.Context.Transform.Position = myPos + dir * step;

        graph.SetOutputValue(Outputs[1].Id, false);
        graph.SetOutputValue(Outputs[2].Id, distance);
    }
}

// Helper to use the RaySphere logic from outside
public static partial class NodeGameplayUtils 
{
    public static bool RaySpherePublic(Vector3 rayOrigin, Vector3 rayDir, Vector3 sphereCenter, float sphereRadius, out float t)
    {
        t = 0f;
        Vector3 oc = rayOrigin - sphereCenter;
        float a = Vector3.Dot(rayDir, rayDir);
        float b = 2f * Vector3.Dot(oc, rayDir);
        float c = Vector3.Dot(oc, oc) - sphereRadius * sphereRadius;
        float disc = b * b - 4f * a * c;
        if (disc < 0f) return false;
        float sqrt = MathF.Sqrt(disc);
        float t0 = (-b - sqrt) / (2f * a);
        float t1 = (-b + sqrt) / (2f * a);
        t = t0 >= 0 ? t0 : t1;
        return t >= 0;
    }
}

// ═══════════════════════════════════════════════════════════════════
//  NODE REGISTRY
// ═══════════════════════════════════════════════════════════════════

public static class NodeRegistry
{
    public static readonly Dictionary<string, List<(string Name, Func<Node> Factory)>> Categories = new()
    {
        ["Events"] = new()
        {
            ("On Start", () => new OnStartNode()),
            ("On Update", () => new OnUpdateNode()),
            ("On Key Press", () => new OnKeyPressNode()),
            ("On Key Release", () => new OnKeyReleaseNode()),
            ("On Look + Key Press", () => new OnLookAndKeyPressNode()),
            ("On Custom Event", () => new OnCustomEventNode()),
            ("Trigger Custom Event", () => new TriggerCustomEventNode()),
        },
        ["Math"] = new()
        {
            ("Add", () => new AddNode()),
            ("Subtract", () => new SubtractNode()),
            ("Multiply", () => new MultiplyNode()),
            ("Divide", () => new DivideNode()),
            ("Modulo", () => new ModuloNode()),
            ("Abs", () => new AbsNode()),
            ("Min", () => new MinNode()),
            ("Max", () => new MaxNode()),
            ("Random Range", () => new RandomRangeNode()),
            ("Clamp", () => new ClampNode()),
            ("Lerp", () => new LerpNode()),
            ("Add (Vector3)", () => new AddVector3Node()),
            ("Make Vector3", () => new MakeVector3Node()),
            ("Break Vector3", () => new BreakVector3Node()),
            ("Vector Length", () => new VectorLengthNode()),
        },
        ["Logic"] = new()
        {
            ("Branch", () => new BranchNode()),
            ("Compare", () => new CompareNode()),
            ("Greater (A > B)", () => new GreaterNode()),
            ("Less (A < B)", () => new LessNode()),
            ("Equal (A == B)", () => new EqualNode()),
            ("AND", () => new AndNode()),
            ("OR", () => new OrNode()),
            ("NOT", () => new NotNode()),
        },
        ["Transform"] = new()
        {
            ("Get Position", () => new GetPositionNode()),
            ("Set Position", () => new SetPositionNode()),
            ("Get Rotation", () => new GetRotationNode()),
            ("Set Rotation", () => new SetRotationNode()),
            ("Get Scale", () => new GetScaleNode()),
            ("Set Scale", () => new SetScaleNode()),
            ("Get Forward", () => new GetForwardNode()),
            ("Set Position X", () => new SetPositionXNode()),
            ("Set Position Y", () => new SetPositionYNode()),
            ("Set Position Z", () => new SetPositionZNode()),
            ("Add To Position X", () => new AddToPositionXNode()),
            ("Add To Position Y", () => new AddToPositionYNode()),
            ("Add To Position Z", () => new AddToPositionZNode()),
            ("Translate", () => new TranslateNode()),
            ("Rotate", () => new RotateNode()),
        },
        ["Physics"] = new()
        {
            ("Line Trace", () => new LineTraceNode()),
        },
        ["Input"] = new()
        {
            ("Is Key Down", () => new IsKeyDownNode()),
            ("Screen Center", () => new ScreenCenterNode()),
            ("Is Looking At Object", () => new IsLookingAtObjectNode()),
            ("Get Looked Entity ID", () => new GetLookedEntityIdNode()),
            ("Get Looked Entity Name", () => new GetLookedEntityNameNode()),
        },
        ["Gameplay"] = new()
        {
            ("Get Health", () => new GetHealthNode()),
            ("Set Health", () => new SetHealthNode()),
            ("Add Health", () => new AddHealthNode()),
            ("Apply Damage", () => new ApplyDamageNode()),
            ("Activate", () => new ActivateNode()),
            ("Deactivate", () => new DeactivateNode()),
        },
        ["Animation"] = new()
        {
            ("Play Animation", () => new PlayAnimationNode()),
        },
        ["Animation"] = new()
        {
            ("Play Animation", () => new PlayAnimationNode()),
        },
        ["Scene"] = new()
        {
            ("Get Entity By ID", () => new GetEntityByIdNode()),
            ("Get Entity Position", () => new GetEntityPositionNode()),
            ("Go To Entity", () => new GoToEntityNode()),
        },
        ["String"] = new()
        {
            ("String Concat", () => new StringConcatNode()),
            ("String Contains", () => new StringContainsNode()),
        },
        ["Debug"] = new()
        {
            ("Print", () => new PrintNode()),
        },
        ["Values"] = new()
        {
            ("Float", () => new FloatNode()),
            ("Int", () => new IntNode()),
            ("Bool", () => new BoolNode()),
            ("String", () => new StringNode()),
            ("Vector3", () => new Vector3Node()),
            ("Time", () => new TimeNode()),
        },
    };
}

public static partial class NodeGameplayUtils
{
    public static bool TryGetLookTarget(NodeGraph graph, float maxDistance, out Entity target)
    {
        target = null;
        if (graph?.SceneRef == null) return false;
        if (maxDistance <= 0f) maxDistance = 5f;

        Entity cameraEntity = graph.SceneRef
            .GetEntitiesWithComponent<CameraComponent>()
            .FirstOrDefault(e => e.Active && e.GetComponent<CameraComponent>().IsPrimary)
            ?? graph.SceneRef.GetEntitiesWithComponent<CameraComponent>().FirstOrDefault(e => e.Active);

        if (cameraEntity == null) return false;

        Vector3 origin = cameraEntity.Transform.WorldMatrix.Translation;
        // Transform.Forward is already the correct world-space forward direction.
        // The old code used -Forward which sent the ray BEHIND the camera.
        Vector3 dir = cameraEntity.Transform.Forward;
        if (dir.LengthSquared() < 0.000001f) return false;
        dir = Vector3.Normalize(dir);

        float bestT = maxDistance;
        Entity best = null;

        foreach (var e in graph.SceneRef.GetAllEntities())
        {
            if (!e.Active || e == cameraEntity || e == graph.Context) continue;
            if (!e.HasComponent<InteractableComponent>() && !e.HasComponent<MeshRendererComponent>()) continue;
            if (e.HasComponent<InteractableComponent>() && !e.GetComponent<InteractableComponent>().IsEnabled) continue;

            Vector3 center = e.Transform.Position;
            float radius = 0.6f;
            if (e.HasComponent<SphereColliderComponent>())
            {
                var c = e.GetComponent<SphereColliderComponent>();
                center += c.Center;
                radius = MathF.Max(0.05f, c.Radius);
            }
            else if (e.HasComponent<BoxColliderComponent>())
            {
                var c = e.GetComponent<BoxColliderComponent>();
                center += c.Center;
                radius = c.Size.Length() * 0.5f;
            }
            else if (e.HasComponent<CapsuleColliderComponent>())
            {
                var c = e.GetComponent<CapsuleColliderComponent>();
                center += c.Center;
                radius = MathF.Max(c.Radius, c.Height * 0.5f);
            }

            if (!RaySphere(origin, dir, center, radius, out var t)) continue;
            if (t < 0 || t > bestT) continue;
            bestT = t;
            best = e;
        }

        target = best;
        return target != null;
    }

    private static bool RaySphere(Vector3 rayOrigin, Vector3 rayDir, Vector3 sphereCenter, float sphereRadius, out float t)
    {
        t = 0f;
        Vector3 oc = rayOrigin - sphereCenter;
        float a = Vector3.Dot(rayDir, rayDir);
        float b = 2f * Vector3.Dot(oc, rayDir);
        float c = Vector3.Dot(oc, oc) - sphereRadius * sphereRadius;
        float disc = b * b - 4f * a * c;
        if (disc < 0f) return false;
        float sqrt = MathF.Sqrt(disc);
        float t0 = (-b - sqrt) / (2f * a);
        float t1 = (-b + sqrt) / (2f * a);
        t = t0 >= 0 ? t0 : t1;
        return t >= 0;
    }
}
