using BANEngine.Core;

namespace BANEngine.Scene;

public class Entity
{
    private static int _nextId = 1;

    public uint ID { get; }
    public string Name { get; set; }
    public bool Active { get; set; } = true;
    public TransformComponent Transform { get; }
    public Entity Parent { get; set; }
    public List<Entity> Children { get; } = new();

    public bool ActiveInHierarchy => Active && (Parent == null || Parent.ActiveInHierarchy);

    private readonly Dictionary<Type, Component> _components = new();

    public Entity(string name = "Entity")
    {
        ID = (uint)System.Threading.Interlocked.Increment(ref _nextId);
        Name = name;
        Transform = new TransformComponent { Entity = this };
    }

    public Entity(uint id, string name)
    {
        ID = id;
        // Synchronize counter
        int current;
        int next;
        do {
            current = _nextId;
            next = Math.Max(current, (int)id);
        } while (System.Threading.Interlocked.CompareExchange(ref _nextId, next, current) != current);

        Name = name;
        Transform = new TransformComponent { Entity = this };
    }

    // ── Component Management ──────────────────────────────────────
    public T AddComponent<T>() where T : Component, new()
    {
        if (typeof(T) == typeof(TransformComponent))
            return Transform as T;

        var comp = new T { Entity = this };
        _components[typeof(T)] = comp;
        return comp;
    }

    public T GetComponent<T>() where T : Component
    {
        if (typeof(T) == typeof(TransformComponent))
            return Transform as T;

        _components.TryGetValue(typeof(T), out var comp);
        return comp as T;
    }

    public bool HasComponent<T>() where T : Component
    {
        if (typeof(T) == typeof(TransformComponent))
            return true;
        return _components.ContainsKey(typeof(T));
    }

    public void RemoveComponent<T>() where T : Component
    {
        if (typeof(T) == typeof(TransformComponent))
            return; // Cannot remove transform
        _components.Remove(typeof(T));
    }

    public Component AddComponentByType(Type type)
    {
        if (type == typeof(TransformComponent))
            return Transform;

        try
        {
            var comp = (Component)Activator.CreateInstance(type);
            comp.Entity = this;
            _components[type] = comp;
            return comp;
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to add component of type {type.Name}: {ex.Message}");
            return null;
        }
    }

    public List<Component> GetAllComponents()
    {
        var result = new List<Component> { Transform };
        result.AddRange(_components.Values);
        return result;
    }

    // ── Hierarchy ─────────────────────────────────────────────────
    public void AddChild(Entity child)
    {
        if (child.Parent != null)
            child.Parent.Children.Remove(child);

        child.Parent = this;
        Children.Add(child);
    }

    public void RemoveChild(Entity child)
    {
        Children.Remove(child);
        child.Parent = null;
    }

    public void SetParent(Entity parent)
    {
        if (Parent != null)
            Parent.Children.Remove(this);

        Parent = parent;
        parent?.Children.Add(this);
    }

    public override string ToString() => $"{Name} (ID: {ID})";
}
