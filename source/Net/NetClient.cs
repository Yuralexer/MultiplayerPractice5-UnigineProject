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

namespace MultiplayerPractice.Net;

public readonly record struct RemotePlayerState(byte Id, Vec3 Position, ushort Yaw, bool OnGround, bool Dashing);

public sealed class NetClient : IDisposable
{
    private sealed class Incoming
    {
        public byte[] Data;
        public Incoming(byte[] data) { Data = data; }
    }

    private readonly record struct HistoryEntry(uint Seq, MoveInput Input, PlayerState State);

    private sealed class SnapshotFrame
    {
        public uint Tick;
        public PlayerSnapshot[] Players = Array.Empty<PlayerSnapshot>();
        public ActorSnapshot[] Actors = Array.Empty<ActorSnapshot>();
    }

    private readonly UdpClient _socket;
    private Thread _receiveThread;
    private readonly ConcurrentQueue<Incoming> _inbox = new();
    private readonly NetEmulator _emulator = new();
    private readonly List<HistoryEntry> _history = new();
    private readonly List<SnapshotFrame> _frames = new();
    private readonly MovementConfig _config = MovementConfig.Default;
    private SecureSession _crypto;
    private volatile bool _running;
    private double _helloTimer;
    private double _pingTimer;
    private uint _pingId;
    private double _lastPingTime;
    private uint _clientTick;

    public Action<string> Log;

    public string PlayerName = "Player";
    public bool HasWelcome { get; private set; }
    public bool IsEncrypted => _crypto != null && _crypto.IsReady;
    public bool Disconnected { get; private set; }
    public string LastReject { get; private set; }
    public byte PlayerId { get; private set; }
    public Vec3 SpawnPosition { get; private set; }
    public ushort SpawnYaw { get; private set; }

    public bool PredictionEnabled { get; set; } = true;
    public double PingMs { get; private set; }
    public int Corrections { get; private set; }
    public double LastCorrectionError { get; private set; }
    public uint LastAck { get; private set; }
    public byte LastServerEvents { get; private set; }
    public uint LatestServerTick { get; private set; }
    public double ServerKbps { get; private set; }
    public int ServerActorsSent { get; private set; }
    public ReplicationMode ServerReplicationMode { get; private set; } = ReplicationMode.Optimized;
    public int LastSnapshotBytes { get; private set; }
    public PlayerState Predicted { get; private set; }
    public PlayerState Authoritative { get; private set; }
    public bool HasState { get; private set; }
    public uint InputSeq => _lastSeq;
    public int PendingInputs => _history.Count;
    public double OutLatencyMs => _emulator.OutLatencyMs;
    public double LossPercent => _emulator.OutLossPercent;

    private uint _lastSeq;
    private bool _forcedDivergence;
    private Level _level;
    private MoveInput _previous1;
    private MoveInput _previous2;

    public NetClient()
    {
        _socket = new UdpClient();
        _socket.Client.ReceiveBufferSize = 1 << 20;
        _socket.Client.SendBufferSize = 1 << 20;
        LastReject = string.Empty;
    }

