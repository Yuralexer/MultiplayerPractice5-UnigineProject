using System;
using System.Net;
using Mp.Core.Net;
using MultiplayerPractice.Net;
using Unigine;

namespace MultiplayerPractice.Game;

/// <summary>
/// First level: connection menu. It owns only the GUI and a camera; the actual
/// network service is created here and survives the world switch.
/// </summary>
public sealed class MenuScene
{
    private NetworkService _net;
    private Gui _gui;
    private WidgetVBox _background;
    private WidgetWindow _window;
    private WidgetEditLine _nameEdit;
    private WidgetEditLine _ipEdit;
    private WidgetEditLine _portEdit;
    private WidgetLabel _status;
    private PlayerDummy _camera;
    private bool _busy;

    public void Init()
    {
        _net = NetworkService.Instance;
        _gui = Gui.GetCurrent();

        _camera = new PlayerDummy
        {
            Fov = 60.0f,
            ZNear = 0.05f,
            ZFar = 1000.0f,
            MainPlayer = true,
        };
        _camera.WorldPosition = new vec3(0, 0, 2);
        _camera.SetWorldDirection(new vec3(0, 1, 0), vec3.UP);

        Input.MouseHandle = Input.MOUSE_HANDLE.USER;
        Input.MouseCursorHide = false;

        BuildUi();
        Log.Message("MenuScene: главное меню загружено\n");

        if (!string.IsNullOrWhiteSpace(_net.AutoConnect))
            AutoConnect();
    }

    private void BuildUi()
    {
        _background = new WidgetVBox(_gui);
        _background.Background = 1;
        _background.BackgroundColor = new vec4(0.02f, 0.035f, 0.06f, 1.0f);
        _gui.AddChild(_background, Gui.ALIGN_EXPAND);

        _window = new WidgetWindow(_gui, "UNIGINE • Multiplayer Prediction Lab", 10, 10);
        _window.Width = 620;
        _window.Height = 500;
        _window.BackgroundColor = new vec4(0.055f, 0.08f, 0.12f, 0.98f);
        _window.Sizeable = false;

        var title = new WidgetLabel(_gui, "Client-Side Prediction • Server Reconciliation • Listen Server");
        title.FontSize = 17;
        _window.AddChild(title, Gui.ALIGN_EXPAND);

        var hint = new WidgetLabel(_gui,
            "Практика №4 на UNIGINE 2.22 / C#. Создайте сервер или подключитесь к уже запущенному.\n" +
            "Оба игрока видят друг друга капсулами; камера — от первого лица.");
        hint.FontSize = 13;
        _window.AddChild(hint, Gui.ALIGN_EXPAND);

        _nameEdit = AddField("Имя", _net?.PlayerName ?? "Player", 24);
        _ipEdit = AddField("IP сервера", "127.0.0.1", 24);
        _portEdit = AddField("Порт", NetProtocol.DefaultPort.ToString(), 8);

        var buttons = new WidgetHBox(_gui, 10, 8);
        var createButton = new WidgetButton(_gui, "Создать свой сервер");
        createButton.FontSize = 18;
        createButton.Flags = Gui.ALIGN_EXPAND;
        createButton.EventClicked.Connect(OnCreateServer);
        buttons.AddChild(createButton, Gui.ALIGN_EXPAND);

        var connectButton = new WidgetButton(_gui, "Подключиться");
        connectButton.FontSize = 18;
        connectButton.Flags = Gui.ALIGN_EXPAND;
        connectButton.EventClicked.Connect(OnConnect);
        buttons.AddChild(connectButton, Gui.ALIGN_EXPAND);
        _window.AddChild(buttons, Gui.ALIGN_EXPAND);

        _status = new WidgetLabel(_gui, "Готово. Для подключения укажите IP и порт сервера.");
        _status.FontSize = 14;
        _window.AddChild(_status, Gui.ALIGN_EXPAND);

        var controls = new WidgetLabel(_gui,
            "В игре: WASD — ходьба, мышь — обзор, Space — прыжок, Shift — рывок.\n" +
            "P — вкл/выкл предсказание, 1/2/0 — профили сети, F8/F9 — расхождение, F10 — меню.");
        controls.FontSize = 12;
        _window.AddChild(controls, Gui.ALIGN_EXPAND);

        _window.Arrange();
        _gui.AddChild(_window, Gui.ALIGN_OVERLAP | Gui.ALIGN_CENTER);
    }

