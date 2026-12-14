using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Mp.Core.Movement;
using Mp.Core.Net;
using MultiplayerPractice.Game;

namespace MultiplayerPractice.Net;

public readonly record struct ServerSpawn(Vec3 Position, ushort Yaw);

public enum ReplicationMode : byte
{
    Baseline = 0,
    Optimized = 1,
}

/// <summary>Simple 10 m spatial grid used by the Replication Graph pass.</summary>
public static class ReplicationGrid
{
    public const float CellSize = 10.0f;

    public static (int X, int Y) Cell(Vec3 position) =>
        ((int)Math.Floor(position.X / CellSize), (int)Math.Floor(position.Y / CellSize));
}

/// <summary>
/// Authoritative UDP server. Besides player movement it replicates a set of
/// arena props: baseline sends every prop to everyone, optimized mode uses
/// spatial relevance, dormancy, dirty flags, quantization and lower update rates.
/// </summary>
public sealed class NetServer : IDisposable
{
    private sealed class Incoming
    {
        public byte[] Data;
        public IPEndPoint Endpoint;
        public bool Decrypted;
        public Incoming(byte[] data, IPEndPoint endpoint) { Data = data; Endpoint = endpoint; }
    }

    private sealed class ServerPlayer
    {
        public byte Id;
        public string Name = "Player";
        public IPEndPoint Endpoint;
        public PlayerState State;
        public uint LastApplied;
        public byte LastEvents;
        public double LastSeen;
        public readonly SortedDictionary<uint, MoveInput> Buffer = new();
        public readonly HashSet<ushort> SentStaticActors = new();
        public readonly Dictionary<ushort, uint> LastActorVersion = new();
        public readonly Dictionary<ushort, uint> LastActorTick = new();
        public int LastActorSentCount;
        public ServerPlayer(byte id, IPEndPoint endpoint, PlayerState state)
        {
            Id = id;
            Endpoint = endpoint;
            State = state;
        }
    }

    private sealed class ServerActor
    {
        public ushort Id;
        public Vec3 Position;
        public ushort YawQ;
        public bool Static;
        public Vec3 Center;
        public double Radius;
        public double AngularSpeed;
        public double Phase;
        public float Size;
        public uint Version;
    }

    private readonly UdpClient _socket;
    private readonly Thread _receiveThread;
    private readonly ConcurrentQueue<Incoming> _inbox = new();
    private readonly Dictionary<IPEndPoint, ServerPlayer> _players = new();
    private readonly Dictionary<IPEndPoint, SecureSession> _sessions = new();
    private readonly List<(IPEndPoint Endpoint, string Name)> _pending = new();
    private readonly List<ServerActor> _actors = new();
    private readonly Dictionary<(int, int), List<ServerActor>> _actorCells = new();
    private readonly MovementConfig _config = MovementConfig.Default;
    private readonly int _port;
    private volatile bool _running;
    private Level _level;
    private IReadOnlyList<ServerSpawn> _spawns = Array.Empty<ServerSpawn>();
    private double _accumulator;
    private double _timeoutTimer;
    private uint _tick;
    private byte _nextId = 1;
    private long _bytesWindow;
    private long _bytesTotal;
    private double _outKbps;
    private int _lastActorsSent;

    public Action<string> Log;
    public Action<byte, string> PlayerJoined;
    public Action<byte, string> PlayerLeft;

    public int Port => _port;
    public int PlayerCount => _players.Count;
    public uint CurrentTick => _tick;
    public int ActorCount => _actors.Count;
    public double OutKbps => _outKbps;
    public long BytesTotal => _bytesTotal;
    public int LastActorsSent => _lastActorsSent;
    public ReplicationMode ReplicationMode { get; set; } = ReplicationMode.Optimized;
    public bool IsRunning => _running;

    public bool TryGetPlayerState(byte id, out PlayerState state)
    {
        foreach (ServerPlayer player in _players.Values)
        {
            if (player.Id == id)
            {
                state = player.State;
                return true;
            }
        }
        state = default;
        return false;
    }

