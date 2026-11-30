using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Mp.Core.Movement;
using Mp.Core.Net;

namespace MultiplayerPractice.Net;

public readonly record struct ServerSpawn(Vec3 Position, ushort Yaw);

public sealed class NetServer : IDisposable
{
    private sealed class Incoming
    {
        public byte[] Data;
        public IPEndPoint Endpoint;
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
        public ServerPlayer(byte id, IPEndPoint endpoint, PlayerState state)
        {
            Id = id;
            Endpoint = endpoint;
            State = state;
        }
    }

    private readonly UdpClient _socket;
    private readonly Thread _receiveThread;
    private readonly ConcurrentQueue<Incoming> _inbox = new();
    private readonly Dictionary<IPEndPoint, ServerPlayer> _players = new();
    private readonly List<(IPEndPoint Endpoint, string Name)> _pending = new();
    private readonly MovementConfig _config = MovementConfig.Default;
    private readonly int _port;
    private volatile bool _running;
    private Level _level;
    private IReadOnlyList<ServerSpawn> _spawns = Array.Empty<ServerSpawn>();
    private double _accumulator;
    private double _timeoutTimer;
    private uint _tick;
    private byte _nextId = 1;

    public Action<string> Log;
    public Action<byte, string> PlayerJoined;
    public Action<byte, string> PlayerLeft;

    public int Port => _port;
    public int PlayerCount => _players.Count;
    public uint CurrentTick => _tick;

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
    public bool IsRunning => _running;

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
                    reader.ReadUInt32(); // client tick
                    reader.ReadDouble(); // client time (unused by server)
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

    private void TryAddPlayer(IPEndPoint endpoint, string name)
    {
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

    private void Send(byte[] data, IPEndPoint endpoint)
    {
        try
        {
            _socket.Send(data, data.Length, endpoint);
        }
        catch (Exception)
        {
            // The endpoint may have gone away between receive and send.
        }
    }

    private void TickOnce()
    {
        _tick++;
        foreach (ServerPlayer player in _players.Values)
            StepPlayer(player);

        if (_tick % (NetProtocol.TickRate / NetProtocol.SnapshotRate) == 0)
            SendSnapshots();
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
        var snapshot = new SnapshotPacket { ServerTick = _tick, Players = players };
        byte[] data = Wire.SerializeSnapshot(snapshot);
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
    }
}
