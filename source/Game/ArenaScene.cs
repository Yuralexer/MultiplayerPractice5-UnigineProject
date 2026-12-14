using System;
using System.Collections.Generic;
using System.Globalization;
using Mp.Core.Movement;
using Mp.Core.Net;
using MultiplayerPractice.Net;
using Unigine;

namespace MultiplayerPractice.Game;

/// <summary>
/// Runtime implementation of the multiplayer arena. The world file only contains
/// static geometry and spawn markers; camera, HUD, remote capsules and all network
/// objects are created from code so the level stays easy to edit.
/// </summary>
public sealed class ArenaScene
{
    private const float EyeHeight = 1.65f;
    private const float CapsuleRadius = 0.38f;
    private const float CapsuleHeight = 1.75f;

    private readonly FixedTicker _ticker = new(6);
    private readonly Dictionary<byte, ObjectMeshDynamic> _capsules = new();
    private readonly Dictionary<ushort, ObjectMeshDynamic> _actorNodes = new();
    private readonly Dictionary<ushort, Vec3> _actorTargets = new();
    private readonly List<ServerSpawn> _spawnPoints = new();

    private NetworkService _net;
    private NetClient _client;
    private Level _level;
    private PlayerDummy _camera;
    private Gui _gui;
    private WidgetWindow _hud;
    private WidgetLabel _statusLabel;
    private WidgetLabel _statsLabel;
    private WidgetLabel _helpLabel;
    private WidgetLabel _crosshair;
    private bool _leaving;
    private bool _ownsLocalState;
    private double _yawDeg;
    private double _pitchDeg;
    private double _connectTimer;
    private double _hudTimer;
    private float _capsuleZOffset = CapsuleHeight * 0.5f;
    private bool _jumpLatch;
    private bool _dashLatch;
    private bool _forceDash;
    private int _remoteCount;
    private int _replicatedActors;

    public void Init()
    {
        _net = NetworkService.Instance;
        if (_net == null)
        {
            Log.Error("ArenaScene: NetworkService не создан\n");
            return;
        }

        BuildLevel();
        _gui = Gui.GetCurrent();
        CreateCamera();
        CreateHud();

        if (_net.Server != null)
        {
            _net.AttachServerLevel(_level, _spawnPoints);
            _net.StartLocalClient();
        }
        else if (_net.Client == null)
        {
            // Arena opened directly (for example from the editor): host a local session.
            Log.Message("ArenaScene: сеть не запущена, создаю локальный listen server\n");
            if (_net.StartHost(NetProtocol.DefaultPort))
            {
                _net.AttachServerLevel(_level, _spawnPoints);
                _net.StartLocalClient();
            }
        }

        _client = _net.Client;
        _client?.SetLevel(_level);
        if (_client != null)
            CreateActorProps();

        Input.MouseHandle = Input.MOUSE_HANDLE.GRAB;
        Input.MouseCursorHide = true;

        Log.Message($"ArenaScene: уровень собран, AABB {_level.Walls.Count}, спавнов {_spawnPoints.Count}\n");
    }

    private void BuildLevel()
    {
        var boxes = new List<Aabb>();
        Node levelNode = World.GetNodeByName("Level");
        if (levelNode != null)
            CollectBoxes(levelNode, boxes);
        else
            Log.Warning("ArenaScene: узел Level не найден, столкновения будут только с полом\n");

        _level = new Level(0.0, boxes);
        AddSpawn("Spawn_0", new vec3(0, -15, 0), 0);
        AddSpawn("Spawn_1", new vec3(0, 15, 0), 32768);

        _capsuleZOffset = DetectCapsuleOffset();
    }

    private static void CollectBoxes(Node parent, List<Aabb> boxes)
    {
        for (int i = 0; i < parent.NumChildren; i++)
        {
            Node child = parent.GetChild(i);
            if (child is Unigine.Object obj)
            {
                var bb = obj.WorldBoundBox;
                boxes.Add(new Aabb(
                    new Vec3(bb.minimum.x, bb.minimum.y, bb.minimum.z),
                    new Vec3(bb.maximum.x, bb.maximum.y, bb.maximum.z)));
            }
            CollectBoxes(child, boxes);
        }
    }

