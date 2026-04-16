using System.Numerics;
using System.Text.Json;
using BANEngine.Core;
using Silk.NET.Input;
using System.Linq;

namespace BANEngine.Scene;

public class GameScene
{
    public string Name { get; set; } = "Untitled Scene";
    public string FilePath { get; set; } = "";

    private readonly Dictionary<uint, Entity> _entities = new();
    private readonly Dictionary<string, TransformAnimationClip> _animationCache = new();
    public Entity SelectedEntity { get; set; }
    private readonly HashSet<Key> _previousKeys = new();

    // ── Entity Management ─────────────────────────────────────────
    public Entity CreateEntity(string name = "Entity")
    {
        var entity = new Entity(name);
        _entities[entity.ID] = entity;
        Logger.Info($"Created entity: {name} (ID: {entity.ID})");
        return entity;
    }

    public Entity CreatePrimitive(string name, PrimitiveType type)
    {
        var entity = CreateEntity(name);
        var mr = entity.AddComponent<MeshRendererComponent>();
        mr.MeshType = type;
        return entity;
    }

    public Entity CreateCamera(string name = "Camera")
    {
        var entity = CreateEntity(name);
        entity.AddComponent<CameraComponent>();
        return entity;
    }

    public Entity CreateLight(string name = "Light", LightType type = LightType.Directional)
    {
        var entity = CreateEntity(name);
        var light = entity.AddComponent<LightComponent>();
        light.Type = type;

        if (type == LightType.Directional)
        {
            entity.Transform.Rotation = new Vector3(50, -30, 0);
        }

        return entity;
    }

    public void DestroyEntity(uint id)
    {
        if (!_entities.TryGetValue(id, out var entity)) return;

        // Destroy children first
        foreach (var child in entity.Children.ToList())
            DestroyEntity(child.ID);

        // Remove from parent
        entity.Parent?.Children.Remove(entity);

        // Remove from scene
        _entities.Remove(id);

        if (SelectedEntity?.ID == id)
            SelectedEntity = null;

        Logger.Info($"Destroyed entity: {entity.Name} (ID: {id})");
    }

    public Entity GetEntity(uint id)
    {
        _entities.TryGetValue(id, out var entity);
        return entity;
    }

    public IReadOnlyCollection<Entity> GetAllEntities() => _entities.Values;

    /// <summary>Remove a cached animation clip so it is reloaded from disk on next play.</summary>
    public void InvalidateAnimationCache(string path) => _animationCache.Remove(path);

    public List<Entity> GetRootEntities()
    {
        return _entities.Values.Where(e => e.Parent == null).ToList();
    }

    // ── Query by Component ────────────────────────────────────────
    public IEnumerable<Entity> GetEntitiesWithComponent<T>() where T : Component
    {
        return _entities.Values.Where(e => e.HasComponent<T>());
    }

    // ── Scene Operations ──────────────────────────────────────────
    public void Clear()
    {
        _entities.Clear();
        SelectedEntity = null;
        Logger.Info("Scene cleared");
    }

    public void CreateDefaultScene()
    {
        Clear();
        Name = "Default Scene";

        // Create directional light
        var light = CreateLight("Directional Light", LightType.Directional);
        light.Transform.Position = new Vector3(0, 10, 0);
        light.Transform.Rotation = new Vector3(50, -30, 0);

        // Create camera
        var cam = CreateCamera("Main Camera");
        cam.Transform.Position = new Vector3(0, 5, -10);
        cam.Transform.Rotation = new Vector3(20, 0, 0);
        cam.GetComponent<CameraComponent>().IsPrimary = true;

        // Create a cube
        var cube = CreatePrimitive("Cube", PrimitiveType.Cube);
        cube.Transform.Position = new Vector3(0, 0.5f, 0);

        // Create ground plane
        var plane = CreatePrimitive("Ground", PrimitiveType.Plane);
        plane.Transform.Scale = new Vector3(10, 1, 10);
        plane.GetComponent<MeshRendererComponent>().Color = new Vector4(1.0f, 1.0f, 1.0f, 1.0f);

        Logger.Success("Default scene created");
    }

