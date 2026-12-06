using Godot;
using DisposableHeroes.Missions;

namespace DisposableHeroes.Core;

/// <summary>
/// Root of the game. Milestone 1: just runs the mission and restarts it on request.
/// Later this becomes the state machine: Menu → Briefing → Mission → Debrief → Barracks.
/// </summary>
public partial class Game : Node
{
	[Export] public PackedScene MissionScene { get; set; } = null!;

	private Mission? _mission;

	public override void _Ready() => StartMission();

	/// <summary>Shutdown: release GPU resources held in static caches, or the renderer reports them as leaked.</summary>
	public override void _ExitTree()
	{
		Fx.ExplosionFx.Release();
		World.JungleMaterials.Release();
	}

	private void StartMission()
	{
		if (_mission != null)
		{
			RemoveChild(_mission);
			_mission.QueueFree();
		}
		_mission = MissionScene.Instantiate<Mission>();
		_mission.RestartRequested += () => Callable.From(StartMission).CallDeferred();
		AddChild(_mission);
	}
}
