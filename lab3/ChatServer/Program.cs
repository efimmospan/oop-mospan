using ChatServer;

var server = new ChatServer.ChatServer(5000); // Указываем полное имя, чтобы C# не путался
server.Start();
Console.WriteLine("Сервер запущен на порту 5000. Enter — остановить.");
Console.ReadLine();
server.Stop();