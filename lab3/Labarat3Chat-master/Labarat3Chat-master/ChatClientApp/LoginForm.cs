namespace ChatClientApp;

public partial class LoginForm : Form
{
    private TextBox _txtHost = null!;
    private TextBox _txtPort = null!;
    private TextBox _txtNick = null!;
    private Button _btnLogin = null!;
    private Label _lblStatus = null!;

    public LoginForm()
    {
        BuildUi();
    }

    private void BuildUi()
    {
        Text = "LABARAT 3 CHAT — Вход";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(340, 260);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var lblHost = new Label { Text = "Сервер (IP / хост):", Left = 20, Top = 18, Width = 280 };
        _txtHost = new TextBox { Text = "127.0.0.1", Left = 20, Top = 38, Width = 280 };

        var lblPort = new Label { Text = "Порт:", Left = 20, Top = 68, Width = 280 };
        _txtPort = new TextBox { Text = "5000", Left = 20, Top = 88, Width = 280 };

        var lblNick = new Label { Text = "Ник:", Left = 20, Top = 118, Width = 280 };
        _txtNick = new TextBox { Text = "", Left = 20, Top = 138, Width = 280 };

        _btnLogin = new Button { Text = "Войти", Left = 215, Top = 172, Width = 85, Height = 30 };
        _btnLogin.Click += async (_, _) => await AttemptLoginAsync();

        _lblStatus = new Label
        {
            Text = "",
            Left = 20,
            Top = 175,
            Width = 188,
            Height = 36,
            ForeColor = Color.Crimson
        };

        AcceptButton = _btnLogin;

        Controls.AddRange([lblHost, _txtHost, lblPort, _txtPort, lblNick, _txtNick, _btnLogin, _lblStatus]);
    }

    private async Task AttemptLoginAsync()
    {
        string host = _txtHost.Text.Trim();
        string nick = _txtNick.Text.Trim();

        if (string.IsNullOrWhiteSpace(host))
        {
            _lblStatus.Text = "Введите адрес сервера.";
            return;
        }

        if (!int.TryParse(_txtPort.Text.Trim(), out int port) || port is <= 0 or > 65535)
        {
            _lblStatus.Text = "Некорректный порт (1..65535).";
            return;
        }

        if (string.IsNullOrWhiteSpace(nick))
        {
            _lblStatus.Text = "Введите ник.";
            return;
        }

        _btnLogin.Enabled = false;
        _lblStatus.ForeColor = Color.DimGray;
        _lblStatus.Text = "Подключение...";

        var client = new ChatClient();
        var (ok, error) = await client.ConnectAndLoginAsync(host, port, nick);

        if (!ok)
        {
            client.Dispose();
            _btnLogin.Enabled = true;
            _lblStatus.ForeColor = Color.Crimson;
            _lblStatus.Text = error;
            return;
        }

        Hide();
        using var chatForm = new ChatForm(client, $"{host}:{port}");
        chatForm.ShowDialog();

        _btnLogin.Enabled = true;
        _lblStatus.ForeColor = Color.DimGray;
        _lblStatus.Text = "";
        Show();
    }
}