    private WidgetEditLine AddField(string caption, string value, int width)
    {
        var row = new WidgetHBox(_gui, 8, 6);
        var label = new WidgetLabel(_gui, caption);
        label.FontSize = 15;
        label.Width = 110;
        row.AddChild(label);

        var edit = new WidgetEditLine(_gui, value);
        edit.FontSize = 16;
        edit.Width = width * 9;
        edit.Flags = Gui.ALIGN_EXPAND;
        row.AddChild(edit, Gui.ALIGN_EXPAND);
        _window.AddChild(row, Gui.ALIGN_EXPAND);
        return edit;
    }


    private void AutoConnect()
    {
        string target = _net.AutoConnect.Trim();
        string host = target;
        int port = NetProtocol.DefaultPort;
        int colon = target.LastIndexOf(':');
        if (colon > 0 && int.TryParse(target[(colon + 1)..], out int parsed))
        {
            host = target[..colon];
            port = parsed;
        }

        _busy = true;
        _status.Text = $"Автоподключение к {host}:{port}...";
        if (!_net.StartClient(host, port, string.IsNullOrWhiteSpace(_net.PlayerName) ? "Player" : _net.PlayerName))
        {
            _status.Text = "Ошибка: " + _net.LastError;
            _busy = false;
            return;
        }
        if (!World.LoadWorld("Arena"))
        {
            _net.Stop();
            _status.Text = "Не удалось загрузить Arena.world";
            _busy = false;
        }
    }

    private void OnCreateServer()
    {
        if (_busy) return;
        if (!TryReadPort(out int port)) return;

        _busy = true;
        string name = string.IsNullOrWhiteSpace(_nameEdit.Text) ? "Player" : _nameEdit.Text.Trim();
        _net.PlayerName = name;

        if (!_net.StartHost(port))
        {
            _status.Text = "Ошибка: " + _net.LastError;
            _busy = false;
            return;
        }

        _status.Text = $"Сервер запущен на порту {port}. Загрузка арены...";
        if (!World.LoadWorld("Arena"))
        {
            _net.Stop();
            _status.Text = "Не удалось загрузить Arena.world";
            _busy = false;
        }
    }

    private void OnConnect()
    {
        if (_busy) return;
        if (!TryReadPort(out int port)) return;

        string host = _ipEdit.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(host))
        {
            _status.Text = "Укажите IP сервера.";
            return;
        }
        if (!IPAddress.TryParse(host, out _) && Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            _status.Text = "Некорректный IP или имя хоста.";
            return;
        }

        _busy = true;
        string name = string.IsNullOrWhiteSpace(_nameEdit.Text) ? "Player" : _nameEdit.Text.Trim();
        _net.PlayerName = name;

        if (!_net.StartClient(host, port, name))
        {
            _status.Text = "Ошибка: " + _net.LastError;
            _busy = false;
            return;
        }

        _status.Text = $"Подключение к {host}:{port}... Загрузка арены.";
        if (!World.LoadWorld("Arena"))
        {
            _net.Stop();
            _status.Text = "Не удалось загрузить Arena.world";
            _busy = false;
        }
    }

    private bool TryReadPort(out int port)
    {
        if (!int.TryParse(_portEdit.Text?.Trim(), out port) || port < 1024 || port > 65535)
        {
            _status.Text = "Порт должен быть числом от 1024 до 65535.";
            port = 0;
            return false;
        }
        return true;
    }

    public void Update()
    {
        // The menu is passive: widgets own the input, the camera stays still.
    }

    public void Shutdown()
    {
        if (_gui != null)
        {
            if (_background != null) _gui.RemoveChild(_background);
            if (_window != null) _gui.RemoveChild(_window);
        }
        _background?.DeleteLater();
        _window?.DeleteLater();
        _background = null;
        _window = null;
        _camera?.DeleteLater();
        _camera = null;
        Input.MouseCursorHide = false;
    }
}