    private void AddSpawn(string nodeName, vec3 fallback, ushort fallbackYaw)
    {
        Node node = World.GetNodeByName(nodeName);
        if (node != null)
        {
            vec3 p = node.WorldPosition;
            _spawnPoints.Add(new ServerSpawn(new Vec3(p.x, p.y, p.z), fallbackYaw));
        }
        else
        {
            _spawnPoints.Add(new ServerSpawn(new Vec3(fallback.x, fallback.y, fallback.z), fallbackYaw));
        }
    }

    private float DetectCapsuleOffset()
    {
        try
        {
            ObjectMeshDynamic probe = Primitives.CreateCapsule(CapsuleRadius, CapsuleHeight, 8, 16);
            probe.WorldPosition = vec3.ZERO;
            float offset = -probe.WorldBoundBox.minimum.z;
            probe.DeleteLater();
            return offset > 0.1f && offset < CapsuleHeight + 0.5f ? offset : CapsuleHeight * 0.5f;
        }
        catch (Exception)
        {
            return CapsuleHeight * 0.5f;
        }
    }

    private void CreateCamera()
    {
        _camera = new PlayerDummy
        {
            Fov = 75.0f,
            ZNear = 0.05f,
            ZFar = 1000.0f,
            MainPlayer = true,
        };
        ServerSpawn spawn = _spawnPoints.Count > 0 ? _spawnPoints[0] : new ServerSpawn(Vec3.Zero, 0);
        _yawDeg = spawn.Yaw * (360.0 / 65536.0);
        _camera.WorldPosition = new vec3((float)spawn.Position.X, (float)spawn.Position.Y, (float)spawn.Position.Z + EyeHeight);
    }

    private void CreateHud()
    {
        _hud = new WidgetWindow(_gui, "UNIGINE • Prediction Lab", 8, 8);
        _hud.SetPosition(18, 18);
        _hud.Width = 640;
        _hud.Height = 290;
        _hud.BackgroundColor = new vec4(0.03f, 0.05f, 0.08f, 0.82f);
        _hud.Sizeable = false;

        _statusLabel = new WidgetLabel(_gui, "Подключение к серверу...");
        _statusLabel.FontSize = 18;
        _hud.AddChild(_statusLabel, Gui.ALIGN_EXPAND);

        _statsLabel = new WidgetLabel(_gui, "");
        _statsLabel.FontSize = 15;
        _hud.AddChild(_statsLabel, Gui.ALIGN_EXPAND);

        _helpLabel = new WidgetLabel(_gui,
            "P — предсказание    1 — 100 мс / 0%    2 — 175 мс / 4%    0 — без эмуляции\n" +
            "R — режим репликации    F8 — рывок в обход кулдауна    F9 — расхождение    F10 — меню");
        _helpLabel.FontSize = 13;
        _hud.AddChild(_helpLabel, Gui.ALIGN_EXPAND);

        _hud.Arrange();
        _gui.AddChild(_hud, Gui.ALIGN_OVERLAP);

        _crosshair = new WidgetLabel(_gui, "+");
        _crosshair.FontSize = 30;
        _crosshair.FontOutline = 1;
        _gui.AddChild(_crosshair, Gui.ALIGN_OVERLAP | Gui.ALIGN_CENTER);
    }