    // ── Gameplay & Physics ─────────────────────────────────────────
    public void UpdateGameplay(float deltaTime)
    {
        var input = Engine.Instance.Input;
        var kb = input.Keyboards[0];
        var mouse = input.Mice[0];

        // 1. Process Player Controllers
        foreach (var entity in GetEntitiesWithComponent<PlayerControllerComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var pc = entity.GetComponent<PlayerControllerComponent>();
            var t = entity.Transform;

            float speed = pc.Speed * deltaTime;
            if (kb.IsKeyPressed(Key.ShiftLeft)) speed *= 2f;

            Vector3 fwd, right;

            // Always derive movement axes from pc.Yaw so WASD follows the look direction.
            float yawRad = pc.Yaw * MathF.PI / 180f;
            fwd   = new Vector3(MathF.Sin(yawRad), 0, -MathF.Cos(yawRad));
            right = new Vector3(MathF.Cos(yawRad), 0,  MathF.Sin(yawRad));

            if (pc.MoveRelativeToCamera)
            {
                // Find primary camera and use its yaw if it's not the player itself
                var primaryCam = GetEntitiesWithComponent<CameraComponent>().FirstOrDefault(e => e.GetComponent<CameraComponent>().IsPrimary);
                if (primaryCam != null && primaryCam != entity)
                {
                    var camYawRad = primaryCam.Transform.Rotation.Y * MathF.PI / 180f;
                    fwd   = new Vector3(MathF.Sin(camYawRad), 0, -MathF.Cos(camYawRad));
                    right = new Vector3(MathF.Cos(camYawRad), 0,  MathF.Sin(camYawRad));
                }
            }

            if (kb.IsKeyPressed(Key.W)) t.Position += fwd * speed;
            if (kb.IsKeyPressed(Key.S)) t.Position -= fwd * speed;
            if (kb.IsKeyPressed(Key.A)) t.Position -= right * speed;
            if (kb.IsKeyPressed(Key.D)) t.Position += right * speed;

            // Simple jump if Rigidbody present
            if (kb.IsKeyPressed(Key.Space) && entity.HasComponent<RigidbodyComponent>())
            {
                var rb = entity.GetComponent<RigidbodyComponent>();
                // Use collider extents for grounded check so it fires at the right height
                float jumpBottomY = ComputeBottomY(entity, t);
                if (jumpBottomY <= 0.05f)
                {
                    rb.Velocity.Y = pc.JumpForce;
                }
            }

            // Mouse Look
            if (mouse.Cursor.CursorMode == CursorMode.Raw) // Only look if locked
            {
                var windowSize = Engine.Instance.MainWindow.Size;
                var center = new Vector2(windowSize.X / 2f, windowSize.Y / 2f);
                var delta = mouse.Position - center; 
                
                pc.Yaw += delta.X * pc.LookSensitivity;

                // Check InvertY on the first CameraComponent child or on the entity itself
                bool invertY = false;
                if (entity.HasComponent<CameraComponent>())
                    invertY = entity.GetComponent<CameraComponent>().InvertY;

                // Mouse Y: moving up = negative delta.Y → pitch must decrease to look up
                // (Forward.Y = -sin(pitch), so smaller pitch = more positive Y = looks up).
                // Non-inverted: +delta.Y. Inverted: -delta.Y.
                float pitchDir = invertY ? -1f : 1f;
                pc.Pitch += pitchDir * delta.Y * pc.LookSensitivity;
                pc.Pitch = Math.Clamp(pc.Pitch, -89f, 89f);

                t.Rotation = new Vector3(pc.Pitch, pc.Yaw, 0);

                // Re-center mouse
                mouse.Position = center;
            }
        }

        // 2. Physics / Rigidbodies
        var allEntities = GetAllEntities().Where(e => e.Active).ToList();

        foreach (var entity in GetEntitiesWithComponent<RigidbodyComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var rb = entity.GetComponent<RigidbodyComponent>();
            var t = entity.Transform;

            if (rb.IsKinematic) continue;

            if (rb.UseGravity)
                rb.Velocity += new Vector3(0, -9.81f, 0) * deltaTime;

            if (rb.Drag > 0)
                rb.Velocity -= rb.Velocity * rb.Drag * deltaTime;

            t.Position += rb.Velocity * deltaTime;

            // Collider-aware floor stop: prevents entities from sinking through Y=0
            float bottomY = ComputeBottomY(entity, t);
            if (bottomY < 0)
            {
                t.Position = new Vector3(t.Position.X, t.Position.Y - bottomY, t.Position.Z);
                rb.Velocity.Y = 0;
            }

            // Entity-vs-Entity collision resolution
            foreach (var other in allEntities)
            {
                if (other == entity) continue;
                if (!HasAnyCollider(other)) continue;

                if (TryGetCollisionPenetration(entity, other, out Vector3 normal, out float depth))
                {
                    t.Position += normal * depth;
                    float velAlongNormal = Vector3.Dot(rb.Velocity, normal);
                    if (velAlongNormal < 0)
                        rb.Velocity -= normal * velAlongNormal;
                }
            }
        }

        // 2b. Kinematic / blueprint-moved entities vs static colliders
        foreach (var entity in allEntities)
        {
            if (!HasAnyCollider(entity)) continue;
            if (entity.HasComponent<RigidbodyComponent>() &&
                !entity.GetComponent<RigidbodyComponent>().IsKinematic) continue;

            foreach (var other in allEntities)
            {
                if (other == entity) continue;
                if (!HasAnyCollider(other)) continue;
                bool otherIsDynamic = other.HasComponent<RigidbodyComponent>() &&
                                      !other.GetComponent<RigidbodyComponent>().IsKinematic;
                if (otherIsDynamic) continue;

                if (TryGetCollisionPenetration(entity, other, out Vector3 normal, out float depth))
                {
                    entity.Transform.Position += normal * depth;
                }
            }
        }

        // 3. Nav Agents
        foreach (var entity in GetEntitiesWithComponent<NavAgentComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var nav = entity.GetComponent<NavAgentComponent>();
            if (!nav.HasDestination) continue;

            var t = entity.Transform;
            var toTarget = nav.Destination - t.Position;
            float dist = toTarget.Length();
            if (dist <= nav.StoppingDistance)
                continue;

            var dir = Vector3.Normalize(toTarget);
            float move = nav.MoveSpeed * deltaTime;
            if (nav.AutoBraking)
            {
                float brakingRange = MathF.Max(nav.StoppingDistance * 4f, 0.0001f);
                move *= Math.Clamp(dist / brakingRange, 0.2f, 1.0f);
            }

            t.Position += dir * move;

            if (nav.AutoRotate)
            {
                float targetYaw = MathF.Atan2(-dir.X, -dir.Z) * 180f / MathF.PI;
                float deltaYaw = NormalizeAngle(targetYaw - t.Rotation.Y);
                float maxYawStep = nav.AngularSpeed * deltaTime;
                float yawStep = Math.Clamp(deltaYaw, -maxYawStep, maxYawStep);
                t.Rotation = new Vector3(t.Rotation.X, t.Rotation.Y + yawStep, t.Rotation.Z);
            }
        }

        // 3b. Blueprints
        UpdateBlueprints(deltaTime);

        // 4. Animator
        foreach (var entity in GetEntitiesWithComponent<AnimatorComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var anim = entity.GetComponent<AnimatorComponent>();

            // ── Primary clip ─────────────────────────────────────
            if (!string.IsNullOrWhiteSpace(anim.AnimationPath))
            {
                if (anim.PlayOnStart && !anim.Playing) anim.Playing = true;
                if (anim.Playing)
                {
                    var clip = GetOrLoadAnimationClip(anim.AnimationPath);
                    if (clip == null)
                    {
                        Logger.Warn($"Animator on '{entity.Name}' failed to load clip: {anim.AnimationPath}");
                        anim.Playing = false;
                    }
                    else if (clip.Keyframes.Count == 0)
                    {
                        Logger.Warn($"Animation clip '{anim.AnimationPath}' has no keyframes!");
                        anim.Playing = false;
                    }
                    else
                    {
                        anim.Time += MathF.Max(0f, anim.Speed) * deltaTime;
                        if (clip.Duration <= 0f) clip.Duration = clip.Keyframes.Max(k => k.Time);
                        if (clip.Duration <= 0f) clip.Duration = 0.0001f;

                        if (anim.Loop)
                            anim.Time %= clip.Duration;
                        else if (anim.Time > clip.Duration)
                        {
                            anim.Time = clip.Duration;
                            anim.Playing = false;
                        }

                        var sample = SampleAnimation(clip, anim.Time);
                        var t = entity.Transform;
                        // Always write local-space values — WorldMatrix handles parent offset
                        if (anim.ApplyPosition) t.Position = sample.Position;
                        if (anim.ApplyRotation) t.Rotation = sample.Rotation;
                        if (anim.ApplyScale)    t.Scale    = sample.Scale;
                    }
                }
            }

            // ── Extra clips (multi-anim support) ─────────────────
            foreach (var state in anim.ExtraClips)
            {
                if (string.IsNullOrWhiteSpace(state.AnimationPath)) continue;
                if (state.PlayOnStart && !state.Playing) state.Playing = true;
                if (!state.Playing) continue;

                var clip = GetOrLoadAnimationClip(state.AnimationPath);
                if (clip == null || clip.Keyframes.Count == 0) { state.Playing = false; continue; }

                state.Time += MathF.Max(0f, state.Speed) * deltaTime;
                if (clip.Duration <= 0f) clip.Duration = clip.Keyframes.Max(k => k.Time);
                if (clip.Duration <= 0f) clip.Duration = 0.0001f;

                if (state.Loop)
                    state.Time %= clip.Duration;
                else if (state.Time > clip.Duration)
                {
                    state.Time = clip.Duration;
                    state.Playing = false;
                }

                var s = SampleAnimation(clip, state.Time);
                var tr = entity.Transform;
                if (state.ApplyPosition) tr.Position = s.Position;
                if (state.ApplyRotation) tr.Rotation = s.Rotation;
                if (state.ApplyScale)    tr.Scale    = s.Scale;
            }
        }

        // 5. Particle Emitter simulation (logic only)
        foreach (var entity in GetEntitiesWithComponent<ParticleEmitterComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var pe = entity.GetComponent<ParticleEmitterComponent>();
            if (!pe.Playing) continue;

            pe.EmissionAccumulator += MathF.Max(0f, pe.EmissionRate) * deltaTime;
            int spawnCount = (int)pe.EmissionAccumulator;
            if (spawnCount > 0)
                pe.EmissionAccumulator -= spawnCount;

            pe.AliveParticles = Math.Min(pe.MaxParticles, pe.AliveParticles + spawnCount);

            if (pe.Lifetime > 0.0001f && pe.AliveParticles > 0)
            {
                int decay = (int)MathF.Ceiling((pe.AliveParticles / pe.Lifetime) * deltaTime);
                pe.AliveParticles = Math.Max(0, pe.AliveParticles - decay);
            }
        }

        // 6. Trail Renderer simulation (logic only)
        foreach (var entity in GetEntitiesWithComponent<TrailRendererComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var tr = entity.GetComponent<TrailRendererComponent>();
            var p = entity.Transform.Position;

            if (!tr.HasLastPoint)
            {
                tr.LastPoint = p;
                tr.HasLastPoint = true;
                continue;
            }

            float segment = Vector3.Distance(tr.LastPoint, p);
            tr.LastPoint = p;

            if (tr.Time > 0.0001f)
            {
                float decay = tr.CurrentLength * (deltaTime / tr.Time);
                tr.CurrentLength = Math.Max(0f, tr.CurrentLength - decay);
            }
            tr.CurrentLength += segment;
        }

        // 7. Health clamp
        foreach (var entity in GetEntitiesWithComponent<HealthComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var h = entity.GetComponent<HealthComponent>();
            if (h.MaxHealth < 1f) h.MaxHealth = 1f;
            h.CurrentHealth = Math.Clamp(h.CurrentHealth, 0f, h.MaxHealth);
        }
    }

