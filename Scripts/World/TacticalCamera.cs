using System;
using Godot;

namespace DisposableHeroes.World;

/// <summary>
/// Elevated tactical camera. Follows a target (the selected squad) until the player pans away;
/// Space resumes following. WASD/arrows pan, Q/E rotate, mouse wheel zooms.
/// Also owns screen-to-world picking, since it owns the projection.
/// </summary>
public partial class TacticalCamera : Node3D
{
    [Export] public float PitchDegrees { get; set; } = -56f;
    [Export] public float MinDistance { get; set; } = 12f;
    [Export] public float MaxDistance { get; set; } = 42f;
    [Export] public float PanSpeed { get; set; } = 26f;
    [Export] public float RotateSpeed { get; set; } = 90f;
    [Export] public float FollowSharpness { get; set; } = 6f;

    public Camera3D Camera { get; private set; } = null!;

    /// <summary>Where the camera wants to look while following. Null = nothing to follow.</summary>
    public Func<Vector3?>? FollowTarget { get; set; }
    public bool Following { get; set; } = true;
    public float MapHalfExtent { get; set; } = 50f;

    private Vector3 _focus;
    private float _yawDeg;
    private float _distance = 28f;
    private float _targetDistance = 28f;
    private float _trauma;
    private readonly Random _rng = new();
    private AudioListener3D _listener = null!;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = 45f, Near = 0.3f, Far = 400f, Current = true };
        AddChild(Camera);
        // Ears hover above the action, not up at the camera: distant fights sound distant.
        _listener = new AudioListener3D();
        AddChild(_listener);
        _listener.MakeCurrent();
        UpdateTransform();
    }

    public void SnapTo(Vector3 point)
    {
        _focus = point;
        UpdateTransform();
    }

    /// <summary>Screen shake, 0..1. Decays on its own.</summary>
    public void AddTrauma(float amount) => _trauma = Mathf.Clamp(_trauma + amount, 0f, 1f);

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp)
                _targetDistance = Mathf.Clamp(_targetDistance - 2.5f, MinDistance, MaxDistance);
            else if (mb.ButtonIndex == MouseButton.WheelDown)
                _targetDistance = Mathf.Clamp(_targetDistance + 2.5f, MinDistance, MaxDistance);
        }
        else if (e.IsActionPressed("cam_follow"))
        {
            Following = true;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        Vector2 pan = Input.GetVector("cam_left", "cam_right", "cam_up", "cam_down");
        if (pan.LengthSquared() > 0.01f)
        {
            Following = false;
            Vector3 move = new Vector3(pan.X, 0f, pan.Y).Rotated(Vector3.Up, Mathf.DegToRad(_yawDeg));
            _focus += move * PanSpeed * dt * (_distance / 28f);
        }
        else if (Following && FollowTarget?.Invoke() is Vector3 target)
        {
            _focus = _focus.Lerp(target, Mathf.Min(1f, dt * FollowSharpness));
        }

        float rotate = Input.GetAxis("cam_rotate_left", "cam_rotate_right");
        _yawDeg += rotate * RotateSpeed * dt;

        _focus.X = Mathf.Clamp(_focus.X, -MapHalfExtent, MapHalfExtent);
        _focus.Z = Mathf.Clamp(_focus.Z, -MapHalfExtent, MapHalfExtent);
        _distance = Mathf.Lerp(_distance, _targetDistance, Mathf.Min(1f, dt * 9f));
        _trauma = Mathf.Max(0f, _trauma - dt * 1.8f);

        UpdateTransform();
    }

    private void UpdateTransform()
    {
        Vector3 offset = new Vector3(0f, 0f, _distance)
            .Rotated(Vector3.Right, Mathf.DegToRad(PitchDegrees))
            .Rotated(Vector3.Up, Mathf.DegToRad(_yawDeg));

        Vector3 shake = Vector3.Zero;
        if (_trauma > 0.01f)
        {
            float amp = _trauma * _trauma * 0.8f;
            shake = new Vector3(Rand() * amp, Rand() * amp * 0.6f, Rand() * amp);
        }

        Camera.GlobalPosition = _focus + offset + shake;
        Camera.LookAt(_focus + Vector3.Up * 0.5f, Vector3.Up);
        _listener.GlobalTransform = new Transform3D(Camera.GlobalTransform.Basis, _focus + Vector3.Up * 8f);
        Core.Sfx.ListenerPosition = _focus;
    }

    private float Rand() => (float)(_rng.NextDouble() * 2.0 - 1.0);

    /// <summary>
    /// Casts a ray from a screen position into the world. Falls back to the y=0 plane when nothing is hit.
    /// </summary>
    public bool Pick(Vector2 screenPos, uint mask, out Vector3 point, out GodotObject? collider)
    {
        point = _focus;
        collider = null;
        Vector3 from = Camera.ProjectRayOrigin(screenPos);
        Vector3 dir = Camera.ProjectRayNormal(screenPos);

        var query = PhysicsRayQueryParameters3D.Create(from, from + dir * 500f, mask);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count > 0)
        {
            point = (Vector3)hit["position"];
            collider = hit["collider"].AsGodotObject();
            return true;
        }

        if (Mathf.Abs(dir.Y) > 0.001f)
        {
            float t = -from.Y / dir.Y;
            if (t > 0f)
            {
                point = from + dir * t;
                return true;
            }
        }
        return false;
    }

    public bool IsOnScreen(Vector3 world, out Vector2 screen)
    {
        screen = Camera.UnprojectPosition(world);
        return !Camera.IsPositionBehind(world);
    }
}
