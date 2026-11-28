using ChatServerApp;

int port = 5000;
if (args.Length > 0 && int.TryParse(args[0], out int customPort) && customPort is > 0 and <= 65535)
{
    port = customPort;
}

var server = new ChatServer(port);

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Console.WriteLine("\nОстановка сервера LABARAT 3 CHAT...");
    server.Stop();
};

server.Start();