using System.Numerics;

namespace BANEngine.Scene;

// ─── Base Component ───────────────────────────────────────────────
public abstract class Component
{
    public Entity Entity { get; internal set; }
    public bool Enabled { get; set; } = true;
    public abstract string TypeName { get; }
}

// ─── Transform (always present) ──────────────────────────────────
public class TransformComponent : Component
{
    public Vector3 Position = Vector3.Zero;
    public Vector3 Rotation = Vector3.Zero; // Euler angles in degrees
    public Vector3 Scale = Vector3.One;

    public override string TypeName => "Transform";

    public Matrix4x4 LocalMatrix
    {
        get
        {
            var radX = Rotation.X * MathF.PI / 180f;
            var radY = Rotation.Y * MathF.PI / 180f;
            var radZ = Rotation.Z * MathF.PI / 180f;

            // System.Numerics is row-major: vectors are row vectors multiplied on the LEFT.
            // Application order (right-to-left): Scale first, then Rotate, then Translate.
            // In row-major that means:  S * R * T  (S applied first, T last).
            return Matrix4x4.CreateScale(Scale)
                 * Matrix4x4.CreateRotationY(radY)
                 * Matrix4x4.CreateRotationX(radX)
                 * Matrix4x4.CreateRotationZ(radZ)
                 * Matrix4x4.CreateTranslation(Position);
        }
    }

    public Matrix4x4 WorldMatrix
    {
        get
        {
            // Row-major: Local * ParentWorld  (local applied first, then parent).
            if (Entity?.Parent != null)
                return LocalMatrix * Entity.Parent.Transform.WorldMatrix;
            return LocalMatrix;
        }
    }

    public void ApplyWorldMatrix(Matrix4x4 world)
    {
        Matrix4x4 localMat = world;
        if (Entity?.Parent != null)
        {
            // world = Local * ParentWorld  =>  Local = world * inv(ParentWorld)
            if (Matrix4x4.Invert(Entity.Parent.Transform.WorldMatrix, out var invParent))
                localMat = world * invParent;
        }

        if (Matrix4x4.Decompose(localMat, out Vector3 scale, out Quaternion rot, out Vector3 pos))
        {
            Position = pos;
            Scale = scale;
            
            // Convert Quaternion to Euler (Degrees)
            // Simplified conversion for YXZ order used in LocalMatrix
            float ysqr = rot.Y * rot.Y;
            float t0 = +2.0f * (rot.W * rot.X + rot.Y * rot.Z);
            float t1 = +1.0f - 2.0f * (rot.X * rot.X + ysqr);
            float pitch = MathF.Atan2(t0, t1);

            float t2 = +2.0f * (rot.W * rot.Y - rot.Z * rot.X);
            t2 = t2 > 1.0f ? 1.0f : t2;
            t2 = t2 < -1.0f ? -1.0f : t2;
            float yaw = MathF.Asin(t2);

            float t3 = +2.0f * (rot.W * rot.Z + rot.X * rot.Y);
            float t4 = +1.0f - 2.0f * (ysqr + rot.Z * rot.Z);
            float roll = MathF.Atan2(t3, t4);

            Rotation = new Vector3(
                pitch * 180f / MathF.PI,
                yaw * 180f / MathF.PI,
                roll * 180f / MathF.PI
            );
        }
    }

    public Vector3 Forward
    {
        get
        {
            var rad = Rotation * MathF.PI / 180f;
            // OpenGL/Silk forward is -Z.
            // Yaw rotates around Y: positive yaw = turn right.
            // sin(yaw) → +X component, -cos(yaw) → -Z component (forward into screen).
            return Vector3.Normalize(new Vector3(
                 MathF.Sin(rad.Y) * MathF.Cos(rad.X),
                -MathF.Sin(rad.X),
                -MathF.Cos(rad.Y) * MathF.Cos(rad.X)
            ));
        }
    }

    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
    public Vector3 Up    => Vector3.Normalize(Vector3.Cross(Right, Forward));
}

// ─── Mesh Renderer ────────────────────────────────────────────────
public enum PrimitiveType
{
    None,
    Cube,
    Sphere,
    Plane,
    Cylinder,
    Capsule,
    Custom
}