    /// <summary>Returns the world-space Y of the lowest point of the entity's collider (or its pivot if none).</summary>
    private static float ComputeBottomY(Entity entity, TransformComponent t)
    {
        if (entity.HasComponent<BoxColliderComponent>())
        {
            var bc = entity.GetComponent<BoxColliderComponent>();
            float halfH = bc.Size.Y * t.Scale.Y * 0.5f;
            return t.Position.Y + bc.Center.Y - halfH;
        }
        if (entity.HasComponent<SphereColliderComponent>())
        {
            var sc = entity.GetComponent<SphereColliderComponent>();
            float r = sc.Radius * Math.Max(t.Scale.X, Math.Max(t.Scale.Y, t.Scale.Z));
            return t.Position.Y + sc.Center.Y - r;
        }
        if (entity.HasComponent<CapsuleColliderComponent>())
        {
            var cc = entity.GetComponent<CapsuleColliderComponent>();
            float scaledH = cc.Height * t.Scale.Y;
            float scaledR = cc.Radius * Math.Max(t.Scale.X, Math.Max(t.Scale.Y, t.Scale.Z));
            return t.Position.Y + cc.Center.Y - (scaledH * 0.5f + scaledR);
        }
        return t.Position.Y;
    }

    private static bool HasAnyCollider(Entity e)
    {
        return e.HasComponent<BoxColliderComponent>() ||
               e.HasComponent<SphereColliderComponent>() ||
               e.HasComponent<CapsuleColliderComponent>();
    }

    /// <summary>
    /// Returns true if two entities overlap, outputs the separation normal (pointing from other -> entity)
    /// and the penetration depth needed to resolve the overlap.
    /// Supports Box-Box, Sphere-Sphere, Box-Sphere.
    /// </summary>
    private static bool TryGetCollisionPenetration(Entity a, Entity b, out Vector3 normal, out float depth)
    {
        normal = Vector3.UnitY;
        depth  = 0f;

        // Get AABB for box, sphere bounds for sphere
        bool aIsBox    = a.HasComponent<BoxColliderComponent>();
        bool aIsSphere = a.HasComponent<SphereColliderComponent>();
        bool bIsBox    = b.HasComponent<BoxColliderComponent>();
        bool bIsSphere = b.HasComponent<SphereColliderComponent>();

        // ── Box vs Box ──
        if (aIsBox && bIsBox)
        {
            var bcA = a.GetComponent<BoxColliderComponent>();
            var bcB = b.GetComponent<BoxColliderComponent>();

            Vector3 centerA = a.Transform.Position + bcA.Center;
            Vector3 centerB = b.Transform.Position + bcB.Center;
            Vector3 halfA   = bcA.Size * a.Transform.Scale * 0.5f;
            Vector3 halfB   = bcB.Size * b.Transform.Scale * 0.5f;

            Vector3 diff = centerA - centerB;
            Vector3 overlap = halfA + halfB - new Vector3(MathF.Abs(diff.X), MathF.Abs(diff.Y), MathF.Abs(diff.Z));

            if (overlap.X <= 0 || overlap.Y <= 0 || overlap.Z <= 0) return false;

            // Pick the axis with smallest overlap
            if (overlap.X < overlap.Y && overlap.X < overlap.Z)
            {
                depth  = overlap.X;
                normal = new Vector3(MathF.Sign(diff.X), 0, 0);
            }
            else if (overlap.Y < overlap.Z)
            {
                depth  = overlap.Y;
                normal = new Vector3(0, MathF.Sign(diff.Y), 0);
            }
            else
            {
                depth  = overlap.Z;
                normal = new Vector3(0, 0, MathF.Sign(diff.Z));
            }
            return true;
        }

        // ── Sphere vs Sphere ──
        if (aIsSphere && bIsSphere)
        {
            var scA = a.GetComponent<SphereColliderComponent>();
            var scB = b.GetComponent<SphereColliderComponent>();

            float rA     = scA.Radius * MathF.Max(a.Transform.Scale.X, MathF.Max(a.Transform.Scale.Y, a.Transform.Scale.Z));
            float rB     = scB.Radius * MathF.Max(b.Transform.Scale.X, MathF.Max(b.Transform.Scale.Y, b.Transform.Scale.Z));
            Vector3 diff = (a.Transform.Position + scA.Center) - (b.Transform.Position + scB.Center);
            float dist   = diff.Length();
            float sum    = rA + rB;

            if (dist >= sum || dist < 0.0001f) return false;

            depth  = sum - dist;
            normal = Vector3.Normalize(diff);
            return true;
        }

        // ── Box vs Sphere (or Sphere vs Box) ──
        Entity boxEntity    = aIsBox    ? a : (bIsBox    ? b : null);
        Entity sphereEntity = aIsSphere ? a : (bIsSphere ? b : null);

        if (boxEntity != null && sphereEntity != null)
        {
            var bc = boxEntity.GetComponent<BoxColliderComponent>();
            var sc = sphereEntity.GetComponent<SphereColliderComponent>();

            Vector3 boxCenter  = boxEntity.Transform.Position + bc.Center;
            Vector3 halfBox    = bc.Size * boxEntity.Transform.Scale * 0.5f;
            Vector3 sphCenter  = sphereEntity.Transform.Position + sc.Center;
            float   radius     = sc.Radius * MathF.Max(sphereEntity.Transform.Scale.X,
                                     MathF.Max(sphereEntity.Transform.Scale.Y, sphereEntity.Transform.Scale.Z));

            // Closest point on box to sphere center
            Vector3 closest = Vector3.Clamp(sphCenter, boxCenter - halfBox, boxCenter + halfBox);
            Vector3 diff    = sphCenter - closest;
            float   dist    = diff.Length();

            if (dist >= radius || dist < 0.0001f) return false;

            depth  = radius - dist;
            normal = Vector3.Normalize(diff);

            // Normal must point from b toward a
            if (a == boxEntity) normal = -normal;
            return true;
        }

        return false;
    }

