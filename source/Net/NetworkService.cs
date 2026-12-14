using System;
using System.Collections.Generic;
using System.Diagnostics;
using Mp.Core.Movement;
using Mp.Core.Net;
using Unigine;

namespace MultiplayerPractice.Net;

public enum NetPendingMode
{
    None,
    Host,
    Client,
}

public sealed class NetworkService
{
    public static NetworkService Instance { get; private set; }

    public NetServer Server { get; private set; }
    public NetClient Client { get; private set; }
    public NetPendingMode Pending { get; private set; }
    public string PendingHost { get; private set; } = "127.0.0.1";
    public int PendingPort { get; private set; } = NetProtocol.DefaultPort;
    public string PlayerName { get; set; } = string.Empty;
    public string AutoConnect { get; private set; }
    public string LastError { get; private set; } = string.Empty;

    public bool IsHost => Server != null;
    public bool IsClient => Client != null;

    public static void Create()
    {
        if (Instance != null) return;
        Instance = new NetworkService();
        Instance.PlayerName = string.IsNullOrWhiteSpace(Environment.UserName) ? "Player" : Environment.UserName;
        Instance.AutoConnect = Environment.GetEnvironmentVariable("MP_AUTOCONNECT");
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (string.Equals(args[i], "-mp_connect", StringComparison.OrdinalIgnoreCase))
                Instance.AutoConnect = args[i + 1];
        }
    }

    public bool StartHost(int port)
    {
        Stop();
        LastError = string.Empty;
        try
        {
            Server = new NetServer(port);
            Server.Log = LogNet;
            Server.PlayerJoined = (id, name) => Log.Message($"NET: игрок #{id} ({name}) вошёл\n");
            Server.PlayerLeft = (id, reason) => Log.Message($"NET: игрок #{id} вышел ({reason})\n");
            string requested = Environment.GetEnvironmentVariable("MP_REPLICATION");
            if (!string.IsNullOrWhiteSpace(requested) &&
                Enum.TryParse(requested, true, out ReplicationMode mode))
                Server.ReplicationMode = mode;
            Pending = NetPendingMode.Host;
            PendingPort = port;
            PendingHost = "127.0.0.1";
            Log.Message($"NET: listen server запущен на порту {port}\n");
            return true;
        }
        catch (Exception e)
        {
            LastError = $"Не удалось занять порт {port}: {e.Message}";
            Log.Error("NET: " + LastError + "\n");
            Server = null;
            return false;
        }
    }

    public bool StartClient(string host, int port, string playerName)
    {
        Stop();
        LastError = string.Empty;
        try
        {
            Client = new NetClient { PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName };
            Client.Log = LogNet;
            Client.Connect(host, port, Client.PlayerName);
            Pending = NetPendingMode.Client;
            PendingHost = host;
            PendingPort = port;
            Log.Message($"NET: клиент подключается к {host}:{port}\n");
            return true;
        }
        catch (Exception e)
        {
            LastError = $"Не удалось подключиться к {host}:{port}: {e.Message}";
            Log.Error("NET: " + LastError + "\n");
            Client = null;
            return false;
        }
    }

    public bool StartLocalClient()
    {
        if (Server == null || Client != null) return Client != null;
        try
        {
            Client = new NetClient { PlayerName = PlayerName };
            Client.Log = LogNet;
            Client.Connect("127.0.0.1", PendingPort, PlayerName);
            Log.Message($"NET: локальный клиент подключён к 127.0.0.1:{PendingPort}\n");
            return true;
        }
        catch (Exception e)
        {
            LastError = $"Не удалось подключить локального клиента: {e.Message}";
            Log.Error("NET: " + LastError + "\n");
            Client = null;
            return false;
        }
    }

    public void AttachServerLevel(Level level, IReadOnlyList<ServerSpawn> spawns)
    {
        Server?.AttachLevel(level, spawns);
    }

    public void Update(float frameSeconds)
    {
        double now = (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
        Server?.Update(frameSeconds, now);
        Client?.Update(frameSeconds, now);
    }

    public void Stop()
    {
        Client?.Dispose();
        Client = null;
        Server?.Dispose();
        Server = null;
        Pending = NetPendingMode.None;
        LastError = string.Empty;
    }

    private static void LogNet(string message)
    {
        Log.Message("NET: " + message + "\n");
    }
}
