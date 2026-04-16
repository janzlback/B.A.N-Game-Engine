using System.Numerics;
using Silk.NET.OpenGL;
using BANEngine.Rendering;
using BANEngine.Scene;

namespace BANEngine.Editor;

/// <summary>
/// Renders translation/rotation/scale gizmos on the selected entity.
/// Drawn as an overlay (no depth test) so it's always visible.
/// </summary>
public class GizmoRenderer : IDisposable
{
    private readonly GL _gl;
    private BANEngine.Rendering.Shader _gizmoShader;

    private BANEngine.Rendering.Mesh _coneMesh;
    private BANEngine.Rendering.Mesh _cylinderMesh;
    private BANEngine.Rendering.Mesh _cubeMesh;

    // Line geometry for axes
    private uint _lineVAO, _lineVBO;

    // Interaction state
    private int _activeAxis = -1; // -1=none, 0=X, 1=Y, 2=Z
    private bool _isDragging;
    private Vector2 _dragStart;
    private Vector2 _accumulatedDelta; // Accumulated mouse delta for infinite drag
    private Vector3 _dragStartPos;
    private Vector3 _dragStartRot;
    private Vector3 _dragStartScale;

    // Colors per axis
    private static readonly Vector4 XAxisColor = new(0.9f, 0.2f, 0.2f, 1.0f); // Red
    private static readonly Vector4 YAxisColor = new(0.2f, 0.9f, 0.2f, 1.0f); // Green
    private static readonly Vector4 ZAxisColor = new(0.2f, 0.4f, 0.9f, 1.0f); // Blue
    private static readonly Vector4 HighlightColor = new(1.0f, 1.0f, 0.3f, 1.0f); // Yellow highlight

    public GizmoRenderer(GL gl)
    {
        _gl = gl;
        CreateShader();
        CreateLineGeometry();
        _coneMesh = BANEngine.Rendering.Mesh.CreateCone(_gl, 16);
        _cylinderMesh = BANEngine.Rendering.Mesh.CreateCylinder(_gl, 16);
        _cubeMesh = BANEngine.Rendering.Mesh.CreateCube(_gl);
    }

    private void CreateShader()
    {
        string vs = @"
#version 330 core
layout(location = 0) in vec3 aPos;

uniform mat4 uViewProjection;
uniform mat4 uModel;
uniform vec4 uColor;

out vec4 vColor;

void main() {
    vColor = uColor;
    gl_Position = uViewProjection * uModel * vec4(aPos, 1.0);
}";

        string fs = @"
#version 330 core
in vec4 vColor;
out vec4 FragColor;

void main() {
    FragColor = vColor;
}";

        _gizmoShader = new BANEngine.Rendering.Shader(_gl, vs, fs);
    }

    private unsafe void CreateLineGeometry()
    {
        // Simple line from origin to (1,0,0) - we'll rotate/scale it per axis
        float[] lineVerts = {
            0, 0, 0,
            1, 0, 0,
        };

        _lineVAO = _gl.GenVertexArray();
        _lineVBO = _gl.GenBuffer();

        _gl.BindVertexArray(_lineVAO);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _lineVBO);