    private static float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private TransformAnimationClip GetOrLoadAnimationClip(string path)
    {
        if (_animationCache.TryGetValue(path, out var cached))
            return cached;

        if (!File.Exists(path))
            return null;

        try
        {
            var text = File.ReadAllText(path);
            var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var clip = new TransformAnimationClip();

            if (root.TryGetProperty("duration", out var dProp))
                clip.Duration = dProp.GetSingle();

            if (root.TryGetProperty("keyframes", out var kfProp))
            {
                foreach (var kf in kfProp.EnumerateArray())
                {
                    var frame = new TransformKeyframe
                    {
                        Time = kf.TryGetProperty("time", out var tProp) ? tProp.GetSingle() : 0f,
                        Position = kf.TryGetProperty("position", out var pProp) ? ReadVec3(pProp) : Vector3.Zero,
                        Rotation = kf.TryGetProperty("rotation", out var rProp) ? ReadVec3(rProp) : Vector3.Zero,
                        Scale = kf.TryGetProperty("scale", out var sProp) ? ReadVec3(sProp) : Vector3.One
                    };
                    clip.Keyframes.Add(frame);
                }
            }

            clip.Keyframes = clip.Keyframes.OrderBy(k => k.Time).ToList();
            if (clip.Duration <= 0f && clip.Keyframes.Count > 0)
                clip.Duration = clip.Keyframes[^1].Time;

            _animationCache[path] = clip;
            return clip;
        }
        catch (Exception ex)
        {
            Logger.Error($"Animation load failed '{path}': {ex.Message}");
            return null;
        }
    }

    private static Vector3 ReadVec3(JsonElement arr)
    {
        var v = arr.EnumerateArray().ToList();
        if (v.Count < 3) return Vector3.Zero;
        return new Vector3(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());
    }

    private static TransformKeyframe SampleAnimation(TransformAnimationClip clip, float time)
    {
        if (clip.Keyframes.Count == 1) return clip.Keyframes[0];
        if (time <= clip.Keyframes[0].Time) return clip.Keyframes[0];
        if (time >= clip.Keyframes[^1].Time) return clip.Keyframes[^1];

        for (int i = 0; i < clip.Keyframes.Count - 1; i++)
        {
            var a = clip.Keyframes[i];
            var b = clip.Keyframes[i + 1];
            if (time < a.Time || time > b.Time) continue;
            float span = MathF.Max(0.0001f, b.Time - a.Time);
            float t = Math.Clamp((time - a.Time) / span, 0f, 1f);
            return new TransformKeyframe
            {
                Time = time,
                Position = Vector3.Lerp(a.Position, b.Position, t),
                Rotation = Vector3.Lerp(a.Rotation, b.Rotation, t),
                Scale = Vector3.Lerp(a.Scale, b.Scale, t),
            };
        }

        return clip.Keyframes[^1];
    }

    // ── Serialization ─────────────────────────────────────────────
    public string Serialize()
    {
        var data = new Dictionary<string, object>
        {
            ["name"] = Name,
            ["entities"] = _entities.Values.Select(e => SerializeEntity(e)).ToList()
        };
        return JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
    }

    private Dictionary<string, object> SerializeEntity(Entity entity)
    {
        var data = new Dictionary<string, object>
        {
            ["id"] = entity.ID,
            ["name"] = entity.Name,
            ["active"] = entity.Active,
            ["parentId"] = entity.Parent?.ID ?? 0,
            ["transform"] = new Dictionary<string, object>
            {
                ["position"] = new[] { entity.Transform.Position.X, entity.Transform.Position.Y, entity.Transform.Position.Z },
                ["rotation"] = new[] { entity.Transform.Rotation.X, entity.Transform.Rotation.Y, entity.Transform.Rotation.Z },
                ["scale"] = new[] { entity.Transform.Scale.X, entity.Transform.Scale.Y, entity.Transform.Scale.Z }
            },
            ["components"] = entity.GetAllComponents()
                .Where(c => c is not TransformComponent)
                .Select(c => SerializeComponent(c))
                .ToList()
        };
        return data;
    }