public class MeshRendererComponent : Component
{
    public PrimitiveType MeshType = PrimitiveType.Cube;
    public uint MeshId;       // For custom meshes
    public uint MaterialId;
    public Vector4 Color = new(0.8f, 0.8f, 0.8f, 1.0f);
    public bool CastShadows = true;
    public bool ReceiveShadows = true;

    public override string TypeName => "Mesh Renderer";
}

// ─── Sprite Renderer ──────────────────────────────────────────────
public class SpriteRendererComponent : Component
{
    public string SpritePath = "";
    public Vector4 Color = Vector4.One;
    public Vector2 FlipPadding = Vector2.Zero; // For internal use
    public bool FlipX = false;
    public bool FlipY = false;

    public override string TypeName => "Sprite Renderer";
}

// ─── Camera ───────────────────────────────────────────────────────
public class CameraComponent : Component
{
    public float FieldOfView = 60.0f;
    public float NearPlane = 0.1f;
    public float FarPlane = 1000.0f;
    public bool IsPrimary = false;
    public bool InvertY = false;
    public Vector4 ClearColor = new(0.1f, 0.1f, 0.12f, 1.0f);

    public override string TypeName => "Camera";

    public Matrix4x4 GetProjectionMatrix(float aspectRatio)
    {
        return Matrix4x4.CreatePerspectiveFieldOfView(
            FieldOfView * MathF.PI / 180f,
            aspectRatio,
            NearPlane,
            FarPlane
        );
    }
}

// ─── Light ────────────────────────────────────────────────────────
public enum LightType
{
    Directional,
    Point,
    Spot
}

public class LightComponent : Component
{
    public LightType Type = LightType.Directional;
    public Vector3 Color = Vector3.One;
    public float Intensity = 1.0f;
    public float Range = 10.0f;
    public float SpotAngle = 30.0f;
    public bool CastShadows = true;

    public override string TypeName => "Light";
}

// ─── Script ───────────────────────────────────────────────────────
public class ScriptComponent : Component
{
    public string ScriptPath = "";
    public string ClassName = "";
    public Dictionary<string, object> Properties = new();
    public bool IsCompiled = false;

    public override string TypeName => "Script";
}

// ─── Blueprint (Visual Scripting) ─────────────────────────────────
public class BlueprintComponent : Component
{
    public string GraphName = "New Blueprint";
    public uint GraphId;
    public Dictionary<string, object> Variables = new();
    
    // Runtime graph data (serialized in Scene.json)
    public BANEngine.VisualScripting.NodeGraph Graph { get; set; }

    public override string TypeName => "Blueprint";
}

// ─── Audio Source ─────────────────────────────────────────────────
public class AudioSourceComponent : Component
{
    public string ClipPath = "";
    public float Volume = 1.0f;
    public float Pitch = 1.0f;
    public bool Loop = false;
    public bool PlayOnStart = false;
    public bool Spatial = true;
    public float MinDistance = 1.0f;
    public float MaxDistance = 50.0f;

    public override string TypeName => "Audio Source";
}

// ─── Rigidbody ────────────────────────────────────────────────────
public class RigidbodyComponent : Component
{
    public float Mass = 1.0f;
    public float Drag = 0.0f;
    public float AngularDrag = 0.05f;
    public bool UseGravity = true;
    public bool IsKinematic = false;

    public Vector3 Velocity = Vector3.Zero;
    public Vector3 AngularVelocity = Vector3.Zero;

    public override string TypeName => "Rigidbody";
}

// ─── Box Collider ─────────────────────────────────────────────────
public class BoxColliderComponent : Component
{
    public Vector3 Center = Vector3.Zero;
    public Vector3 Size = Vector3.One;
    public bool IsTrigger = false;

    public override string TypeName => "Box Collider";
}

// ─── Sphere Collider ──────────────────────────────────────────────
public class SphereColliderComponent : Component
{
    public Vector3 Center = Vector3.Zero;
    public float Radius = 0.5f;
    public bool IsTrigger = false;

    public override string TypeName => "Sphere Collider";
}

// ─── Capsule Collider ─────────────────────────────────────────────
public class CapsuleColliderComponent : Component
{
    public Vector3 Center = Vector3.Zero;
    public float Radius = 0.5f;
    public float Height = 2.0f;
    public bool IsTrigger = false;

    public override string TypeName => "Capsule Collider";
}

// ─── Player Controller ────────────────────────────────────────────
public class PlayerControllerComponent : Component
{
    public float Speed = 5.0f;
    public float JumpForce = 5.0f;
    public float LookSensitivity = 0.1f;
    