    public void Update()
    {
        if (_client == null || _leaving) return;

        float dt = Unigine.Game.IFps;
        HandleHotkeys();

        if (_client.Disconnected)
        {
            _statusLabel.Text = "Сервер отклонил подключение: " + _client.LastReject + "\nF10 — вернуться в меню";
            return;
        }

        if (!_client.HasWelcome)
        {
            _connectTimer += dt;
            _statusLabel.Text = _connectTimer > 6.0
                ? "Нет ответа сервера. Проверьте IP/порт и firewall.\nF10 — вернуться в меню"
                : $"Подключение... {_connectTimer:0.0} с";
            UpdateCameraAtSpawn();
            UpdateHud();
            return;
        }

        if (!_client.HasState)
        {
            _statusLabel.Text = "Ожидание первого снимка состояния...";
            UpdateHud();
            return;
        }

        if (!_ownsLocalState)
        {
            _ownsLocalState = true;
            _yawDeg = _client.SpawnYaw * (360.0 / 65536.0);
            Log.Message($"ArenaScene: локальный игрок #{_client.PlayerId} готов\n");
        }

        UpdateLook();
        int ticks = _ticker.Advance(dt);
        for (int i = 0; i < ticks; i++)
        {
            MoveInput input = SampleInput();
            if (_forceDash)
            {
                input = input with { Dash = true };
                _forceDash = false;
            }
            _client.Simulate(input);
            _jumpLatch = false;
            _dashLatch = false;
        }

        UpdateCamera();
        UpdateRemotePlayers();
        UpdateActors();
        UpdateHud();
    }

    private void HandleHotkeys()
    {
        if (Input.IsKeyDown(Input.KEY.P))
        {
            _client.PredictionEnabled = !_client.PredictionEnabled;
            Log.Message($"Prediction: {(_client.PredictionEnabled ? "ON" : "OFF")}\n");
        }

        if (Input.IsKeyDown(Input.KEY.DIGIT_0))
            _client.SetEmulation(0, 0);
        else if (Input.IsKeyDown(Input.KEY.DIGIT_1))
            _client.SetEmulation(100, 0);
        else if (Input.IsKeyDown(Input.KEY.DIGIT_2))
            _client.SetEmulation(175, 4);

        if (Input.IsKeyDown(Input.KEY.F8))
        {
            _client.ForceDashBypass();
            _forceDash = true;
            Log.Message("Debug: локальный рывок в обход кулдауна (сервер должен отклонить)\n");
        }

        if (Input.IsKeyDown(Input.KEY.F9))
        {
            _client.ForceDivergence();
            Log.Message("Debug: вызвано локальное расхождение\n");
        }

        if (Input.IsKeyDown(Input.KEY.R))
        {
            ReplicationMode next = _client.ServerReplicationMode == ReplicationMode.Optimized
                ? ReplicationMode.Baseline
                : ReplicationMode.Optimized;
            _client.RequestReplicationToggle(next);
            Log.Message($"Репликация: запрошен режим {next}\n");
        }

        if (Input.IsKeyDown(Input.KEY.F10))
            ReturnToMenu();
    }

    private void ReturnToMenu()
    {
        if (_leaving) return;
        _leaving = true;
        _net?.Stop();
        World.LoadWorld("Menu");
    }

    private void UpdateLook()
    {
        if (!Input.MouseGrab) return;
        float sensitivity = 0.1f;
        _yawDeg -= Input.MouseDeltaRaw.x * sensitivity;
        _pitchDeg -= Input.MouseDeltaRaw.y * sensitivity;
        _pitchDeg = MathLib.Clamp(_pitchDeg, -89.0, 89.0);
        _yawDeg %= 360.0;
        if (_yawDeg < 0) _yawDeg += 360.0;

        if (Input.IsKeyDown(Input.KEY.SPACE)) _jumpLatch = true;
        if (Input.IsKeyDown(Input.KEY.ANY_SHIFT)) _dashLatch = true;
    }

    private MoveInput SampleInput()
    {
        int moveX = 0;
        int moveY = 0;
        if (Input.MouseGrab)
        {
            if (Input.IsKeyPressed(Input.KEY.W)) moveY += 127;
            if (Input.IsKeyPressed(Input.KEY.S)) moveY -= 127;
            if (Input.IsKeyPressed(Input.KEY.D)) moveX += 127;
            if (Input.IsKeyPressed(Input.KEY.A)) moveX -= 127;
        }

        var input = new MoveInput(
            (sbyte)moveX, (sbyte)moveY,
            MoveInput.YawFromRadians(_yawDeg * Math.PI / 180.0),
            _jumpLatch, _dashLatch);
        return input;
    }

