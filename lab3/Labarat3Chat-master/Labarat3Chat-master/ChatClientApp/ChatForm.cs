using ChatProtocol;

namespace ChatClientApp;

public partial class ChatForm : Form
{
    private readonly ChatClient _client;
    private readonly string _endpointLabel;

    private RichTextBox _rtbFeed = null!;
    private ListBox _lstUsers = null!;
    private Label _lblOnlineHeader = null!;
    private TextBox _txtMessage = null!;
    private Button _btnSend = null!;
    private Label _lblTarget = null!;
    private Button _btnClearTarget = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _statusLabel = null!;

    public ChatForm(ChatClient client, string endpointLabel)
    {
        _client = client;
        _endpointLabel = endpointLabel;
        Text = $"LABARAT 3 CHAT — {_client.Nick}";

        BuildUi();

        _client.MessageReceived += OnMessageReceived;
        _client.Disconnected += OnDisconnected;

        foreach (var histMsg in _client.InitialHistory)
        {
            OnMessageReceived(histMsg);
        }

        if (_client.LastUsers.Count > 0)
        {
            OnMessageReceived(new ChatMessage("users", Time: ChatMessage.NowTime(), Users: _client.LastUsers));
        }

        FormClosing += (_, _) =>
        {
            _client.MessageReceived -= OnMessageReceived;
            _client.Disconnected -= OnDisconnected;
            _client.Dispose();
        };
    }

    private void BuildUi()
    {
        Size = new Size(760, 480);
        MinimumSize = new Size(580, 360);
        StartPosition = FormStartPosition.CenterScreen;

        _rtbFeed = new RichTextBox
        {
            ReadOnly = true,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Location = new Point(12, 12),
            Size = new Size(520, 355)
        };

        _lblOnlineHeader = new Label
        {
            Text = "Онлайн (0)",
            Font = new Font(Font, FontStyle.Bold),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(544, 12),
            Size = new Size(188, 20)
        };

        _lstUsers = new ListBox
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right,
            Location = new Point(544, 36),
            Size = new Size(188, 331)
        };
        _lstUsers.SelectedIndexChanged += (_, _) => UpdateRecipientLabel();

        _lblTarget = new Label
        {
            Text = "Кому: всем (кликните по участнику для личного сообщения)",
            ForeColor = Color.DimGray,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Location = new Point(12, 372),
            Size = new Size(440, 18)
        };

        _btnClearTarget = new Button
        {
            Text = "Всем",
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Location = new Point(458, 370),
            Size = new Size(74, 22)
        };
        _btnClearTarget.Click += (_, _) =>
        {
            _lstUsers.ClearSelected();
            UpdateRecipientLabel();
        };

        _txtMessage = new TextBox
        {
            PlaceholderText = "Сообщение... (Enter — отправить)",
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Location = new Point(12, 396),
            Size = new Size(620, 28)
        };
        _txtMessage.KeyDown += OnMessageKeyDown;

        _btnSend = new Button
        {
            Text = "Отправить",
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Location = new Point(640, 395),
            Size = new Size(92, 28)
        };
        _btnSend.Click += (_, _) => SendCurrentMessage();

        _statusStrip = new StatusStrip();
        _statusLabel = new ToolStripStatusLabel($"Подключено к {_endpointLabel}");
        _statusStrip.Items.Add(_statusLabel);

