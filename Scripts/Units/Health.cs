using System;
using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Units;

/// <summary>Hit points. A component: works on any node that can be hurt.</summary>
public partial class Health : Node
{
    [Export] public float Max { get; set; } = 100f;

    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;
    public float Fraction => Max > 0f ? Current / Max : 0f;

    /// <summary>Fires on every hit, including the killing one (before Died).</summary>
    public event Action<DamageInfo>? Damaged;
    public event Action<DamageInfo>? Died;

    public override void _Ready() => Current = Max;

    public void Apply(DamageInfo info)
    {
        if (IsDead || info.Amount <= 0f) return;
        Current = Mathf.Max(0f, Current - info.Amount);
        Damaged?.Invoke(info);
        if (IsDead) Died?.Invoke(info);
    }

    /// <summary>Changes the maximum and refills to it (used for difficulty scaling at spawn).</summary>
    public void SetMax(float max)
    {
        Max = max;
        Current = max;
    }

    public void Heal(float amount)
    {
        if (!IsDead) Current = Mathf.Min(Max, Current + amount);
    }
}