    private void UpdateCameraAtSpawn()
    {
        if (_spawnPoints.Count == 0) return;
        ServerSpawn spawn = _spawnPoints[0];
        _camera.WorldPosition = new vec3((float)spawn.Position.X, (float)spawn.Position.Y, (float)spawn.Position.Z + EyeHeight);
        _camera.SetWorldDirection(new vec3(0, 1, 0), vec3.UP);
    }

    private void UpdateCamera()
    {
        PlayerState state = _client.Predicted;
        _camera.WorldPosition = new vec3(
            (float)state.Position.X,
            (float)state.Position.Y,
            (float)state.Position.Z + EyeHeight);

        double yaw = _yawDeg * Math.PI / 180.0;
        double pitch = _pitchDeg * Math.PI / 180.0;
        double cp = Math.Cos(pitch);
        _camera.SetWorldDirection(
            new vec3((float)(-Math.Sin(yaw) * cp), (float)(Math.Cos(yaw) * cp), (float)Math.Sin(pitch)),
            vec3.UP);
    }

    private void UpdateRemotePlayers()
    {
        List<RemotePlayerState> players = _client.GetRemotePlayers();
        if (_remoteCount != players.Count)
            Log.Message($"ArenaScene: удалённых игроков {players.Count}\n");
        _remoteCount = players.Count;
        var seen = new HashSet<byte>();

        foreach (RemotePlayerState player in players)
        {
            seen.Add(player.Id);
            if (!_capsules.TryGetValue(player.Id, out ObjectMeshDynamic capsule))
            {
                capsule = Primitives.CreateCapsule(CapsuleRadius, CapsuleHeight, 16, 32);
                capsule.Name = $"RemotePlayer_{player.Id}";
                capsule.SetMaterialParameterFloat4("albedo_color", ColorFor(player.Id), 0);
                _capsules[player.Id] = capsule;
            }

            capsule.WorldPosition = new vec3(
                (float)player.Position.X,
                (float)player.Position.Y,
                (float)player.Position.Z + _capsuleZOffset);
            float yaw = player.Yaw * (360.0f / 65536.0f);
            capsule.SetWorldRotation(new quat(vec3.UP, yaw));
        }

        var stale = new List<byte>();
        foreach (byte id in _capsules.Keys)
            if (!seen.Contains(id)) stale.Add(id);
        foreach (byte id in stale)
        {
            _capsules[id].DeleteLater();
            _capsules.Remove(id);
        }
    }

    private void CreateActorProps()
    {
        foreach (ArenaActorDescriptor descriptor in ArenaActors.CreateDescriptors())
        {
            ObjectMeshDynamic box = Primitives.CreateBox(new vec3(descriptor.Size, descriptor.Size, descriptor.Size));
            box.Name = $"ReplicatedActor_{descriptor.Id}";
            box.WorldPosition = new vec3(
                (float)descriptor.Spawn.X,
                (float)descriptor.Spawn.Y,
                (float)descriptor.Spawn.Z);
            vec4 color = descriptor.Static
                ? new vec4(0.45f, 0.55f, 0.65f, 1.0f)
                : new vec4(0.95f, 0.55f, 0.18f, 1.0f);
            box.SetMaterialParameterFloat4("albedo_color", color, 0);
            _actorNodes[descriptor.Id] = box;
            _actorTargets[descriptor.Id] = descriptor.Spawn;
        }
        Log.Message($"ArenaScene: создано {_actorNodes.Count} сетевых объектов\n");
    }

    private void UpdateActors()
    {
        ActorSnapshot[] actors = _client.GetActorStates();
        _replicatedActors = actors.Length;
        foreach (ActorSnapshot actor in actors)
            _actorTargets[actor.Id] = actor.Position;

        float blend = MathLib.Clamp(Unigine.Game.IFps * 12.0f, 0.0f, 1.0f);
        foreach (var pair in _actorNodes)
        {
            if (!_actorTargets.TryGetValue(pair.Key, out Vec3 target)) continue;
            vec3 current = pair.Value.WorldPosition;
            vec3 destination = new vec3((float)target.X, (float)target.Y, (float)target.Z);
            vec3 next = new vec3(
                current.x + (destination.x - current.x) * blend,
                current.y + (destination.y - current.y) * blend,
                current.z + (destination.z - current.z) * blend);
            pair.Value.WorldPosition = next;
        }
    }

