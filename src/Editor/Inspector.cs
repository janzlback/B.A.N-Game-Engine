using System.Numerics;
using ImGuiNET;
using BANEngine.Scene;

namespace BANEngine.Editor;

public class InspectorPanel
{
    private GameScene _scene;

    // ── Events wired by EditorLayer ───────────────────────────────────────
    /// <summary>Fired when "Open Editor" is clicked on a BlueprintComponent.</summary>
    public event Action<BlueprintComponent> OnOpenBlueprintEditor;

    /// <summary>Fired when "Compile" is clicked on a ScriptComponent.</summary>
    public event Action<ScriptComponent> OnCompileScript;

    public void SetScene(GameScene scene) => _scene = scene;

    public void OnGUI()
    {
        if (ImGui.Begin("Inspector"))
        {
            if (_scene?.SelectedEntity == null)
            {
                ImGui.TextColored(new Vector4(0.5f, 0.5f, 0.5f, 1), "No entity selected");
                ImGui.End();
                return;
            }

            var entity = _scene.SelectedEntity;

            // Entity header
            bool active = entity.Active;
            if (ImGui.Checkbox("##active", ref active))
                entity.Active = active;

            ImGui.SameLine();
            string name = entity.Name;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText("##name", ref name, 256))
                entity.Name = name;

            // Entity ID (read-only, displayed subtly)
            ImGui.TextColored(new Vector4(0.4f, 0.4f, 0.4f, 1f), $"ID: {entity.ID}");

            ImGui.Separator();
            ImGui.Spacing();

            foreach (var comp in entity.GetAllComponents().ToList())
                DrawComponent(entity, comp);

            // Add Component button
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();

            float buttonWidth = 200;
            ImGui.SetCursorPosX((ImGui.GetWindowWidth() - buttonWidth) * 0.5f);
            if (ImGui.Button("+ Add Component", new Vector2(buttonWidth, 30)))
                ImGui.OpenPopup("AddComponentPopup");

            // Drag-drop target: drop .cs files here to add / update ScriptComponent
            if (ImGui.BeginDragDropTarget())
            {
                var payload = ImGui.AcceptDragDropPayload("ASSET_PATH");
                unsafe
                {
                    if (payload.NativePtr != null && payload.DataSize > 0)
                    {
                        string path = System.Text.Encoding.UTF8.GetString(
                            (byte*)payload.Data, (int)payload.DataSize).TrimEnd('\0');

                        if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                        {
                            // BUG FIX: don't blindly add a second ScriptComponent if one
                            // already exists – update its path/class instead.
                            var existing = entity.GetComponent<ScriptComponent>();
                            if (existing == null)
                                existing = entity.AddComponent<ScriptComponent>();

                            existing.ScriptPath = path;
                            existing.ClassName = System.IO.Path.GetFileNameWithoutExtension(path);
                            existing.IsCompiled = false; // Needs recompile after path change
                            Core.Logger.Success($"Script component updated: {existing.ClassName}");
                        }
                    }
                }
                ImGui.EndDragDropTarget();
            }

            ImGui.Spacing();
            ImGui.TextColored(new Vector4(0.4f, 0.4f, 0.4f, 1),
                "Drag a .cs file here to add as script");

            if (ImGui.BeginPopup("AddComponentPopup"))
            {
                DrawAddComponentMenu(entity);
                ImGui.EndPopup();
            }
        }
        ImGui.End();
    }

    private void DrawComponent(Entity entity, Component comp)
    {
        var flags = ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.AllowOverlap | ImGuiTreeNodeFlags.Framed;
        bool open = ImGui.CollapsingHeader(comp.TypeName, flags);

        if (comp is not TransformComponent)
        {
            ImGui.SameLine(ImGui.GetWindowWidth() - 30);
            if (ImGui.SmallButton($"X##{comp.GetHashCode()}"))
            {
                var type = comp.GetType();
                RemoveComponentByType(entity, type);
                return;
            }
        }

        if (!open) return;

        ImGui.PushID(comp.GetHashCode());
        ImGui.Indent(5);

        switch (comp)
        {
            case TransformComponent t:          DrawTransform(t);       break;
            case MeshRendererComponent mr:      DrawMeshRenderer(mr);   break;
            case CameraComponent cam:           DrawCamera(cam);        break;
            case LightComponent light:          DrawLight(light);       break;
            case ScriptComponent script:        DrawScript(script);     break;
            case BlueprintComponent bp:         DrawBlueprint(bp);      break;
            case AudioSourceComponent audio:    DrawAudioSource(audio); break;
            case RigidbodyComponent rb:         DrawRigidbody(rb);      break;
            case BoxColliderComponent bc:       DrawBoxCollider(bc);    break;
            case SphereColliderComponent sc:    DrawSphereCollider(sc); break;
            case CapsuleColliderComponent cc:   DrawCapsuleCollider(cc); break;
            case SpriteRendererComponent sr:    DrawSpriteRenderer(sr); break;
            case PlayerControllerComponent pc:  DrawPlayerController(pc); break;
            case CharacterControllerComponent ch: DrawCharacterController(ch); break;
            case AnimatorComponent anim: DrawAnimator(anim); break;
            case NavAgentComponent nav: DrawNavAgent(nav); break;
            case ParticleEmitterComponent pe: DrawParticleEmitter(pe); break;
            case TrailRendererComponent tr: DrawTrailRenderer(tr); break;
            case HealthComponent h: DrawHealth(h); break;
            case InteractableComponent i: DrawInteractable(i); break;
        }

        ImGui.Unindent(5);
        ImGui.PopID();
        ImGui.Spacing();
    }

    // ── Transform ────────────────────────────────────────────────
    private void DrawTransform(TransformComponent t)
    {
        t.Position = DrawVec3Control("Position", t.Position);
        t.Rotation = DrawVec3Control("Rotation", t.Rotation);
        t.Scale    = DrawVec3Control("Scale",    t.Scale, 1.0f);
    }

    private Vector3 DrawVec3Control(string label, Vector3 values, float resetValue = 0.0f)
    {
        ImGui.PushID(label);
        ImGui.Columns(2, null, false);
        ImGui.SetColumnWidth(0, 80);
        ImGui.Text(label);
        ImGui.NextColumn();

        if (ImGui.Button("R", new Vector2(20, 20)))
        {
            values = new Vector3(resetValue);
        }
        ImGui.SameLine();
        
        ImGui.PushItemWidth(-1);
        ImGui.DragFloat3($"##{label}", ref values, 0.1f);
        ImGui.PopItemWidth();

        ImGui.Columns(1);
        ImGui.PopID();
        
        return values;
    }

    // ── Mesh Renderer ────────────────────────────────────────────
    private void DrawMeshRenderer(MeshRendererComponent mr)
    {
        // Keep Custom visible when already assigned (imported models).
        var validTypes = Enum.GetValues<PrimitiveType>()
            .Where(t => t != PrimitiveType.None)
            .ToArray();
        var typeNames = validTypes.Select(t => t.ToString()).ToArray();

        int currentIndex = Array.IndexOf(validTypes, mr.MeshType);
        if (currentIndex < 0) currentIndex = 0;

        if (ImGui.Combo("Mesh", ref currentIndex, typeNames, typeNames.Length))
            mr.MeshType = validTypes[currentIndex];

        if (mr.MeshType == PrimitiveType.Custom)
        {
            ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.6f, 1), $"Custom Mesh ID: {mr.MeshId}");
        }

        var color = mr.Color;
        if (ImGui.ColorEdit4("Color", ref color))
            mr.Color = color;

        ImGui.Checkbox("Cast Shadows",    ref mr.CastShadows);
        ImGui.Checkbox("Receive Shadows", ref mr.ReceiveShadows);
    }

    // ── Camera ───────────────────────────────────────────────────
    private void DrawCamera(CameraComponent cam)
    {
        ImGui.DragFloat("Field of View", ref cam.FieldOfView, 0.5f, 1.0f, 179.0f);
        ImGui.DragFloat("Near Plane",    ref cam.NearPlane,   0.01f, 0.001f, 100.0f);
        ImGui.DragFloat("Far Plane",     ref cam.FarPlane,    1.0f, 1.0f, 10000.0f);
        ImGui.Checkbox("Primary", ref cam.IsPrimary);
        ImGui.Checkbox("Invert Y (Mouse Look)", ref cam.InvertY);
        var clearCol = cam.ClearColor;
        if (ImGui.ColorEdit4("Clear Color", ref clearCol))
            cam.ClearColor = clearCol;
    }

    // ── Light ────────────────────────────────────────────────────
    private void DrawLight(LightComponent light)
    {
        var lightTypes = Enum.GetNames(typeof(LightType));
        int currentType = (int)light.Type;
        if (ImGui.Combo("Type", ref currentType, lightTypes, lightTypes.Length))
            light.Type = (LightType)currentType;

        var color = light.Color;
        if (ImGui.ColorEdit3("Color", ref color))
            light.Color = color;

        ImGui.DragFloat("Intensity", ref light.Intensity, 0.01f, 0.0f, 100.0f);

        if (light.Type == LightType.Point || light.Type == LightType.Spot)
            ImGui.DragFloat("Range", ref light.Range, 0.1f, 0.0f, 1000.0f);

        if (light.Type == LightType.Spot)
            ImGui.DragFloat("Spot Angle", ref light.SpotAngle, 0.5f, 1.0f, 179.0f);

        ImGui.Checkbox("Cast Shadows", ref light.CastShadows);
    }

    // ── Sprite Renderer ──────────────────────────────────────────
    private void DrawSpriteRenderer(SpriteRendererComponent sr)
    {
        ImGui.InputText("Sprite Path", ref sr.SpritePath, 512);
        var color = sr.Color;
        if (ImGui.ColorEdit4("Color", ref color))
            sr.Color = color;
        ImGui.Checkbox("Flip X", ref sr.FlipX);
        ImGui.Checkbox("Flip Y", ref sr.FlipY);
    }

    // ── Script ───────────────────────────────────────────────────
    private void DrawScript(ScriptComponent script)
    {
        ImGui.InputText("Script Path", ref script.ScriptPath, 512);
        ImGui.InputText("Class",       ref script.ClassName,  256);

        if (script.IsCompiled)
        {
            ImGui.TextColored(new Vector4(0.2f, 0.8f, 0.2f, 1), "● Compiled");
        }
        else
        {
            ImGui.TextColored(new Vector4(0.8f, 0.3f, 0.3f, 1), "● Not compiled");

            // BUG FIX: add Compile button next to the "Not compiled" status so the user
            // can trigger compilation without leaving the inspector.
            ImGui.SameLine();
            if (ImGui.SmallButton($"Compile##{script.GetHashCode()}"))
            {
                if (!string.IsNullOrEmpty(script.ScriptPath) && System.IO.File.Exists(script.ScriptPath))
                    OnCompileScript?.Invoke(script);
                else
                    Core.Logger.Warn($"Script path not found: {script.ScriptPath}");
            }
        }

        // Display exposed script properties
        if (script.Properties.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextColored(new Vector4(0.7f, 0.7f, 0.7f, 1), "Properties");
            ImGui.Separator();
            var keys = script.Properties.Keys.ToList();
            foreach (var key in keys)
            {
                var val = script.Properties[key];
                if (val is bool b)
                {
                    if (ImGui.Checkbox(key, ref b)) script.Properties[key] = b;
                }
                else if (val is float f)
                {
                    if (ImGui.DragFloat(key, ref f)) script.Properties[key] = f;
                }
                else if (val is int i)
                {
                    if (ImGui.DragInt(key, ref i)) script.Properties[key] = i;
                }
                else if (val is Vector3 v)
                {
                    script.Properties[key] = DrawVec3Control(key, v);
                }
                else
                {
                    string sVal = val?.ToString() ?? "";
                    if (ImGui.InputText(key, ref sVal, 256))
                        script.Properties[key] = sVal;
                }
            }
        }
    }

    // ── Blueprint ────────────────────────────────────────────────
    private void DrawBlueprint(BlueprintComponent bp)
    {
        ImGui.InputText("Graph Name", ref bp.GraphName, 256);

        // BUG FIX: the button now fires an event handled by EditorLayer, which sets
        // ShowNodeEditor = true and loads the correct graph. Previously it only logged.
        if (ImGui.Button("Open Editor"))
            OnOpenBlueprintEditor?.Invoke(bp);
    }

    // ── Audio Source ─────────────────────────────────────────────
    private void DrawAudioSource(AudioSourceComponent audio)
    {
        ImGui.InputText("Clip", ref audio.ClipPath, 512);
        ImGui.DragFloat("Volume", ref audio.Volume, 0.01f, 0.0f, 1.0f);
        ImGui.DragFloat("Pitch",  ref audio.Pitch,  0.01f, 0.1f, 3.0f);
        ImGui.Checkbox("Loop",         ref audio.Loop);
        ImGui.Checkbox("Play On Start", ref audio.PlayOnStart);
        ImGui.Checkbox("3D Spatial",    ref audio.Spatial);
        if (audio.Spatial)
        {
            ImGui.DragFloat("Min Distance", ref audio.MinDistance, 0.1f, 0.0f, 100.0f);
            ImGui.DragFloat("Max Distance", ref audio.MaxDistance, 0.1f, 0.0f, 1000.0f);
        }
    }

    // ── Rigidbody ────────────────────────────────────────────────
    private void DrawRigidbody(RigidbodyComponent rb)
    {
        ImGui.DragFloat("Mass",         ref rb.Mass,        0.1f, 0.001f, 10000.0f);
        ImGui.DragFloat("Drag",         ref rb.Drag,        0.01f, 0.0f, 100.0f);
        ImGui.DragFloat("Angular Drag", ref rb.AngularDrag, 0.01f, 0.0f, 100.0f);
        ImGui.Checkbox("Use Gravity",   ref rb.UseGravity);
        ImGui.Checkbox("Is Kinematic",  ref rb.IsKinematic);
    }

    // ── Box Collider ─────────────────────────────────────────────
    private void DrawBoxCollider(BoxColliderComponent bc)
    {
        bc.Center = DrawVec3Control("Center", bc.Center);
        bc.Size   = DrawVec3Control("Size",   bc.Size, 1.0f);
        ImGui.Checkbox("Is Trigger", ref bc.IsTrigger);
    }

    // ── Sphere Collider ──────────────────────────────────────────
    private void DrawSphereCollider(SphereColliderComponent sc)
    {
        sc.Center = DrawVec3Control("Center", sc.Center);
        ImGui.DragFloat("Radius", ref sc.Radius, 0.1f, 0.001f, 1000.0f);
        ImGui.Checkbox("Is Trigger", ref sc.IsTrigger);
    }

    private void DrawCapsuleCollider(CapsuleColliderComponent cc)
    {
        cc.Center = DrawVec3Control("Center", cc.Center);
        ImGui.DragFloat("Radius", ref cc.Radius, 0.1f, 0.001f, 1000.0f);
        ImGui.DragFloat("Height", ref cc.Height, 0.1f, 0.001f, 1000.0f);
        ImGui.Checkbox("Is Trigger", ref cc.IsTrigger);
    }

    // ── Player Controller ────────────────────────────────────────
    private void DrawPlayerController(PlayerControllerComponent pc)
    {
        ImGui.DragFloat("Speed", ref pc.Speed, 0.1f, 0.0f, 100.0f);
        ImGui.DragFloat("Jump Force", ref pc.JumpForce, 0.1f, 0.0f, 100.0f);
        ImGui.DragFloat("Look Sens.", ref pc.LookSensitivity, 0.01f, 0.001f, 10.0f);
        ImGui.Checkbox("Move Relative To Camera", ref pc.MoveRelativeToCamera);
    }

    private void DrawCharacterController(CharacterControllerComponent ch)
    {
        ImGui.DragFloat("Height", ref ch.Height, 0.1f, 0.1f, 10.0f);
        ImGui.DragFloat("Radius", ref ch.Radius, 0.05f, 0.05f, 5.0f);
        ImGui.DragFloat("Step Offset", ref ch.StepOffset, 0.01f, 0.0f, 2.0f);
        ImGui.DragFloat("Slope Limit", ref ch.SlopeLimit, 0.5f, 0.0f, 89.0f);
    }

    private void DrawAnimator(AnimatorComponent anim)
    {
        ImGui.InputText("Animation Path", ref anim.AnimationPath, 512);
        if (ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload("ASSET_PATH");
            unsafe
            {
                if (payload.NativePtr != null && payload.DataSize > 0)
                {
                    string path = System.Text.Encoding.UTF8.GetString((byte*)payload.Data, (int)payload.DataSize).TrimEnd('\0');
                    if (path.EndsWith(".anim.json", StringComparison.OrdinalIgnoreCase))
                        anim.AnimationPath = path;
                }
            }
            ImGui.EndDragDropTarget();
        }
        ImGui.DragFloat("Speed", ref anim.Speed, 0.05f, 0.0f, 10.0f);
        ImGui.Checkbox("Loop", ref anim.Loop);
        ImGui.Checkbox("Play On Start", ref anim.PlayOnStart);
        ImGui.Checkbox("Apply Position", ref anim.ApplyPosition);
        ImGui.Checkbox("Apply Rotation", ref anim.ApplyRotation);
        ImGui.Checkbox("Apply Scale", ref anim.ApplyScale);

        if (ImGui.Button(anim.Playing ? "Pause" : "Play"))
            anim.Playing = !anim.Playing;
        ImGui.SameLine();
        if (ImGui.Button("Stop"))
        {
            anim.Playing = false;
            anim.Time = 0f;
        }
        ImGui.TextColored(new Vector4(0.7f, 0.7f, 0.7f, 1), $"Time: {anim.Time:F2}s");
        ImGui.TextColored(new Vector4(0.45f, 0.45f, 0.45f, 1), "Drag a .anim.json file from Asset Browser here.");
    }

    private void DrawNavAgent(NavAgentComponent nav)
    {
        ImGui.DragFloat("Move Speed", ref nav.MoveSpeed, 0.05f, 0.0f, 50.0f);
        ImGui.DragFloat("Angular Speed", ref nav.AngularSpeed, 1f, 0.0f, 1080.0f);
        ImGui.DragFloat("Stopping Distance", ref nav.StoppingDistance, 0.01f, 0.0f, 10.0f);
        ImGui.Checkbox("Auto Braking", ref nav.AutoBraking);
        ImGui.Checkbox("Auto Rotate", ref nav.AutoRotate);
        ImGui.Checkbox("Has Destination", ref nav.HasDestination);
        nav.Destination = DrawVec3Control("Destination", nav.Destination);
        if (ImGui.Button("Set Destination = Current Position") && nav.Entity != null)
        {
            nav.Destination = nav.Entity.Transform.Position;
            nav.HasDestination = true;
        }
    }

    private void DrawParticleEmitter(ParticleEmitterComponent pe)
    {
        ImGui.DragInt("Max Particles", ref pe.MaxParticles, 1f, 1, 100000);
        ImGui.DragFloat("Emission Rate", ref pe.EmissionRate, 0.5f, 0.0f, 10000.0f);
        ImGui.DragFloat("Lifetime", ref pe.Lifetime, 0.05f, 0.01f, 60.0f);
        ImGui.DragFloat("Start Speed", ref pe.StartSpeed, 0.05f, 0.0f, 100.0f);
        ImGui.DragFloat("Start Size", ref pe.StartSize, 0.01f, 0.0f, 10.0f);
        ImGui.Checkbox("Loop", ref pe.Loop);
        ImGui.Checkbox("Playing", ref pe.Playing);
        ImGui.TextColored(new Vector4(0.7f, 0.7f, 0.7f, 1), $"Alive: {pe.AliveParticles}");
    }

    private void DrawTrailRenderer(TrailRendererComponent tr)
    {
        ImGui.DragFloat("Width", ref tr.Width, 0.01f, 0.0f, 10.0f);
        ImGui.DragFloat("Time", ref tr.Time, 0.01f, 0.0f, 60.0f);
        var color = tr.Color;
        if (ImGui.ColorEdit4("Color", ref color))
            tr.Color = color;
        ImGui.TextColored(new Vector4(0.7f, 0.7f, 0.7f, 1), $"Current Length: {tr.CurrentLength:F2}");
    }

    private void DrawHealth(HealthComponent h)
    {
        ImGui.DragFloat("Max Health", ref h.MaxHealth, 0.5f, 1f, 100000f);
        ImGui.DragFloat("Current Health", ref h.CurrentHealth, 0.5f, 0f, 100000f);
        ImGui.Checkbox("Invincible", ref h.Invincible);
    }

    private void DrawInteractable(InteractableComponent i)
    {
        ImGui.InputText("Prompt", ref i.Prompt, 256);
        ImGui.InputText("Interaction Key", ref i.InteractionKey, 16);
        ImGui.Checkbox("Enabled", ref i.IsEnabled);
    }

    // ── Add Component Menu ───────────────────────────────────────
    private void DrawAddComponentMenu(Entity entity)
    {
        if (!entity.HasComponent<MeshRendererComponent>() && ImGui.MenuItem("Mesh Renderer"))
            entity.AddComponent<MeshRendererComponent>();
        if (!entity.HasComponent<CameraComponent>() && ImGui.MenuItem("Camera"))
            entity.AddComponent<CameraComponent>();
        if (!entity.HasComponent<LightComponent>() && ImGui.MenuItem("Light"))
            entity.AddComponent<LightComponent>();

        ImGui.Separator();

        if (ImGui.MenuItem("Script"))    entity.AddComponent<ScriptComponent>();
        if (ImGui.MenuItem("Blueprint")) entity.AddComponent<BlueprintComponent>();

        ImGui.Separator();

        if (!entity.HasComponent<AudioSourceComponent>() && ImGui.MenuItem("Audio Source"))
            entity.AddComponent<AudioSourceComponent>();
        if (!entity.HasComponent<RigidbodyComponent>() && ImGui.MenuItem("Rigidbody"))
            entity.AddComponent<RigidbodyComponent>();
        if (!entity.HasComponent<BoxColliderComponent>() && ImGui.MenuItem("Box Collider"))
            entity.AddComponent<BoxColliderComponent>();
        if (!entity.HasComponent<SphereColliderComponent>() && ImGui.MenuItem("Sphere Collider"))
            entity.AddComponent<SphereColliderComponent>();
        if (!entity.HasComponent<CapsuleColliderComponent>() && ImGui.MenuItem("Capsule Collider"))
            entity.AddComponent<CapsuleColliderComponent>();
        if (!entity.HasComponent<SpriteRendererComponent>() && ImGui.MenuItem("Sprite Renderer"))
            entity.AddComponent<SpriteRendererComponent>();
        if (!entity.HasComponent<PlayerControllerComponent>() && ImGui.MenuItem("Player Controller"))
            entity.AddComponent<PlayerControllerComponent>();
        if (!entity.HasComponent<CharacterControllerComponent>() && ImGui.MenuItem("Character Controller"))
            entity.AddComponent<CharacterControllerComponent>();
        if (!entity.HasComponent<AnimatorComponent>() && ImGui.MenuItem("Animator"))
            entity.AddComponent<AnimatorComponent>();
        if (!entity.HasComponent<NavAgentComponent>() && ImGui.MenuItem("Nav Agent"))
            entity.AddComponent<NavAgentComponent>();
        if (!entity.HasComponent<ParticleEmitterComponent>() && ImGui.MenuItem("Particle Emitter"))
            entity.AddComponent<ParticleEmitterComponent>();
        if (!entity.HasComponent<TrailRendererComponent>() && ImGui.MenuItem("Trail Renderer"))
            entity.AddComponent<TrailRendererComponent>();
        if (!entity.HasComponent<HealthComponent>() && ImGui.MenuItem("Health"))
            entity.AddComponent<HealthComponent>();
        if (!entity.HasComponent<InteractableComponent>() && ImGui.MenuItem("Interactable"))
            entity.AddComponent<InteractableComponent>();
    }

    private void RemoveComponentByType(Entity entity, Type type)
    {
        var method = typeof(Entity).GetMethod("RemoveComponent");
        var generic = method.MakeGenericMethod(type);
        generic.Invoke(entity, null);
    }
}
