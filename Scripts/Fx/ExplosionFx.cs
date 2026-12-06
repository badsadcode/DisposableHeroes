using Godot;
using DisposableHeroes.Core;

namespace DisposableHeroes.Fx;

/// <summary>
/// The look of an explosion, layered in the order the eye reads it:
///   flash (real light) → fireball → shockwave distortion → dirt debris + embers → rolling smoke → dust ring
///   → scorch painted into the ground.
/// <c>scale</c> 1 = hand grenade; bigger for barrels and vehicles, so they look AND feel different.
/// Explosions are rare, so their nodes are created per blast and freed when done; materials are shared.
/// </summary>
public static class ExplosionFx
{
    private static ShaderMaterial? _fireballMat, _smokeMat, _shockMat;
    private static NoiseTexture2D? _noise;
    private static readonly SphereMesh FireballMesh = new() { Radius = 1f, Height = 2f, RadialSegments = 24, Rings = 12 };
    private static readonly QuadMesh PuffMesh = new() { Size = Vector2.One };
    private static readonly PlaneMesh ShockMesh = new() { Size = new Vector2(2f, 2f) };

    /// <summary>Drops the shared GPU resources. Call once at game shutdown (they outlive missions on purpose).</summary>
    public static void Release()
    {
        _fireballMat?.Dispose(); _smokeMat?.Dispose(); _shockMat?.Dispose(); _noise?.Dispose();
        _fireballMat = _smokeMat = _shockMat = null;
        _noise = null;
    }

    /// <summary>
    /// Draws one tiny, invisible-in-practice explosion far below the map at mission start, so every explosion
    /// shader is compiled before the first real blast (first-use compilation is a classic mid-fight hitch).
    /// </summary>
    public static void Prewarm()
    {
        var fx = FxManager.Current;
        if (fx == null) return;
        Vector3 hidden = new(0f, -200f, 0f);
        Fireball(fx, hidden, 1f, 0.2f);
        Shockwave(fx, hidden, 1f);
        Smoke(fx, hidden, 1f, 0.2f);
    }

    public static void Spawn(Vector3 position, float radius, float scale)
    {
        var fx = FxManager.Current;
        if (fx == null) return;
        Vector3 ground = new(position.X, 0f, position.Z);

        Flash(fx, position + Vector3.Up * 1.2f, scale);
        Fireball(fx, position + Vector3.Up * 0.6f, radius, scale);
        Shockwave(fx, ground + Vector3.Up * 0.15f, radius);
        Debris(fx, position, scale);
        for (int i = 0; i < (int)(7 * scale); i++) Smoke(fx, position, radius, scale);
        for (int i = 0; i < 10; i++) Dust(fx, ground, radius, i / 10f);

        fx.Paint.Stamp(ground, radius * 0.45f, GroundPaint.Channel.Scorch, 0.95f);
        Sfx.Play3D(SfxId.Explosion, position, 4f + scale * 2f);
    }

    private static void Flash(FxManager fx, Vector3 at, float scale)
    {
        var light = new OmniLight3D
        {
            LightColor = new Color(1f, 0.62f, 0.28f),
            LightEnergy = 14f * scale,
            OmniRange = 12f * scale,
            ShadowEnabled = false, // shadow-casting omni lights in a chain reaction tanked the frame rate
            LightVolumetricFogEnergy = 3f
        };
        fx.AddChild(light);
        light.GlobalPosition = at;
        var tw = light.CreateTween();
        tw.TweenProperty(light, "light_energy", 0f, 0.45f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(light.QueueFree));
    }