    private static vec4 ColorFor(byte id)
    {
        float h = (id * 0.17f) % 1.0f;
        float r = Math.Abs(h * 6.0f - 3.0f) - 1.0f;
        float g = 2.0f - Math.Abs(h * 6.0f - 2.0f);
        float b = 2.0f - Math.Abs(h * 6.0f - 4.0f);
        return new vec4(MathLib.Clamp(r, 0.25f, 1.0f), MathLib.Clamp(g, 0.25f, 1.0f), MathLib.Clamp(b, 0.25f, 1.0f), 1.0f);
    }

    private void UpdateHud()
    {
        _hudTimer += Unigine.Game.IFps;
        if (_hudTimer < 0.1) return;
        _hudTimer = 0;

        string role = _net.Server != null ? "Listen Server" : "Client";
        int players = _net.Server != null ? _net.Server.PlayerCount : _remoteCount + 1;
        _statusLabel.Text = $"{role} • игрок #{_client.PlayerId} • {players} в сессии • " +
            (_client.IsEncrypted ? "AES-256-GCM" : "ключи...");

        string emu = _client.OutLatencyMs <= 0 && _client.LossPercent <= 0
            ? "выкл."
            : $"{_client.OutLatencyMs:0} мс / {_client.LossPercent:0.#}%";
        string serverEvent = "";
        byte ev = _client.LastServerEvents;
        if ((ev & (byte)StepEvents.DashRejectedCooldown) != 0) serverEvent = "\nСервер: рывок отклонён (кулдаун)";
        else if ((ev & (byte)StepEvents.DashRejectedAirborne) != 0) serverEvent = "\nСервер: рывок отклонён (в воздухе)";
        else if ((ev & (byte)StepEvents.HitWall) != 0) serverEvent = "\nСервер: столкновение со стеной";

        _statsLabel.Text =
            string.Format(CultureInfo.InvariantCulture,
                "Ping: {0:0} мс\nПредсказание: {1}\nЭмуляция: {2}\nКоррекций: {3} (последняя {4:0.00} м)\nSeq: {5} / ack {6}, в полёте {7}\nОбъектов: {8}, в снимке: {9}, режим: {10}\nСервер: {11:0.0} KB/s",
                _client.PingMs,
                _client.PredictionEnabled ? "ВКЛ" : "ВЫКЛ",
                emu,
                _client.Corrections,
                _client.LastCorrectionError,
                _client.InputSeq,
                _client.LastAck,
                _client.PendingInputs,
                _actorNodes.Count,
                _replicatedActors,
                _client.ServerReplicationMode == ReplicationMode.Baseline ? "BASELINE" : "OPTIMIZED",
                _client.ServerKbps) + serverEvent;
    }

    public void Shutdown()
    {
        if (_gui != null)
        {
            if (_hud != null) _gui.RemoveChild(_hud);
            if (_crosshair != null) _gui.RemoveChild(_crosshair);
        }
        _hud?.DeleteLater();
        _crosshair?.DeleteLater();
        _hud = null;
        _crosshair = null;

        foreach (ObjectMeshDynamic capsule in _capsules.Values)
            capsule.DeleteLater();
        _capsules.Clear();
        foreach (ObjectMeshDynamic actor in _actorNodes.Values)
            actor.DeleteLater();
        _actorNodes.Clear();
        _actorTargets.Clear();

        _camera?.DeleteLater();
        _camera = null;

        if (!_leaving)
            _net?.Stop();

        Input.MouseCursorHide = false;
        Input.MouseHandle = Input.MOUSE_HANDLE.USER;
    }
}
