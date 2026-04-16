using System.Numerics;

namespace BANEngine.Rendering;

public class EditorCamera
{
    public Vector3 Position { get; set; } = new(5, 5, 5);
    public Vector3 Target { get; set; } = Vector3.Zero;

    public float FOV { get; set; } = 60.0f;
    public float NearPlane { get; set; } = 0.01f;
    public float FarPlane { get; set; } = 1000.0f;
    public float AspectRatio { get; set; } = 16.0f / 9.0f;

    private float _distance = 10.0f;
    private float _yaw = 45.0f;
    private float _pitch = 30.0f;

    public float OrbitSpeed { get; set; } = 0.3f;
    public float PanSpeed { get; set; } = 0.01f;
    public float ZoomSpeed { get; set; } = 1.0f;
    public float FlySpeed { get; set; } = 8.0f;

    public EditorCamera() => UpdatePosition();

    public Matrix4x4 ViewMatrix =>
        Matrix4x4.CreateLookAt(Position, Target, Vector3.UnitY);

    public Matrix4x4 ProjectionMatrix =>
        Matrix4x4.CreatePerspectiveFieldOfView(
            FOV * MathF.PI / 180f, AspectRatio, NearPlane, FarPlane);

    public Matrix4x4 ViewProjectionMatrix => ViewMatrix * ProjectionMatrix;

    public Vector3 Forward => Vector3.Normalize(Target - Position);
    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));

    public void Orbit(float deltaX, float deltaY)
    {
        _yaw -= deltaX * OrbitSpeed;
        _pitch += deltaY * OrbitSpeed;
        _pitch = Math.Clamp(_pitch, -89.0f, 89.0f);
        UpdatePosition();
    }

    public void Pan(float deltaX, float deltaY)
    {
        var right = Vector3.Normalize(Vector3.Cross(
            Vector3.Normalize(Position - Target), Vector3.UnitY));
        var up = Vector3.Normalize(Vector3.Cross(right,
            Vector3.Normalize(Position - Target)));
        var offset = (right * -deltaX + up * deltaY) * PanSpeed * _distance * 0.1f;
        Position += offset;
        Target += offset;
    }

    public void Zoom(float delta)
    {
        _distance -= delta * ZoomSpeed;
        _distance = Math.Clamp(_distance, 0.5f, 500.0f);
        UpdatePosition();
    }

    public void LookAround(float deltaX, float deltaY)
    {
        _yaw -= deltaX * OrbitSpeed;
        _pitch += deltaY * OrbitSpeed;
        _pitch = Math.Clamp(_pitch, -89.0f, 89.0f);

        // Calculate a new Target so Position stays the same
        float pitchRad = _pitch * MathF.PI / 180f;
        float yawRad = _yaw * MathF.PI / 180f;

        Target = Position - new Vector3(
            _distance * MathF.Cos(pitchRad) * MathF.Sin(yawRad),
            _distance * MathF.Sin(pitchRad),
            _distance * MathF.Cos(pitchRad) * MathF.Cos(yawRad)
        );
    }

    public void FlyMove(float forward, float right, float up, float speed)
    {
        float yawRad = _yaw * MathF.PI / 180f;
        float pitchRad = _pitch * MathF.PI / 180f;

        // FIX: UpdatePosition() places Position = Target + offset, so the real camera
        // forward is (Target - Position), i.e. the NEGATIVE of (cos*sin, sin, cos*cos).
        // The original code used the positive form which pointed BEHIND the camera,
        // causing W to go backward and S to go forward. Negating fwd fixes this.
        var fwd = Vector3.Normalize(-new Vector3(
            MathF.Cos(pitchRad) * MathF.Sin(yawRad),
            MathF.Sin(pitchRad),
            MathF.Cos(pitchRad) * MathF.Cos(yawRad)
        ));

        var rgt = Vector3.Normalize(new Vector3(MathF.Cos(yawRad), 0, -MathF.Sin(yawRad)));
        var upDir = Vector3.UnitY;

        var move = (fwd * forward + rgt * right + upDir * up) * speed;
        Target += move;
        UpdatePosition();
    }

    public void FocusOn(Vector3 target, float distance = 5.0f)
    {
        Target = target;
        _distance = distance;
        UpdatePosition();
    }

    private void UpdatePosition()
    {
        float pitchRad = _pitch * MathF.PI / 180f;
        float yawRad = _yaw * MathF.PI / 180f;
        Position = Target + new Vector3(
            _distance * MathF.Cos(pitchRad) * MathF.Sin(yawRad),
            _distance * MathF.Sin(pitchRad),
            _distance * MathF.Cos(pitchRad) * MathF.Cos(yawRad)
        );
    }
}
