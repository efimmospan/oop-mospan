using ChatCommon;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ChatClient
{
    public class ChatForm : Form
    {
        private ChatClient _client;
        private string _myNick;

        private RichTextBox rtbLog;
        private ListBox lbUsers;
        private TextBox txtInput;
        private Button btnSend;
        private Label lblStatus;

        public ChatForm(ChatClient client, string myNick)
        {
            _client = client;
            _myNick = myNick;

            this.Text = $"Чат — {_myNick}";
            this.Size = new Size(800, 600);
            this.StartPosition = FormStartPosition.CenterScreen;

            rtbLog = new RichTextBox() { ReadOnly = true, Location = new Point(10, 10), Size = new Size(560, 450), BackColor = Color.White };
            lbUsers = new ListBox() { Location = new Point(580, 10), Size = new Size(190, 450) };
            txtInput = new TextBox() { Location = new Point(10, 470), Size = new Size(480, 25) };
            btnSend = new Button() { Text = "Отправить", Location = new Point(500, 468), Size = new Size(100, 28) };
            lblStatus = new Label() { Text = "Подключено", Location = new Point(10, 510), AutoSize = true, ForeColor = Color.Gray };

            txtInput.KeyDown += TxtInput_KeyDown;
            btnSend.Click += BtnSend_Click;

            this.Controls.Add(rtbLog);
            this.Controls.Add(lbUsers);
            this.Controls.Add(txtInput);
            this.Controls.Add(btnSend);
            this.Controls.Add(lblStatus);

            _client.MessageReceived += OnMessage;
            _client.Disconnected += () => SafeUi(() => lblStatus.Text = "Соединение потеряно");
            this.FormClosed += (_, _) => _client.Close();
        }

        private void SafeUi(Action a)
        {
            if (InvokeRequired) BeginInvoke(a);
            else a();
        }

        private void OnMessage(ChatMessage m)
        {
            SafeUi(() =>
            {
                switch (m.Type)
                {
                    case "text":
                        // Максимально простой и надежный вывод в RichTextBox
                        rtbLog.AppendText($"{m.Time:HH:mm} {m.Nick}: {m.Text}\r\n");
                        rtbLog.ScrollToCaret();
                        break;
                    case "system":
                        rtbLog.AppendText($"{m.Time:HH:mm} {m.Text}\r\n");
                        rtbLog.ScrollToCaret();
                        break;
                    case "users":
                        lbUsers.Items.Clear();
                        if (m.Users != null)
                        {
                            foreach (var u in m.Users) lbUsers.Items.Add(u);
                        }
                        break;
                }
            });
        }

        private void SendCurrent()
        {
            string text = txtInput.Text.Trim();
            if (text.Length == 0) return;

            string? to = lbUsers.SelectedItem as string;
            _client.Send(new ChatMessage("text", _myNick, text, DateTime.Now) { To = to });
            txtInput.Clear();
        }

        private void BtnSend_Click(object sender, EventArgs e) => SendCurrent();

        private void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SendCurrent();
            }
        }
    }
}