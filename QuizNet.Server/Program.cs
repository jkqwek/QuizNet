using System.Net;
using System.Text.Json;
using QuizNet.Server.Network;
using QuizNet.Shared.Enums;
using QuizNet.Shared.Messages;

var server = new TcpGameServer();

server.ClientConnected += client =>
{
    Console.WriteLine(
        $"Игрок подключился: {client.Id} | {client.RemoteEndPoint}"
    );
};

server.ClientDisconnected += clientId =>
{
    Console.WriteLine($"Игрок отключился: {clientId}");
};

server.MessageReceived = async (client, message) =>
{
    Console.WriteLine(
        $"Получено сообщение от {client.Id}: {message.Type}"
    );

    switch (message.Type)
    {
        case MessageType.Ping:
            await client.SendAsync(
                new ServerMessage
                {
                    Type = MessageType.Pong,
                    Payload = message.Payload
                }
            );
            break;

        default:
            await client.SendAsync(
                new ServerMessage
                {
                    Type = MessageType.Error,
                    Payload = JsonSerializer.SerializeToElement(
                        new
                        {
                            message = "Данная команда пока не реализована"
                        }
                    )
                }
            );
            break;
    }
};

try
{
    await server.StartAsync(IPAddress.Any, 5000);

    Console.WriteLine("          QUIZNET SERVER        ");
    Console.WriteLine("Сервер успешно запущен");
    Console.WriteLine("Порт: 5000");
    Console.WriteLine("Ожидание подключений...");
    Console.WriteLine("Для остановки нажмите Enter");

    Console.ReadLine();
}
finally
{
    await server.StopAsync();

    Console.WriteLine("Сервер остановлен");
}