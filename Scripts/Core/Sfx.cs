using System;
using System.Collections.Generic;
using Godot;

namespace DisposableHeroes.Core;

public enum SfxId
{
    RifleSquad,
    RifleJunta,
    Impact,
    FleshHit,
    Death,
    Rustle,
    Explosion
}

/// <summary>
/// Placeholder sound effects, synthesized at startup (autoloaded as "Sfx"). Positional playback
/// through a voice pool. Real recorded/designed sounds replace the synth in the vertical slice;
/// the API (Sfx.Play3D) stays.
/// </summary>
public partial class Sfx : Node
{
    private const int MixRate = 22050;
    private const int Voices = 32;

    private static Sfx? _instance;

    /// <summary>Where the ears are (the camera's focus point). Updated by the tactical camera.</summary>
    public static Vector3 ListenerPosition { get; set; }

    private readonly Dictionary<SfxId, AudioStreamWav[]> _streams = new();
    private readonly List<AudioStreamPlayer3D> _voices = new();
    private int _nextVoice;
    private readonly Random _rng = new(1234);

    public override void _EnterTree() => _instance = this;

    public override void _Ready()
    {
        for (int i = 0; i < Voices; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                UnitSize = 14f,
                MaxDistance = 90f,
                AttenuationFilterCutoffHz = 6000f,
                AttenuationFilterDb = -18f
            };
            AddChild(p);
            _voices.Add(p);
        }

        _streams[SfxId.RifleSquad] = Variants(3, v => Gunshot(0.9f + v * 0.05f, 1.0f));
        _streams[SfxId.RifleJunta] = Variants(3, v => Gunshot(1.12f + v * 0.05f, 0.85f));
        _streams[SfxId.Impact] = Variants(3, v => Thud(0.07f, 900f + v * 300f, 0f, 0.5f));
        _streams[SfxId.FleshHit] = Variants(3, v => Thud(0.13f, 500f + v * 120f, 110f, 0.9f));
        _streams[SfxId.Death] = Variants(2, v => Thud(0.32f, 380f + v * 80f, 75f, 1.0f));
        _streams[SfxId.Rustle] = Variants(2, _ => Rustle(0.28f));
        _streams[SfxId.Explosion] = Variants(3, v => Boom(0.9f + v * 0.08f));
    }

    /// <summary>Plays a sound at a world position. Safe to call when the bank isn't loaded (does nothing).</summary>
    public static void Play3D(SfxId id, Vector3 position, float volumeDb = 0f)
    {
        if (_instance == null || !_instance._streams.TryGetValue(id, out var variants)) return;
        var voice = _instance._voices[_instance._nextVoice];
        _instance._nextVoice = (_instance._nextVoice + 1) % _instance._voices.Count;
        voice.Stream = variants[_instance._rng.Next(variants.Length)];
        voice.GlobalPosition = position;
        voice.VolumeDb = volumeDb;
        voice.PitchScale = 0.94f + (float)_instance._rng.NextDouble() * 0.12f;
        voice.Play();
    }

    // ---- Synthesis ----

    private AudioStreamWav[] Variants(int count, Func<int, float[]> make)
    {
        var result = new AudioStreamWav[count];
        for (int i = 0; i < count; i++) result[i] = ToWav(make(i));
        return result;
    }

    /// <summary>Crack + noise body + low thump, with a short decaying tail.</summary>
    private float[] Gunshot(float pitch, float gain)
    {
        int n = (int)(MixRate * 0.45f);
        var s = new float[n];
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)MixRate;
            float noise = Noise();
            lp += (noise - lp) * 0.35f;              // body: low-passed noise
            lp2 += (lp - lp2) * 0.08f;               // tail: darker still
            float crack = t < 0.006f ? noise * (1f - t / 0.006f) : 0f;
            float body = lp * MathF.Exp(-t * 28f);
            float tail = lp2 * MathF.Exp(-t * 7f) * 0.9f;
            float thump = MathF.Sin(Mathf.Tau * 62f * pitch * t) * MathF.Exp(-t * 22f) * 0.9f;
            s[i] = (crack * 0.8f + body * 1.3f + tail + thump) * gain;
        }
        return s;
    }

    /// <summary>A dull hit: low-passed noise burst, optionally with a low sine for weight.</summary>
    private float[] Thud(float duration, float cutoffHz, float toneHz, float gain)
    {
        int n = (int)(MixRate * duration);
        var s = new float[n];
        float a = Mathf.Clamp(cutoffHz / MixRate * 6f, 0.01f, 1f);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)MixRate;
            lp += (Noise() - lp) * a;
            float env = MathF.Exp(-t * (8f / duration));
            float tone = toneHz > 0f ? MathF.Sin(Mathf.Tau * toneHz * t) * 0.8f : 0f;
            s[i] = (lp * 1.6f + tone) * env * gain;
        }
        return s;
    }

    /// <summary>Explosion: sharp crack, deep sub thump sliding down in pitch, long rumbling tail.</summary>
    private float[] Boom(float pitch)
    {
        int n = (int)(MixRate * 2.2f);
        var s = new float[n];
        float lp = 0f, lp2 = 0f, phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)MixRate;
            float noise = Noise();
            lp += (noise - lp) * 0.12f;
            lp2 += (lp - lp2) * 0.03f;
            float crack = t < 0.012f ? noise * (1f - t / 0.012f) : 0f;
            phase += Mathf.Tau * (38f + 50f * MathF.Exp(-t * 9f)) * pitch / MixRate;
            float thump = MathF.Sin(phase) * MathF.Exp(-t * 4.5f);
            float body = lp * MathF.Exp(-t * 6f) * 2.2f;
            float rumble = lp2 * MathF.Exp(-t * 1.6f) * 6f;
            s[i] = crack * 0.7f + thump * 1.1f + body + rumble;
        }
        return s;
    }

    /// <summary>Leaves being torn up: fluttering high noise.</summary>
    private float[] Rustle(float duration)
    {
        int n = (int)(MixRate * duration);
        var s = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)MixRate;
            float noise = Noise();
            lp += (noise - lp) * 0.5f;
            float hp = noise - lp;
            float flutter = 0.5f + 0.5f * MathF.Sin(Mathf.Tau * 23f * t);
            s[i] = hp * flutter * MathF.Exp(-t * 9f) * 0.6f;
        }
        return s;
    }

    private float Noise() => (float)(_rng.NextDouble() * 2.0 - 1.0);

    private static AudioStreamWav ToWav(float[] samples)
    {
        float peak = 0.0001f;
        foreach (float v in samples) peak = MathF.Max(peak, MathF.Abs(v));
        float norm = 0.9f / peak;

        var bytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)(Mathf.Clamp(samples[i] * norm, -1f, 1f) * 32767f);
            bytes[i * 2] = (byte)(v & 0xFF);
            bytes[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = MixRate,
            Stereo = false,
            Data = bytes
        };
    }
}