    private Dictionary<string, object> SerializeComponent(Component comp)
    {
        var data = new Dictionary<string, object> { ["type"] = comp.TypeName };

        switch (comp)
        {
            case MeshRendererComponent mr:
                data["meshType"] = mr.MeshType.ToString();
                data["meshId"] = mr.MeshId;
                data["color"] = new[] { mr.Color.X, mr.Color.Y, mr.Color.Z, mr.Color.W };
                data["castShadows"] = mr.CastShadows;
                data["receiveShadows"] = mr.ReceiveShadows;
                break;
            case CameraComponent cam:
                data["fov"] = cam.FieldOfView;
                data["near"] = cam.NearPlane;
                data["far"] = cam.FarPlane;
                data["isPrimary"] = cam.IsPrimary;
                data["invertY"] = cam.InvertY;
                data["clearColor"] = new[] { cam.ClearColor.X, cam.ClearColor.Y, cam.ClearColor.Z, cam.ClearColor.W };
                break;
            case LightComponent light:
                data["lightType"] = light.Type.ToString();
                data["color"] = new[] { light.Color.X, light.Color.Y, light.Color.Z };
                data["intensity"] = light.Intensity;
                data["range"] = light.Range;
                data["spotAngle"] = light.SpotAngle;
                data["castShadows"] = light.CastShadows;
                break;
            case ScriptComponent script:
                data["scriptPath"] = script.ScriptPath;
                data["className"] = script.ClassName;
                data["properties"] = script.Properties;
                break;
            case SpriteRendererComponent sr:
                data["spritePath"] = sr.SpritePath;
                data["color"] = new[] { sr.Color.X, sr.Color.Y, sr.Color.Z, sr.Color.W };
                data["flipX"] = sr.FlipX;
                data["flipY"] = sr.FlipY;
                break;
            case AudioSourceComponent audio:
                data["clipPath"] = audio.ClipPath;
                data["volume"] = audio.Volume;
                data["pitch"] = audio.Pitch;
                data["loop"] = audio.Loop;
                data["playOnStart"] = audio.PlayOnStart;
                data["spatial"] = audio.Spatial;
                data["minDistance"] = audio.MinDistance;
                data["maxDistance"] = audio.MaxDistance;
                break;
            case RigidbodyComponent rb:
                data["mass"] = rb.Mass;
                data["drag"] = rb.Drag;
                data["angularDrag"] = rb.AngularDrag;
                data["useGravity"] = rb.UseGravity;
                data["isKinematic"] = rb.IsKinematic;
                break;
            case BoxColliderComponent bc:
                data["center"] = new[] { bc.Center.X, bc.Center.Y, bc.Center.Z };
                data["size"] = new[] { bc.Size.X, bc.Size.Y, bc.Size.Z };
                data["isTrigger"] = bc.IsTrigger;
                break;
            case SphereColliderComponent sc:
                data["center"] = new[] { sc.Center.X, sc.Center.Y, sc.Center.Z };
                data["radius"] = sc.Radius;
                data["isTrigger"] = sc.IsTrigger;
                break;
            case CapsuleColliderComponent cc:
                data["center"] = new[] { cc.Center.X, cc.Center.Y, cc.Center.Z };
                data["radius"] = cc.Radius;
                data["height"] = cc.Height;
                data["isTrigger"] = cc.IsTrigger;
                break;
            case PlayerControllerComponent pc:
                data["speed"] = pc.Speed;
                data["jumpForce"] = pc.JumpForce;
                data["lookSensitivity"] = pc.LookSensitivity;
                data["moveRelativeToCamera"] = pc.MoveRelativeToCamera;
                break;
            case CharacterControllerComponent ch:
                data["height"] = ch.Height;
                data["radius"] = ch.Radius;
                data["stepOffset"] = ch.StepOffset;
                data["slopeLimit"] = ch.SlopeLimit;
                break;
            case AnimatorComponent anim:
                data["animationPath"] = anim.AnimationPath;
                data["speed"] = anim.Speed;
                data["loop"] = anim.Loop;
                data["playOnStart"] = anim.PlayOnStart;
                data["applyPosition"] = anim.ApplyPosition;
                data["applyRotation"] = anim.ApplyRotation;
                data["applyScale"] = anim.ApplyScale;
                break;
            case NavAgentComponent nav:
                data["moveSpeed"] = nav.MoveSpeed;
                data["angularSpeed"] = nav.AngularSpeed;
                data["stoppingDistance"] = nav.StoppingDistance;
                data["autoBraking"] = nav.AutoBraking;
                data["autoRotate"] = nav.AutoRotate;
                data["hasDestination"] = nav.HasDestination;
                data["destination"] = new[] { nav.Destination.X, nav.Destination.Y, nav.Destination.Z };
                break;
            case ParticleEmitterComponent pe:
                data["maxParticles"] = pe.MaxParticles;
                data["emissionRate"] = pe.EmissionRate;
                data["lifetime"] = pe.Lifetime;
                data["startSpeed"] = pe.StartSpeed;
                data["startSize"] = pe.StartSize;
                data["loop"] = pe.Loop;
                break;
            case TrailRendererComponent tr:
                data["width"] = tr.Width;
                data["time"] = tr.Time;
                data["color"] = new[] { tr.Color.X, tr.Color.Y, tr.Color.Z, tr.Color.W };
                break;
            case HealthComponent h:
                data["maxHealth"] = h.MaxHealth;
                data["currentHealth"] = h.CurrentHealth;
                data["invincible"] = h.Invincible;
                break;
            case InteractableComponent i:
                data["prompt"] = i.Prompt;
                data["interactionKey"] = i.InteractionKey;
                data["enabled"] = i.IsEnabled;
                break;
            case BlueprintComponent bp:
                data["graphName"] = bp.GraphName;
                data["graphId"] = bp.GraphId;
                // Save graph data if it's currently loaded in the editor or cached
                // For now, let's assume the NodeEditorPanel handles the global graph cache
                // But since we are serializing the SCENE, we should probably have access to the graph.
                // A better way is to store the graph inside the BlueprintComponent itself at runtime.
                if (bp.Graph != null)
                {
                    data["graphData"] = bp.Graph.Serialize();
                }
                break;
        }

        return data;
    }

    public void SaveToFile(string path)
    {
        var json = Serialize();
        File.WriteAllText(path, json);
        FilePath = path;
        Logger.Success($"Scene saved: {path}");
    }

    public void ExecuteStarts()
    {
        // Pass 1: Register all custom event listeners across all blueprints
        foreach (var entity in GetEntitiesWithComponent<BlueprintComponent>())
        {
            var bp = entity.GetComponent<BlueprintComponent>();
            if (!entity.ActiveInHierarchy || bp.Graph == null) continue;
            
            bp.Graph.Context = entity;
            bp.Graph.SceneRef = this;
            
            foreach (var node in bp.Graph.Nodes.OfType<BANEngine.VisualScripting.OnCustomEventNode>())
                node.Execute(bp.Graph);
        }

        // Pass 2: Execute On Start logic
        foreach (var entity in GetEntitiesWithComponent<BlueprintComponent>())
        {
            var bp = entity.GetComponent<BlueprintComponent>();
            if (!entity.ActiveInHierarchy || bp.Graph == null) continue;
            
            var startNodes = bp.Graph.Nodes.OfType<BANEngine.VisualScripting.OnStartNode>().ToList();
            foreach (var node in startNodes)
                bp.Graph.ExecuteFrom(node);
        }
    }