    private static void Fireball(FxManager fx, Vector3 at, float radius, float scale)
    {
        _fireballMat ??= Material("res://Shaders/fireball.gdshader");
        var ball = new MeshInstance3D { Mesh = FireballMesh, MaterialOverride = _fireballMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        fx.AddChild(ball);
        ball.GlobalPosition = at;
        ball.Scale = Vector3.One * 0.3f;
        ball.SetInstanceShaderParameter("seed", GD.Randf() * 10f);

        float size = radius * 0.32f * Mathf.Sqrt(scale);
        var tw = ball.CreateTween().SetParallel(true);
        tw.TweenProperty(ball, "scale", Vector3.One * size, 0.22f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(ball, "position:y", at.Y + size * 0.9f, 0.9f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(p => ball.SetInstanceShaderParameter("progress", p)), 0f, 1f, 0.9f);
        tw.Chain().TweenCallback(Callable.From(ball.QueueFree));
    }

    private static void Shockwave(FxManager fx, Vector3 at, float radius)
    {
        _shockMat ??= Material("res://Shaders/shockwave.gdshader");
        var ring = new MeshInstance3D { Mesh = ShockMesh, MaterialOverride = _shockMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        fx.AddChild(ring);
        ring.GlobalPosition = at;
        ring.Scale = Vector3.One * 0.5f;
        var tw = ring.CreateTween().SetParallel(true);
        tw.TweenProperty(ring, "scale", new Vector3(radius * 1.4f, 1f, radius * 1.4f), 0.32f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tw.TweenMethod(Callable.From<float>(p => ring.SetInstanceShaderParameter("progress", p)), 0f, 1f, 0.32f);
        tw.Chain().TweenCallback(Callable.From(ring.QueueFree));
    }

    private static void Debris(FxManager fx, Vector3 at, float scale)
    {
        int dirt = (int)(45 * scale);
        for (int i = 0; i < dirt; i++)
        {
            Vector3 v = new((float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(0.6, 1.8), (float)GD.RandRange(-1.0, 1.0));
            v = v.Normalized() * (float)GD.RandRange(5.0, 13.0) * Mathf.Sqrt(scale);
            Color c = new Color(0.12f, 0.085f, 0.055f).Lerp(new Color(0.24f, 0.17f, 0.1f), GD.Randf());
            fx.Particles.Emit(at + Vector3.Up * 0.3f, v, (float)GD.RandRange(0.08, 0.22), (float)GD.RandRange(5.0, 10.0), c);
        }
        int embers = (int)(28 * scale);
        for (int i = 0; i < embers; i++)
        {
            Vector3 v = new((float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(0.4, 1.6), (float)GD.RandRange(-1.0, 1.0));
            v = v.Normalized() * (float)GD.RandRange(4.0, 11.0) * Mathf.Sqrt(scale);
            Color c = new Color(3.5f, 1.4f, 0.3f).Lerp(new Color(5f, 3.2f, 1.2f), GD.Randf());
            fx.Embers.Emit(at + Vector3.Up * 0.5f, v, (float)GD.RandRange(0.05, 0.1), (float)GD.RandRange(0.8, 2.0), c);
        }
    }

    private static void Smoke(FxManager fx, Vector3 at, float radius, float scale)
    {
        var puff = Puff(fx, at + new Vector3((float)GD.RandRange(-0.6, 0.6), 0.8f, (float)GD.RandRange(-0.6, 0.6)),
            new Color(0.16f, 0.15f, 0.14f, 0.9f), 1.2f);
        float life = (float)GD.RandRange(3.0, 5.5) * Mathf.Sqrt(scale);
        Vector3 drift = new((float)GD.RandRange(-1.5, 1.5), (float)GD.RandRange(2.5, 5.0) * scale, (float)GD.RandRange(-1.5, 1.5));
        var tw = puff.CreateTween().SetParallel(true);
        tw.TweenProperty(puff, "position", puff.Position + drift, life).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(puff, "scale", Vector3.One * radius * (float)GD.RandRange(0.7, 1.1) * Mathf.Sqrt(scale), life)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(o => puff.SetInstanceShaderParameter("opacity", o)), 0.9f, 0f, life)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(puff.QueueFree));
    }

    private static void Dust(FxManager fx, Vector3 ground, float radius, float t)
    {
        float a = t * Mathf.Tau + (float)GD.RandRange(-0.2, 0.2);
        Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
        var puff = Puff(fx, ground + dir * 0.5f + Vector3.Up * 0.35f, new Color(0.45f, 0.38f, 0.28f, 0.7f), 0.8f);
        var tw = puff.CreateTween().SetParallel(true);
        tw.TweenProperty(puff, "position", puff.Position + dir * radius * 1.1f, 1.6f).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(puff, "scale", Vector3.One * 2.4f, 1.6f);
        tw.TweenMethod(Callable.From<float>(o => puff.SetInstanceShaderParameter("opacity", o)), 0.8f, 0f, 1.6f);
        tw.Chain().TweenCallback(Callable.From(puff.QueueFree));
    }

    private static MeshInstance3D Puff(FxManager fx, Vector3 at, Color color, float startScale)
    {
        _smokeMat ??= Material("res://Shaders/smoke.gdshader");
        var puff = new MeshInstance3D { Mesh = PuffMesh, MaterialOverride = _smokeMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        fx.AddChild(puff);
        puff.GlobalPosition = at;
        puff.Scale = Vector3.One * startScale;
        puff.SetInstanceShaderParameter("smoke_color", color);
        puff.SetInstanceShaderParameter("seed", GD.Randf() * 10f);
        return puff;
    }

    private static ShaderMaterial Material(string shaderPath)
    {
        _noise ??= new NoiseTexture2D
        {
            Width = 256,
            Height = 256,
            Seamless = true,
            Noise = new FastNoiseLite { Frequency = 0.02f, FractalOctaves = 4 }
        };
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(shaderPath) };
        m.SetShaderParameter("noise_tex", _noise);
        return m;
    }
}
