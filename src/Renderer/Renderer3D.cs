using System.Numerics;
using Silk.NET.OpenGL;
using BANEngine.Core;
using BANEngine.Scene;
using System.Linq;

namespace BANEngine.Rendering;

public class Renderer3D : IDisposable
{
    private readonly GL _gl;
    private Shader _defaultShader;
    private Shader _shadowShader;
    private Texture _whiteTexture;
    private MaterialLibrary _materialLib;

    // Shadow map
    private uint _shadowFBO;
    private uint _shadowDepthTexture;
    private Matrix4x4 _lightSpaceMatrix = Matrix4x4.Identity;
    private const uint SHADOW_WIDTH = 2048, SHADOW_HEIGHT = 2048;

    // Primitive meshes
    private Mesh _cubeMesh;
    private Mesh _sphereMesh;
    private Mesh _planeMesh;
    private Mesh _cylinderMesh;

    // Custom imported meshes
    private readonly Dictionary<uint, Mesh> _meshes = new();
    private uint _nextMeshId = 1;

    public Renderer3D(GL gl)
    {
        _gl = gl;
        Init();
    }

    private void Init()
    {
        _gl.Enable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.CullFace);
        _gl.CullFace(TriangleFace.Back);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        // ── Main shader (with shadow map support) ──────────────────────────
        string vs = @"
#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aTexCoords;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;
uniform mat4 uLightSpaceMatrix;

out vec3 vWorldPos;
out vec3 vNormal;
out vec2 vTexCoords;
out vec4 vLightSpaceFragPos;

void main() {
    vec4 worldPos = uModel * vec4(aPos, 1.0);
    vWorldPos = worldPos.xyz;
    vNormal = mat3(transpose(inverse(uModel))) * aNormal;
    vTexCoords = aTexCoords;
    vLightSpaceFragPos = uLightSpaceMatrix * worldPos;
    gl_Position = uProjection * uView * worldPos;
}";

        string fs = @"
#version 330 core
in vec3 vWorldPos;
in vec3 vNormal;
in vec2 vTexCoords;
in vec4 vLightSpaceFragPos;

out vec4 FragColor;

#define MAX_LIGHTS 8
struct Light {
    int type;
    vec3 position;
    vec3 direction;
    vec3 color;
    float intensity;
    float range;
    float spotAngle;
};

uniform vec4 uAlbedoColor;
uniform int uHasTexture;
uniform sampler2D uAlbedoMap;
uniform float uMetallic;
uniform float uRoughness;
uniform float uAO;
uniform vec2 uTiling;
uniform vec2 uOffset;

uniform vec3 uViewPos;
uniform int uSelected;
uniform int uReceiveShadows;
uniform sampler2D uShadowMap;

uniform int uLightCount;
uniform Light uLights[MAX_LIGHTS];

float CalcShadow(vec4 fragPosLS, vec3 N, vec3 L) {
    if (uReceiveShadows == 0) return 0.0;

    // Perspective divide -> NDC [-1,1]
    vec3 proj = fragPosLS.xyz / fragPosLS.w;
    // Remap to [0,1] for texture sampling
    proj = proj * 0.5 + 0.5;

    // Fragments outside the shadow frustum are always lit
    if (proj.z > 1.0) return 0.0;
    if (proj.x < 0.0 || proj.x > 1.0 || proj.y < 0.0 || proj.y > 1.0) return 0.0;

    // Slope-scaled depth bias to fight shadow acne
    float bias = max(0.05 * (1.0 - dot(N, L)), 0.005);

    // 3x3 PCF for smooth shadow edges
    float shadow = 0.0;
    vec2 texelSize = vec2(1.0 / 2048.0);
    for (int x = -1; x <= 1; ++x) {
        for (int y = -1; y <= 1; ++y) {
            float depth = texture(uShadowMap, proj.xy + vec2(x, y) * texelSize).r;
            shadow += (proj.z - bias) > depth ? 1.0 : 0.0;
        }
    }
    return shadow / 9.0;
}

void main() {
    vec3 N = normalize(vNormal);
    vec3 V = normalize(uViewPos - vWorldPos);

    vec4 baseColor = uAlbedoColor;
    if (uHasTexture == 1) {
        vec2 uv = vTexCoords * uTiling + uOffset;
        baseColor *= texture(uAlbedoMap, uv);
    }
    
    vec3 ambient = 0.15 * baseColor.rgb * uAO;
    vec3 totalDiffuse = vec3(0.0);
    vec3 totalSpecular = vec3(0.0);

    // Only the first active light casts shadows
    vec3 primaryL = vec3(0.0, 1.0, 0.0);
    if (uLightCount > 0) {
        primaryL = uLights[0].type == 0 ? normalize(-uLights[0].direction) : normalize(uLights[0].position - vWorldPos);
    }
    float shadow = CalcShadow(vLightSpaceFragPos, N, primaryL);

    for(int i = 0; i < uLightCount; ++i) {
        Light light = uLights[i];
        vec3 L;
        float attenuation = 1.0;
        
        if (light.type == 0) { // Directional
            L = normalize(-light.direction);
        } else { // Point / Spot
            L = normalize(light.position - vWorldPos);
            float dist = length(light.position - vWorldPos);
            attenuation = clamp(1.0 - (dist * dist) / (light.range * light.range), 0.0, 1.0);
            attenuation *= attenuation;
            
            if (light.type == 2) { // Spot
                float theta = dot(L, normalize(-light.direction));
                float epsilon = cos(radians(light.spotAngle - 5.0)) - cos(radians(light.spotAngle));
                float intensity = clamp((theta - cos(radians(light.spotAngle))) / epsilon, 0.0, 1.0);
                attenuation *= intensity;
            }
        }
        
        vec3 H = normalize(L + V);
        
        float diff = max(dot(N, L), 0.0);
        vec3 diffuse = diff * baseColor.rgb * light.color * light.intensity * attenuation;
        
        float spec = pow(max(dot(N, H), 0.0), mix(8.0, 256.0, 1.0 - uRoughness));
        vec3 specular = spec * light.color * mix(0.04, 1.0, uMetallic) * light.intensity * attenuation;
        
        if (i == 0) {
            totalDiffuse += (1.0 - shadow) * diffuse;
            totalSpecular += (1.0 - shadow) * specular;
        } else {
            totalDiffuse += diffuse;
            totalSpecular += specular;
        }
    }

    vec3 result = ambient + totalDiffuse + totalSpecular;

    // Selection highlight
    if (uSelected == 1) {
        result = mix(result, vec3(0.2, 0.5, 1.0), 0.15);
    }

    FragColor = vec4(result, baseColor.a);
}";

