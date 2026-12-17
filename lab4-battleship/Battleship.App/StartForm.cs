using System.Net;
using System.Net.Sockets;
using Battleship.Model;
using Battleship.Network;

namespace Battleship.App;

/// <summary>Стартовое окно: создать игру, подключиться или играть с компьютером.</summary>
public class StartForm : Form
{
    private readonly TextBox _txtName = new() { Text = "Игрок", Left = 20, Top = 38, Width = 300, MaxLength = 24 };
    private readonly TextBox _txtHost = new() { Text = "127.0.0.1", Left = 20, Top = 94, Width = 200 };
    private readonly TextBox _txtPort = new() { Text = "5000", Left = 230, Top = 94, Width = 90 };
    private readonly Button _btnHost = new() { Text = "Создать игру", Left = 20, Top = 134, Width = 145, Height = 32 };
    private readonly Button _btnJoin = new() { Text = "Подключиться", Left = 175, Top = 134, Width = 145, Height = 32 };
    private readonly Button _btnBot = new() { Text = "Играть с компьютером", Left = 20, Top = 174, Width = 300, Height = 32 };
    private readonly Button _btnCancel = new() { Text = "Отмена", Left = 235, Top = 214, Width = 85, Height = 30, Enabled = false };
    private readonly Label _lblStatus = new() { Left = 20, Top = 214, Width = 205, Height = 66 };

    private CancellationTokenSource? _cts;

    public StartForm()
    {
        Text = "Морской бой — вход";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(340, 290);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        Controls.AddRange([
            new Label { Text = "Ваше имя:", Left = 20, Top = 18, Width = 300 },
            _txtName,
            new Label { Text = "Адрес соперника:", Left = 20, Top = 74, Width = 200 },
            _txtHost,
            new Label { Text = "Порт:", Left = 230, Top = 74, Width = 90 },
            _txtPort,
            _btnHost, _btnJoin, _btnBot, _btnCancel, _lblStatus
        ]);

        _btnHost.Click += async (_, _) => await ConnectAsync(host: true);
        _btnJoin.Click += async (_, _) => await ConnectAsync(host: false);
        _btnBot.Click += (_, _) => PlayWithBot();
        _btnCancel.Click += (_, _) => _cts?.Cancel();
        FormClosing += (_, _) => _cts?.Cancel();
    }

    private string PlayerName =>
        string.IsNullOrWhiteSpace(_txtName.Text) ? "Игрок" : _txtName.Text.Trim();

    private void PlayWithBot()
    {
        var bot = new BotPlayer(TimeSpan.FromMilliseconds(600));
        OpenGame(bot, iShootFirst: true, connection: null);
    }

    private async Task ConnectAsync(bool host)
    {
        if (!int.TryParse(_txtPort.Text.Trim(), out int port) || port is <= 0 or > 65535)
        {
            ShowStatus("Некорректный порт (1..65535).", Color.Crimson);
            return;
        }

        string address = _txtHost.Text.Trim();
        if (!host && address.Length == 0)
        {
            ShowStatus("Введите адрес соперника.", Color.Crimson);
            return;
        }

        using var cts = new CancellationTokenSource();
        _cts = cts;
        SetBusy(true);
        ShowStatus(host ? $"Ждём соперника. Ваш адрес: {LocalAddresses()}" : "Подключение...", Color.DimGray);

        Connection? connection = null;
        try
        {
            connection = host
                ? await Connection.HostAsync(port, cts.Token)
                : await Connection.JoinAsync(address, port, cts.Token);

            var opponent = new NetworkPlayer(connection);
            await opponent.HandshakeAsync(PlayerName, cts.Token);

            // Первым стреляет тот, кто создал игру.
            OpenGame(opponent, iShootFirst: host, connection);
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed)
                ShowStatus(cts.IsCancellationRequested ? "Отменено." : "Сервер не отвечает.", Color.Crimson);
        }
        catch (Exception ex) when (ex is SocketException or IOException or RuleException)
        {
            ShowStatus($"Не удалось соединиться: {ex.Message}", Color.Crimson);
        }
        finally
        {
            connection?.Dispose();
            _cts = null;
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private void OpenGame(Player opponent, bool iShootFirst, Connection? connection)
    {
        ShowStatus("", Color.DimGray);
        Hide();
        using (var form = new MainForm(PlayerName, opponent, iShootFirst, connection))
        {
            form.ShowDialog();
        }
        Show();
    }

    private void SetBusy(bool busy)
    {
        _btnHost.Enabled = _btnJoin.Enabled = _btnBot.Enabled = !busy;
        _btnCancel.Enabled = busy;
    }

    private void ShowStatus(string text, Color color)
    {
        _lblStatus.ForeColor = color;
        _lblStatus.Text = text;
    }

    private static string LocalAddresses()
    {
        var list = Dns.GetHostAddresses(Dns.GetHostName())
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
            .Select(a => a.ToString())
            .ToList();

        return list.Count > 0 ? string.Join(", ", list) : "127.0.0.1";
    }
}
