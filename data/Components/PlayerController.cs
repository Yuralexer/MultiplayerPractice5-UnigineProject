#if UNIGINE_DOUBLE
using Scalar = System.Double;
using UVec3 = Unigine.dvec3;
#else
using Scalar = System.Single;
using UVec3 = Unigine.vec3;
#endif
using Unigine;
using Mp.Core.Movement;

public partial class PlayerController : Component
{
	[ShowInEditor] [Parameter(Group = "Input")] private Input.KEY forwardKey = Input.KEY.W;
	[ShowInEditor] [Parameter(Group = "Input")] private Input.KEY backwardKey = Input.KEY.S;
	[ShowInEditor] [Parameter(Group = "Input")] private Input.KEY rightKey = Input.KEY.D;
	[ShowInEditor] [Parameter(Group = "Input")] private Input.KEY leftKey = Input.KEY.A;
	[ShowInEditor] [Parameter(Group = "Input")] private Input.KEY jumpKey = Input.KEY.SPACE;
	[ShowInEditor] [Parameter(Group = "Input")] private Input.KEY dashKey = Input.KEY.ANY_SHIFT;

	[ShowInEditor]
	[ParameterSlider(Min = 0.0f, Max = 5.0f, Group = "Input", Tooltip = "Чувствительность мыши")]
	private float mouseSensitivity = 1.0f;

	[ShowInEditor]
	[ParameterSlider(Min = 30.0f, Max = 120.0f, Group = "Camera", Tooltip = "Угол обзора")]
	private float fov = 70.0f;

	[ShowInEditor]
	[ParameterSlider(Min = 0.1f, Max = 2.5f, Group = "Camera", Tooltip = "Высота глаз над землёй, м")]
	private float eyeHeight = 1.65f;

	private PlayerMovementComponent movement;
	private PlayerDummy camera;
	private readonly FixedTicker ticker = new FixedTicker();

	private float yawDeg;
	private float pitchDeg;
	private bool jumpLatched;
	private bool dashLatched;

	private Input.MOUSE_HANDLE previousMouseHandle;
	private Engine.BACKGROUND_UPDATE previousBackgroundUpdate;

	private void Init()
	{
		movement = node.GetComponent<PlayerMovementComponent>();
		if (movement == null)
		{
			Log.Error("PlayerController: на ноде нет PlayerMovementComponent\n");
			return;
		}

		Log.Message($"PlayerController: рантайм .NET {System.Environment.Version}\n");

		previousBackgroundUpdate = Engine.BackgroundUpdate;
		Engine.BackgroundUpdate = Engine.BACKGROUND_UPDATE.BACKGROUND_UPDATE_RENDER_NON_MINIMIZED;

		previousMouseHandle = Input.MouseHandle;
		Input.MouseHandle = Input.MOUSE_HANDLE.GRAB;

		camera = new PlayerDummy();
		camera.Fov = fov;
		camera.ZNear = 0.05f;
		camera.ZFar = 1000.0f;
		camera.MainPlayer = true;

		yawDeg = node.GetWorldRotation().GetAngle(vec3.UP);
	}

	private void Shutdown()
	{
		Input.MouseHandle = previousMouseHandle;
		Engine.BackgroundUpdate = previousBackgroundUpdate;
	}

	private void Update()
	{
		if (movement == null || camera == null)
			return;

		if (Input.MouseGrab)
		{
			yawDeg -= Input.MouseDeltaRaw.x * mouseSensitivity * 0.1f;
			pitchDeg -= Input.MouseDeltaRaw.y * mouseSensitivity * 0.1f;
			pitchDeg = MathLib.Clamp(pitchDeg, -89.0f, 89.0f);
			yawDeg %= 360.0f;
			if (yawDeg < 0.0f) yawDeg += 360.0f;

			if (Input.IsKeyDown(jumpKey)) jumpLatched = true;
			if (Input.IsKeyDown(dashKey)) dashLatched = true;
		}

		int ticks = ticker.Advance(Game.IFps);
		for (int i = 0; i < ticks; i++)
			movement.Simulate(SampleInput());

		movement.ApplyToNode(ticker.Alpha);
		node.SetWorldRotation(new quat(vec3.UP, yawDeg));
		UpdateCamera();
	}

	private MoveInput SampleInput()
	{
		int moveX = 0, moveY = 0;
		if (Input.MouseGrab)
		{
			if (Input.IsKeyPressed(forwardKey)) moveY += 127;
			if (Input.IsKeyPressed(backwardKey)) moveY -= 127;
			if (Input.IsKeyPressed(rightKey)) moveX += 127;
			if (Input.IsKeyPressed(leftKey)) moveX -= 127;
		}

		var input = new MoveInput(
			(sbyte)moveX, (sbyte)moveY,
			MoveInput.YawFromRadians(yawDeg * System.Math.PI / 180.0),
			jumpLatched, dashLatched);

		jumpLatched = false;
		dashLatched = false;
		return input;
	}

	private void UpdateCamera()
	{
		var p = movement.RenderPosition(ticker.Alpha);
		camera.WorldPosition = new UVec3((Scalar)p.X, (Scalar)p.Y, (Scalar)(p.Z + eyeHeight));

		double yaw = yawDeg * System.Math.PI / 180.0;
		double pitch = pitchDeg * System.Math.PI / 180.0;
		double cp = System.Math.Cos(pitch);
		camera.SetWorldDirection(
			new vec3((float)(-System.Math.Sin(yaw) * cp), (float)(System.Math.Cos(yaw) * cp), (float)System.Math.Sin(pitch)),
			vec3.UP);
	}
}