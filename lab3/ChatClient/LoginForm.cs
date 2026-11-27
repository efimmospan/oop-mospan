using ChatCommon;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ChatClient
{
    public class LoginForm : Form
    {
        private TextBox txtServer;
        private TextBox txtPort;
        private TextBox txtNick;
        private Button btnLogin;
        private Label lblError;

        public LoginForm()
        {
            // Настройка самого окна
            this.Text = "Вход в чат";
            this.Size = new Size(300, 250);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;

            // Создаем элементы и задаем им координаты (X, Y)

            Label lblServer = new Label() { Text = "Сервер:", Location = new Point(20, 20), AutoSize = true };
            txtServer = new TextBox() { Text = "127.0.0.1", Location = new Point(20, 40), Width = 240 };

            Label lblPort = new Label() { Text = "Порт:", Location = new Point(20, 70), AutoSize = true };
            txtPort = new TextBox() { Text = "5000", Location = new Point(20, 90), Width = 240 };

            Label lblNick = new Label() { Text = "Ник:", Location = new Point(20, 120), AutoSize = true };
            txtNick = new TextBox() { Text = "vasya", Location = new Point(20, 140), Width = 240 };

            btnLogin = new Button() { Text = "Войти", Location = new Point(20, 180), Width = 240, Height = 30 };
            btnLogin.Click += BtnLogin_Click; // Привязываем событие нажатия

            lblError = new Label() { ForeColor = Color.Red, Location = new Point(20, 215), AutoSize = true };

            // Добавляем все элементы на форму
            this.Controls.Add(lblServer);
            this.Controls.Add(txtServer);
            this.Controls.Add(lblPort);
            this.Controls.Add(txtPort);
            this.Controls.Add(lblNick);
            this.Controls.Add(txtNick);
            this.Controls.Add(btnLogin);
            this.Controls.Add(lblError);
        }

        private void BtnLogin_Click(object sender, EventArgs e)
        {
            string host = txtServer.Text.Trim();
            if (!int.TryParse(txtPort.Text, out int port))
            {
                lblError.Text = "Неверный порт";
                return;
            }
            string nick = txtNick.Text.Trim();
            if (nick.Length == 0)
            {
                lblError.Text = "Введите ник";
                return;
            }

            var client = new ChatClient();
            if (!client.Connect(host, port, nick))
            {
                lblError.Text = "Сервер недоступен или ник занят";
                return;
            }

            var chat = new ChatForm(client, nick);
            Hide();
            chat.FormClosed += (_, _) => Close();
            chat.Show();
        }
    }
}