    public void UpdateBlueprints(float deltaTime)
    {
        var input = Engine.Instance.Input;
        if (input == null || input.Keyboards.Count == 0) return;
        var kb = input.Keyboards[0];

        var currentKeys = new HashSet<Key>();
        foreach (var key in Enum.GetValues<Key>())
        {
            if (key != Key.Unknown && kb.IsKeyPressed(key))
                currentKeys.Add(key);
        }

        foreach (var entity in GetEntitiesWithComponent<BlueprintComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var bp = entity.GetComponent<BlueprintComponent>();
            if (bp.Graph == null) continue;

            bp.Graph.Context = entity;
            bp.Graph.SceneRef = this;

            // Updates
            foreach (var node in bp.Graph.Nodes.OfType<BANEngine.VisualScripting.OnUpdateNode>())
                bp.Graph.ExecuteFrom(node);

            // Key Press
            foreach (var node in bp.Graph.Nodes.OfType<BANEngine.VisualScripting.OnKeyPressNode>())
            {
                string kName = bp.Graph.GetInputValue<string>(node.Inputs[0].Id, "W");
                if (Enum.TryParse<Key>(kName, true, out var k) && currentKeys.Contains(k))
                    bp.Graph.ExecuteFrom(node);
            }

            // Key Release
            foreach (var node in bp.Graph.Nodes.OfType<BANEngine.VisualScripting.OnKeyReleaseNode>())
            {
                string kName = bp.Graph.GetInputValue<string>(node.Inputs[0].Id, "W");
                if (Enum.TryParse<Key>(kName, true, out var k) && _previousKeys.Contains(k) && !currentKeys.Contains(k))
                    bp.Graph.ExecuteFrom(node);
            }
            
            // Interaction nodes (Look + Key)
            foreach (var node in bp.Graph.Nodes.OfType<BANEngine.VisualScripting.OnLookAndKeyPressNode>())
            {
                string kName = bp.Graph.GetInputValue<string>(node.Inputs[0].Id, "E");
                if (Enum.TryParse<Key>(kName, true, out var k) && currentKeys.Contains(k))
                {
                    float dist = bp.Graph.GetInputValue<float>(node.Inputs[1].Id, 5f);
                    if (BANEngine.VisualScripting.NodeGameplayUtils.TryGetLookTarget(bp.Graph, dist, out var target))
                    {
                        bp.Graph.SetOutputValue(node.Outputs[1].Id, target);
                        bp.Graph.SetOutputValue(node.Outputs[2].Id, (int)target.ID);
                        bp.Graph.ExecuteFrom(node);
                    }
                }
            }
        }

        _previousKeys.Clear();
        foreach (var k in currentKeys) _previousKeys.Add(k);
    }

    public static GameScene LoadFromJson(string json)
    {
        var scene = new GameScene();
        try
        {
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("name", out var nameProp))
                scene.Name = nameProp.GetString() ?? "Untitled Scene";

            if (root.TryGetProperty("entities", out var entitiesProp))
            {
                var idMap = new Dictionary<uint, Entity>();
                var parentMap = new Dictionary<uint, uint>();

                foreach (var entObj in entitiesProp.EnumerateArray())
                {
                    uint id = entObj.GetProperty("id").GetUInt32();
                    string name = entObj.GetProperty("name").GetString();
                    bool active = entObj.GetProperty("active").GetBoolean();
                    uint parentId = entObj.GetProperty("parentId").GetUInt32();

                    var entity = new Entity(id, name);
                    entity.Active = active;

                    var transformObj = entObj.GetProperty("transform");
                    var posArr = transformObj.GetProperty("position").EnumerateArray().ToList();
                    var rotArr = transformObj.GetProperty("rotation").EnumerateArray().ToList();
                    var scaleArr = transformObj.GetProperty("scale").EnumerateArray().ToList();

                    entity.Transform.Position = new Vector3(posArr[0].GetSingle(), posArr[1].GetSingle(), posArr[2].GetSingle());
                    entity.Transform.Rotation = new Vector3(rotArr[0].GetSingle(), rotArr[1].GetSingle(), rotArr[2].GetSingle());
                    entity.Transform.Scale = new Vector3(scaleArr[0].GetSingle(), scaleArr[1].GetSingle(), scaleArr[2].GetSingle());

                    if (entObj.TryGetProperty("components", out var compsProp))
                        foreach (var compObj in compsProp.EnumerateArray())
                            DeserializeComponent(entity, compObj);

                    scene._entities[id] = entity;
                    idMap[id] = entity;
                    if (parentId != 0) parentMap[id] = parentId;
                }

                foreach (var kvp in parentMap)
                    if (idMap.TryGetValue(kvp.Key, out var child) && idMap.TryGetValue(kvp.Value, out var parent))
                        child.SetParent(parent);
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to restore scene snapshot: {ex.Message}");
        }
        return scene;
    }

    public static GameScene LoadFromFile(string path)
    {
        var scene = new GameScene();
        scene.FilePath = path;
        
        if (!File.Exists(path))
        {
            Logger.Error($"Scene file not found: {path}");
            return scene;
        }

        try
        {
            var json = File.ReadAllText(path);
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("name", out var nameProp))
                scene.Name = nameProp.GetString() ?? "Untitled Scene";

            if (root.TryGetProperty("entities", out var entitiesProp))
            {
                // First pass: create entities
                var idMap = new Dictionary<uint, Entity>();
                var parentMap = new Dictionary<uint, uint>();

                foreach (var entObj in entitiesProp.EnumerateArray())
                {
                    if (!entObj.TryGetProperty("id", out var idProp)) continue;
                    uint id = idProp.GetUInt32();

                    if (!entObj.TryGetProperty("name", out var entNameProp)) continue;
                    string name = entNameProp.GetString();
                    
                    Logger.Info($"Processing entity: {name} (ID: {id})");
                    
                    bool active = entObj.TryGetProperty("active", out var actProp) ? actProp.GetBoolean() : true;
                    uint parentId = entObj.TryGetProperty("parentId", out var pidProp) ? pidProp.GetUInt32() : 0;

                    var entity = new Entity(id, name);
                    entity.Active = active;
                    
                    if (entObj.TryGetProperty("transform", out var transformObj))
                    {
                        if (transformObj.TryGetProperty("position", out var posProp))
                        {
                            var posArr = posProp.EnumerateArray().ToList();
                            if (posArr.Count >= 3)
                                entity.Transform.Position = new Vector3(posArr[0].GetSingle(), posArr[1].GetSingle(), posArr[2].GetSingle());
                        }
                        if (transformObj.TryGetProperty("rotation", out var rotProp))
                        {
                            var rotArr = rotProp.EnumerateArray().ToList();
                            if (rotArr.Count >= 3)
                                entity.Transform.Rotation = new Vector3(rotArr[0].GetSingle(), rotArr[1].GetSingle(), rotArr[2].GetSingle());
                        }
                        if (transformObj.TryGetProperty("scale", out var scaleProp))
                        {
                            var scaleArr = scaleProp.EnumerateArray().ToList();
                            if (scaleArr.Count >= 3)
                                entity.Transform.Scale = new Vector3(scaleArr[0].GetSingle(), scaleArr[1].GetSingle(), scaleArr[2].GetSingle());
                        }
                    }

                    if (entObj.TryGetProperty("components", out var compsProp))
                    {
                        foreach (var compObj in compsProp.EnumerateArray())
                        {
                            DeserializeComponent(entity, compObj);
                        }
                    }

                    scene._entities[id] = entity;
                    idMap[id] = entity;
                    if (parentId != 0) parentMap[id] = parentId;
                }

                // Second pass: setup parenting
                foreach (var kvp in parentMap)
                {
                    if (idMap.TryGetValue(kvp.Key, out var child) && idMap.TryGetValue(kvp.Value, out var parent))
                    {
                        child.SetParent(parent);
                    }
                }
            }

            Logger.Success($"Scene loaded: {path}");
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to load scene: {ex.Message}");
        }