        _defaultShader = new Shader(_gl, vs, fs);

        // ── Shadow-pass shader (depth only) ────────────────────────────────
        string shadowVS = @"
#version 330 core
layout(location = 0) in vec3 aPos;
uniform mat4 uModel;
uniform mat4 uLightSpaceMatrix;
void main() {
    gl_Position = uLightSpaceMatrix * uModel * vec4(aPos, 1.0);
}";
        string shadowFS = @"
#version 330 core
void main() { }";
        _shadowShader = new Shader(_gl, shadowVS, shadowFS);

        // ── Shadow map FBO ─────────────────────────────────────────────────
        _shadowDepthTexture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _shadowDepthTexture);
        unsafe
        {
            _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent,
                SHADOW_WIDTH, SHADOW_HEIGHT, 0,
                PixelFormat.DepthComponent, PixelType.Float, null);
        }
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToBorder);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToBorder);
        unsafe
        {
            float* border = stackalloc float[] { 1f, 1f, 1f, 1f };
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBorderColor, border);
        }

        _shadowFBO = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _shadowFBO);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
            TextureTarget.Texture2D, _shadowDepthTexture, 0);
        _gl.DrawBuffer(DrawBufferMode.None);
        _gl.ReadBuffer(ReadBufferMode.None);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        // ── Primitives & defaults ──────────────────────────────────────────
        _cubeMesh = Mesh.CreateCube(_gl);
        _sphereMesh = Mesh.CreateSphere(_gl);
        _planeMesh = Mesh.CreatePlane(_gl);
        _cylinderMesh = Mesh.CreateCylinder(_gl);
        _whiteTexture = Texture.CreateWhite(_gl);
        _materialLib = new MaterialLibrary();

        Logger.Success("Renderer3D initialized");
    }

    public uint RegisterMesh(Mesh mesh)
    {
        uint id = _nextMeshId++;
        _meshes[id] = mesh;
        return id;
    }

    public Mesh GetMesh(uint id) => _meshes.TryGetValue(id, out var m) ? m : null;

    public Mesh GetPrimitiveMesh(BANEngine.Scene.PrimitiveType type) => type switch
    {
        BANEngine.Scene.PrimitiveType.Cube => _cubeMesh,
        BANEngine.Scene.PrimitiveType.Sphere => _sphereMesh,
        BANEngine.Scene.PrimitiveType.Plane => _planeMesh,
        BANEngine.Scene.PrimitiveType.Cylinder => _cylinderMesh,
        _ => _cubeMesh
    };

    /// <summary>
    /// Two-pass rendering: shadow map pass then lit scene pass.
    /// targetFBO / viewportW / viewportH tell us which FBO to restore after the shadow pass.
    /// </summary>
    public void RenderScene(GameScene scene, EditorCamera camera, uint selectedEntityId = 0,
        uint targetFBO = 0, uint viewportWidth = 800, uint viewportHeight = 600)
    {
        // ── Gather light info ──────────────────────────────────────────────
        var lightDir = Vector3.Normalize(new Vector3(0.5f, -1.0f, 0.3f));
        var lightColor = Vector3.One;
        float lightIntensity = 1.0f;
        int lightType = 0;
        Vector3 lightPosInScene = camera.Position + camera.Forward * 20.0f - lightDir * 50.0f;
        float lightRange = 20.0f;
        float spotAngle = 30.0f;

        var activeLights = scene.GetEntitiesWithComponent<LightComponent>()
                                .Where(e => e.Active).Take(8).ToList();

        if (activeLights.Count > 0)
        {
            var pLight = activeLights[0].GetComponent<LightComponent>();
            var worldMatrix = activeLights[0].Transform.WorldMatrix;

            // Use WORLD position and WORLD forward (accounts for parent transforms)
            lightPosInScene = worldMatrix.Translation;
            lightDir = Vector3.Normalize(new Vector3(worldMatrix.M31, worldMatrix.M32, worldMatrix.M33));

            lightColor = pLight.Color;
            lightIntensity = pLight.Intensity;
            lightType = (int)pLight.Type;
            lightRange = pLight.Range;
            spotAngle = pLight.SpotAngle;
        }

        // ── Compute scene center from mesh entities (better than camera.Target) ──
        Vector3 sceneCenter = Vector3.Zero;
        var meshEntities = scene.GetEntitiesWithComponent<MeshRendererComponent>()
                                .Where(e => e.Active).ToList();
        if (meshEntities.Count > 0)
        {
            foreach (var me in meshEntities)
                sceneCenter += me.Transform.WorldMatrix.Translation;
            sceneCenter /= meshEntities.Count;
        }

        // ── Pass 1: Shadow depth map ───────────────────────────────────────
        const float shadowMapWorldSize = 50.0f;
        
        Vector3 lightUp = Vector3.UnitY;
        var normDir = Vector3.Normalize(lightDir);
        if (MathF.Abs(Vector3.Dot(normDir, lightUp)) > 0.99f)
            lightUp = Vector3.UnitZ;

        Vector3 shadowEye;
        Vector3 shadowTarget;
        float shadowNear = 0.1f;
        float shadowFar = 200.0f;
        float shadowOrthoSize = shadowMapWorldSize;

        if (lightType == 0) // Directional
        {
            // Center shadow frustum on the actual scene content, not camera.Target
            shadowEye    = sceneCenter - normDir * 80.0f;
            shadowTarget = sceneCenter;
        }
        else // Point / Spot — use world position, cast toward scene center
        {
            shadowEye    = lightPosInScene;
            // Spot: cast along its forward. Point: cast toward scene objects for best coverage.
            if (lightType == 2) // Spot
                shadowTarget = lightPosInScene + normDir * lightRange;
            else // Point — aim at scene center for best shadow coverage
                shadowTarget = Vector3.Distance(lightPosInScene, sceneCenter) > 0.5f
                    ? sceneCenter
                    : lightPosInScene + normDir * lightRange;
            shadowOrthoSize = lightRange * 1.5f;
            shadowFar = lightRange * 3.0f;
        }

        var lightView = Matrix4x4.CreateLookAt(shadowEye, shadowTarget, lightUp);
        var lightProj = Matrix4x4.CreateOrthographicOffCenter(
            -shadowOrthoSize, shadowOrthoSize,
            -shadowOrthoSize, shadowOrthoSize,
            shadowNear, shadowFar);
        _lightSpaceMatrix = lightView * lightProj;

        _gl.Viewport(0, 0, SHADOW_WIDTH, SHADOW_HEIGHT);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _shadowFBO);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.DepthTest);
        // Front-face culling during shadow pass avoids "peter panning" artifacts
        _gl.CullFace(TriangleFace.Front);

        _shadowShader.Use();
        _shadowShader.SetMat4("uLightSpaceMatrix", _lightSpaceMatrix);

        foreach (var entity in scene.GetEntitiesWithComponent<MeshRendererComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;
            var mr = entity.GetComponent<MeshRendererComponent>();

            // Only cast-shadow meshes write to the shadow map
            if (!mr.CastShadows) continue;

            var mesh = mr.MeshType == BANEngine.Scene.PrimitiveType.Custom
                ? GetMesh(mr.MeshId)
                : GetPrimitiveMesh(mr.MeshType);
            if (mesh == null) continue;

            _shadowShader.SetMat4("uModel", entity.Transform.WorldMatrix);
            mesh.Draw();
        }

        _gl.CullFace(TriangleFace.Back);

        // ── Restore scene FBO and viewport ────────────────────────────────
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, targetFBO);
        _gl.Viewport(0, 0, viewportWidth, viewportHeight);

        // ── Pass 2: Lit scene ──────────────────────────────────────────────
        _defaultShader.Use();
        _defaultShader.SetMat4("uView", camera.ViewMatrix);
        _defaultShader.SetMat4("uProjection", camera.ProjectionMatrix);
        _defaultShader.SetVec3("uViewPos", camera.Position);
        _defaultShader.SetInt("uLightCount", activeLights.Count);
        for(int i = 0; i < activeLights.Count; i++)
        {
            var lComp = activeLights[i].GetComponent<LightComponent>();
            var lWorld = activeLights[i].Transform.WorldMatrix;
            var lWorldPos = lWorld.Translation;
            var lWorldFwd = Vector3.Normalize(new Vector3(lWorld.M31, lWorld.M32, lWorld.M33));

            string prefix = $"uLights[{i}]";
            _defaultShader.SetInt($"{prefix}.type", (int)lComp.Type);
            _defaultShader.SetVec3($"{prefix}.position", lWorldPos);
            _defaultShader.SetVec3($"{prefix}.direction", lWorldFwd);
            _defaultShader.SetVec3($"{prefix}.color", lComp.Color);
            _defaultShader.SetFloat($"{prefix}.intensity", lComp.Intensity);
            _defaultShader.SetFloat($"{prefix}.range", lComp.Range);
            _defaultShader.SetFloat($"{prefix}.spotAngle", lComp.SpotAngle);
        }
        _defaultShader.SetMat4("uLightSpaceMatrix", _lightSpaceMatrix);

        // Bind shadow map to texture unit 1
        _gl.ActiveTexture(TextureUnit.Texture1);
        _gl.BindTexture(TextureTarget.Texture2D, _shadowDepthTexture);
        _defaultShader.SetInt("uShadowMap", 1);

        // Albedo map stays on unit 0
        _gl.ActiveTexture(TextureUnit.Texture0);

        foreach (var entity in scene.GetEntitiesWithComponent<MeshRendererComponent>())
        {
            if (!entity.ActiveInHierarchy) continue;

            var mr = entity.GetComponent<MeshRendererComponent>();
            var mesh = mr.MeshType == BANEngine.Scene.PrimitiveType.Custom
                ? GetMesh(mr.MeshId)
                : GetPrimitiveMesh(mr.MeshType);

            if (mesh == null) continue;

            // Disable back-face culling for planes and cylinders (visible from both sides)
            bool noCull = mr.MeshType == BANEngine.Scene.PrimitiveType.Plane
                       || mr.MeshType == BANEngine.Scene.PrimitiveType.Cylinder;
            if (noCull) _gl.Disable(EnableCap.CullFace);

            _defaultShader.SetMat4("uModel", entity.Transform.WorldMatrix);
            _defaultShader.SetInt("uSelected", entity.ID == selectedEntityId ? 1 : 0);
            _defaultShader.SetInt("uReceiveShadows", mr.ReceiveShadows ? 1 : 0);

            var mat = new Material { AlbedoColor = mr.Color };
            mat.Apply(_defaultShader);

            if (mr.Color.W < 1.0f)
            {
                _gl.Enable(EnableCap.Blend);
                _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                _gl.DepthMask(false); // Don't write depth for transparent objects
            }

            mesh.Draw();

            if (mr.Color.W < 1.0f)
            {
                _gl.DepthMask(true);
            }

            if (noCull) _gl.Enable(EnableCap.CullFace);
        }

        // ── Pass 3: Debug visualization ──────────────────────────────────
        DebugDrawer.Render(camera.ViewProjectionMatrix, Time.DeltaTime);
    }

    public void Clear(float r = 0.2f, float g = 0.2f, float b = 0.22f)
    {
        _gl.ClearColor(r, g, b, 1.0f);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    public void Dispose()
    {
        _defaultShader?.Dispose();
        _shadowShader?.Dispose();
        if (_shadowFBO != 0) _gl.DeleteFramebuffer(_shadowFBO);
        if (_shadowDepthTexture != 0) _gl.DeleteTexture(_shadowDepthTexture);
        _cubeMesh?.Dispose();
        _sphereMesh?.Dispose();
        _planeMesh?.Dispose();
        _cylinderMesh?.Dispose();
        _whiteTexture?.Dispose();
        foreach (var m in _meshes.Values) m?.Dispose();
    }
}