        fixed (float* ptr = lineVerts)
        {
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(lineVerts.Length * sizeof(float)),
                ptr, BufferUsageARB.StaticDraw);
        }

        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);

        _gl.BindVertexArray(0);
    }

    /// <summary>
    /// Draw gizmos on the selected entity.
    /// </summary>
    public void Draw(Entity entity, EditorCamera camera, GizmoMode mode)
    {
        if (entity == null) return;

        _gl.Enable(EnableCap.DepthTest);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        _gl.Disable(EnableCap.CullFace);
        _gl.LineWidth(3.0f);

        _gizmoShader.Use();
        var vp = camera.ViewProjectionMatrix;
        _gizmoShader.SetMat4("uViewProjection", vp);

        // Always use world-space position so gizmo sits on the entity even when it has a parent
        var entityPos = entity.Transform.WorldMatrix.Translation;

        if (entity.HasComponent<CameraComponent>())
        {
            DrawCameraFrustum(entity, camera);

            // Draw a camera body
            var camScale = Matrix4x4.CreateScale(0.3f, 0.3f, 0.5f);
            var model = camScale * entity.Transform.WorldMatrix;
            _gizmoShader.SetMat4("uModel", model);
            _gizmoShader.SetVec4("uColor", new Vector4(0.4f, 0.4f, 0.4f, 1.0f));
            _cubeMesh.Draw();
        }

        if (entity.HasComponent<BoxColliderComponent>())
            DrawBoxCollider(entity, camera);

        if (entity.HasComponent<LightComponent>())
            DrawLightGizmo(entity, camera);

        if (entity.HasComponent<AudioSourceComponent>())
            DrawAudioSource(entity, camera);

        // Scale gizmo based on distance from camera so it's always the same screen size
        float dist = Vector3.Distance(camera.Position, entityPos);
        float gizmoScale = dist * 0.15f;
        gizmoScale = Math.Clamp(gizmoScale, 0.5f, 50f);

        switch (mode)
        {
            case GizmoMode.Translate:
                DrawTranslateGizmo(entity, entityPos, gizmoScale);
                break;
            case GizmoMode.Rotate:
                DrawRotateGizmo(entityPos, gizmoScale);
                break;
            case GizmoMode.Scale:
                DrawScaleGizmo(entity, entityPos, gizmoScale);
                break;
        }

        _gl.LineWidth(1.0f);
        _gl.Enable(EnableCap.CullFace);
    }

    private unsafe void DrawLine(Vector3 start, Vector3 end, Vector4 color)
    {
        float[] pts = { start.X, start.Y, start.Z, end.X, end.Y, end.Z };
        _gl.BindVertexArray(_lineVAO);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _lineVBO);
        fixed(float* p = pts)
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(pts.Length * sizeof(float)), p, BufferUsageARB.StreamDraw);
        _gizmoShader.SetVec4("uColor", color);
        _gizmoShader.SetMat4("uModel", Matrix4x4.Identity);
        _gl.DrawArrays(Silk.NET.OpenGL.PrimitiveType.Lines, 0, 2);
    }

    private void DrawCameraFrustum(Entity entity, EditorCamera editorCamera)
    {
        var cam = entity.GetComponent<CameraComponent>();
        Matrix4x4.Invert(cam.GetProjectionMatrix(editorCamera.AspectRatio), out var invProj);

        Vector3[] corners = new Vector3[8];
        int i = 0;
        for (int z = 0; z < 2; z++)
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                {
                    // Map Z from [-1, 1] for OpenGL NDC
                    Vector4 pt = Vector4.Transform(new Vector4((x * 2 - 1), (y * 2 - 1), (z * 2 - 1), 1), invProj);
                    corners[i++] = new Vector3(pt.X / pt.W, pt.Y / pt.W, pt.Z / pt.W);
                }

        var wMat = entity.Transform.WorldMatrix;
        for (int c = 0; c < 8; c++)
            corners[c] = Vector3.Transform(corners[c], wMat);

        Vector4 clr = new Vector4(1, 1, 1, 0.7f);
        DrawLine(corners[0], corners[1], clr); DrawLine(corners[1], corners[3], clr);
        DrawLine(corners[3], corners[2], clr); DrawLine(corners[2], corners[0], clr);
        DrawLine(corners[4], corners[5], clr); DrawLine(corners[5], corners[7], clr);
        DrawLine(corners[7], corners[6], clr); DrawLine(corners[6], corners[4], clr);
        DrawLine(corners[0], corners[4], clr); DrawLine(corners[1], corners[5], clr);
        DrawLine(corners[2], corners[6], clr); DrawLine(corners[3], corners[7], clr);
    }

    private void DrawBoxCollider(Entity entity, EditorCamera editorCamera)
    {
        var box = entity.GetComponent<BoxColliderComponent>();
        var halfSizes = box.Size * 0.5f;
        var center = box.Center;

        Vector3[] corners = new Vector3[8]
        {
            center + new Vector3(-halfSizes.X, -halfSizes.Y, -halfSizes.Z),
            center + new Vector3( halfSizes.X, -halfSizes.Y, -halfSizes.Z),
            center + new Vector3( halfSizes.X,  halfSizes.Y, -halfSizes.Z),
            center + new Vector3(-halfSizes.X,  halfSizes.Y, -halfSizes.Z),
            center + new Vector3(-halfSizes.X, -halfSizes.Y,  halfSizes.Z),
            center + new Vector3( halfSizes.X, -halfSizes.Y,  halfSizes.Z),
            center + new Vector3( halfSizes.X,  halfSizes.Y,  halfSizes.Z),
            center + new Vector3(-halfSizes.X,  halfSizes.Y,  halfSizes.Z),
        };

        var wMat = entity.Transform.WorldMatrix;
        for (int c = 0; c < 8; c++)
            corners[c] = Vector3.Transform(corners[c], wMat);

        Vector4 clr = new Vector4(0.2f, 1.0f, 0.2f, 1.0f); // Green for colliders
        DrawLine(corners[0], corners[1], clr); DrawLine(corners[1], corners[2], clr);
        DrawLine(corners[2], corners[3], clr); DrawLine(corners[3], corners[0], clr);
        DrawLine(corners[4], corners[5], clr); DrawLine(corners[5], corners[6], clr);
        DrawLine(corners[6], corners[7], clr); DrawLine(corners[7], corners[4], clr);
        DrawLine(corners[0], corners[4], clr); DrawLine(corners[1], corners[5], clr);
        DrawLine(corners[2], corners[6], clr); DrawLine(corners[3], corners[7], clr);
    }

    private void DrawLightGizmo(Entity entity, EditorCamera editorCamera)
    {
        var light = entity.GetComponent<LightComponent>();
        Vector4 clr = new Vector4(1.0f, 0.9f, 0.2f, 1.0f); // Yellowish

        if (light.Type == LightType.Point)
        {
            DrawCircle(entity.Transform.Position, light.Range, 0, clr, 32);
            DrawCircle(entity.Transform.Position, light.Range, 1, clr, 32);
            DrawCircle(entity.Transform.Position, light.Range, 2, clr, 32);
        }
        else if (light.Type == LightType.Spot)
        {
            float len = light.Range;
            float r = MathF.Tan(light.SpotAngle * MathF.PI / 180f) * len;
            var wMat = entity.Transform.WorldMatrix;
            var tip = Vector3.Transform(Vector3.Zero, wMat);
            DrawLine(tip, Vector3.Transform(new Vector3(-r, 0, len), wMat), clr);
            DrawLine(tip, Vector3.Transform(new Vector3(r, 0, len), wMat), clr);
            DrawLine(tip, Vector3.Transform(new Vector3(0, -r, len), wMat), clr);
            DrawLine(tip, Vector3.Transform(new Vector3(0, r, len), wMat), clr);
        }
    }

    private void DrawAudioSource(Entity entity, EditorCamera editorCamera)
    {
        var audio = entity.GetComponent<AudioSourceComponent>();
        Vector4 minClr = new Vector4(0.2f, 0.7f, 1.0f, 1.0f); 
        Vector4 maxClr = new Vector4(0.1f, 0.3f, 1.0f, 0.5f); 

        DrawCircle(entity.Transform.Position, audio.MinDistance, 0, minClr, 32);
        DrawCircle(entity.Transform.Position, audio.MinDistance, 1, minClr, 32);
        DrawCircle(entity.Transform.Position, audio.MinDistance, 2, minClr, 32);

        DrawCircle(entity.Transform.Position, audio.MaxDistance, 0, maxClr, 32);
        DrawCircle(entity.Transform.Position, audio.MaxDistance, 1, maxClr, 32);
        DrawCircle(entity.Transform.Position, audio.MaxDistance, 2, maxClr, 32);
    }

    private void DrawTranslateGizmo(Entity entity, Vector3 position, float scale)
    {
        var axisX = GetAxisDirectionWorld(entity, 0);
        var axisY = GetAxisDirectionWorld(entity, 1);
        var axisZ = GetAxisDirectionWorld(entity, 2);

        var rotX = AxisToRotationMatrix(axisX);
        var rotY = AxisToRotationMatrix(axisY);
        var rotZ = AxisToRotationMatrix(axisZ);

        DrawAxis(position, scale, rotX, _activeAxis == 0 ? HighlightColor : XAxisColor);
        DrawAxis(position, scale, rotY, _activeAxis == 1 ? HighlightColor : YAxisColor);
        DrawAxis(position, scale, rotZ, _activeAxis == 2 ? HighlightColor : ZAxisColor);

        _gl.LineWidth(5.0f);
        DrawArrowHead(position, scale, rotX, _activeAxis == 0 ? HighlightColor : XAxisColor);
        DrawArrowHead(position, scale, rotY, _activeAxis == 1 ? HighlightColor : YAxisColor);
        DrawArrowHead(position, scale, rotZ, _activeAxis == 2 ? HighlightColor : ZAxisColor);
        _gl.LineWidth(3.0f);
    }

    private void DrawRotateGizmo(Vector3 position, float scale)
    {
        Vector4 xClr = _activeAxis == 0 ? HighlightColor : XAxisColor;
        Vector4 yClr = _activeAxis == 1 ? HighlightColor : YAxisColor;
        Vector4 zClr = _activeAxis == 2 ? HighlightColor : ZAxisColor;
        
        float r = scale;
        int segments = 48;

        // Draw 3 layers for "thickness"
        DrawCircle(position, r * 0.98f, 0, xClr, segments);
        DrawCircle(position, r, 0, xClr, segments);
        DrawCircle(position, r * 1.02f, 0, xClr, segments);

        DrawCircle(position, r * 0.98f, 1, yClr, segments);
        DrawCircle(position, r, 1, yClr, segments);
        DrawCircle(position, r * 1.02f, 1, yClr, segments);

        DrawCircle(position, r * 0.98f, 2, zClr, segments);
        DrawCircle(position, r, 2, zClr, segments);
        DrawCircle(position, r * 1.02f, 2, zClr, segments);
    }

    private void DrawScaleGizmo(Entity entity, Vector3 position, float scale)
    {
        var axisX = GetAxisDirectionWorld(entity, 0);
        var axisY = GetAxisDirectionWorld(entity, 1);
        var axisZ = GetAxisDirectionWorld(entity, 2);

        var rotX = AxisToRotationMatrix(axisX);
        var rotY = AxisToRotationMatrix(axisY);
        var rotZ = AxisToRotationMatrix(axisZ);

        DrawAxis(position, scale, rotX, _activeAxis == 0 ? HighlightColor : XAxisColor);
        DrawAxis(position, scale, rotY, _activeAxis == 1 ? HighlightColor : YAxisColor);
        DrawAxis(position, scale, rotZ, _activeAxis == 2 ? HighlightColor : ZAxisColor);

        _gl.LineWidth(6.0f);
        DrawScaleEndpoint(position, scale, axisX, _activeAxis == 0 ? HighlightColor : XAxisColor);
        DrawScaleEndpoint(position, scale, axisY, _activeAxis == 1 ? HighlightColor : YAxisColor);
        DrawScaleEndpoint(position, scale, axisZ, _activeAxis == 2 ? HighlightColor : ZAxisColor);
        _gl.LineWidth(3.0f);

        var centerScale = Matrix4x4.CreateScale(scale * 0.2f);
        _gizmoShader.SetVec4("uColor", _activeAxis == 3 ? HighlightColor : new Vector4(0.9f, 0.9f, 0.9f, 1));
        _gizmoShader.SetMat4("uModel", centerScale * Matrix4x4.CreateTranslation(position));
        _cubeMesh.Draw();
    }

    private void DrawAxis(Vector3 position, float scale, Matrix4x4 rotation, Vector4 color)
    {
        var rotToX = Matrix4x4.CreateRotationZ(-MathF.PI / 2f);
        var cylinderScale = Matrix4x4.CreateScale(scale * 0.05f, scale, scale * 0.05f);
        var toHalf = Matrix4x4.CreateTranslation(new Vector3(0, scale * 0.5f, 0));
        
        var model = cylinderScale * toHalf * rotToX * rotation * Matrix4x4.CreateTranslation(position);
        _gizmoShader.SetMat4("uModel", model);
        _gizmoShader.SetVec4("uColor", color);
        _cylinderMesh.Draw();
    }

    private void DrawArrowHead(Vector3 position, float scale, Matrix4x4 rotation, Vector4 color)
    {
        var rotToX = Matrix4x4.CreateRotationZ(-MathF.PI / 2f);
        var coneScale = Matrix4x4.CreateScale(scale * 0.15f, scale * 0.3f, scale * 0.15f);
        var toTip = Matrix4x4.CreateTranslation(new Vector3(0, scale, 0));
        
        var model = coneScale * toTip * rotToX * rotation * Matrix4x4.CreateTranslation(position);
        _gizmoShader.SetMat4("uModel", model);
        _gizmoShader.SetVec4("uColor", color);
        _coneMesh.Draw();
    }

    private void DrawScaleEndpoint(Vector3 position, float scale, Vector3 axis, Vector4 color)
    {
        var cubeScale = Matrix4x4.CreateScale(scale * 0.15f);
        var toTip = Matrix4x4.CreateTranslation(axis * scale);
        
        var model = cubeScale * toTip * Matrix4x4.CreateTranslation(position);
        _gizmoShader.SetMat4("uModel", model);
        _gizmoShader.SetVec4("uColor", color);
        _cubeMesh.Draw();
    }

    private unsafe void DrawCircle(Vector3 center, float radius, int axis, Vector4 color, int segments)
    {
        // Generate circle vertices on the fly
        float[] circleVerts = new float[(segments + 1) * 3];
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * MathF.PI * 2;
            float c = MathF.Cos(angle) * radius;
            float s = MathF.Sin(angle) * radius;

            int idx = i * 3;
            switch (axis)
            {
                case 0: // X rotation - YZ plane
                    circleVerts[idx] = 0; circleVerts[idx + 1] = c; circleVerts[idx + 2] = s;
                    break;
                case 1: // Y rotation - XZ plane
                    circleVerts[idx] = c; circleVerts[idx + 1] = 0; circleVerts[idx + 2] = s;
                    break;
                case 2: // Z rotation - XY plane
                    circleVerts[idx] = c; circleVerts[idx + 1] = s; circleVerts[idx + 2] = 0;
                    break;
            }
        }

        uint circleVAO = _gl.GenVertexArray();
        uint circleVBO = _gl.GenBuffer();

        _gl.BindVertexArray(circleVAO);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, circleVBO);

        fixed (float* ptr = circleVerts)
        {
            _gl.BufferData(BufferTargetARB.ArrayBuffer,
                (nuint)(circleVerts.Length * sizeof(float)), ptr, BufferUsageARB.StreamDraw);
        }

        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);

        var model = Matrix4x4.CreateTranslation(center);
        _gizmoShader.SetMat4("uModel", model);
        _gizmoShader.SetVec4("uColor", color);

        _gl.DrawArrays(Silk.NET.OpenGL.PrimitiveType.LineStrip, 0, (uint)(segments + 1));

        _gl.BindVertexArray(0);
        _gl.DeleteBuffer(circleVBO);
        _gl.DeleteVertexArray(circleVAO);
    }

    /// <summary>
    /// Handle mouse interaction with gizmo axes.
    /// Returns true if gizmo is consuming the input.
    /// </summary>
    public bool HandleInput(Entity entity, EditorCamera camera, GizmoMode mode,
        Vector2 mousePos, Vector2 viewportPos, Vector2 viewportSize, bool isViewportHovered)
    {
        if (entity == null) return false;

        var io = ImGuiNET.ImGui.GetIO();

        // Always use world-space position so handles stay on the actual object
        var worldPos = entity.Transform.WorldMatrix.Translation;

        if (!_isDragging && isViewportHovered)
        {
            _activeAxis = GetHoveredAxis(entity, camera, mousePos, viewportPos, viewportSize, mode);

            if (_activeAxis >= 0 && ImGuiNET.ImGui.IsMouseClicked(ImGuiNET.ImGuiMouseButton.Left))
            {
                _isDragging = true;
                _dragStart = mousePos;
                _accumulatedDelta = Vector2.Zero;
                // Snapshot world position for translate; local rot/scale for rotate/scale
                _dragStartPos   = worldPos;
                _dragStartRot   = entity.Transform.Rotation;
                _dragStartScale = entity.Transform.Scale;
            }
        }

        if (_isDragging && _activeAxis >= 0)
        {
            var deltaFrame = io.MouseDelta;
            if (Math.Abs(deltaFrame.X) > 200 || Math.Abs(deltaFrame.Y) > 200)
                deltaFrame = Vector2.Zero;

            _accumulatedDelta += deltaFrame;
            var delta = _accumulatedDelta;
            float sensitivity;

            switch (mode)
            {
                case GizmoMode.Translate:
                    float dist = Vector3.Distance(camera.Position, worldPos);
                    sensitivity = 0.0008f * dist;
                    var moveDir = GetAxisDirectionWorld(entity, _activeAxis);
                    // Project using WORLD start pos so screen projection is accurate
                    var screenStart = WorldToScreen(_dragStartPos, camera.ViewProjectionMatrix, viewportPos, viewportSize);
                    var screenEnd   = WorldToScreen(_dragStartPos + moveDir, camera.ViewProjectionMatrix, viewportPos, viewportSize);

                    if (screenStart.HasValue && screenEnd.HasValue)
                    {
                        var axisScreenVec = screenEnd.Value - screenStart.Value;
                        if (axisScreenVec.LengthSquared() > 0.001f)
                        {
                            var screenDir   = Vector2.Normalize(axisScreenVec);
                            float moveDelta = Vector2.Dot(delta, screenDir) * sensitivity;
                            // Compute new world position then convert back to local
                            var newWorldPos = _dragStartPos + moveDir * moveDelta;
                            entity.Transform.Position = WorldPosToLocal(entity, newWorldPos);
                        }
                    }
                    break;

                case GizmoMode.Rotate:
                    sensitivity = 0.25f;
                    float rotDelta = 0;
                    if (_activeAxis == 0)      rotDelta = (delta.X - delta.Y) * sensitivity;
                    else if (_activeAxis == 1) rotDelta =  delta.X * sensitivity;
                    else if (_activeAxis == 2) rotDelta = -delta.Y * sensitivity;

                    var rot = _dragStartRot;
                    if (_activeAxis == 0)      rot.X += rotDelta;
                    else if (_activeAxis == 1) rot.Y += rotDelta;
                    else if (_activeAxis == 2) rot.Z += rotDelta;
                    entity.Transform.Rotation = rot;
                    break;

                case GizmoMode.Scale:
                    sensitivity = 0.003f;
                    float scaleDelta = 0;
                    if (_activeAxis == 0)      scaleDelta =  delta.X * sensitivity;
                    else if (_activeAxis == 1) scaleDelta = -delta.Y * sensitivity;
                    else if (_activeAxis == 2) scaleDelta =  delta.X * sensitivity;

                    var s = _dragStartScale;
                    if (_activeAxis == 0)      s.X = Math.Max(0.01f, s.X + scaleDelta);
                    else if (_activeAxis == 1) s.Y = Math.Max(0.01f, s.Y + scaleDelta);
                    else if (_activeAxis == 2) s.Z = Math.Max(0.01f, s.Z + scaleDelta);
                    else if (_activeAxis == 3)
                    {
                        float uDelta = (delta.X - delta.Y) * 0.5f * sensitivity;
                        s.X = Math.Max(0.01f, s.X + uDelta);
                        s.Y = Math.Max(0.01f, s.Y + uDelta);
                        s.Z = Math.Max(0.01f, s.Z + uDelta);
                    }
                    entity.Transform.Scale = s;
                    break;
            }

            if (ImGuiNET.ImGui.IsMouseReleased(ImGuiNET.ImGuiMouseButton.Left))
            {
                _isDragging = false;
                _activeAxis = -1;
            }
            else
            {
                var dispSize = io.DisplaySize;
                bool wrapped = false;
                var newPos = mousePos;

                if (mousePos.X <= 2)                   { newPos.X = dispSize.X - 5; wrapped = true; }
                else if (mousePos.X >= dispSize.X - 2) { newPos.X = 5;              wrapped = true; }
                if (mousePos.Y <= 2)                   { newPos.Y = dispSize.Y - 5; wrapped = true; }
                else if (mousePos.Y >= dispSize.Y - 2) { newPos.Y = 5;              wrapped = true; }

                if (wrapped)
                {
                    var mouse = BANEngine.Core.Engine.Instance.Input.Mice[0];
                    mouse.Position = new System.Numerics.Vector2(newPos.X, newPos.Y);
                    _dragStart = newPos;
                }
            }

            return true;
        }

        if (ImGuiNET.ImGui.IsMouseReleased(ImGuiNET.ImGuiMouseButton.Left))
            _isDragging = false;

        return false;
    }

    /// <summary>Converts a world-space position back to the entity's local space.</summary>
    private static Vector3 WorldPosToLocal(Entity entity, Vector3 worldPos)
    {
        if (entity.Parent == null) return worldPos;
        if (Matrix4x4.Invert(entity.Parent.Transform.WorldMatrix, out var invParent))
            return Vector3.Transform(worldPos, invParent);
        return worldPos;
    }

    private Vector3 GetAxisDirection(int axis) => axis switch
    {
        0 => Vector3.UnitX,
        1 => Vector3.UnitY,
        2 => Vector3.UnitZ,
        _ => Vector3.Zero
    };

    // Builds a rotation matrix that aligns the local +X axis (used by DrawAxis) to the given world direction.
    private static Matrix4x4 AxisToRotationMatrix(Vector3 dir)
    {
        // DrawAxis draws along local +Y after a rotToX transform inside it, 
        // but we pass a rotation matrix that pre-rotates the gizmo.
        // We need: Identity rotated so that +X maps to dir.
        // Use Rodrigues: rotate from UnitX to dir.
        var from = Vector3.UnitX;
        dir = Vector3.Normalize(dir);
        float dot = Vector3.Dot(from, dir);
        if (dot > 0.9999f) return Matrix4x4.Identity;
        if (dot < -0.9999f) return Matrix4x4.CreateRotationZ(MathF.PI);
        var axis = Vector3.Normalize(Vector3.Cross(from, dir));
        float angle = MathF.Acos(Math.Clamp(dot, -1f, 1f));
        return Matrix4x4.CreateFromAxisAngle(axis, angle);
    }

    // Returns the axis direction in WORLD space using the entity's local axes (so gizmo follows object rotation).
    private Vector3 GetAxisDirectionWorld(Entity entity, int axis)
    {
        var world = entity.Transform.WorldMatrix;
        // In System.Numerics row-major, the local axes are the rows of the matrix (before translation).
        return axis switch
        {
            0 => Vector3.Normalize(new Vector3(world.M11, world.M12, world.M13)), // local X in world
            1 => Vector3.Normalize(new Vector3(world.M21, world.M22, world.M23)), // local Y in world
            2 => Vector3.Normalize(new Vector3(world.M31, world.M32, world.M33)), // local Z in world
            _ => Vector3.Zero
        };
    }

    /// <summary>
    /// Simple screen-space axis hit test.
    /// Projects each axis endpoint to screen space and checks proximity.
    /// </summary>
    private int GetHoveredAxis(Entity entity, EditorCamera camera, Vector2 mousePos,
        Vector2 viewportPos, Vector2 viewportSize, GizmoMode mode)
    {
        var entityPos = entity.Transform.WorldMatrix.Translation;
        float dist = Vector3.Distance(camera.Position, entityPos);
        float gizmoLen = dist * 0.15f;
        gizmoLen = Math.Clamp(gizmoLen, 0.5f, 50f);

        var vp = camera.ViewProjectionMatrix;
        var screenCenter = WorldToScreen(entityPos, vp, viewportPos, viewportSize);

        if (mode == GizmoMode.Scale && screenCenter.HasValue)
        {
            if (Vector2.Distance(mousePos, screenCenter.Value) < 18.0f)
                return 3;
        }

        int bestAxis = -1;
        float bestScore = float.MaxValue;

        for (int i = 0; i < 3; i++)
        {
            // Use local (object-space) axis directions so hit-test matches the drawn gizmo
            var localAxis = GetAxisDirectionWorld(entity, i);

            if (mode == GizmoMode.Rotate)
            {
                if (!screenCenter.HasValue) continue;

                const int sampleCount = 32;
                float minDistToRing = float.MaxValue;

                for (int s = 0; s < sampleCount; s++)
                {
                    float angle = s * MathF.PI * 2f / sampleCount;
                    float c = MathF.Cos(angle) * gizmoLen;
                    float si = MathF.Sin(angle) * gizmoLen;

                    // axis 0 → ring in YZ plane, axis 1 → XZ plane, axis 2 → XY plane (world-aligned for rotate)
                    Vector3 ringPt = i switch
                    {
                        0 => entityPos + new Vector3(0, c, si),
                        1 => entityPos + new Vector3(c, 0, si),
                        _ => entityPos + new Vector3(c, si, 0),
                    };

                    var screenPt = WorldToScreen(ringPt, vp, viewportPos, viewportSize);
                    if (!screenPt.HasValue) continue;

                    float d = Vector2.Distance(mousePos, screenPt.Value);
                    if (d < minDistToRing) minDistToRing = d;
                }

                if (minDistToRing < 16.0f && minDistToRing < bestScore)
                {
                    bestScore = minDistToRing;
                    bestAxis = i;
                }
            }
            else
            {
                // Use the entity's local axis direction for translate/scale hit detection
                var axisEnd = entityPos + localAxis * gizmoLen;
                var screenStart = WorldToScreen(entityPos, vp, viewportPos, viewportSize);
                var screenEnd   = WorldToScreen(axisEnd, vp, viewportPos, viewportSize);

                if (!screenStart.HasValue || !screenEnd.HasValue) continue;

                float distToLine = DistancePointToSegment(mousePos, screenStart.Value, screenEnd.Value);
                if (distToLine < 18.0f && distToLine < bestScore)
                {
                    bestScore = distToLine;
                    bestAxis = i;
                }
            }
        }

        return bestAxis;
    }

    private Vector2? WorldToScreen(Vector3 worldPos, Matrix4x4 viewProj, Vector2 vpPos, Vector2 vpSize)
    {
        var clip = Vector4.Transform(new Vector4(worldPos, 1), viewProj);
        if (clip.W <= 0) return null;

        var ndc = new Vector3(clip.X / clip.W, clip.Y / clip.W, clip.Z / clip.W);
        float screenX = vpPos.X + (ndc.X * 0.5f + 0.5f) * vpSize.X;
        float screenY = vpPos.Y + (1.0f - (ndc.Y * 0.5f + 0.5f)) * vpSize.Y;

        return new Vector2(screenX, screenY);
    }

    private float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var ap = p - a;
        float t = Vector2.Dot(ap, ab) / Vector2.Dot(ab, ab);
        t = Math.Clamp(t, 0, 1);
        var closest = a + ab * t;
        return Vector2.Distance(p, closest);
    }

    public void Dispose()
    {
        _gizmoShader?.Dispose();
        _gl.DeleteVertexArray(_lineVAO);
        _gl.DeleteBuffer(_lineVBO);
        _coneMesh?.Dispose();
        _cylinderMesh?.Dispose();
        _cubeMesh?.Dispose();
    }
}