        return scene;
    }

    private static void DeserializeComponent(Entity entity, JsonElement compObj)
    {
        if (!compObj.TryGetProperty("type", out var typeProp)) return;
        string type = typeProp.GetString();
        Logger.Info($"  Loading component: {type}");
        
        switch (type)
        {
            case "Mesh Renderer":
                var mr = entity.AddComponent<MeshRendererComponent>();
                if (compObj.TryGetProperty("meshType", out var meshTypeProp))
                    if (Enum.TryParse<PrimitiveType>(meshTypeProp.GetString(), out var bt))
                        mr.MeshType = bt;
                if (compObj.TryGetProperty("meshId", out var meshIdProp)) mr.MeshId = meshIdProp.GetUInt32();
                
                if (compObj.TryGetProperty("color", out var colorProp))
                {
                    var c = colorProp.EnumerateArray().ToList();
                    mr.Color = new Vector4(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle(), c[3].GetSingle());
                }
                if (compObj.TryGetProperty("castShadows", out var csmProp)) mr.CastShadows = csmProp.GetBoolean();
                if (compObj.TryGetProperty("receiveShadows", out var rsmProp)) mr.ReceiveShadows = rsmProp.GetBoolean();
                break;
            case "Camera":
                var cam = entity.AddComponent<CameraComponent>();
                if (compObj.TryGetProperty("fov", out var fovProp)) cam.FieldOfView = fovProp.GetSingle();
                if (compObj.TryGetProperty("near", out var nearProp)) cam.NearPlane = nearProp.GetSingle();
                if (compObj.TryGetProperty("far", out var farProp)) cam.FarPlane = farProp.GetSingle();
                if (compObj.TryGetProperty("isPrimary", out var priProp)) cam.IsPrimary = priProp.GetBoolean();
                if (compObj.TryGetProperty("invertY", out var inyProp)) cam.InvertY = inyProp.GetBoolean();
                if (compObj.TryGetProperty("clearColor", out var ccProp))
                {
                    var c = ccProp.EnumerateArray().ToList();
                    cam.ClearColor = new Vector4(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle(), c[3].GetSingle());
                }
                break;
            case "Light":
                var l = entity.AddComponent<LightComponent>();
                if (compObj.TryGetProperty("lightType", out var dtProp) && Enum.TryParse<LightType>(dtProp.GetString(), out var lt))
                    l.Type = lt;
                if (compObj.TryGetProperty("color", out var lcProp))
                {
                    var c = lcProp.EnumerateArray().ToList();
                    l.Color = new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
                }
                if (compObj.TryGetProperty("intensity", out var intProp)) l.Intensity = intProp.GetSingle();
                if (compObj.TryGetProperty("range", out var rngProp)) l.Range = rngProp.GetSingle();
                if (compObj.TryGetProperty("spotAngle", out var saProp)) l.SpotAngle = saProp.GetSingle();
                if (compObj.TryGetProperty("castShadows", out var lcsProp)) l.CastShadows = lcsProp.GetBoolean();
                break;
            case "Script":
                var s = entity.AddComponent<ScriptComponent>();
                if (compObj.TryGetProperty("scriptPath", out var spProp)) s.ScriptPath = spProp.GetString();
                if (compObj.TryGetProperty("className", out var clsProp)) s.ClassName = clsProp.GetString();
                break;
            case "Sprite Renderer":
                var sr = entity.AddComponent<SpriteRendererComponent>();
                if (compObj.TryGetProperty("spritePath", out var sprProp)) sr.SpritePath = sprProp.GetString();
                if (compObj.TryGetProperty("color", out var clrProp))
                {
                    var c = clrProp.EnumerateArray().ToList();
                    sr.Color = new Vector4(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle(), c[3].GetSingle());
                }
                if (compObj.TryGetProperty("flipX", out var fxProp)) sr.FlipX = fxProp.GetBoolean();
                if (compObj.TryGetProperty("flipY", out var fyProp)) sr.FlipY = fyProp.GetBoolean();
                break;
            case "Audio Source":
                var audio = entity.AddComponent<AudioSourceComponent>();
                if (compObj.TryGetProperty("clipPath", out var cpProp)) audio.ClipPath = cpProp.GetString();
                if (compObj.TryGetProperty("volume", out var volProp)) audio.Volume = volProp.GetSingle();
                if (compObj.TryGetProperty("pitch", out var pitProp)) audio.Pitch = pitProp.GetSingle();
                if (compObj.TryGetProperty("loop", out var lpProp)) audio.Loop = lpProp.GetBoolean();
                if (compObj.TryGetProperty("playOnStart", out var posProp)) audio.PlayOnStart = posProp.GetBoolean();
                if (compObj.TryGetProperty("spatial", out var spatialProp)) audio.Spatial = spatialProp.GetBoolean();
                if (compObj.TryGetProperty("minDistance", out var mdProp)) audio.MinDistance = mdProp.GetSingle();
                if (compObj.TryGetProperty("maxDistance", out var xdProp)) audio.MaxDistance = xdProp.GetSingle();
                break;
            case "Rigidbody":
                var rb = entity.AddComponent<RigidbodyComponent>();
                if (compObj.TryGetProperty("mass", out var massProp)) rb.Mass = massProp.GetSingle();
                if (compObj.TryGetProperty("drag", out var dragProp)) rb.Drag = dragProp.GetSingle();
                if (compObj.TryGetProperty("angularDrag", out var adProp)) rb.AngularDrag = adProp.GetSingle();
                if (compObj.TryGetProperty("useGravity", out var ugProp)) rb.UseGravity = ugProp.GetBoolean();
                if (compObj.TryGetProperty("isKinematic", out var ikProp)) rb.IsKinematic = ikProp.GetBoolean();
                break;
            case "Box Collider":
                var bc = entity.AddComponent<BoxColliderComponent>();
                if (compObj.TryGetProperty("center", out var bccProp))
                {
                    var c = bccProp.EnumerateArray().ToList();
                    bc.Center = new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
                }
                if (compObj.TryGetProperty("size", out var bcsProp))
                {
                    var sizeArr = bcsProp.EnumerateArray().ToList();
                    bc.Size = new Vector3(sizeArr[0].GetSingle(), sizeArr[1].GetSingle(), sizeArr[2].GetSingle());
                }
                if (compObj.TryGetProperty("isTrigger", out var bctProp)) bc.IsTrigger = bctProp.GetBoolean();
                break;
            case "Sphere Collider":
                var sc = entity.AddComponent<SphereColliderComponent>();
                if (compObj.TryGetProperty("center", out var sccProp))
                {
                    var c = sccProp.EnumerateArray().ToList();
                    sc.Center = new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
                }
                if (compObj.TryGetProperty("radius", out var scrProp)) sc.Radius = scrProp.GetSingle();
                if (compObj.TryGetProperty("isTrigger", out var sctProp)) sc.IsTrigger = sctProp.GetBoolean();
                break;
            case "Capsule Collider":
                var cc = entity.AddComponent<CapsuleColliderComponent>();
                if (compObj.TryGetProperty("center", out var cccProp))
                {
                    var c = cccProp.EnumerateArray().ToList();
                    cc.Center = new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
                }
                if (compObj.TryGetProperty("radius", out var ccrProp)) cc.Radius = ccrProp.GetSingle();
                if (compObj.TryGetProperty("height", out var cchProp)) cc.Height = cchProp.GetSingle();
                if (compObj.TryGetProperty("isTrigger", out var cctProp)) cc.IsTrigger = cctProp.GetBoolean();
                break;
            case "Player Controller":
                var pc = entity.AddComponent<PlayerControllerComponent>();
                if (compObj.TryGetProperty("speed", out var pspProp)) pc.Speed = pspProp.GetSingle();
                if (compObj.TryGetProperty("jumpForce", out var pjfProp)) pc.JumpForce = pjfProp.GetSingle();
                if (compObj.TryGetProperty("lookSensitivity", out var plsProp)) pc.LookSensitivity = plsProp.GetSingle();
                if (compObj.TryGetProperty("moveRelativeToCamera", out var pmrcProp)) pc.MoveRelativeToCamera = pmrcProp.GetBoolean();
                break;
            case "Character Controller":
                var ch = entity.AddComponent<CharacterControllerComponent>();
                if (compObj.TryGetProperty("height", out var chhProp)) ch.Height = chhProp.GetSingle();
                if (compObj.TryGetProperty("radius", out var chrProp)) ch.Radius = chrProp.GetSingle();
                if (compObj.TryGetProperty("stepOffset", out var csoProp)) ch.StepOffset = csoProp.GetSingle();
                if (compObj.TryGetProperty("slopeLimit", out var cslProp)) ch.SlopeLimit = cslProp.GetSingle();
                break;
            case "Animator":
                var anim = entity.AddComponent<AnimatorComponent>();
                if (compObj.TryGetProperty("animationPath", out var apProp)) anim.AnimationPath = apProp.GetString();
                if (compObj.TryGetProperty("speed", out var asProp)) anim.Speed = asProp.GetSingle();
                if (compObj.TryGetProperty("loop", out var alProp)) anim.Loop = alProp.GetBoolean();
                if (compObj.TryGetProperty("playOnStart", out var apsProp)) anim.PlayOnStart = apsProp.GetBoolean();
                if (compObj.TryGetProperty("applyPosition", out var appProp)) anim.ApplyPosition = appProp.GetBoolean();
                if (compObj.TryGetProperty("applyRotation", out var aprProp)) anim.ApplyRotation = aprProp.GetBoolean();
                if (compObj.TryGetProperty("applyScale", out var apscProp)) anim.ApplyScale = apscProp.GetBoolean();
                break;
            case "Nav Agent":
                var nav = entity.AddComponent<NavAgentComponent>();
                if (compObj.TryGetProperty("moveSpeed", out var nmsProp)) nav.MoveSpeed = nmsProp.GetSingle();
                if (compObj.TryGetProperty("angularSpeed", out var nasProp)) nav.AngularSpeed = nasProp.GetSingle();
                if (compObj.TryGetProperty("stoppingDistance", out var nsdProp)) nav.StoppingDistance = nsdProp.GetSingle();
                if (compObj.TryGetProperty("autoBraking", out var nabProp)) nav.AutoBraking = nabProp.GetBoolean();
                if (compObj.TryGetProperty("autoRotate", out var narProp)) nav.AutoRotate = narProp.GetBoolean();
                if (compObj.TryGetProperty("hasDestination", out var nhdProp)) nav.HasDestination = nhdProp.GetBoolean();
                if (compObj.TryGetProperty("destination", out var ndProp))
                {
                    var c = ndProp.EnumerateArray().ToList();
                    if (c.Count >= 3)
                        nav.Destination = new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
                }
                break;
            case "Particle Emitter":
                var pe = entity.AddComponent<ParticleEmitterComponent>();
                if (compObj.TryGetProperty("maxParticles", out var pmpProp)) pe.MaxParticles = pmpProp.GetInt32();
                if (compObj.TryGetProperty("emissionRate", out var perProp)) pe.EmissionRate = perProp.GetSingle();
                if (compObj.TryGetProperty("lifetime", out var pltProp)) pe.Lifetime = pltProp.GetSingle();
                if (compObj.TryGetProperty("startSpeed", out var pssProp)) pe.StartSpeed = pssProp.GetSingle();
                if (compObj.TryGetProperty("startSize", out var pszProp)) pe.StartSize = pszProp.GetSingle();
                if (compObj.TryGetProperty("loop", out var plpProp)) pe.Loop = plpProp.GetBoolean();
                break;
            case "Trail Renderer":
                var tr = entity.AddComponent<TrailRendererComponent>();
                if (compObj.TryGetProperty("width", out var trwProp)) tr.Width = trwProp.GetSingle();
                if (compObj.TryGetProperty("time", out var trtProp)) tr.Time = trtProp.GetSingle();
                if (compObj.TryGetProperty("color", out var trcProp))
                {
                    var c = trcProp.EnumerateArray().ToList();
                    tr.Color = new Vector4(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle(), c[3].GetSingle());
                }
                break;
            case "Health":
                var h = entity.AddComponent<HealthComponent>();
                if (compObj.TryGetProperty("maxHealth", out var mhProp)) h.MaxHealth = mhProp.GetSingle();
                if (compObj.TryGetProperty("currentHealth", out var chProp)) h.CurrentHealth = chProp.GetSingle();
                if (compObj.TryGetProperty("invincible", out var invProp)) h.Invincible = invProp.GetBoolean();
                break;
            case "Interactable":
                var i = entity.AddComponent<InteractableComponent>();
                if (compObj.TryGetProperty("prompt", out var prmProp)) i.Prompt = prmProp.GetString();
                if (compObj.TryGetProperty("interactionKey", out var interactionKeyProp)) i.InteractionKey = interactionKeyProp.GetString();
                if (compObj.TryGetProperty("enabled", out var ieProp)) i.IsEnabled = ieProp.GetBoolean();
                break;
            case "Blueprint":
                var bp = entity.AddComponent<BlueprintComponent>();
                if (compObj.TryGetProperty("graphName", out var gnProp)) bp.GraphName = gnProp.GetString();
                if (compObj.TryGetProperty("graphId", out var giProp)) bp.GraphId = giProp.GetUInt32();
                if (compObj.TryGetProperty("graphData", out var gdProp))
                {
                    bp.Graph = BANEngine.VisualScripting.NodeGraph.Deserialize(gdProp);
                    bp.Graph.Name = bp.GraphName;
                }
                break;
        }
    }
}

internal class TransformAnimationClip
{
    public float Duration { get; set; } = 1f;
    public List<TransformKeyframe> Keyframes { get; set; } = new();
}

internal struct TransformKeyframe
{
    public float Time;
    public Vector3 Position;
    public Vector3 Rotation;
    public Vector3 Scale;
}
