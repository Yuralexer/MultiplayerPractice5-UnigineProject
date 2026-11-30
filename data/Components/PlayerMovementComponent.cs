#if UNIGINE_DOUBLE
using Scalar = System.Double;
using UVec3 = Unigine.dvec3;
#else
using Scalar = System.Single;
using UVec3 = Unigine.vec3;
#endif
using Unigine;
using Mp.Core.Movement;
using MpVec3 = Mp.Core.Movement.Vec3;


public partial class PlayerMovementComponent : Component
{
	[ShowInEditor]
	[ParameterSlider(Min = 0.5f, Max = 15.0f, Group = "Movement", Tooltip = "Скорость ходьбы, м/с")]
	private float walkSpeed = 6.0f;

	[ShowInEditor]
	[ParameterSlider(Min = 0.1f, Max = 3.0f, Group = "Movement", Tooltip = "Высота прыжка, м")]
	private float jumpHeight = 1.2f;

	[ShowInEditor]
	[ParameterSlider(Min = 1.0f, Max = 50.0f, Group = "Movement", Tooltip = "Гравитация, м/с²")]
	private float gravity = 20.0f;

	[ShowInEditor]
	[ParameterSlider(Min = 1.0f, Max = 30.0f, Group = "Dash", Tooltip = "Скорость рывка, м/с")]
	private float dashSpeed = 18.0f;

	[ShowInEditor]
	[ParameterSlider(Min = 1, Max = 60, Group = "Dash", Tooltip = "Длительность рывка, тиков (60 тиков = 1 с)")]
	private int dashDurationTicks = 10;

	[ShowInEditor]
	[ParameterSlider(Min = 1, Max = 600, Group = "Dash", Tooltip = "Кулдаун рывка, тиков (не короче длительности)")]
	private int dashCooldownTicks = 120;

	[ShowInEditor]
	[ParameterSlider(Min = 0.1f, Max = 1.0f, Group = "Body", Tooltip = "Половина ширины бокса, м")]
	private float radius = 0.4f;

	[ShowInEditor]
	[ParameterSlider(Min = 0.5f, Max = 3.0f, Group = "Body", Tooltip = "Высота бокса, м")]
	private float height = 1.8f;

	public MovementConfig Config { get; private set; }
	public PlayerState Current { get; private set; }
	public PlayerState Previous { get; private set; }
	public StepEvents LastEvents { get; private set; }

	private void Init()
	{
		Config = BuildConfig();
		var p = node.WorldPosition;
		Current = PlayerState.Spawn(new MpVec3(p.x, p.y, p.z));
		Previous = Current;
	}

	public void Simulate(MoveInput input)
	{
		Previous = Current;
		Current = MovementSimulator.Step(Current, input, Config, LevelFromScene.Current ?? Level.Empty, out var events);
		LastEvents = events;

		if (events != StepEvents.None && events != StepEvents.HitWall)
			Log.Message($"[Move] {events}\n");
	}

	public MpVec3 RenderPosition(double alpha) =>
		Previous.Position + (Current.Position - Previous.Position) * alpha;

	public void ApplyToNode(double alpha)
	{
		var p = RenderPosition(alpha);
		node.WorldPosition = new UVec3((Scalar)p.X, (Scalar)p.Y, (Scalar)p.Z);
	}

	private MovementConfig BuildConfig()
	{
		var cfg = new MovementConfig
		{
			WalkSpeed = walkSpeed,
			JumpHeight = jumpHeight,
			Gravity = gravity,
			DashSpeed = dashSpeed,
			DashDurationTicks = dashDurationTicks,
			DashCooldownTicks = dashCooldownTicks,
			PlayerRadius = radius,
			PlayerHeight = height,
		};
		try
		{
			cfg.Validate();
			return cfg;
		}
		catch (System.ArgumentException e)
		{
			Log.Error($"PlayerMovementComponent: неверные параметры ({e.Message}), использую значения по умолчанию\n");
			return new MovementConfig();
		}
	}
}