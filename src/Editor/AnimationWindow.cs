using System.Numerics;
using ImGuiNET;
using BANEngine.Scene;
using BANEngine.Core;
using System.Text.Json;

namespace BANEngine.Editor;

public class AnimationWindow
{
    private GameScene _scene;
    private Entity _selectedEntity;

    // ── Per-entity recorded clips (Key = Entity.ID) ────────────────
    private readonly Dictionary<uint, TransformAnimationClip> _entityClips = new();

    // ── Record state ───────────────────────────────────────────────
    private bool  _recording    = false;
    private float _currentTime  = 0f;
    private string _saveFileName = "new_animation";

    private Vector3 _lastPos;
    private Vector3 _lastRot;
    private Vector3 _lastScale;

    // ── Preview state (driven directly, never touches AnimatorComponent) ──
    private bool  _previewing   = false;
    private float _previewTime  = 0f;
    private float _previewDuration = 0f;

    // Snapshot of each entity's transform BEFORE preview (so we can restore them)
    private readonly Dictionary<uint, (Vector3 pos, Vector3 rot, Vector3 scl)> _previewSnapshots = new();

    public void SetScene(GameScene scene) => _scene = scene;

    private TransformAnimationClip CurrentClip
    {
        get
        {
            if (_selectedEntity == null) return null;
            if (!_entityClips.TryGetValue(_selectedEntity.ID, out var c))
            {
                c = new TransformAnimationClip();
                _entityClips[_selectedEntity.ID] = c;
            }
            return c;
        }
    }

    // ── Main GUI ──────────────────────────────────────────────────

    public void OnGUI()
    {
        // Advance preview each frame BEFORE drawing
        if (_previewing)
            TickPreview(BANEngine.Core.Time.DeltaTime);

        if (ImGui.Begin("\uf008  Animation"))
        {
            if (_scene == null)
            {
                ImGui.Text("No scene loaded.");
                ImGui.End();
                return;
            }

            ImGui.Columns(2, "AnimColumns", true);
            if (ImGui.GetColumnWidth() < 100) ImGui.SetColumnWidth(0, 250);

            // ─── Left: Hierarchy ───
            ImGui.TextColored(new Vector4(0.4f, 0.8f, 1f, 1f), "Hierarchy");
            ImGui.Separator();
            if (ImGui.BeginChild("AnimHierarchy"))
                foreach (var e in _scene.GetRootEntities())
                    DrawEntityNode(e);
            ImGui.EndChild();

            ImGui.NextColumn();

            // ─── Right: Controls + Timeline ───
            if (_selectedEntity == null)
                ImGui.Text("Select an entity to animate.");
            else
            {
                DrawControls();
                ImGui.Separator();
                DrawTimeline();
            }

            ImGui.Columns(1);
        }
        ImGui.End();

        if (_recording && _selectedEntity != null)
            UpdateRecording();
    }

    // ── Controls ──────────────────────────────────────────────────