    public NetServer(int port)
    {
        _port = port;
        _socket = new UdpClient(new IPEndPoint(IPAddress.Any, port));
        _socket.Client.ReceiveBufferSize = 1 << 20;
        _running = true;
        _receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "MpServerRx" };
        _receiveThread.Start();
    }

    private void ReceiveLoop()
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);
        while (_running)
        {
            try
            {
                byte[] data = _socket.Receive(ref remote);
                _inbox.Enqueue(new Incoming(data, new IPEndPoint(remote.Address, remote.Port)));
            }
            catch (SocketException)
            {
                if (!_running) break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception)
            {
                if (!_running) break;
            }
        }
    }

    public void AttachLevel(Level level, IReadOnlyList<ServerSpawn> spawns)
    {
        _level = level;
        _spawns = spawns;
        if (_actors.Count == 0)
        {
            foreach (ArenaActorDescriptor descriptor in ArenaActors.CreateDescriptors())
            {
                _actors.Add(new ServerActor
                {
                    Id = descriptor.Id,
                    Position = descriptor.Spawn,
                    YawQ = 0,
                    Static = descriptor.Static,
                    Center = descriptor.Center,
                    Radius = descriptor.Radius,
                    AngularSpeed = descriptor.AngularSpeed,
                    Phase = descriptor.Phase,
                    Size = descriptor.Size,
                });
            }
            Log?.Invoke($"Репликация: {_actors.Count} объектов ({ArenaActors.StaticCount} статических, {ArenaActors.DynamicCount} динамических)");
            foreach (ServerActor actor in _actors)
            {
                (int x, int y) cell = ReplicationGrid.Cell(actor.Position);
                if (!_actorCells.TryGetValue(cell, out List<ServerActor> list))
                {
                    list = new List<ServerActor>();
                    _actorCells[cell] = list;
                }
                list.Add(actor);
            }
        }

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            var pending = _pending[i];
            _pending.RemoveAt(i);
            TryAddPlayer(pending.Endpoint, pending.Name);
        }
    }

    public void Update(double frameSeconds, double now)
    {
        if (!_running) return;
        PumpInbox(now);

        _timeoutTimer += frameSeconds;
        if (_timeoutTimer >= 1.0)
        {
            _timeoutTimer = 0;
            RemoveTimedOut(now);
        }

        if (_level == null) return;

        _accumulator += Math.Min(frameSeconds, 0.1);
        int steps = 0;
        while (_accumulator >= Mp.Core.Movement.Tick.Dt && steps < 8)
        {
            _accumulator -= Mp.Core.Movement.Tick.Dt;
            TickOnce();
            steps++;
        }
        if (_accumulator > 0.5) _accumulator = 0;
    }

    private void PumpInbox(double now)
    {
        int processed = 0;
        while (processed < 512 && _inbox.TryDequeue(out Incoming incoming))
        {
            processed++;
            HandleDatagram(incoming, now);
        }
    }

    private void HandleDatagram(Incoming incoming, double now)
    {
        byte[] data = incoming.Data;
        if (data.Length < 1 || data.Length > NetProtocol.MaxDatagramSize) return;

        try
        {
            using var reader = Wire.Reader(data);
            PacketType type = (PacketType)reader.ReadByte();

            if (type == PacketType.KeyExchange)
            {
                HandleKeyExchange(reader, incoming.Endpoint);
                return;
            }

            if (type == PacketType.Encrypted)
            {
                if (!incoming.Decrypted)
                    DecryptAndHandle(reader, incoming.Endpoint, now);
                return;
            }

            // Everything except the key exchange must be encrypted.
            if (!incoming.Decrypted)
                return;

            switch (type)
            {
                case PacketType.Hello:
                {
                    byte version = reader.ReadByte();
                    string name = reader.ReadString();
                    if (version != NetProtocol.Version)
                    {
                        Send(Wire.SerializeReject(new RejectPacket($"Несовпадение версии протокола: сервер {NetProtocol.Version}, клиент {version}")), incoming.Endpoint);
                        return;
                    }
                    if (_players.TryGetValue(incoming.Endpoint, out ServerPlayer existing))
                    {
                        existing.LastSeen = now;
                        SendWelcome(existing);
                        return;
                    }
                    if (_level == null)
                    {
                        _pending.RemoveAll(p => p.Endpoint.Equals(incoming.Endpoint));
                        _pending.Add((incoming.Endpoint, name));
                        return;
                    }
                    TryAddPlayer(incoming.Endpoint, name);
                    break;
                }
                case PacketType.Input:
                {
                    if (!_players.TryGetValue(incoming.Endpoint, out ServerPlayer player)) return;
                    player.LastSeen = now;
                    uint seq = reader.ReadUInt32();
                    reader.ReadUInt32();
                    reader.ReadDouble();
                    MoveInput current = Wire.ReadMove(reader);
                    MoveInput prev1 = Wire.ReadMove(reader);
                    MoveInput prev2 = Wire.ReadMove(reader);
                    if (seq > 0) player.Buffer.TryAdd(seq, current);
                    if (seq > 1) player.Buffer.TryAdd(seq - 1, prev1);
                    if (seq > 2) player.Buffer.TryAdd(seq - 2, prev2);
                    break;
                }
                case PacketType.Ping:
                {
                    uint id = reader.ReadUInt32();
                    double time = reader.ReadDouble();
                    Send(Wire.SerializePong(new PongPacket(id, time)), incoming.Endpoint);
                    break;
                }
                case PacketType.ReplicationToggle:
                {
                    byte mode = reader.ReadByte();
                    ReplicationMode = mode == 0 ? ReplicationMode.Baseline : ReplicationMode.Optimized;
                    Log?.Invoke($"Режим репликации: {ReplicationMode}");
                    break;
                }
                case PacketType.Disconnect:
                {
                    if (_players.TryGetValue(incoming.Endpoint, out ServerPlayer player))
                        RemovePlayer(player, "disconnect");
                    break;
                }
            }
        }
        catch (Exception)
        {
            // A malformed or truncated datagram must never take the server down.
        }
    }

    private void HandleKeyExchange(BinaryReader reader, IPEndPoint endpoint)
    {
        byte version = reader.ReadByte();
        if (version != NetProtocol.Version) return;
        int length = reader.ReadUInt16();
        if (length <= 0 || length > 256) return;
        byte[] publicKey = reader.ReadBytes(length);

        SecureSession session = _sessions.GetValueOrDefault(endpoint);
        if (session == null)
        {
            session = new SecureSession();
            _sessions[endpoint] = session;
        }
        if (!session.IsReady)
        {
            try
            {
                session.DeriveKey(publicKey);
                Log?.Invoke($"Ключи: сессия с {endpoint} установлена");
            }
            catch (Exception e)
            {
                Log?.Invoke($"Ключи: ошибка обмена с {endpoint}: {e.Message}");
            }
        }
        SendDirect(Wire.SerializeKeyExchange(new KeyExchangePacket(session.PublicKey)), endpoint);
    }

    private void DecryptAndHandle(BinaryReader reader, IPEndPoint endpoint, double now)
    {
        SecureSession session = _sessions.GetValueOrDefault(endpoint);
        if (session == null || !session.IsReady) return;
        uint sequence = reader.ReadUInt32();
        int length = reader.ReadUInt16();
        if (length <= 0 || length > NetProtocol.MaxDatagramSize) return;
        byte[] sealedData = reader.ReadBytes(length);
        byte[] aad = Wire.EncryptedAad(sequence);
        if (!session.TryOpen(sequence, sealedData, aad, out byte[] plaintext))
        {
            Log?.Invoke($"AUTH_FAIL: отклонён пакет от {endpoint}");
            return;
        }
        HandleDatagram(new Incoming(plaintext, endpoint) { Decrypted = true }, now);
    }

    private void TryAddPlayer(IPEndPoint endpoint, string name)
    {
        if (!_sessions.TryGetValue(endpoint, out SecureSession session) || !session.IsReady)
            return;
        if (_level == null)
        {
            _pending.RemoveAll(p => p.Endpoint.Equals(endpoint));
            _pending.Add((endpoint, name));
            return;
        }
        if (_players.Count >= NetProtocol.MaxPlayers)
        {
            Send(Wire.SerializeReject(new RejectPacket("Сервер заполнен")), endpoint);
            return;
        }

        byte id = _nextId++;
        while (id == 0 || _players.Values.Any(p => p.Id == id))
            id = _nextId++;

        ServerSpawn spawn = SpawnFor(id - 1);
        PlayerState state = PlayerState.Spawn(new Vec3(spawn.Position.X, spawn.Position.Y, spawn.Position.Z), _level.FloorZ)
            with { YawQ = spawn.Yaw };
        var player = new ServerPlayer(id, endpoint, state) { LastSeen = NowSeconds(), Name = name };
        _players[endpoint] = player;
        Log?.Invoke($"Игрок #{id} ({name}) подключился с {endpoint}");
        PlayerJoined?.Invoke(id, name);
        SendWelcome(player);
    }

    private ServerSpawn SpawnFor(int index)
    {
        if (_spawns.Count == 0)
            return new ServerSpawn(Vec3.Zero, 0);
        int wrapped = index % _spawns.Count;
        ServerSpawn spawn = _spawns[wrapped];
        if (index >= _spawns.Count)
        {
            int ring = index / _spawns.Count;
            Vec3 offset = spawn.Position + new Vec3(1.5 * ring, 0, 0);
            return spawn with { Position = offset };
        }
        return spawn;
    }

    private void SendWelcome(ServerPlayer player)
    {
        var welcome = new WelcomePacket(player.Id, _tick,
            (float)player.State.Position.X,
            (float)player.State.Position.Y,
            (float)player.State.Position.Z,
            player.State.YawQ);
        Send(Wire.SerializeWelcome(welcome), player.Endpoint);
    }

    private void Send(byte[] plaintext, IPEndPoint endpoint)
    {
        SecureSession session = _sessions.GetValueOrDefault(endpoint);
        if (session == null || !session.IsReady) return;
        uint sequence = session.NextSequence;
        byte[] sealedData = session.Seal(plaintext, Wire.EncryptedAad(sequence));
        SendDirect(Wire.SerializeEncrypted(sequence, sealedData), endpoint);
    }

    private void SendDirect(byte[] data, IPEndPoint endpoint)
    {
        try
        {
            _socket.Send(data, data.Length, endpoint);
            _bytesWindow += data.Length;
            _bytesTotal += data.Length;
        }
        catch (Exception)
        {
            // The endpoint may have gone away between receive and send.
        }
    }

    private void TickOnce()
    {
        _tick++;
        UpdateActors();
        foreach (ServerPlayer player in _players.Values)
            StepPlayer(player);

        if (_tick % (NetProtocol.TickRate / NetProtocol.SnapshotRate) == 0)
            SendSnapshots();
    }

    private void UpdateActors()
    {
        double time = _tick * Mp.Core.Movement.Tick.Dt;
        foreach (ServerActor actor in _actors)
        {
            if (actor.Static) continue;
            double angle = actor.Phase + time * actor.AngularSpeed;
            actor.Position = new Vec3(
                actor.Center.X + Math.Cos(angle) * actor.Radius,
                actor.Center.Y + Math.Sin(angle) * actor.Radius,
                0.8);
            actor.YawQ = MoveInput.YawFromRadians(angle + Math.PI / 2.0);
            if (_tick % 3 == 0)
                actor.Version++;
        }
    }

    private void StepPlayer(ServerPlayer player)
    {
        if (_level == null) return;
        int applied = 0;
        while (player.Buffer.Count > 0 && applied < 8)
        {
            uint first = player.Buffer.Keys.First();
            if (first <= player.LastApplied)
            {
                player.Buffer.Remove(first);
                continue;
            }
            if (first > player.LastApplied + 1)
                player.LastApplied = first - 1;

            MoveInput input = player.Buffer[first];
            player.Buffer.Remove(first);
            player.State = MovementSimulator.Step(player.State, input, _config, _level, out StepEvents events);
            player.LastApplied = first;
            player.LastEvents = (byte)events;
            applied++;
        }
    }

    private void SendSnapshots()
    {
        if (_players.Count == 0) return;
        PlayerSnapshot[] players = _players.Values
            .OrderBy(p => p.Id)
            .Select(p => new PlayerSnapshot(p.Id, p.LastApplied, p.State, p.LastEvents))
            .ToArray();

        _lastActorsSent = 0;
        foreach (ServerPlayer player in _players.Values)
        {
            ActorSnapshot[] actors = BuildActorsFor(player);
            _lastActorsSent = Math.Max(_lastActorsSent, actors.Length);
            var snapshot = new SnapshotPacket
            {
                ServerTick = _tick,
                Players = players,
                ActorEncoding = ReplicationMode == ReplicationMode.Baseline ? ActorEncoding.Baseline : ActorEncoding.Quantized,
                Actors = actors,
            };
            Send(Wire.SerializeSnapshot(snapshot), player.Endpoint);
            player.LastActorSentCount = actors.Length;
        }

        if (_tick % NetProtocol.TickRate == 0)
        {
            _outKbps = _bytesWindow / 1024.0;
            _bytesWindow = 0;
            SendStats();
            if (_tick % (NetProtocol.TickRate * 5) == 0)
                Log?.Invoke($"Трафик: mode={ReplicationMode} actors={_lastActorsSent}/{_actors.Count} out={_outKbps:0.0} KB/s");
        }
    }

    private ActorSnapshot[] BuildActorsFor(ServerPlayer player)
    {
        if (ReplicationMode == ReplicationMode.Baseline)
        {
            var all = new ActorSnapshot[_actors.Count];
            for (int i = 0; i < _actors.Count; i++)
            {
                ServerActor actor = _actors[i];
                all[i] = new ActorSnapshot(actor.Id, actor.Position, actor.YawQ,
                    (byte)((actor.Static ? ActorFlags.Static : ActorFlags.Dynamic) | (actor.Static ? 0 : ActorFlags.Moving)));
            }
            return all;
        }

        var relevant = new List<ActorSnapshot>(16);
        Vec3 playerPos = player.State.Position;
        double playerYaw = player.State.YawQ * (2.0 * Math.PI / 65536.0);
        double forwardX = -Math.Sin(playerYaw);
        double forwardY = Math.Cos(playerYaw);

        (int cellX, int cellY) = ReplicationGrid.Cell(playerPos);
        var candidates = new List<ServerActor>(64);
        for (int x = cellX - 3; x <= cellX + 3; x++)
        for (int y = cellY - 3; y <= cellY + 3; y++)
            if (_actorCells.TryGetValue((x, y), out List<ServerActor> list))
                candidates.AddRange(list);

        foreach (ServerActor actor in candidates)
        {
            double dx = actor.Position.X - playerPos.X;
            double dy = actor.Position.Y - playerPos.Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance > 32.0) continue;

            // Unreal-style IsNetRelevantFor: distance + view direction.
            double dot = distance < 0.01 ? 1 : (dx * forwardX + dy * forwardY) / distance;
            if (dot < -0.55 && distance > 8.0) continue;

            if (actor.Static)
            {
                if (player.SentStaticActors.Add(actor.Id))
                    relevant.Add(new ActorSnapshot(actor.Id, actor.Position, actor.YawQ, ActorFlags.Static));
                continue;
            }

            int minTicks = distance < 15.0 ? 3 : 6;
            if (player.LastActorVersion.TryGetValue(actor.Id, out uint version) &&
                version == actor.Version &&
                _tick - player.LastActorTick.GetValueOrDefault(actor.Id) < minTicks)
                continue;
            if (_tick - player.LastActorTick.GetValueOrDefault(actor.Id) < minTicks)
                continue;

            player.LastActorVersion[actor.Id] = actor.Version;
            player.LastActorTick[actor.Id] = _tick;
            relevant.Add(new ActorSnapshot(actor.Id, actor.Position, actor.YawQ,
                ActorFlags.Dynamic | ActorFlags.Moving));
        }
        return relevant.ToArray();
    }

    private void SendStats()
    {
        var stats = new StatsPacket(_outKbps, (byte)ReplicationMode, (ushort)_lastActorsSent,
            (byte)_players.Count, (uint)Math.Min(_bytesTotal, uint.MaxValue));
        byte[] data = Wire.SerializeStats(stats);
        foreach (ServerPlayer player in _players.Values)
            Send(data, player.Endpoint);
    }

    private void RemoveTimedOut(double now)
    {
        List<ServerPlayer> dead = _players.Values
            .Where(p => now - p.LastSeen > NetProtocol.PlayerTimeoutSeconds)
            .ToList();
        foreach (ServerPlayer player in dead)
            RemovePlayer(player, "timeout");
    }

    private void RemovePlayer(ServerPlayer player, string reason)
    {
        if (reason == "timeout")
            Send(Wire.SerializeReject(new RejectPacket("Сервер не отвечает: таймаут")), player.Endpoint);
        _players.Remove(player.Endpoint);
        if (_sessions.Remove(player.Endpoint, out SecureSession session))
            session.Dispose();
        Log?.Invoke($"Игрок #{player.Id} отключился ({reason})");
        PlayerLeft?.Invoke(player.Id, reason);
    }

    private static double NowSeconds() => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    public void Dispose()
    {
        if (!_running) return;
        _running = false;
        try { _socket.Close(); } catch { }
        try { _receiveThread.Join(300); } catch { }
        _socket.Dispose();
        _players.Clear();
        _pending.Clear();
        foreach (SecureSession session in _sessions.Values)
            session.Dispose();
        _sessions.Clear();
    }
}