        Controls.AddRange([
            _rtbFeed, _lblOnlineHeader, _lstUsers,
            _lblTarget, _btnClearTarget, _txtMessage, _btnSend, _statusStrip
        ]);
    }

    private string? GetSelectedRecipient()
    {
        if (_lstUsers.SelectedItem is not string selectedNick)
            return null;

        if (string.Equals(selectedNick, _client.Nick, StringComparison.OrdinalIgnoreCase))
            return null;

        return selectedNick;
    }

    private void UpdateRecipientLabel()
    {
        string? recipient = GetSelectedRecipient();
        if (recipient is null)
        {
            _lblTarget.ForeColor = Color.DimGray;
            _lblTarget.Text = "Кому: всем (выберите участника в списке онлайн для личного сообщения)";
        }
        else
        {
            _lblTarget.ForeColor = Color.Indigo;
            _lblTarget.Text = $"Лично для: {recipient}";
        }
    }

    private void OnMessageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && !e.Shift)
        {
            e.SuppressKeyPress = true;
            SendCurrentMessage();
        }
    }

    private void SendCurrentMessage()
    {
        string text = _txtMessage.Text.Trim();
        if (string.IsNullOrEmpty(text))
            return;

        string? recipient = GetSelectedRecipient();
        if (recipient is not null)
        {
            _client.SendPrivateMessage(recipient, text);
        }
        else
        {
            _client.SendPublicMessage(text);
        }

        _txtMessage.Clear();
        _txtMessage.Focus();
    }

    private void OnMessageReceived(ChatMessage msg)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => OnMessageReceived(msg));
            return;
        }

        switch (msg.Type)
        {
            case "users":
                if (msg.Users is not null)
                {
                    string? prevSelected = GetSelectedRecipient();
                    _lstUsers.BeginUpdate();
                    _lstUsers.Items.Clear();
                    foreach (var user in msg.Users)
                    {
                        _lstUsers.Items.Add(user);
                    }
                    _lstUsers.EndUpdate();

                    if (prevSelected is not null && _lstUsers.Items.Contains(prevSelected))
                    {
                        _lstUsers.SelectedItem = prevSelected;
                    }

                    _lblOnlineHeader.Text = $"Онлайн ({_lstUsers.Items.Count})";
                    UpdateRecipientLabel();
                }
                break;

            case "system":
                AppendLine($"[{msg.Time}] ", Color.Gray, FontStyle.Regular, Color.White);
                AppendLine($"{msg.Text}\n", Color.Gray, FontStyle.Italic, Color.White);
                break;

            case "text":
                AppendLine($"{msg.Time} ", Color.Gray, FontStyle.Regular, Color.White);
                Color nickColor = string.Equals(msg.Nick, _client.Nick, StringComparison.OrdinalIgnoreCase)
                    ? Color.RoyalBlue
                    : Color.Firebrick;
                AppendLine($"{msg.Nick}: ", nickColor, FontStyle.Bold, Color.White);
                AppendLine($"{msg.Text}\n", Color.Black, FontStyle.Regular, Color.White);
                break;

            case "private":
                Color highlightBg = Color.FromArgb(255, 248, 214);
                string header = string.Equals(msg.To, _client.Nick, StringComparison.OrdinalIgnoreCase)
                    ? $"{msg.Time} {msg.Nick} → вам лично: "
                    : $"{msg.Time} Вы → {msg.To} лично: ";

                AppendLine(header, Color.DarkSlateBlue, FontStyle.Bold, highlightBg);
                AppendLine($"{msg.Text}\n", Color.Indigo, FontStyle.Bold, highlightBg);
                break;
        }
    }

    private void OnDisconnected(string reason)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => OnDisconnected(reason));
            return;
        }

        _statusLabel.Text = reason;
        _btnSend.Enabled = false;
        _txtMessage.Enabled = false;
        AppendLine($"[{ChatMessage.NowTime()}] {reason}\n", Color.Crimson, FontStyle.Bold, Color.White);
    }

    private void AppendLine(string text, Color foreColor, FontStyle style, Color backColor)
    {
        int start = _rtbFeed.TextLength;
        _rtbFeed.AppendText(text);
        _rtbFeed.Select(start, text.Length);
        _rtbFeed.SelectionColor = foreColor;
        _rtbFeed.SelectionBackColor = backColor;
        _rtbFeed.SelectionFont = new Font(_rtbFeed.Font, style);
        _rtbFeed.SelectionLength = 0;
        _rtbFeed.ScrollToCaret();
    }
}