    public void Connect(string host, int port, string playerName)
    {
        PlayerName = playerName;
        _crypto = new SecureSession();
        _socket.Connect(host, port);
        _running = true;
        _receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "MpClientRx" };
        _receiveThread.Start();
        Log?.Invoke($"UDP клиент направлен на {host}:{port}");
    }

    public void SetLevel(Level level)
    {
        _level = level;
        if (HasWelcome && !HasState)
            InitializeAtSpawn();
    }

    public void SetEmulation(double latencyMs, double lossPercent)
    {
        _emulator.Reset(latencyMs, lossPercent);
    }

    public void SetLossless()
    {
        _emulator.Reset(0, 0);
    }

    private void ReceiveLoop()
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);
        while (_running)
        {
            try
            {
                byte[] data = _socket.Receive(ref remote);
                _inbox.Enqueue(new Incoming(data));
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

    public void Update(double frameSeconds, double now)
    {
        if (!_running) return;

        while (_inbox.TryDequeue(out Incoming incoming))
            _emulator.QueueInbound(incoming.Data, Stopwatch.GetTimestamp());

        _emulator.FlushInbound(Stopwatch.GetTimestamp(), HandleDatagram);
        _emulator.FlushOutbound(Stopwatch.GetTimestamp(), SendDirect);

        if (!_crypto.IsReady)
        {
            _helloTimer += frameSeconds;
            if (_helloTimer >= 0.25)
            {
                _helloTimer = 0;
                SendKeyExchange();
            }
        }
        else if (!HasWelcome && !Disconnected)
        {
            _helloTimer += frameSeconds;
            if (_helloTimer >= 0.25)
            {
                _helloTimer = 0;
                SendRaw(Wire.SerializeHello(new HelloPacket(PlayerName)));
            }
        }

        if (HasWelcome)
        {
            _pingTimer += frameSeconds;
            if (_pingTimer >= 1.0)
            {
                _pingTimer = 0;
                _lastPingTime = now;
                SendRaw(Wire.SerializePing(new PingPacket(++_pingId, now)));
            }
        }
    }

    public void Simulate(MoveInput input)
    {
        if (!_running || !HasWelcome || _level == null) return;
        if (!HasState) InitializeAtSpawn();

        _lastSeq++;
        _clientTick++;

        if (PredictionEnabled)
        {
            PlayerState next = MovementSimulator.Step(Predicted, input, _config, _level, out _);
            Predicted = next;
            _history.Add(new HistoryEntry(_lastSeq, input, next));
            if (_history.Count > 360) _history.RemoveAt(0);
        }

        var packet = new InputPacket(_lastSeq, _clientTick, NowSeconds(), input, _previous1, _previous2);
        _previous2 = _previous1;
        _previous1 = input;
        SendRaw(Wire.SerializeInput(packet));
    }

    private void InitializeAtSpawn()
    {
        double floorZ = _level?.FloorZ ?? 0;
        Authoritative = PlayerState.Spawn(SpawnPosition, floorZ) with { YawQ = SpawnYaw };
        Predicted = Authoritative;
        HasState = true;
    }

    private void HandleDatagram(byte[] data)
    {
        if (data.Length < 1 || data.Length > NetProtocol.MaxDatagramSize) return;
        try
        {
            using var reader = Wire.Reader(data);
            PacketType type = (PacketType)reader.ReadByte();
            if (type == PacketType.KeyExchange)
            {
                HandleKeyExchange(reader);
                return;
            }
            if (type == PacketType.Encrypted)
            {
                if (_crypto == null || !_crypto.IsReady) return;
                uint sequence = reader.ReadUInt32();
                int length = reader.ReadUInt16();
                if (length <= 0 || length > NetProtocol.MaxDatagramSize) return;
                byte[] sealedData = reader.ReadBytes(length);
                if (!_crypto.TryOpen(sequence, sealedData, Wire.EncryptedAad(sequence), out byte[] plaintext))
                {
                    Log?.Invoke("AUTH_FAIL: пакет не прошёл проверку");
                    return;
                }
                HandlePlain(plaintext);
            }
        }
        catch (Exception)
        {
            // Ignore malformed packets.
        }
    }

    private void HandlePlain(byte[] data)
    {
        if (data.Length < 1 || data.Length > NetProtocol.MaxDatagramSize) return;
        try
        {
            using var reader = Wire.Reader(data);
            PacketType type = (PacketType)reader.ReadByte();
            switch (type)
            {
                case PacketType.Welcome:
                {
                    byte id = reader.ReadByte();
                    uint tick = reader.ReadUInt32();
                    float x = reader.ReadSingle();
                    float y = reader.ReadSingle();
                    float z = reader.ReadSingle();
                    ushort yaw = reader.ReadUInt16();
                    PlayerId = id;
                    LatestServerTick = tick;
                    SpawnPosition = new Vec3(x, y, z);
                    SpawnYaw = yaw;
                    HasWelcome = true;
                    if (_level != null) InitializeAtSpawn();
                    Log?.Invoke($"Подключено: игрок #{id}, спавн ({x:0.0}, {y:0.0}, {z:0.0})");
                    break;
                }
                case PacketType.Reject:
                {
                    LastReject = reader.ReadString();
                    Disconnected = true;
                    HasWelcome = false;
                    Log?.Invoke("Сервер отклонил подключение: " + LastReject);
                    break;
                }
                case PacketType.Snapshot:
                {
                    SnapshotPacket snapshot = Wire.ReadSnapshot(reader);
                    LastSnapshotBytes = data.Length;
                    AcceptSnapshot(snapshot);
                    break;
                }
                case PacketType.Stats:
                {
                    ServerKbps = reader.ReadDouble();
                    ServerReplicationMode = (ReplicationMode)reader.ReadByte();
                    ServerActorsSent = reader.ReadUInt16();
                    reader.ReadByte();
                    reader.ReadUInt32();
                    break;
                }
                case PacketType.Pong:
                {
                    reader.ReadUInt32();
                    double sent = reader.ReadDouble();
                    PingMs = Math.Max(0, (NowSeconds() - sent) * 1000.0);
                    break;
                }
            }
        }
        catch (Exception)
        {
            // Ignore malformed packets.
        }
    }

    private void AcceptSnapshot(SnapshotPacket snapshot)
    {
        uint tick = snapshot.ServerTick;
        PlayerSnapshot[] players = snapshot.Players;
        if (tick > LatestServerTick) LatestServerTick = tick;

        if (_frames.Count == 0 || tick > _frames[^1].Tick)
        {
            _frames.Add(new SnapshotFrame { Tick = tick, Players = players, Actors = snapshot.Actors });
            if (_frames.Count > 48) _frames.RemoveAt(0);
        }

        PlayerSnapshot local = default;
        bool found = false;
        foreach (PlayerSnapshot p in players)
        {
            if (p.Id != PlayerId) continue;
            local = p;
            found = true;
            break;
        }
        if (!found) return;

        if (!HasWelcome) return;
        if (!HasState)
        {
            if (_level == null) return;
            InitializeAtSpawn();
        }

        Authoritative = local.State;
        LastAck = local.AckSeq;
        LastServerEvents = local.Events;

        if (PredictionEnabled)
            Reconcile(local);
        else
        {
            Predicted = local.State;
            _history.Clear();
        }
    }

    public void RequestReplicationToggle(ReplicationMode mode)
    {
        if (!_running || !HasWelcome) return;
        SendRaw(Wire.SerializeReplicationToggle(new ReplicationTogglePacket((byte)mode)));
    }

    public ActorSnapshot[] GetActorStates()
    {
        if (_frames.Count == 0) return Array.Empty<ActorSnapshot>();
        return _frames[^1].Actors;
    }

    private void Reconcile(PlayerSnapshot snapshot)
    {
        uint ack = snapshot.AckSeq;
        PlayerState authoritative = snapshot.State;

        HistoryEntry ackEntry = default;
        bool hasAckEntry = false;
        foreach (HistoryEntry entry in _history)
        {
            if (entry.Seq == ack)
            {
                ackEntry = entry;
                hasAckEntry = true;
                break;
            }
        }

        double error = hasAckEntry
            ? (ackEntry.State.Position - authoritative.Position).Length
            : 0;

        if (_forcedDivergence || (hasAckEntry && error > 0.02))
        {
            Corrections++;
            LastCorrectionError = _forcedDivergence ? Math.Max(error, 1.0) : error;
        }
        _forcedDivergence = false;

        PlayerState state = authoritative;
        var replay = new List<HistoryEntry>(_history.Count);
        foreach (HistoryEntry entry in _history)
        {
            if (entry.Seq <= ack) continue;
            state = MovementSimulator.Step(state, entry.Input, _config, _level, out _);
            replay.Add(entry with { State = state });
        }
        Predicted = state;
        _history.Clear();
        _history.AddRange(replay);
    }

    public void ForceDivergence()
    {
        if (!HasState) return;
        Predicted = Predicted with { Position = Predicted.Position + new Vec3(1.4, 0, 0) };
        _forcedDivergence = true;
    }

    public void ForceDashBypass()
    {
        if (!HasState) return;
        Predicted = Predicted with { DashCooldownLeft = 0, DashTicksLeft = 0 };
    }

    public List<RemotePlayerState> GetRemotePlayers()
    {
        var result = new List<RemotePlayerState>();
        if (_frames.Count == 0) return result;

        uint renderTick = LatestServerTick > 6 ? LatestServerTick - 6 : 0;
        SnapshotFrame older = _frames[0];
        SnapshotFrame newer = _frames[^1];
        foreach (SnapshotFrame frame in _frames)
        {
            if (frame.Tick <= renderTick)
            {
                older = frame;
            }
            else
            {
                newer = frame;
                break;
            }
        }

        double t = 1.0;
        if (newer.Tick > older.Tick)
            t = Math.Clamp((double)(renderTick - older.Tick) / (newer.Tick - older.Tick), 0, 1);

        foreach (PlayerSnapshot o in older.Players)
        {
            if (o.Id == PlayerId) continue;
            PlayerSnapshot n = o;
            foreach (PlayerSnapshot candidate in newer.Players)
            {
                if (candidate.Id == o.Id)
                {
                    n = candidate;
                    break;
                }
            }
            Vec3 pos = o.State.Position + (n.State.Position - o.State.Position) * t;
            ushort yaw = LerpYaw(o.State.YawQ, n.State.YawQ, t);
            bool dashing = n.State.DashTicksLeft > 0 || o.State.DashTicksLeft > 0;
            result.Add(new RemotePlayerState(o.Id, pos, yaw, n.State.OnGround, dashing));
        }
        return result;
    }

    private static ushort LerpYaw(ushort a, ushort b, double t)
    {
        int delta = b - a;
        if (delta > 32768) delta -= 65536;
        else if (delta < -32768) delta += 65536;
        int yaw = (int)Math.Round(a + delta * t) & 0xFFFF;
        return (ushort)yaw;
    }

    private void SendRaw(byte[] data)
    {
        if (_crypto == null || !_crypto.IsReady) return;
        uint sequence = _crypto.NextSequence;
        byte[] sealedData = _crypto.Seal(data, Wire.EncryptedAad(sequence));
        _emulator.QueueOutbound(Wire.SerializeEncrypted(sequence, sealedData), Stopwatch.GetTimestamp());
    }

    private void SendDirect(byte[] data)
    {
        try
        {
            _socket.Send(data, data.Length);
        }
        catch (Exception)
        {
            // Socket already closed or network unreachable.
        }
    }

    private void SendKeyExchange()
    {
        if (_crypto == null) return;
        SendDirect(Wire.SerializeKeyExchange(new KeyExchangePacket(_crypto.PublicKey)));
    }

    private void HandleKeyExchange(BinaryReader reader)
    {
        byte version = reader.ReadByte();
        if (version != NetProtocol.Version) return;
        int length = reader.ReadUInt16();
        if (length <= 0 || length > 256) return;
        byte[] publicKey = reader.ReadBytes(length);
        if (_crypto == null || _crypto.IsReady) return;
        try
        {
            _crypto.DeriveKey(publicKey);
            Log?.Invoke("Ключи: сессия установлена");
        }
        catch (Exception e)
        {
            Log?.Invoke("Ключи: ошибка " + e.Message);
        }
    }

    private static double NowSeconds() => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    public void Dispose()
    {
        if (!_running) return;
        try
        {
            if (_crypto != null && _crypto.IsReady)
            {
                uint sequence = _crypto.NextSequence;
                byte[] sealedData = _crypto.Seal(Wire.SerializeDisconnect(), Wire.EncryptedAad(sequence));
                SendDirect(Wire.SerializeEncrypted(sequence, sealedData));
            }
        }
        catch { }
        _running = false;
        try { _socket.Close(); } catch { }
        try { _receiveThread?.Join(300); } catch { }
        _socket.Dispose();
        _history.Clear();
        _frames.Clear();
        _crypto?.Dispose();
        _crypto = null;
    }
}
