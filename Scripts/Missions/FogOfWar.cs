using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Units;

namespace DisposableHeroes.Missions;

/// <summary>
/// You see what your soldiers see. An enemy is drawn only while at least one living squad soldier can
/// see it, or while it has just fired (muzzle flashes give you away). Terrain is never hidden, only enemies.
/// </summary>
public partial class FogOfWar : Node
{
    private const float UpdateInterval = 0.1f;

    private readonly List<Unit> _soldiers = new();
    private readonly List<Unit> _enemies = new();
    private float _timer;

    public void Track(IEnumerable<Unit> soldiers, IEnumerable<Unit> enemies)
    {
        _soldiers.AddRange(soldiers);
        _enemies.AddRange(enemies);
        Refresh();
    }

    public override void _PhysicsProcess(double delta)
    {
        _timer -= (float)delta;
        if (_timer > 0f) return;
        _timer = UpdateInterval;
        Refresh();
    }

    private void Refresh()
    {
        foreach (var enemy in _enemies)
        {
            if (!IsInstanceValid(enemy) || !enemy.IsAlive) continue; // the dead are always visible
            enemy.SetVisibleToPlayer(enemy.IsRevealed || SeenBySquad(enemy));
        }
    }

    private bool SeenBySquad(Unit enemy)
    {
        foreach (var s in _soldiers)
            if (s.IsAlive && Perception.CanSee(s, enemy, Perception.SightRange))
                return true;
        return false;
    }
}
