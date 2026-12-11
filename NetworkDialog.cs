using System.Drawing;
using System.Net;
using System.Net.Sockets;

namespace SeaBattle;

/// <summary>Окно выбора: создать игру (хост) или подключиться к ней.</summary>
public sealed class NetworkDialog : Form
{
    private readonly RadioButton _rbHost = new() { Text = "Создать игру (ждать соперника)", Checked = true, Left = 12, Top = 12, Width = 330 };
    private readonly RadioButton _rbJoin = new() { Text = "Подключиться к игре соперника", Left = 12, Top = 38, Width = 330 };
    private readonly TextBox _myIps = new() { ReadOnly = true, Left = 12, Top = 92, Width = 336 };
    private readonly TextBox _host = new() { Text = "127.0.0.1", Left = 12, Top = 146, Width = 200, Enabled = false };
    private readonly NumericUpDown _port = new() { Minimum = 1024, Maximum = 65535, Value = NetworkOpponent.DefaultPort, Left = 228, Top = 146, Width = 120 };
    private readonly Label _status = new() { Left = 12, Top = 180, Width = 336, Height = 36 };
    private readonly Button _ok = new() { Text = "Играть", Left = 190, Top = 222, Width = 75 };
    private readonly Button _cancel = new() { Text = "Отмена", Left = 273, Top = 222, Width = 75 };
    private CancellationTokenSource? _cts;

    public NetworkOpponent? Opponent { get; private set; }

    public NetworkDialog()
    {
        Text = "Сетевая игра";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(360, 260);

        _myIps.Text = GetLocalIps();

        Controls.AddRange(new Control[]
        {
            _rbHost, _rbJoin,
            new Label { Text = "Ваш IP-адрес (сообщите его сопернику):", Left = 12, Top = 70, Width = 336 },
            _myIps,
            new Label { Text = "IP-адрес хоста:", Left = 12, Top = 124, Width = 200 },
            new Label { Text = "Порт:", Left = 228, Top = 124, Width = 120 },
            _host, _port, _status, _ok, _cancel
        });

        _rbJoin.CheckedChanged += (_, _) => _host.Enabled = _rbJoin.Checked;
        _ok.Click += OnOk;
        _cancel.Click += (_, _) => { if (_cts != null) _cts.Cancel(); else DialogResult = DialogResult.Cancel; };
        FormClosing += (_, _) => _cts?.Cancel();
    }

    private static string GetLocalIps()
    {
        try
        {
            var ips = Dns.GetHostEntry(Dns.GetHostName()).AddressList
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.ToString());
            return string.Join(", ", ips);
        }
        catch (SocketException)
        {
            return "не удалось определить";
        }
    }

    private void SetBusy(bool busy)
    {
        _ok.Enabled = !busy;
        _rbHost.Enabled = !busy;
        _rbJoin.Enabled = !busy;
        _port.Enabled = !busy;
        _host.Enabled = !busy && _rbJoin.Checked;
    }

    private async void OnOk(object? sender, EventArgs e)
    {
        string host = _host.Text.Trim();
        if (_rbJoin.Checked && host.Length == 0)
        {
            _status.Text = "Введите IP-адрес хоста.";
            return;
        }

        int port = (int)_port.Value;
        _cts = new CancellationTokenSource();
        SetBusy(true);
        try
        {
            if (_rbHost.Checked)
            {
                _status.Text = $"Ожидание соперника на порту {port}...";
                Opponent = await NetworkOpponent.HostAsync(port, _cts.Token);
            }
            else
            {
                _status.Text = "Подключение...";
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                Opponent = await NetworkOpponent.ConnectAsync(host, port, timeout.Token);
            }
            DialogResult = DialogResult.OK;
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed) _status.Text = "Отменено или истекло время ожидания.";
        }
        catch (SocketException ex)
        {
            if (!IsDisposed)
                _status.Text = ex.SocketErrorCode switch
                {
                    SocketError.AddressAlreadyInUse => "Порт занят. Выберите другой порт.",
                    SocketError.ConnectionRefused => "Отказано в соединении: проверьте IP, порт и что хост уже создал игру.",
                    SocketError.HostNotFound => "Хост не найден. Проверьте адрес.",
                    _ => $"Ошибка сети: {ex.SocketErrorCode}"
                };
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            if (!IsDisposed) SetBusy(false);
        }
    }
}