    // Internal state
    public float Pitch = 0.0f;
    public float Yaw = 0.0f;
    public bool MoveRelativeToCamera = true;

    public override string TypeName => "Player Controller";
}

// ─── Character Controller ─────────────────────────────────────────
public class CharacterControllerComponent : Component
{
    public float Height = 2.0f;
    public float Radius = 0.5f;
    public float StepOffset = 0.3f;
    public float SlopeLimit = 45.0f;

    public override string TypeName => "Character Controller";
}

// ─── Animator ─────────────────────────────────────────────────────
public class AnimationClipState
{
    public string AnimationPath  = "";
    public float  Speed          = 1.0f;
    public bool   Loop           = true;
    public bool   PlayOnStart    = false;
    public bool   ApplyPosition  = true;
    public bool   ApplyRotation  = true;
    public bool   ApplyScale     = true;

    // Runtime state
    public bool   Playing        = false;
    public float  Time           = 0.0f;
    public string LoadedPath     = "";
}

public class AnimatorComponent : Component
{
    // Legacy single-clip fields kept for backwards-compatibility and Inspector display
    public string AnimationPath = "";
    public float  Speed         = 1.0f;
    public bool   Loop          = true;
    public bool   PlayOnStart   = true;
    public bool   ApplyPosition = true;
    public bool   ApplyRotation = true;
    public bool   ApplyScale    = true;

    // Runtime state for the primary (legacy) clip
    public bool   Playing       = false;
    public float  Time          = 0.0f;
    public string LoadedPath    = "";

    // ── Multi-clip support ───────────────────────────────────────
    // Additional clips that run alongside the primary clip.
    // Each clip has independent playback state.
    public List<AnimationClipState> ExtraClips { get; set; } = new();

    /// <summary>Add and optionally start an extra animation clip on this animator.</summary>
    public AnimationClipState AddClip(string path, bool loop = true, float speed = 1f,
                                      bool applyPos = true, bool applyRot = true, bool applyScale = true)
    {
        var state = new AnimationClipState
        {
            AnimationPath = path,
            Loop          = loop,
            Speed         = speed,
            ApplyPosition = applyPos,
            ApplyRotation = applyRot,
            ApplyScale    = applyScale,
            Playing       = true,
            Time          = 0f
        };
        ExtraClips.Add(state);
        return state;
    }

    public override string TypeName => "Animator";
}

// ─── Nav Agent ────────────────────────────────────────────────────
public class NavAgentComponent : Component
{
    public float MoveSpeed = 3.5f;
    public float AngularSpeed = 360f;
    public float StoppingDistance = 0.2f;
    public bool AutoBraking = true;
    public bool AutoRotate = true;
    public bool HasDestination = false;
    public Vector3 Destination = Vector3.Zero;

    public override string TypeName => "Nav Agent";
}

// ─── Particle Emitter ─────────────────────────────────────────────
public class ParticleEmitterComponent : Component
{
    public int MaxParticles = 256;
    public float EmissionRate = 32f;
    public float Lifetime = 1.0f;
    public float StartSpeed = 2.0f;
    public float StartSize = 0.2f;
    public bool Loop = true;
    public bool Playing = true;

    // Runtime-only counters
    public int AliveParticles = 0;
    public float EmissionAccumulator = 0f;

    public override string TypeName => "Particle Emitter";
}

// ─── Trail Renderer ───────────────────────────────────────────────
public class TrailRendererComponent : Component
{
    public float Width = 0.1f;
    public float Time = 1.0f;
    public Vector4 Color = Vector4.One;
    
    // Runtime-only stats
    public bool HasLastPoint = false;
    public Vector3 LastPoint = Vector3.Zero;
    public float CurrentLength = 0f;

    public override string TypeName => "Trail Renderer";
}

// ─── Health ───────────────────────────────────────────────────────
public class HealthComponent : Component
{
    public float MaxHealth = 100f;
    public float CurrentHealth = 100f;
    public bool Invincible = false;

    public override string TypeName => "Health";
}

// ─── Interactable ─────────────────────────────────────────────────
public class InteractableComponent : Component
{
    public string Prompt = "Press E";
    public string InteractionKey = "E";
    public bool IsEnabled = true;

    public override string TypeName => "Interactable";
}