    private void DrawControls()
    {
        ImGui.TextColored(new Vector4(1, 1, 0, 1), $"Selected: {_selectedEntity.Name}");

        int clipsWithData = _entityClips.Count(kv => kv.Value.Keyframes.Count > 0);
        if (clipsWithData > 1)
            ImGui.TextColored(new Vector4(0.6f, 1f, 0.6f, 1f), $"({clipsWithData} entities recorded)");

        // ── Record ──
        if (_recording)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.8f, 0.2f, 0.2f, 1.0f));
            if (ImGui.Button("\uf04d  Stop Recording")) _recording = false;
            ImGui.PopStyleColor();
        }
        else
        {
            if (ImGui.Button("\uf130  Record"))
            {
                // Stop preview first if running
                if (_previewing) StopPreview();

                _recording   = true;
                _currentTime = 0f;
                // Only clear the selected entity's clip — other entities' clips are preserved
                // so you can record multiple entities across several Record sessions.
                if (_selectedEntity != null)
                    _entityClips.Remove(_selectedEntity.ID);
                CaptureKeyframe(0f);
            }
        }

        ImGui.SameLine();

        // ── Preview (drives transforms directly — never touches AnimatorComponent) ──
        if (_previewing)
        {
            if (ImGui.Button("\uf04d  Stop Preview"))
                StopPreview();
        }
        else
        {
            if (ImGui.Button("\uf04b  Preview"))
            {
                if (clipsWithData > 0 && !_recording)
                    StartPreview();
            }
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(120);
        ImGui.InputText("##filename", ref _saveFileName, 64);
        ImGui.SameLine();
        if (ImGui.Button("\uf0c7  Save"))
            SaveAllClips();
    }

    // ── Recording ─────────────────────────────────────────────────

    private void UpdateRecording()
    {
        _currentTime += BANEngine.Core.Time.DeltaTime;

        var t = _selectedEntity.Transform;
        bool changed = Vector3.Distance(t.Position, _lastPos)   > 0.001f ||
                       Vector3.Distance(t.Rotation, _lastRot)   > 0.001f ||
                       Vector3.Distance(t.Scale,    _lastScale) > 0.001f;

        if (changed) CaptureKeyframe(_currentTime);
    }

    private void CaptureKeyframe(float time)
    {
        var t    = _selectedEntity.Transform;
        var clip = CurrentClip;

        clip.Keyframes.Add(new TransformKeyframe
        {
            Time     = time,
            Position = t.Position,
            Rotation = t.Rotation,
            Scale    = t.Scale
        });

        _lastPos   = t.Position;
        _lastRot   = t.Rotation;
        _lastScale = t.Scale;

        // Always keep duration tight to the actual keyframe span (don't let the default 1f
        // cause the preview to run longer than the recorded content).
        if (clip.Keyframes.Count > 0)
            clip.Duration = MathF.Max(clip.Keyframes.Max(k => k.Time), time);
        else
            clip.Duration = time;
    }

    // ── Preview (direct transform, no AnimatorComponent) ──────────

    private void StartPreview()
    {
        // Snapshot every entity's current transform so we can restore after preview
        _previewSnapshots.Clear();
        foreach (var (id, clip) in _entityClips)
        {
            if (clip.Keyframes.Count == 0) continue;
            var entity = FindEntity(id);
            if (entity == null) continue;
            var tr = entity.Transform;
            _previewSnapshots[id] = (tr.Position, tr.Rotation, tr.Scale);
        }

        _previewDuration = _entityClips.Values
            .Where(c => c.Keyframes.Count > 0)
            .Select(c => c.Duration)
            .DefaultIfEmpty(0f)
            .Max();

        _previewTime = 0f;
        _previewing  = true;
    }

    private void StopPreview()
    {
        _previewing = false;

        // Restore transforms to pre-preview state
        foreach (var (id, snap) in _previewSnapshots)
        {
            var entity = FindEntity(id);
            if (entity == null) continue;
            entity.Transform.Position = snap.pos;
            entity.Transform.Rotation = snap.rot;
            entity.Transform.Scale    = snap.scl;
        }
        _previewSnapshots.Clear();
    }

    private void TickPreview(float deltaTime)
    {
        _previewTime += deltaTime;
        if (_previewTime > _previewDuration)
        {
            // Loop preview so the user can watch it easily
            _previewTime = 0f;
        }

        foreach (var (id, clip) in _entityClips)
        {
            if (clip.Keyframes.Count == 0) continue;
            var entity = FindEntity(id);
            if (entity == null) continue;

            var sample = SampleAnimation(clip, _previewTime);
            entity.Transform.Position = sample.Position;
            entity.Transform.Rotation = sample.Rotation;
            entity.Transform.Scale    = sample.Scale;
        }
    }

    // ── Save ──────────────────────────────────────────────────────

    private void SaveAllClips()
    {
        bool single = _entityClips.Count(kv => kv.Value.Keyframes.Count > 0) == 1;

        foreach (var (entityId, clip) in _entityClips)
        {
            if (clip.Keyframes.Count == 0) continue;

            var entity  = FindEntity(entityId);
            string suffix   = single ? "" : $"_{entity?.Name ?? entityId.ToString()}";
            string fileName = _saveFileName + suffix;
            string saved    = SaveClipToFile(clip, fileName);
            if (saved != null)
                Logger.Success($"Saved: {saved}");
        }
    }

    private string SaveClipToFile(TransformAnimationClip clip, string fileName)
    {
        try
        {
            string dir  = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "animations");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, fileName + ".anim");

            var data = new
            {
                duration  = clip.Duration,
                keyframes = clip.Keyframes.Select(k => new
                {
                    time     = k.Time,
                    position = new[] { k.Position.X, k.Position.Y, k.Position.Z },
                    rotation = new[] { k.Rotation.X, k.Rotation.Y, k.Rotation.Z },
                    scale    = new[] { k.Scale.X,    k.Scale.Y,    k.Scale.Z    }
                }).ToList()
            };

            File.WriteAllText(path,
                JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            return path;
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save animation: {ex.Message}");
            return null;
        }
    }

    // ── Timeline ──────────────────────────────────────────────────

    private void DrawTimeline()
    {
        var clip = CurrentClip;
        if (clip == null) return;

        ImGui.Text($"Duration: {clip.Duration:F2}s | Keyframes: {clip.Keyframes.Count}");

        float scrubTime = _previewing ? _previewTime : _currentTime;
        float maxTime   = MathF.Max(_previewDuration, MathF.Max(clip.Duration, 0.001f));

        if (ImGui.SliderFloat("Playhead", ref scrubTime, 0f, maxTime))
        {
            if (_previewing)
            {
                _previewTime = scrubTime;
                TickPreview(0f); // Apply immediately at scrub position
            }
            else
            {
                _currentTime = scrubTime;
                if (clip.Keyframes.Count > 0)
                {
                    var s = SampleAnimation(clip, scrubTime);
                    _selectedEntity.Transform.Position = s.Position;
                    _selectedEntity.Transform.Rotation = s.Rotation;
                    _selectedEntity.Transform.Scale    = s.Scale;
                }
            }
        }

        if (ImGui.BeginChild("TimelineScroll", Vector2.Zero, ImGuiChildFlags.Border))
        {
            float displayTime = _previewing ? _previewTime : _currentTime;
            for (int i = 0; i < clip.Keyframes.Count; i++)
            {
                var kf = clip.Keyframes[i];
                if (ImGui.Selectable($"[{kf.Time:F2}s] Keyframe {i}",
                    MathF.Abs(displayTime - kf.Time) < 0.05f))
                {
                    _selectedEntity.Transform.Position = kf.Position;
                    _selectedEntity.Transform.Rotation = kf.Rotation;
                    _selectedEntity.Transform.Scale    = kf.Scale;
                }
                ImGui.SameLine(150);
                ImGui.TextColored(new Vector4(0.7f, 0.7f, 0.7f, 1f),
                    $"P:{kf.Position.X:F1},{kf.Position.Y:F1},{kf.Position.Z:F1}");
            }
        }
        ImGui.EndChild();
    }

    // ── Helpers ───────────────────────────────────────────────────

    private Entity FindEntity(uint id)
        => _scene.GetAllEntities().FirstOrDefault(e => e.ID == id);

    private static TransformKeyframe SampleAnimation(TransformAnimationClip clip, float time)
    {
        if (clip.Keyframes.Count == 0) return new TransformKeyframe { Scale = Vector3.One };
        if (clip.Keyframes.Count == 1) return clip.Keyframes[0];

        var kfs = clip.Keyframes; // already sorted (OrderBy at capture)
        if (time <= kfs[0].Time)  return kfs[0];
        if (time >= kfs[^1].Time) return kfs[^1];

        for (int i = 0; i < kfs.Count - 1; i++)
        {
            var a = kfs[i]; var b = kfs[i + 1];
            if (time >= a.Time && time <= b.Time)
            {
                float t = (time - a.Time) / (b.Time - a.Time);
                return new TransformKeyframe
                {
                    Time     = time,
                    Position = Vector3.Lerp(a.Position, b.Position, t),
                    Rotation = Vector3.Lerp(a.Rotation, b.Rotation, t),
                    Scale    = Vector3.Lerp(a.Scale,    b.Scale,    t)
                };
            }
        }
        return kfs[^1];
    }

    // ── Hierarchy ─────────────────────────────────────────────────

    private void DrawEntityNode(Entity entity)
    {
        var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;
        if (_selectedEntity == entity) flags |= ImGuiTreeNodeFlags.Selected;
        if (entity.Children.Count == 0) flags |= ImGuiTreeNodeFlags.Leaf;

        bool hasClip = _entityClips.TryGetValue(entity.ID, out var c) && c.Keyframes.Count > 0;
        string label = hasClip
            ? $"\uf111 {entity.Name}###anim_{entity.ID}"
            : $"{entity.Name}###anim_{entity.ID}";

        bool opened = ImGui.TreeNodeEx(label, flags);
        if (ImGui.IsItemClicked())
        {
            // When switching entities mid-recording:
            // 1. Finalize a keyframe for the entity we're leaving
            // 2. Immediately capture a rest keyframe for the new entity
            // Without this, the new entity has 0 keyframes and is ignored during preview.
            if (_recording && _selectedEntity != null && _selectedEntity != entity)
                CaptureKeyframe(_currentTime);

            _selectedEntity = entity;
            _lastPos   = entity.Transform.Position;
            _lastRot   = entity.Transform.Rotation;
            _lastScale = entity.Transform.Scale;

            if (_recording)
                CaptureKeyframe(_currentTime); // rest-pose keyframe for the new entity
        }

        if (opened)
        {
            foreach (var child in entity.Children) DrawEntityNode(child);
            ImGui.TreePop();
        }
    }
}
